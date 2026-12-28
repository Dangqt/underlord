using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Title screen (T-063): a full-screen overlay on top of the HUD — key art, wordmark, kicker,
    /// the Autonomy Arc tagline, Enter Ashford / Quit, and a one-line hint. Legacy uGUI
    /// Text/Image/Button only, no TextMeshPro.
    ///
    /// Presentation only: no WorldState or GameManager writes, no pause / timeScale change, no
    /// tick-driver or scene change. The world keeps running behind it; the panel covers the
    /// screen with a raycast-target background and is the LAST child of HUD_Canvas (drawn above
    /// every other panel). Dismissing just hides TITLE_Panel and raises Dismissed.
    ///
    /// Show/hide: OnEnable hides the panel; Start shows it when showOnStart is true and the
    /// required refs (panelRoot, startButton) are assigned, otherwise it stays hidden. Missing
    /// required refs: one warning at Start, panel hidden, nothing throws. Optional refs
    /// (background, titleText, kickerText, taglineText, hintText, creditText, startLabel,
    /// quitButton, quitLabel) are skipped silently when null.
    ///
    /// Dismiss (startButton.onClick, and when dismissOnAnyKey is true also Enter / Space via
    /// legacy Input inside `#if ENABLE_LEGACY_INPUT_MANAGER`, or a pointer click on any
    /// non-button part of the panel via IPointerClickHandler on this component — pointer events
    /// bubble from TITLE_Background up to the HUD_Canvas root). Quit: quitButton.onClick ->
    /// QuitGame(): static QuitHandler when set (test seam), else in the Editor
    /// UnityEditor.EditorApplication.isPlaying = false, else Application.Quit().
    ///
    /// Copy comes from the engine-free TitleFormat; startLabel reads "CONTINUE" when
    /// GameManager.Instance.SaveSystem.HasSave() is true, otherwise "ENTER ASHFORD".
    /// When TITLE_Background has no sprite, it is painted the dark backing colour so the text
    /// title stays legible on a blank background.
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class TitleScreenUI : MonoBehaviour, IPointerClickHandler
    {
        [Header("Panel")]
        [Tooltip("TITLE_Panel (last child of HUD_Canvas). Hidden in OnEnable; shown in Start when showOnStart is true.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Art and copy (optional; strings come from TitleFormat)")]
        [Tooltip("TITLE_Background. Key art sprite; with no sprite it is painted blankBackdropColor.")]
        [SerializeField] private Image background;
        [Tooltip("TITLE_Title (\"UNDERLORD\"). Leave unassigned when the background art carries a painted wordmark.")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text kickerText;      // TITLE_Kicker
        [SerializeField] private Text taglineText;     // TITLE_Tagline
        [SerializeField] private Text hintText;        // TITLE_Hint
        [SerializeField] private Text creditText;      // TITLE_Credit

        [Header("Menu")]
        [Tooltip("TITLE_Start (required). onClick -> Dismiss().")]
        [SerializeField] private Button startButton;
        [SerializeField] private Text startLabel;      // TITLE_Start_Label ("ENTER ASHFORD" / "CONTINUE")
        [Tooltip("TITLE_Quit (optional). onClick -> QuitGame().")]
        [SerializeField] private Button quitButton;
        [SerializeField] private Text quitLabel;       // TITLE_Quit_Label ("QUIT")

        [Header("Behaviour")]
        [SerializeField] private bool showOnStart = true;
        [SerializeField] private bool dismissOnAnyKey = true;

        [Header("Character select (optional)")]
        [Tooltip("CharacterSelectUI opened when ENTER is clicked (narrative update: the 20 playable characters). When assigned, Start hides the title (no Dismissed event) and opens the select screen; when empty, Start behaves as before (Dismiss).")]
        [SerializeField] private CharacterSelectUI characterSelect;

        [Header("Blank-background fallback")]
        [Tooltip("Colour applied to TITLE_Background when it has no sprite, so the text title stays legible.")]
        [SerializeField] private Color blankBackdropColor = new Color(0.03922f, 0.04314f, 0.06275f, 1f); // #0A0B10

        /// <summary>Test seam: when set, QuitGame() invokes this instead of Application.Quit(). Reset to null after use.</summary>
        public static Action QuitHandler;

        private UnityAction _startAction;
        private UnityAction _quitAction;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;

        /// <summary>True while the title panel is visible.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Same as IsShown — the public visibility flag other modals (PauseMenuUI) read.</summary>
        public bool IsVisible { get { return IsShown; } }

        /// <summary>Raised once each time a shown title screen is dismissed (never on a hidden/seed state).</summary>
        public event Action Dismissed;

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            BindButtons();
            ApplyStaticText();
            IsShown = false;
            SetActiveSafe(panelRoot, false);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            BindButtons();
            ApplyStaticText();
            if (!showOnStart || !HasRequiredRefs())
            {
                IsShown = false;
                SetActiveSafe(panelRoot, false);
                return;
            }
            Show();
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsShown = false;
            SetActiveSafe(panelRoot, false);
        }

        private void Update()
        {
            if (!IsShown) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // Active Input Handling is "Both" in this project (ProjectSettings activeInputHandler 2),
            // so legacy Input works here. Compiled out under New-only: the Start button and a
            // pointer click still dismiss. Esc quits (the hint says so: [Enter] Start · [Esc] Quit).
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                QuitGame();
                return;
            }
            if (!dismissOnAnyKey) return;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                OnStartClicked();
            }
#endif
        }

        // ------------------------------------------------------------------ pointer (click anywhere)

        /// <summary>
        /// IPointerClickHandler. A click on any non-button part of the title (the full-screen
        /// TITLE_Background) bubbles up to the HUD_Canvas root and dismisses when dismissOnAnyKey
        /// is true. Clicks on TITLE_Start / TITLE_Quit are consumed by their Buttons; clicks while
        /// the title is hidden are ignored.
        /// </summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsShown || !dismissOnAnyKey) return;
            OnStartClicked();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Shows the title overlay (fills texts, binds buttons). No-op, staying hidden, when panelRoot or startButton is missing.</summary>
        public void Show()
        {
            if (!HasRequiredRefs())
            {
                IsShown = false;
                SetActiveSafe(panelRoot, false);
                return;
            }
            BindButtons();
            ApplyStaticText();
            IsShown = true;
            SetActiveSafe(panelRoot, true);
        }

        /// <summary>
        /// Hides the title overlay and raises Dismissed once. Idempotent: calling it while hidden
        /// does nothing and raises no event. No state, pause, timeScale or scene change.
        /// </summary>
        public void Dismiss()
        {
            bool wasShown = IsShown;
            IsShown = false;
            SetActiveSafe(panelRoot, false);
            if (!wasShown) return;
            Action handler = Dismissed;
            if (handler != null) handler();
        }

        /// <summary>
        /// Quits the application: QuitHandler when set (tests), UnityEditor.EditorApplication.isPlaying
        /// = false in the Editor, Application.Quit() in a build. Does not touch game state.
        /// </summary>
        public void QuitGame()
        {
            Action hook = QuitHandler;
            if (hook != null)
            {
                hook();
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ buttons

        private void OnStartClicked()
        {
            if (characterSelect != null)
            {
                // New Game opens the character select first: hide the title without raising
                // Dismissed (the run has not started yet); CharacterSelectUI.ConfirmSelected
                // calls GameManager.NewGame(characterId).
                IsShown = false;
                SetActiveSafe(panelRoot, false);
                characterSelect.Open();
                return;
            }
            Dismiss();
        }

        /// <summary>Optional wiring seam: assign the CharacterSelectUI the Start button opens (same slot as the serialized field).</summary>
        public void WireCharacterSelect(CharacterSelectUI select)
        {
            characterSelect = select;
        }

        /// <summary>The CharacterSelectUI Start opens (null = Start only dismisses the title, v1 behaviour).</summary>
        public CharacterSelectUI CharacterSelect { get { return characterSelect; } }

        private void OnQuitClicked()
        {
            QuitGame();
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (startButton != null)
            {
                if (_startAction == null) _startAction = OnStartClicked;
                startButton.onClick.RemoveListener(_startAction);
                startButton.onClick.AddListener(_startAction);
            }
            if (quitButton != null)
            {
                if (_quitAction == null) _quitAction = OnQuitClicked;
                quitButton.onClick.RemoveListener(_quitAction);
                quitButton.onClick.AddListener(_quitAction);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (startButton != null && _startAction != null) startButton.onClick.RemoveListener(_startAction);
            if (quitButton != null && _quitAction != null) quitButton.onClick.RemoveListener(_quitAction);
        }

        // ------------------------------------------------------------------ text

        private bool HasRequiredRefs()
        {
            return panelRoot != null && startButton != null;
        }

        private void ApplyStaticText()
        {
            ApplyBackdropFallback();
            SetText(titleText, TitleFormat.Title);
            SetText(kickerText, TitleFormat.Kicker);
            SetText(taglineText, TitleFormat.TaglineLines);
            SetText(hintText, TitleFormat.HintFor(dismissOnAnyKey));
            SetText(creditText, TitleFormat.Credit);
            SetText(startLabel, TitleFormat.HasSaveLabel(HasSave()));
            SetText(quitLabel, TitleFormat.Quit);
        }

        private void ApplyBackdropFallback()
        {
            // The prefab builder assigns the key art as a sprite; a blank background (sprite == null)
            // would otherwise be an opaque white quad, so paint it the dark backing colour instead.
            if (background != null && background.sprite == null) background.color = blankBackdropColor;
        }

        private static bool HasSave()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.SaveSystem == null) return false;
            return gm.SaveSystem.HasSave();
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
            if (panelRoot == null) missing += " panelRoot";
            if (startButton == null) missing += " startButton";

            if (missing.Length > 0)
            {
                Debug.LogWarning("TitleScreenUI: unassigned required serialized field(s):" + missing + ". The title screen is hidden.");
            }
        }
    }
}
