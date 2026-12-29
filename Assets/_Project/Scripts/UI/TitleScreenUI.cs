using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Title screen main menu (T-063 → UI upgrade → Phase 1): full-screen overlay on top of the
    /// HUD — key art, wordmark, kicker, THE RETURN hook, and a FIVE-row menu:
    ///   0 CONTINUE  (disabled + muted "No saves yet." when no save exists)
    ///   1 NEW GAME  (existing character-select path: characterSelect.Open(), or Dismiss when unwired)
    ///   2 LOAD      (LoadHandler or muted "No saves yet." / "Load unavailable.")
    ///   3 SETTINGS  (SettingsHandler or muted "Settings unavailable.")
    ///   4 QUIT      (QuitGame: QuitHandler seam / Editor / Application.Quit())
    /// Legacy uGUI Text/Image/Button only, no TextMeshPro. Copy comes from TitleFormat.
    ///
    /// Show/hide: OnEnable hides the panel; Start shows it when showOnStart is true and panelRoot
    /// is assigned. Missing panelRoot: one warning at Start, panel hidden, nothing throws. The
    /// title no longer dismisses on any key or a background click: it is a menu. Legacy keys while
    /// shown (inside `#if ENABLE_LEGACY_INPUT_MANAGER`): W/S or Up/Down move (wrap), Enter /
    /// KeypadEnter / Space / E confirm, Esc quits. Mouse: hover selects a row (TitleRowHover),
    /// click selects + confirms (Button.onClick).
    ///
    /// Prefab path / runtime rows: when the prefab wires a legacy 2-row menu (TITLE_Start +
    /// TITLE_Quit) or fewer than 5 row nodes, a 5-row menu is built at runtime under the serialized
    /// menuRoot (TITLE_Menu) or panelRoot: TITLE_Row_1..5 pills (UiKit ui_pill, 5 rows) with
    /// TITLE_Row_n_Label, plus TITLE_Feedback — the legacy buttons are deactivated. Row tones:
    /// Primary (Continue / New Game) amber fill + ink text, Normal panel-2 + cream, Selected
    /// cream fill + ink text (plus the "> " text marker), Disabled panel-2 + muted text. A 5-row
    /// prefab can be bound with WireMenu(menuRoot, buttons, images, labels, feedback).
    ///
    /// Hooks (static, same style as PauseMenuUI; UiHooksBinder wires them at runtime):
    ///   ContinueHandler : () => bool — loads the latest save (+ dismisses the title). Tried first;
    ///                     false falls through to the direct GameManager path.
    ///   LoadHandler     : () => SaveLoadUI.OpenLoad() != null
    ///   SettingsHandler : () => SettingsUI.Open() (resolved via Instance or FindFirstObjectByType)
    ///   CreditsHandler  : () => CreditsUI.OpenIfAvailable() != null ([C] while the title is top-most;
    ///                     fallback CreditsUI.OpenIfAvailable() when unwired)
    /// Direct Continue (no hook): GameManager.Instance.Slots.LatestSlot() → gm.LoadGame(slot) →
    /// Dismiss(); failure shows "Load failed — &lt;error&gt;" in red and stays on the title.
    ///
    /// The world keeps running behind the title (no pause / timeScale change). The screen is
    /// classified by UIScreenRules as LiveOverlay "title" (cursor free, timeScale 1.0).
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

        [Header("Menu (optional 5-row wiring; runtime rows are built when fewer than 5 are bound)")]
        [Tooltip("TITLE_Menu root the runtime 5-row menu is parented under (falls back to panelRoot).")]
        [SerializeField] private RectTransform menuRoot;
        [Tooltip("Optional 5-row prefab bindings (TITLE_Row_1..5) — buttons, pill images, labels, feedback.")]
        [SerializeField] private Button[] rowButtons = new Button[0];
        [SerializeField] private Image[] rowImages = new Image[0];
        [SerializeField] private Text[] rowLabels = new Text[0];
        [SerializeField] private Text feedbackText;    // TITLE_Feedback (optional)

        [Header("Legacy 2-row prefab (TITLE_Start / TITLE_Quit) — kept for the existing prefab")]
        [Tooltip("TITLE_Start (legacy New Game button). Deactivated when the runtime 5-row menu replaces the 2-row menu.")]
        [SerializeField] private Button startButton;
        [SerializeField] private Text startLabel;      // TITLE_Start_Label
        [Tooltip("TITLE_Quit (legacy Quit button). Deactivated when the runtime 5-row menu replaces the 2-row menu.")]
        [SerializeField] private Button quitButton;
        [SerializeField] private Text quitLabel;       // TITLE_Quit_Label

        [Header("Behaviour")]
        [SerializeField] private bool showOnStart = true;
        // (The old dismissOnAnyKey flag was retired with the 5-row menu: the title no longer dismisses on any key/click.)

        [Header("Character select (optional)")]
        [Tooltip("CharacterSelectUI opened by New Game. When assigned, New Game hides the title (no Dismissed event) and opens the select screen; when empty, New Game behaves as before (Dismiss).")]
        [SerializeField] private CharacterSelectUI characterSelect;

        [Header("Blank-background fallback")]
        [Tooltip("Colour applied to TITLE_Background when it has no sprite, so the text title stays legible.")]
        [SerializeField] private Color blankBackdropColor = new Color(0.03922f, 0.04314f, 0.06275f, 1f); // #0A0B10

        /// <summary>Test seam: when set, QuitGame() invokes this instead of Application.Quit(). Reset to null after use.</summary>
        public static Action QuitHandler;

        /// <summary>Optional Continue hook: returns true when it loaded the latest save and dismissed the title. False falls through to the direct GameManager path.</summary>
        public static Func<bool> ContinueHandler;

        /// <summary>Optional Load hook (SaveLoadUI Load mode): returns true when it opened the load screen. Null -> muted "No saves yet." / "Load unavailable.".</summary>
        public static Func<bool> LoadHandler;

        /// <summary>Optional Settings hook (SettingsUI): returns true when it opened the settings modal. Null -> muted "Settings unavailable.".</summary>
        public static Func<bool> SettingsHandler;

        /// <summary>
        /// Credits hook ([C] on the title; T-52 credits addendum): () =&gt; bool. UiHooksBinder wires
        /// it to () =&gt; CreditsUI.OpenIfAvailable() != null. When null, OpenCredits() falls back to
        /// CreditsUI.OpenIfAvailable() directly (no feedback line; the key is simply a no-op when no
        /// CreditsUI exists).
        /// </summary>
        public static Func<bool> CreditsHandler;

        private UnityAction _startAction;
        private UnityAction _quitAction;
        private UnityAction[] _rowActions;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;
        private bool _menuReady;
        private bool _runtimeMenu;
        private int _selected = TitleFormat.ContinueIndex;
        private bool _hasSave;
        private string _feedback = "";
        private bool _feedbackOk = true;
        private bool _feedbackMuted = false;

        /// <summary>True while the title panel is visible.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Same as IsShown — the public visibility flag other modals and UIScreenStack read.</summary>
        public bool IsVisible { get { return IsShown; } }

        /// <summary>Raised once each time a shown title screen is dismissed (never on a hidden/seed state).</summary>
        public event Action Dismissed;

        /// <summary>Selected row 0..4 (0 Continue, 1 New Game, 2 Load, 3 Settings, 4 Quit).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Last feedback line ("No saves yet." / "Settings unavailable." / "Load failed — …"); "" when clean.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback is a muted unavailable note.</summary>
        public bool FeedbackIsMuted { get { return _feedback.Length > 0 && _feedbackMuted; } }

        /// <summary>True when the feedback is an error (red).</summary>
        public bool FeedbackIsError { get { return _feedback.Length > 0 && !_feedbackOk && !_feedbackMuted; } }

        /// <summary>True when Continue has a save to load (Continue / New Game availability re-read on Show()/Refresh()).</summary>
        public bool HasContinue { get { return _hasSave; } }

        /// <summary>True when the 5-row menu was built at runtime (no 5-row prefab wiring).</summary>
        public bool UsesRuntimeMenu { get { return _runtimeMenu; } }

        /// <summary>Row count of the title menu (5).</summary>
        public static int RowCount { get { return TitleFormat.RowCount; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            BindButtons();
            ApplyStaticText();
            IsShown = false;
            UiTransition.Deactivate(panelRoot);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            EnsureMenu();
            BindButtons();
            ApplyStaticText();
            if (!showOnStart || !HasRequiredRefs())
            {
                IsShown = false;
                UiTransition.Deactivate(panelRoot);
                return;
            }
            Show();
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsShown = false;
            UiTransition.Deactivate(panelRoot);
        }

        private void Update()
        {
            if (!IsShown) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // The title is a Layer-2 (Meta) menu: it owns the keys while it is the top screen; a System/Meta screen opened
            // above it (Credits, Settings, Confirm, Pause, Character Select ...) or a screen that closed this frame takes them.
            if (UIScreenStack.ClosedThisFrame) return;
            if (UIScreenStack.CurrentLayer >= UILayer.System) return;
            if (UIScreenStack.CurrentLayer >= UILayer.Meta && UIScreenStack.TopScreenId != "title") return;
            // Legacy Input (Active Input Handling = Both). Under New-only the rows still work via
            // mouse clicks / the public API.
            if (Input.GetKeyDown(KeyCode.Escape)) { QuitGame(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.C)) { OpenCredits(); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E))
            {
                Confirm();
            }
#endif
        }

        /// <summary>
        /// [C] Credits (T-52 credits addendum): CreditsHandler when wired (returns its result,
        /// exceptions -> false), else CreditsUI.OpenIfAvailable() != null. Leaves the 5-row title
        /// menu untouched (the title stays shown underneath the Meta credits screen; Esc there
        /// closes Credits and returns to the title). True when the credits opened.
        /// </summary>
        public bool OpenCredits()
        {
            if (!IsShown) return false;
            Func<bool> hook = CreditsHandler;
            if (hook != null)
            {
                try { return hook(); }
                catch (Exception) { return false; }
            }
            try { return CreditsUI.OpenIfAvailable() != null; }
            catch (Exception) { return false; }
        }

        // ------------------------------------------------------------------ pointer

        /// <summary>IPointerClickHandler: kept for EventSystem compatibility; background clicks no longer start the game (the title is a menu).</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Shows the title menu: builds the 5-row menu if needed, refreshes Continue availability and fills texts. No-op, staying hidden, when panelRoot is missing.</summary>
        public void Show()
        {
            if (!HasRequiredRefs())
            {
                IsShown = false;
                UiTransition.Deactivate(panelRoot);
                return;
            }
            EnsureMenu();
            BindButtons();
            // Backdrop: main-menu fix — the key art T_TitleBg_AshfordDusk (the Rusty Spur street at dusk) had been left at
            // alpha 0 by the UI restyle, so the bright live world (lit motel room walls, HUD, auto-opened panels) showed
            // straight through the title and made it look washed out. Show the key art again at full opacity and drop the
            // left/bottom dark shades that only existed to keep the text legible over the live scene.
            if (background != null) background.color = background.sprite != null ? Color.white : blankBackdropColor;
            if (panelRoot != null)
            {
                Transform shadeL = panelRoot.transform.Find("TITLE_Shade");
                if (shadeL != null) shadeL.gameObject.SetActive(false);
                Transform shadeB = panelRoot.transform.Find("TITLE_ShadeBottom");
                if (shadeB != null) shadeB.gameObject.SetActive(false);
            }
            _selected = TitleFormat.ContinueIndex;
            _feedback = "";
            _feedbackMuted = false;
            _feedbackOk = true;
            Refresh();
            IsShown = true;
            UiTransition.Activate(panelRoot);
        }

        /// <summary>
        /// Hides the title overlay and raises Dismissed once. Idempotent: calling it while hidden
        /// does nothing and raises no event. No state, pause, timeScale or scene change.
        /// </summary>
        public void Dismiss()
        {
            bool wasShown = IsShown;
            IsShown = false;
            UiTransition.Deactivate(panelRoot);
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

        /// <summary>Re-reads Continue availability and repaints every row / the feedback line from the current state.</summary>
        public void Refresh()
        {
            EnsureMenu();
            _hasSave = ResolveHasSave();
            ApplyStaticText();
            for (int i = 0; i < TitleFormat.RowCount; i++)
            {
                bool selected = i == _selected;
                TitleRowTone tone = TitleFormat.ToneOf(i, selected, _hasSave);
                Text label = RowLabelNode(i);
                if (label != null)
                {
                    SetText(label, TitleFormat.RowLine(i, selected));
                    label.color = TextColor(tone);
                }
                Image img = RowImageNode(i);
                if (img != null) UiKit.Style(img, UiKit.Pill(), FillColor(tone), true);
            }
            if (feedbackText != null)
            {
                SetText(feedbackText, _feedback);
                feedbackText.color = _feedbackMuted ? UiKit.Muted : (_feedbackOk ? UiKit.Green : UiKit.Red);
                SetActiveSafe(feedbackText.gameObject, _feedback.Length > 0);
            }
        }

        /// <summary>Selects row `index` (clamped 0..4); clears the feedback line when the row changes.</summary>
        public void Select(int index)
        {
            int max = TitleFormat.RowCount - 1;
            int next = index < 0 ? 0 : (index > max ? max : index);
            if (next == _selected) return;
            _selected = next;
            _feedback = "";
            _feedbackMuted = false;
            Refresh();
        }

        /// <summary>Moves the selection by delta with wrap-around (W/S, Up/Down, mouse hover).</summary>
        public void MoveSelection(int delta)
        {
            int next = TitleFormat.NextIndex(_selected, delta, TitleFormat.RowCount);
            if (next == _selected) return;
            _selected = next;
            _feedback = "";
            _feedbackMuted = false;
            Refresh();
        }

        /// <summary>Enter / click on the selected row. Returns true when the action ran (loaded, opened, closed or quit).</summary>
        public bool Confirm()
        {
            if (!IsShown) return false;
            switch (_selected)
            {
                case TitleFormat.ContinueIndex: return ActContinue();
                case TitleFormat.NewGameIndex: return ActNewGame();
                case TitleFormat.LoadIndex: return ActLoad();
                case TitleFormat.SettingsIndex: return ActSettings();
                case TitleFormat.QuitIndex: return ActQuit();
                default: return false;
            }
        }

        /// <summary>
        /// Continue: muted "No saves yet." when no save exists. Otherwise ContinueHandler is tried
        /// first (true = loaded + title dismissed); when it is absent or returns false the direct
        /// path runs: GameManager.Instance.Slots.LatestSlot() -> gm.LoadGame(slot) -> Dismiss().
        /// A failed load shows "Load failed — &lt;error&gt;" in red and leaves the title up.
        /// </summary>
        public bool ActContinue()
        {
            Refresh();
            if (!_hasSave)
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            Func<bool> hook = ContinueHandler;
            if (hook != null)
            {
                bool handled = false;
                try { handled = hook(); }
                catch (Exception) { handled = false; }
                if (handled)
                {
                    ClearFeedback();
                    return true;
                }
            }
            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            string slot = "";
            if (gm.Slots != null) slot = gm.Slots.LatestSlot();
            else if (gm.SaveSystem != null && gm.SaveSystem.HasSave()) slot = SaveSystem.DefaultSlot;
            if (string.IsNullOrEmpty(slot))
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            SaveLoadResult result = gm.LoadGame(slot);
            if (result == null || !result.success || result.state == null)
            {
                SetFeedback(TitleFormat.LoadFailedLine(result != null ? result.error : ""), false, false);
                return false;
            }
            ClearFeedback();
            Dismiss();
            return true;
        }

        /// <summary>New Game: opens the CharacterSelectUI when assigned (hiding the title without Dismissed), else Dismiss().</summary>
        public bool ActNewGame()
        {
            if (characterSelect != null)
            {
                // New Game opens the character select first: hide the title without raising
                // Dismissed (the run has not started yet); CharacterSelectUI.ConfirmSelected
                // calls GameManager.NewGame(characterId).
                IsShown = false;
                UiTransition.Deactivate(panelRoot);
                characterSelect.Open();
                return true;
            }
            Dismiss();
            return true;
        }

        /// <summary>Load: LoadHandler when wired; otherwise muted "No saves yet." (no save) or "Load unavailable." (no hook).</summary>
        public bool ActLoad()
        {
            Refresh();
            if (!_hasSave)
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            return RunHook(LoadHandler, TitleFormat.LoadUnavailableLine);
        }

        /// <summary>Settings: SettingsHandler when wired; otherwise muted "Settings unavailable.".</summary>
        public bool ActSettings()
        {
            return RunHook(SettingsHandler, TitleFormat.SettingsUnavailableLine);
        }

        /// <summary>Quit: QuitGame() (QuitHandler seam / Editor / Application.Quit()).</summary>
        public bool ActQuit()
        {
            QuitGame();
            return true;
        }

        // ------------------------------------------------------------------ wiring (prefab builder / tests)

        /// <summary>Optional wiring seam: assign the CharacterSelectUI New Game opens (same slot as the serialized field).</summary>
        public void WireCharacterSelect(CharacterSelectUI select)
        {
            characterSelect = select;
        }

        /// <summary>The CharacterSelectUI New Game opens (null = New Game dismisses the title, v1 behaviour).</summary>
        public CharacterSelectUI CharacterSelect { get { return characterSelect; } }

        /// <summary>
        /// Programmatic wiring for a 5-row prefab title menu: TITLE_Menu root, row buttons/images/
        /// labels (TITLE_Row_1..5) and the feedback text. Marks the menu as wired (no runtime rows).
        /// </summary>
        public void WireMenu(RectTransform menu, Button[] buttons, Image[] images, Text[] labels, Text feedback)
        {
            menuRoot = menu;
            rowButtons = buttons ?? new Button[0];
            rowImages = images ?? new Image[0];
            rowLabels = labels ?? new Text[0];
            feedbackText = feedback;
            _rowActions = null;
            _buttonsBound = false;
            _menuReady = rowButtons.Length >= TitleFormat.RowCount;
            _runtimeMenu = false;
            BindButtons();
        }

        // ------------------------------------------------------------------ menu build

        private void EnsureMenu()
        {
            if (_menuReady) return;
            if (HasWiredRows())
            {
                _menuReady = true;
                return;
            }
            BuildRuntimeMenu();
            _menuReady = true;
        }

        private bool HasWiredRows()
        {
            return rowButtons != null && rowButtons.Length >= TitleFormat.RowCount
                && rowLabels != null && rowLabels.Length >= TitleFormat.RowCount;
        }

        /// <summary>
        /// Builds the 5-row title menu in code: deactivates the legacy 2-row buttons (TITLE_Start /
        /// TITLE_Quit) and creates TITLE_Row_1..5 (Button + ui_pill Image + TITLE_Row_n_Label) +
        /// TITLE_Feedback. Rows copy the legacy start button's RectTransform layout (anchors,
        /// pivot, size, x; stacked downward with a 10 px gap) when one is wired; otherwise a
        /// centred 420x52 stack is created under the parent.
        /// </summary>
        public void BuildRuntimeMenu()
        {
            if (HasWiredRows()) return;
            // The prefab layout keeps the menu card in TITLE_Menu (bottom-right). Without menuRoot the runtime rows
            // used to be parented to the full-screen TITLE_Panel while copying TITLE_Start's TopLeft coordinates,
            // which dropped the whole 5-row menu into the top-left corner on top of the wordmark. Resolve the
            // TITLE_Menu child automatically when the field is not wired.
            if (menuRoot == null && panelRoot != null)
            {
                Transform found = panelRoot.transform.Find("TITLE_Menu");
                if (found is RectTransform) menuRoot = (RectTransform)found;
            }
            Transform parent = menuRoot != null ? (Transform)menuRoot : (panelRoot != null ? panelRoot.transform : transform);
            if (parent == null) parent = transform;

            // Legacy 2-row prefab buttons are replaced by the 5-row menu.
            if (startButton != null && startButton.gameObject != null) SetActiveSafe(startButton.gameObject, false);
            if (quitButton != null && quitButton.gameObject != null) SetActiveSafe(quitButton.gameObject, false);

            RectTransform baseRt = startButton != null ? startButton.GetComponent<RectTransform>() : null;
            bool hasBase = baseRt != null;
            Vector2 baseAnchorMin = hasBase ? baseRt.anchorMin : new Vector2(0.5f, 0.5f);
            Vector2 baseAnchorMax = hasBase ? baseRt.anchorMax : new Vector2(0.5f, 0.5f);
            Vector2 basePivot = hasBase ? baseRt.pivot : new Vector2(0.5f, 0.5f);
            Vector2 basePos = hasBase ? baseRt.anchoredPosition : Vector2.zero;
            float baseW = hasBase && baseRt.sizeDelta.x > 1f ? Math.Max(baseRt.sizeDelta.x, 240f) : 420f;
            float baseH = hasBase && baseRt.sizeDelta.y > 1f ? baseRt.sizeDelta.y : 52f;
            float gap = 10f;

            rowButtons = new Button[TitleFormat.RowCount];
            rowImages = new Image[TitleFormat.RowCount];
            rowLabels = new Text[TitleFormat.RowCount];
            for (int i = 0; i < TitleFormat.RowCount; i++)
            {
                string node = TitleFormat.RowNodeName(i);
                Image img = UiKit.MakeSizedImage(parent, node, UiKit.Pill(), UiKit.Panel2,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, baseW, baseH, true);
                RectTransform rt = UiKit.RectOf(img.gameObject);
                if (rt != null)
                {
                    rt.anchorMin = baseAnchorMin;
                    rt.anchorMax = baseAnchorMax;
                    rt.pivot = basePivot;
                    float y = hasBase ? basePos.y - i * (baseH + gap) : 124f - i * (baseH + gap);
                    float x = hasBase ? basePos.x : 0f;
                    rt.anchoredPosition = new Vector2(x, y);
                    rt.sizeDelta = new Vector2(baseW, baseH);
                }
                Button btn = img.gameObject.AddComponent<Button>();
                Text label = UiKit.MakeText(img.transform, TitleFormat.RowLabelNodeName(i), TitleFormat.RowLabel(i), 22, UiKit.Cream, true,
                    TextAnchor.MiddleCenter, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 14f, 4f, 14f, 4f);
                TitleRowHover hover = img.gameObject.AddComponent<TitleRowHover>();
                hover.owner = this;
                hover.index = i;
                rowButtons[i] = btn;
                rowImages[i] = img;
                rowLabels[i] = label;
            }

            if (feedbackText == null)
            {
                feedbackText = UiKit.MakeText(panelRoot != null ? panelRoot.transform : parent, TitleFormat.FeedbackNodeName, "", 18, UiKit.Muted, true,
                    TextAnchor.MiddleCenter, 0.5f, 0f, 0.5f, 0f, 0f, 150f, 760f, 26f);
            }

            // Grow the TITLE_Menu card (anchored bottom-right, pivot bottom-right -> grows upward) so all 5 rows
            // and the credit line fit inside it, and drop the credit line below the last row.
            if (menuRoot != null)
            {
                float creditH = 26f;
                float rowsH = TitleFormat.RowCount * baseH + (TitleFormat.RowCount - 1) * gap;
                float needH = 24f + rowsH + 16f + creditH + 14f;
                float needW = Mathf.Max(menuRoot.sizeDelta.x, baseW + 48f);
                menuRoot.sizeDelta = new Vector2(needW, needH);
                if (creditText != null)
                {
                    RectTransform crt = creditText.GetComponent<RectTransform>();
                    if (crt != null)
                    {
                        crt.anchorMin = new Vector2(0f, 1f);
                        crt.anchorMax = new Vector2(0f, 1f);
                        crt.pivot = new Vector2(0f, 1f);
                        crt.anchoredPosition = new Vector2(24f, -(24f + rowsH + 16f));
                        crt.sizeDelta = new Vector2(baseW, creditH);
                    }
                }
            }

            _runtimeMenu = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
        }

        // ------------------------------------------------------------------ buttons

        private void OnRowClicked(int index)
        {
            Select(index);
            Confirm();
        }

        private void OnStartClicked()
        {
            ActNewGame();
        }

        private void OnQuitClicked()
        {
            ActQuit();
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
            if (rowButtons != null && rowButtons.Length > 0)
            {
                if (_rowActions == null || _rowActions.Length != rowButtons.Length) _rowActions = new UnityAction[rowButtons.Length];
                for (int i = 0; i < rowButtons.Length && i < TitleFormat.RowCount; i++)
                {
                    Button b = rowButtons[i];
                    if (b == null) continue;
                    if (_rowActions[i] == null)
                    {
                        int index = i;
                        _rowActions[i] = delegate { OnRowClicked(index); };
                    }
                    b.onClick.RemoveListener(_rowActions[i]);
                    b.onClick.AddListener(_rowActions[i]);
                }
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (startButton != null && _startAction != null) startButton.onClick.RemoveListener(_startAction);
            if (quitButton != null && _quitAction != null) quitButton.onClick.RemoveListener(_quitAction);
            if (rowButtons != null && _rowActions != null)
            {
                for (int i = 0; i < rowButtons.Length && i < _rowActions.Length; i++)
                {
                    if (rowButtons[i] != null && _rowActions[i] != null) rowButtons[i].onClick.RemoveListener(_rowActions[i]);
                }
            }
        }

        // ------------------------------------------------------------------ internals

        private bool RunHook(Func<bool> hook, string unavailableLine)
        {
            bool handled = false;
            if (hook != null)
            {
                try { handled = hook(); }
                catch (Exception) { handled = false; }
            }
            if (!handled)
            {
                SetFeedback(unavailableLine, false, true);
                return false;
            }
            ClearFeedback();
            return true;
        }

        private void SetFeedback(string message, bool ok, bool muted)
        {
            _feedback = message ?? "";
            _feedbackOk = ok;
            _feedbackMuted = muted;
            if (IsShown) Refresh();
        }

        private void ClearFeedback()
        {
            _feedback = "";
            _feedbackOk = true;
            _feedbackMuted = false;
            if (IsShown) Refresh();
        }

        private bool HasRequiredRefs()
        {
            return panelRoot != null;
        }

        private static bool ResolveHasSave()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            if (gm.Slots != null) return gm.Slots.HasAnySave;
            return gm.SaveSystem != null && gm.SaveSystem.HasSave();
        }

        private void ApplyStaticText()
        {
            ApplyBackdropFallback();
            SetText(titleText, TitleFormat.Title);
            SetText(kickerText, TitleFormat.Kicker);
            SetText(taglineText, TitleFormat.TaglineLines);
            SetText(hintText, TitleFormat.Hint);
            SetText(creditText, TitleFormat.Credit);
            SetText(startLabel, TitleFormat.NewGameLabel);
            SetText(quitLabel, TitleFormat.QuitLabel);
        }

        private void ApplyBackdropFallback()
        {
            // The prefab builder assigns the key art as a sprite; a blank background (sprite == null)
            // would otherwise be an opaque white quad, so paint it the dark backing colour instead.
            if (background != null && background.sprite == null) background.color = blankBackdropColor;
        }

        private Text RowLabelNode(int i)
        {
            return rowLabels != null && i >= 0 && i < rowLabels.Length ? rowLabels[i] : null;
        }

        private Image RowImageNode(int i)
        {
            if (rowImages != null && i >= 0 && i < rowImages.Length && rowImages[i] != null) return rowImages[i];
            return null;
        }

        private static Color FillColor(TitleRowTone tone)
        {
            switch (tone)
            {
                case TitleRowTone.Primary: return UiKit.Amber;
                case TitleRowTone.Selected: return UiKit.Cream;
                case TitleRowTone.Disabled: return UiKit.Panel2;
                default: return UiKit.Panel2;
            }
        }

        private static Color TextColor(TitleRowTone tone)
        {
            switch (tone)
            {
                case TitleRowTone.Primary: return UiKit.Ink;
                case TitleRowTone.Selected: return UiKit.Ink;
                case TitleRowTone.Disabled: return UiKit.Muted;
                default: return UiKit.Cream;
            }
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

            if (missing.Length > 0)
            {
                Debug.LogWarning("TitleScreenUI: unassigned required serialized field(s):" + missing + ". The title screen is hidden.");
            }
        }
    }

    /// <summary>Pointer hover on a TITLE_Row_n pill selects that row (EventSystem). Added by TitleScreenUI.BuildRuntimeMenu.</summary>
    public sealed class TitleRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public TitleScreenUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.Select(index);
        }
    }
}
