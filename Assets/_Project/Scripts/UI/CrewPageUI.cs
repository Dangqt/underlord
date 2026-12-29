using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// L2 crew page (hud-spec section 20.2): the "CREW" page inside the burner phone — one row per
    /// hired crew member (GameManager.Crew order, capped at 4), with name · role, loyalty band +
    /// number, the band bar and the wage / days-unpaid warning. Legacy uGUI Text/Image only, no TMP.
    ///
    /// Host: sits on the HUD_Canvas root next to PhoneController (which shows/hides it via its
    /// optional crewPageUI reference: C while the phone is open). It can also be driven directly
    /// with Show() / Hide() / Toggle().
    ///
    /// Read-only over Core: reads GameManager.Instance.Crew (underlingId, loyalty, wagePerDay,
    /// daysUnpaid), GameManager.Instance.GetWagePerDay(id) and Catalog.FindUnderlink(id) for the
    /// display name; the Copy/rules come from the engine-free CrewFormat. Subscribes
    /// GameEvents.OnCrewChanged + OnStateReplaced in OnEnable, unsubscribes in OnDisable; refreshes
    /// on Show, on those events (while shown) and on a light 4 Hz poll while shown (for wage /
    /// clean-cash changes the event does not carry). Never writes WorldState.
    ///
    /// Hidden by default: the page object is deactivated in OnEnable / Start; a null crewPage hides
    /// and logs one warning at Start; any missing optional ref is skipped silently.
    /// Serialized fields (exact names for Mika, hud-spec section 20.5):
    ///   crewPage, crewTitle, emptyText, hintText,
    ///   row1Root..row4Root, row1Name..row4Name, row1Loyalty..row4Loyalty,
    ///   row1BarFill..row4BarFill, row1Wage..row4Wage, row1Warning..row4Warning   (4 + 4 x 6 = 28)
    ///
    /// Bar fill: row{i}BarFill is an Image whose RectTransform is anchored inside
    /// PHONE_Crew_Row_{i}_BarBack with anchorMin (0, 0) and anchorMax (fraction, 1) — this
    /// component writes anchorMax.x = loyalty / 100 and tints the Image by band.
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class CrewPageUI : MonoBehaviour
    {
        /// <summary>Refresh poll interval while the page is shown (unscaled seconds).</summary>
        public const float PollSeconds = 0.25f;

        [Header("Crew page (PHONE_Crew_Page, hidden by default)")]
        [Tooltip("PHONE_Crew_Page. Hidden in OnEnable/Start; shown by Show() or PhoneController while the phone is open.")]
        [SerializeField] private GameObject crewPage;
        [SerializeField] private Text crewTitle;       // PHONE_Crew_Title ("CREW")
        [SerializeField] private Text emptyText;       // PHONE_Crew_Empty ("No crew yet — …")
        [SerializeField] private Text hintText;        // PHONE_Crew_Hint ("[C] close crew")

        [Header("Row 1")]
        [SerializeField] private GameObject row1Root;
        [SerializeField] private Text row1Name;
        [SerializeField] private Text row1Loyalty;
        [SerializeField] private Image row1BarFill;
        [SerializeField] private Text row1Wage;
        [SerializeField] private Text row1Warning;

        [Header("Row 2")]
        [SerializeField] private GameObject row2Root;
        [SerializeField] private Text row2Name;
        [SerializeField] private Text row2Loyalty;
        [SerializeField] private Image row2BarFill;
        [SerializeField] private Text row2Wage;
        [SerializeField] private Text row2Warning;

        [Header("Row 3")]
        [SerializeField] private GameObject row3Root;
        [SerializeField] private Text row3Name;
        [SerializeField] private Text row3Loyalty;
        [SerializeField] private Image row3BarFill;
        [SerializeField] private Text row3Wage;
        [SerializeField] private Text row3Warning;

        [Header("Row 4")]
        [SerializeField] private GameObject row4Root;
        [SerializeField] private Text row4Name;
        [SerializeField] private Text row4Loyalty;
        [SerializeField] private Image row4BarFill;
        [SerializeField] private Text row4Wage;
        [SerializeField] private Text row4Warning;

        // palette (hud-spec section 20.2): phone cream / amber / red warn
        private static readonly Color Cream = new Color(0.96078f, 0.94510f, 0.90196f, 1f); // #F5F1E6
        private static readonly Color Amber = new Color(1f, 0.82353f, 0.47843f, 1f);       // #FFD27A
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);         // #FF9A8C

        private readonly string[] _rowText = new string[CrewFormat.MaxRows];
        private bool _warnedMissingRefs;
        private float _nextPollTime;

        /// <summary>True while the crew page is being shown (by Show() / PhoneController).</summary>
        public bool IsShown { get; private set; }

        /// <summary>Number of row slots the page provides (4 = CrewFormat.MaxRows).</summary>
        public int RowCount { get { return CrewFormat.MaxRows; } }

        /// <summary>Number of rows currently shown (0..min(crew count, 4)).</summary>
        public int VisibleRows { get; private set; }

        /// <summary>
        /// Test read-out of one row (1-based, 1..4): "Name | Loyalty | Wage | Warning" as rendered,
        /// or "" when the row is hidden. Reads the same strings RefreshNow() wrote.
        /// </summary>
        public string RowText(int rowNumber)
        {
            if (rowNumber < 1 || rowNumber > CrewFormat.MaxRows) return "";
            return _rowText[rowNumber - 1] ?? "";
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            IsShown = false;
            SetActiveSafe(crewPage, false);
            for (int i = 0; i < _rowText.Length; i++) _rowText[i] = "";
        }

        private void OnEnable()
        {
            GameEvents.OnCrewChanged -= HandleCrewChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnCrewChanged += HandleCrewChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            IsShown = false;
            SetActiveSafe(crewPage, false);
            ApplyStaticText();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            ApplyStaticText();
            IsShown = false;
            SetActiveSafe(crewPage, false);
        }

        private void OnDisable()
        {
            GameEvents.OnCrewChanged -= HandleCrewChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            IsShown = false;
            SetActiveSafe(crewPage, false);
        }

        private void Update()
        {
            if (!IsShown) return;
            if (Time.unscaledTime < _nextPollTime) return;
            _nextPollTime = Time.unscaledTime + PollSeconds;
            RefreshNow();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Shows the crew page and refreshes it now. No-op (stays hidden) when crewPage is null.</summary>
        public void Show()
        {
            if (crewPage == null)
            {
                IsShown = false;
                return;
            }
            RefreshNow();
            IsShown = true;
            SetActiveSafe(crewPage, true);
            _nextPollTime = Time.unscaledTime + PollSeconds;
        }

        /// <summary>Hides the crew page.</summary>
        public void Hide()
        {
            IsShown = false;
            SetActiveSafe(crewPage, false);
        }

        /// <summary>Shows the crew page when hidden, hides it when shown.</summary>
        public void Toggle()
        {
            if (IsShown) Hide();
            else Show();
        }

        /// <summary>
        /// Re-reads GameManager.Instance.Crew and rewrites every row (and the empty state).
        /// Safe without a GameManager (no crew → empty line, rows hidden).
        /// </summary>
        public void RefreshNow()
        {
            ApplyStaticText();

            GameManager gm = GameManager.Instance;
            IReadOnlyList<UnderlingAssignment> crew = null;
            if (gm != null && gm.State != null && gm.State.player != null) crew = gm.Crew;
            int total = crew != null ? crew.Count : 0;

            GameObject[] roots = { row1Root, row2Root, row3Root, row4Root };
            Text[] names = { row1Name, row2Name, row3Name, row4Name };
            Text[] loyalties = { row1Loyalty, row2Loyalty, row3Loyalty, row4Loyalty };
            Image[] fills = { row1BarFill, row2BarFill, row3BarFill, row4BarFill };
            Text[] wages = { row1Wage, row2Wage, row3Wage, row4Wage };
            Text[] warnings = { row1Warning, row2Warning, row3Warning, row4Warning };

            int shown = 0;
            for (int i = 0; i < CrewFormat.MaxRows; i++)
            {
                bool visible = i < total;
                if (!visible)
                {
                    _rowText[i] = "";
                    if (roots[i] != null) SetActiveSafe(roots[i], false);
                    continue;
                }

                UnderlingAssignment a = crew[i];
                string id = a != null ? (a.underlingId ?? "") : "";
                string display = id;
                UnderlinkData def = gm != null && gm.Catalog != null ? gm.Catalog.FindUnderlink(id) : null;
                if (def != null && !string.IsNullOrEmpty(def.displayName)) display = def.displayName;
                string role = CrewFormat.RoleFor(id);
                int loyalty = a != null ? a.loyalty : 0;
                int daysUnpaid = a != null ? a.daysUnpaid : 0;
                int wage = gm != null ? gm.GetWagePerDay(id) : 0;

                string nameLine = CrewFormat.RowName(display, role);
                string loyaltyLine = CrewFormat.RowLoyalty(loyalty);
                string wageLine = CrewFormat.RowWage(wage, daysUnpaid);
                string warningLine = CrewFormat.WarningLine(daysUnpaid, loyalty);
                CrewFormat.CrewTone bandTone = CrewFormat.BandTone(loyalty);

                SetText(names[i], nameLine);
                SetText(loyalties[i], loyaltyLine);
                if (loyalties[i] != null) loyalties[i].color = ColourOf(bandTone);

                if (fills[i] != null)
                {
                    fills[i].color = ColourOf(bandTone);
                    SetFill(fills[i], CrewFormat.BarFraction(loyalty));
                }

                SetText(wages[i], wageLine);
                SetText(warnings[i], warningLine);
                if (warnings[i] != null)
                {
                    warnings[i].color = ColourOf(CrewFormat.WarningTone(daysUnpaid, loyalty));
                    SetActiveSafe(warnings[i].gameObject, warningLine.Length > 0);
                }

                if (roots[i] != null) SetActiveSafe(roots[i], true);

                _rowText[i] = nameLine + " | " + loyaltyLine + " | " + wageLine + (warningLine.Length > 0 ? " | " + warningLine : " |");
                shown++;
            }

            VisibleRows = shown;
            if (emptyText != null)
            {
                SetText(emptyText, CrewFormat.EmptyLine);
                SetActiveSafe(emptyText.gameObject, shown == 0);
            }
        }

        // ------------------------------------------------------------------ events

        private void HandleCrewChanged(string underlingId, int loyalty, int daysUnpaid)
        {
            if (IsShown) RefreshNow();
        }

        private void HandleStateReplaced()
        {
            if (IsShown) RefreshNow();
        }

        // ------------------------------------------------------------------ rendering helpers

        private void ApplyStaticText()
        {
            SetText(crewTitle, CrewFormat.Title);
            SetText(emptyText, CrewFormat.EmptyLine);
            SetText(hintText, CrewFormat.Hint);
        }

        private static Color ColourOf(CrewFormat.CrewTone tone)
        {
            switch (tone)
            {
                case CrewFormat.CrewTone.Amber: return Amber;
                case CrewFormat.CrewTone.Red: return Red;
                case CrewFormat.CrewTone.Cream: return Cream;
                default: return Cream;
            }
        }

        private static void SetFill(Image fill, float fraction)
        {
            RectTransform rt = fill != null ? fill.rectTransform : null;
            if (rt == null) return;
            float f = float.IsNaN(fraction) ? 0f : (fraction < 0f ? 0f : (fraction > 1f ? 1f : fraction));
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;

            string missing = "";
            if (crewPage == null) missing += " crewPage";

            if (missing.Length > 0)
            {
                Debug.LogWarning("CrewPageUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
