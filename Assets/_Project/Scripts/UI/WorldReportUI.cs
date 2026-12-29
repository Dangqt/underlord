using System.Collections.Generic;
using System.Text;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// "Day N — what happened" cycle report panel for the WorldTicker (live-play clock). Legacy
    /// uGUI Text/Button only (no TextMeshPro), modelled on AwayDigestUI.
    ///
    /// The ticker (WorldTicker, UL.Gameplay) does not reference this class directly (UL.Gameplay
    /// cannot see UL.UI): it talks to the panel through the IWorldReportView interface —
    ///   IsVisible : true while the panel is showing (the ticker pauses while it is)
    ///   Show(report) : shows / replaces the report (title + body text built via TickReportFormat)
    /// WorldReportUI implements that interface. While a report is visible the ticker stays paused
    /// (WorldReportUI.IsVisible is one of its built-in blockers), so the next 60 s cycle starts
    /// after the panel is dismissed.
    ///
    /// Dismiss: the Continue button (bound per instance in OnEnable / removed in OnDisable) or
    /// Enter / KeypadEnter / Space / Esc while visible (legacy Input inside
    /// `#if ENABLE_LEGACY_INPUT_MANAGER`, i.e. Old or Both; compiled out under New-only). OnDisable
    /// hides the panel. Null refs: one warning at Start, those parts are skipped.
    ///
    /// Key ownership (Ada UI/UX audit M-3): UIScreenStack classifies this panel as the Meta built-in
    /// screen "world_report", but the prefab panel draws UNDER runtime-built LiveOverlay panels
    /// (vendor / container / recipe / vehicle / map / phone) which are appended last to HUD_Canvas.
    /// Legacy keys are therefore read only when the report is the ONLY open screen in the stack
    /// (CanHandleLegacyKeys): never on the frame another screen closed (UIScreenStack.ClosedThisFrame),
    /// never while another screen sits above or beneath it (a LiveOverlay panel, another Meta panel or
    /// a System panel). The Continue button keeps working whenever the panel is actually reachable.
    /// The WorldTicker also defers Show() while a screen above the HUD layer is open.
    ///
    /// Prefab wiring (HudPrefabBuilder / Mika): create an object "HUD_WorldReport" under HUD_Canvas
    /// (after HUD_Toast, before modal panels; raycast off except the Continue button):
    ///   WORLDREPORT_Panel (Image #0A0B10 alpha 0.86; hidden by default)
    ///     WORLDREPORT_Title  Text 26 Bold (titleText)
    ///     WORLDREPORT_Body   Text 20 (bodyText, multi-line)
    ///     WORLDREPORT_Continue Button + label "Continue" (dismissButton)
    ///     WORLDREPORT_Hint   Text 16 "[Enter] Continue" (hintText, optional)
    /// then call Wire(panel, titleText, bodyText, dismissButton, hintText) or assign the five
    /// serialized fields. The panel GameObject is what Show/Dismiss toggle (SetActive).
    /// </summary>
    public sealed class WorldReportUI : MonoBehaviour, IWorldReportView
    {
        /// <summary>UIScreenStack built-in screen id (UIScreenRules.ScreenIdFor("WorldReportUI")).</summary>
        public const string ScreenIdValue = "world_report";

        [Header("Panel")]
        [Tooltip("When false, periodic cycle reports stay in the Phone feed instead of interrupting live gameplay with a popup modal.")]
        [SerializeField] private bool showPopupModal = false;
        [Tooltip("WORLDREPORT_Panel. Hidden until Show(report) is called; SetActive(true/false) on show/dismiss.")]
        [SerializeField] private GameObject panel;

        [Header("Content")]
        [Tooltip("WORLDREPORT_Title: Day N — what happened.")]
        [SerializeField] private Text titleText;
        [Tooltip("WORLDREPORT_Body: income / production / event lines separated by newlines.")]
        [SerializeField] private Text bodyText;
        [Tooltip("WORLDREPORT_Continue: dismisses the report.")]
        [SerializeField] private Button dismissButton;
        [Tooltip("WORLDREPORT_Hint (optional): static hint line, set to \"[Enter] Continue\".")]
        [SerializeField] private Text hintText;

        [Header("Text")]
        [Tooltip("Maximum event lines shown in the body; extra events collapse into '+N more in the phone feed'.")]
        [SerializeField] private int maxEventLines = TickReportFormat.DefaultMaxEventLines;

        private UnityAction _dismissAction;
        private bool _buttonBound;
        private bool _warnedMissingRefs;

        /// <summary>True while the report panel is visible (IWorldReportView; the WorldTicker pauses while this is true).</summary>
        public bool IsVisible { get; private set; }

        // ------------------------------------------------------------------ wiring

        /// <summary>
        /// Programmatic wiring for the prefab builder / tests. Same five objects as the serialized
        /// fields; hintText is optional. Safe to call before OnEnable (the button is bound on enable).
        /// </summary>
        public void Wire(GameObject panelRoot, Text title, Text body, Button dismiss, Text hint = null)
        {
            panel = panelRoot;
            titleText = title;
            bodyText = body;
            dismissButton = dismiss;
            hintText = hint;
            BindButton();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panel, false);
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            BindButton();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panel, false);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            BindButton();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panel, false);
        }

        private void OnDisable()
        {
            UnbindButton();
            IsVisible = false;
            SetActiveSafe(panel, false);
        }

        private void Update()
        {
            if (!IsVisible) return;
            // M-3: no legacy keys unless this report is the only open screen (see CanHandleLegacyKeys).
            if (!CanHandleLegacyKeys()) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: dismiss through the Continue button or Dismiss().
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
            {
                Dismiss();
            }
#endif
        }

        /// <summary>
        /// M-3 legacy-key ownership gate: true only when the report is the sole open screen in
        /// UIScreenStack — Meta layer on top, TopScreenId "world_report", no other screen open
        /// (a LiveOverlay panel is drawn above this prefab panel, Meta/System panels are on top in the
        /// stack), and never on the frame another screen closed. A hidden report is never gated here
        /// (Update returns on !IsVisible first).
        /// </summary>
        private static bool CanHandleLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                if (UIScreenStack.CurrentLayer != UILayer.Meta) return false;
                if (UIScreenStack.TopScreenId != ScreenIdValue) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) continue;
                    if ((screen.ScreenId ?? "") != ScreenIdValue) return false;
                }
                return true;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private void BindButton()
        {
            if (_buttonBound || dismissButton == null) return;
            if (_dismissAction == null) _dismissAction = OnDismissClicked;
            dismissButton.onClick.RemoveListener(_dismissAction);
            dismissButton.onClick.AddListener(_dismissAction);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound) return;
            _buttonBound = false;
            if (dismissButton != null && _dismissAction != null) dismissButton.onClick.RemoveListener(_dismissAction);
        }

        private void OnDismissClicked()
        {
            if (IsVisible) Dismiss();
        }

        // ------------------------------------------------------------------ IWorldReportView

        /// <summary>
        /// Shows the cycle report (title "Day N — what happened"; body: income line, production
        /// line, the cycle's event lines, or the quiet-cycle line). Replaces a report already
        /// shown. A null report dismisses.
        /// </summary>
        public void Show(WorldCycleReport report)
        {
            if (report == null || !showPopupModal)
            {
                Dismiss();
                return;
            }

            IsVisible = true;
            SetActiveSafe(panel, true);
            ApplyStaticText();

            if (titleText != null)
            {
                string title = TickReportFormat.Title(report.day);
                if (titleText.text != title) titleText.text = title;
            }
            if (bodyText != null)
            {
                string body = FormatBody(report);
                if (bodyText.text != body) bodyText.text = body;
            }
        }

        /// <summary>Hides the report panel (the WorldTicker resumes on its next Update).</summary>
        public void Dismiss()
        {
            IsVisible = false;
            SetActiveSafe(panel, false);
        }

        // ------------------------------------------------------------------ internals

        private string FormatBody(WorldCycleReport report)
        {
            GameManager manager = GameManager.Instance;
            BalanceConfig config = manager != null ? manager.Config : null;
            if (config == null) config = new BalanceConfig(); // formatting fallback only

            List<string> eventLines = new List<string>();
            if (report.events != null)
            {
                for (int i = 0; i < report.events.Count; i++)
                {
                    string line = DigestFormat.EventLine(report.events[i], config);
                    if (!string.IsNullOrEmpty(line)) eventLines.Add(line);
                }
            }

            List<string> lines = TickReportFormat.Build(report.day, report.cleanDelta, report.dirtyDelta, report.unitsDelta, eventLines, maxEventLines);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(lines[i]);
            }
            return sb.ToString();
        }

        private void ApplyStaticText()
        {
            if (hintText != null && hintText.text != TickReportFormat.Hint) hintText.text = TickReportFormat.Hint;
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
            if (panel == null) missing += " panel";
            if (titleText == null) missing += " titleText";
            if (bodyText == null) missing += " bodyText";
            if (dismissButton == null) missing += " dismissButton";

            if (missing.Length > 0)
            {
                Debug.LogWarning("WorldReportUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
