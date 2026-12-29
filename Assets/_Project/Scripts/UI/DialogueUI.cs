using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Dialogue box for Rocco's DialogueRunner (T-025/T-026): speaker, line, up to 4 option rows,
    /// a control/lock hint and an error line. Legacy uGUI only (UnityEngine.UI.Text / Button),
    /// no TextMeshPro.
    ///
    /// Bound to DialogueRunner's real public members:
    ///   events   DialogueOpened(string treeId), NodeChanged(DialogueNode, IReadOnlyList&lt;DialogueOption&gt;),
    ///            DialogueActionApplied(DialogueResult), DialogueFailed(string), DialogueClosed()
    ///   methods  IsOpen, CurrentNode, CurrentOptions, LastError, IsOptionAvailable(option, out lockReason),
    ///            Select(index), Close()
    ///
    /// Behaviour:
    ///   - Opens on DialogueOpened / NodeChanged: shows speaker + line, renders options through
    ///     DialogueFormat.OptionLine. Every option is gated through runner.IsOptionAvailable
    ///     (Respect: "Requires Respect N"; dirty cash: "Requires $N cash"): an unavailable option
    ///     is dimmed AND its text gets the lock reason appended, e.g. " (Requires Respect 30)" -
    ///     never colour-only. Available options have Button.interactable true; locked ones false.
    ///   - Rows are keyed 1..4. Keyboard (legacy Input inside `#if ENABLE_LEGACY_INPUT_MANAGER`, i.e.
    ///     Old or Both; compiled out under New-only): 1-4 select, Up/W and Down/S
    ///     move the highlight between available options, Enter/Space confirms the highlighted
    ///     option, Esc calls runner.Close() (same state effect as a polite End exit: no deltas).
    ///     Mouse: each row's Button.onClick (listener added per instance in OnEnable, removed in
    ///     OnDisable) selects it; two DialogueUI components (one per NPC runner) can share one
    ///     DIALOGUE_* panel without clearing each other's listeners.
    ///   - A locked row is never sent to Core: selecting it shows its lock reason in the error line.
    ///     Availability is re-checked at selection time, so a row that became affordable since it
    ///     was rendered (dirty cash changed) un-dims and goes through. An available row goes to
    ///     runner.Select(index); if Core rejects it DialogueFailed arrives, LastError is shown in
    ///     the error line, the panel stays open and the node does not change.
    ///   - Highlight is shown two ways: a "> " marker at the start of the row text AND the
    ///     highlighted colour. Locked rows are dimmed AND carry the reason text.
    ///   - DialogueClosed hides the panel and clears the error. Null runner / fields: one warning
    ///     at Start, then those parts no-op (nothing throws).
    ///   - Access tab (Phase 4): speaker / line / option / lock-hint text sizes are scaled by
    ///     AccessibilityState.SubtitleScale (0.8..1.5, floor 16 pt via GameSettingsRules.SubtitleFontSize);
    ///     base font sizes are captured once in Awake and re-applied on AccessibilityState.Changed.
    ///
    /// Compile/run not yet verified in PlayMode by this author: legacy uGUI only; mouse clicks
    /// need a GraphicRaycaster on the canvas + an EventSystem in the scene.
    /// </summary>
    public sealed class DialogueUI : MonoBehaviour
    {
        [Header("Runner (Underlord.Gameplay.DialogueRunner)")]
        [Tooltip("DialogueRunner component on the Darlene / Randy NPC. Assign on the scene instance (a prefab cannot reference a scene object).")]
        [SerializeField] private DialogueRunner runner;

        [Header("Panel")]
        [SerializeField] private GameObject panelRoot;   // DIALOGUE_Panel
        [SerializeField] private Text speakerText;       // DIALOGUE_Speaker
        [SerializeField] private Text lineText;          // DIALOGUE_Line

        [Header("Options (rows 1..4, top to bottom)")]
        [Tooltip("Row roots with a Button (mouse clicks). Optional: leave empty for keyboard-only.")]
        [SerializeField] private Button[] optionButtons; // DIALOGUE_Options/DIALOGUE_Option_1..4
        [Tooltip("Row Texts, same order as optionButtons.")]
        [SerializeField] private Text[] optionTexts;     // DIALOGUE_Options/DIALOGUE_Option_1..4/DIALOGUE_Option_N_Text

        [Header("Hints and feedback")]
        [SerializeField] private Text lockHintText;      // DIALOGUE_LockHint
        [SerializeField] private Text errorText;         // DIALOGUE_Error

        [Header("Option colours (never the only cue: marker + reason text carry state)")]
        [SerializeField] private Color normalOptionColor = new Color(0.96078f, 0.94510f, 0.90196f, 1f);      // #F5F1E6
        [SerializeField] private Color highlightedOptionColor = new Color(1f, 0.82353f, 0.47843f, 1f);       // #FFD27A
        [SerializeField] private Color lockedOptionColor = new Color(0.72549f, 0.67451f, 0.60784f, 1f);      // #B9AC9B

        private readonly List<DialogueOption> _options = new List<DialogueOption>();
        private readonly List<bool> _available = new List<bool>();
        private readonly List<string> _lockReasons = new List<string>();

        private UnityAction[] _buttonActions;

        private bool _isOpen;
        private int _optionCount;
        private int _highlight = -1;
        private bool _subscribed;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;

        // Access tab (Phase 4): base font sizes captured in Awake, scaled by AccessibilityState.SubtitleScale.
        private bool _baseFontSizesCaptured;
        private int _baseSpeakerFontSize;
        private int _baseLineFontSize;
        private int _baseLockHintFontSize;
        private int[] _baseOptionFontSizes;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            CaptureBaseFontSizes();
            ApplySubtitleScale();
        }

        private void OnEnable()
        {
            AccessibilityState.Changed += ApplySubtitleScale;
            ApplySubtitleScale();
            Subscribe();
            BindButtons();
            if (runner != null && runner.IsOpen && runner.CurrentNode != null)
            {
                ShowNode(runner.CurrentNode, runner.CurrentOptions);
            }
            else
            {
                HidePanel();
            }
        }

        private void OnDisable()
        {
            AccessibilityState.Changed -= ApplySubtitleScale;
            Unsubscribe();
            UnbindButtons();
            HidePanel();
        }

        // ------------------------------------------------------------------ Access tab (subtitle size)

        private void CaptureBaseFontSizes()
        {
            if (_baseFontSizesCaptured) return;
            _baseFontSizesCaptured = true;
            _baseSpeakerFontSize = speakerText != null ? speakerText.fontSize : 0;
            _baseLineFontSize = lineText != null ? lineText.fontSize : 0;
            _baseLockHintFontSize = lockHintText != null ? lockHintText.fontSize : 0;
            int count = optionTexts != null ? optionTexts.Length : 0;
            _baseOptionFontSizes = new int[count];
            for (int i = 0; i < count; i++) _baseOptionFontSizes[i] = optionTexts[i] != null ? optionTexts[i].fontSize : 0;
        }

        /// <summary>
        /// Scales speaker / line / option / lock-hint font sizes by AccessibilityState.SubtitleScale
        /// (0.8..1.5; GameSettingsRules.SubtitleFontSize keeps every size at 16 pt or more). Runs in Awake,
        /// OnEnable and on AccessibilityState.Changed (Access tab adjustments / boot Load / ResetDefaults).
        /// </summary>
        private void ApplySubtitleScale()
        {
            CaptureBaseFontSizes();
            float scale = AccessibilityState.SubtitleScale;
            ApplyFontSize(speakerText, _baseSpeakerFontSize, scale);
            ApplyFontSize(lineText, _baseLineFontSize, scale);
            ApplyFontSize(lockHintText, _baseLockHintFontSize, scale);
            if (optionTexts != null && _baseOptionFontSizes != null)
            {
                int count = optionTexts.Length < _baseOptionFontSizes.Length ? optionTexts.Length : _baseOptionFontSizes.Length;
                for (int i = 0; i < count; i++) ApplyFontSize(optionTexts[i], _baseOptionFontSizes[i], scale);
            }
        }

        private static void ApplyFontSize(Text text, int baseFontSize, float scale)
        {
            if (text == null || baseFontSize <= 0) return;
            int size = GameSettingsRules.SubtitleFontSize(baseFontSize, scale);
            if (text.fontSize != size) text.fontSize = size;
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            // Idempotent: covers a runner assigned after OnEnable, and re-asserts the static bits.
            Subscribe();
            BindButtons();
            if (runner != null && runner.IsOpen && runner.CurrentNode != null)
            {
                ShowNode(runner.CurrentNode, runner.CurrentOptions);
            }
            else
            {
                HidePanel();
            }
        }

        private void Subscribe()
        {
            if (_subscribed || runner == null) return;
            runner.DialogueOpened += HandleOpened;
            runner.NodeChanged += HandleNodeChanged;
            runner.DialogueActionApplied += HandleActionApplied;
            runner.DialogueFailed += HandleFailed;
            runner.DialogueClosed += HandleClosed;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (runner != null)
            {
                runner.DialogueOpened -= HandleOpened;
                runner.NodeChanged -= HandleNodeChanged;
                runner.DialogueActionApplied -= HandleActionApplied;
                runner.DialogueFailed -= HandleFailed;
                runner.DialogueClosed -= HandleClosed;
            }
            _subscribed = false;
        }

        private void BindButtons()
        {
            if (_buttonsBound || optionButtons == null) return;
            int count = optionButtons.Length < DialogueFormat.MaxOptions ? optionButtons.Length : DialogueFormat.MaxOptions;
            if (_buttonActions == null || _buttonActions.Length < count) _buttonActions = new UnityAction[count];
            for (int i = 0; i < count; i++)
            {
                Button button = optionButtons[i];
                if (button == null) continue;
                int index = i;
                UnityAction action = _buttonActions[i];
                if (action == null)
                {
                    action = () => OnOptionClicked(index);
                    _buttonActions[i] = action;
                }
                // Add/remove only this instance's own listener, so two DialogueUI components can
                // share one panel (one per NPC runner) without clearing each other's clicks.
                button.onClick.RemoveListener(action);
                button.onClick.AddListener(action);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (optionButtons == null || _buttonActions == null) return;
            int count = optionButtons.Length < _buttonActions.Length ? optionButtons.Length : _buttonActions.Length;
            if (count > DialogueFormat.MaxOptions) count = DialogueFormat.MaxOptions;
            for (int i = 0; i < count; i++)
            {
                if (optionButtons[i] != null && _buttonActions[i] != null)
                {
                    optionButtons[i].onClick.RemoveListener(_buttonActions[i]);
                }
            }
        }

        // ------------------------------------------------------------------ runner events

        private void HandleOpened(string treeId)
        {
            _isOpen = true;
            SetError("");
            SetPanelActive(true);
        }

        private void HandleNodeChanged(DialogueNode node, IReadOnlyList<DialogueOption> options)
        {
            ShowNode(node, options);
        }

        private void HandleActionApplied(DialogueResult result)
        {
            SetError("");
        }

        private void HandleFailed(string error)
        {
            string message = string.IsNullOrEmpty(error) && runner != null ? runner.LastError : error;
            ShowError(message);
        }

        private void HandleClosed()
        {
            HidePanel();
        }

        // ------------------------------------------------------------------ input

        private void Update()
        {
            if (!_isOpen || runner == null || !runner.IsOpen) return;

#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this block is compiled out: use the row Buttons (EventSystem) or TrySelect(int).
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) TrySelect(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) TrySelect(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) TrySelect(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) TrySelect(3);
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) MoveHighlight(-1);
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) MoveHighlight(1);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) TrySelect(_highlight);
            else if (Input.GetKeyDown(KeyCode.Escape)) runner.Close();
#endif
        }

        private void OnOptionClicked(int index)
        {
            if (_isOpen) TrySelect(index);
        }

        /// <summary>
        /// Selects row `index` (0-based). Availability is re-checked through
        /// runner.IsOptionAvailable at selection time (Respect and dirty-cash gates, reasons like
        /// "Requires Respect 40" / "Requires $300 cash"): still locked -> show the fresh reason
        /// without calling Core; became affordable since rendering -> un-dim the row and forward
        /// to DialogueRunner.Select(index).
        /// </summary>
        public void TrySelect(int index)
        {
            if (!_isOpen || runner == null || !runner.IsOpen) return;
            if (index < 0 || index >= _optionCount) return;

            DialogueOption option = _options[index];
            string reason;
            bool available = runner.IsOptionAvailable(option, out reason);

            if (!available)
            {
                string fresh = string.IsNullOrEmpty(reason) ? "Locked" : reason;
                if (_available[index] || _lockReasons[index] != fresh)
                {
                    _available[index] = false;
                    _lockReasons[index] = fresh;
                    RenderOptions();
                }
                ShowError(fresh);
                return;
            }

            if (!_available[index])
            {
                // The row was rendered locked and is affordable now (dirty cash changed): refresh it.
                _available[index] = true;
                _lockReasons[index] = "";
                RenderOptions();
            }
            runner.Select(index);
        }

        /// <summary>Moves the highlight to the next/previous available row, wrapping around.</summary>
        private void MoveHighlight(int delta)
        {
            int n = _optionCount;
            if (n <= 0 || delta == 0) return;
            int start = _highlight;
            if (start < 0 || start >= n) start = delta > 0 ? -1 : 0;
            for (int step = 1; step <= n; step++)
            {
                int idx = (start + delta * step) % n;
                if (idx < 0) idx += n;
                if (_available[idx])
                {
                    if (idx != _highlight)
                    {
                        _highlight = idx;
                        RenderOptions();
                    }
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ rendering

        private void ShowNode(DialogueNode node, IReadOnlyList<DialogueOption> options)
        {
            if (node == null)
            {
                HidePanel();
                return;
            }

            _isOpen = true;
            SetPanelActive(true);
            SetError("");

            if (speakerText != null && speakerText.text != (node.speaker ?? "")) speakerText.text = node.speaker ?? "";
            if (lineText != null && lineText.text != (node.text ?? "")) lineText.text = node.text ?? "";

            _options.Clear();
            _available.Clear();
            _lockReasons.Clear();

            // Track up to MaxOptions even if no row widgets are assigned, so keyboard selection
            // and button clicks keep working when only the panel/runner are wired.
            int count = options != null ? options.Count : 0;
            if (count > DialogueFormat.MaxOptions) count = DialogueFormat.MaxOptions;

            for (int i = 0; i < count; i++)
            {
                DialogueOption option = options[i];
                bool ok;
                string reason;
                if (runner != null)
                {
                    ok = runner.IsOptionAvailable(option, out reason);
                }
                else
                {
                    ok = false;
                    reason = "no dialogue runner";
                }
                _options.Add(option);
                _available.Add(ok);
                _lockReasons.Add(ok ? "" : (reason ?? "Locked"));
            }

            _optionCount = count;
            _highlight = FirstAvailableIndex();
            RenderOptions();
        }

        private void RenderOptions()
        {
            int rows = RowCount;
            bool anyLocked = false;

            for (int i = 0; i < rows; i++)
            {
                Text text = OptionTextAt(i);
                Button button = OptionButtonAt(i);
                bool present = i < _optionCount;

                if (!present)
                {
                    if (text != null && text.text.Length > 0) text.text = "";
                    if (button != null) button.interactable = false;
                    SetOptionRowActive(i, false);
                    continue;
                }

                DialogueOption option = _options[i];
                bool available = _available[i];
                if (!available) anyLocked = true;

                string raw = option != null ? option.text : "";
                string line = DialogueFormat.OptionLine(i, raw, available, _lockReasons[i], i == _highlight);
                if (text != null)
                {
                    if (text.text != line) text.text = line;
                    text.color = !available ? lockedOptionColor : (i == _highlight ? highlightedOptionColor : normalOptionColor);
                }
                if (button != null) button.interactable = available;
                SetOptionRowActive(i, true);
            }

            if (lockHintText != null)
            {
                string hint = DialogueFormat.HintLine(anyLocked);
                if (lockHintText.text != hint) lockHintText.text = hint;
            }
        }

        private void HidePanel()
        {
            _isOpen = false;
            _optionCount = 0;
            _highlight = -1;
            _options.Clear();
            _available.Clear();
            _lockReasons.Clear();

            int rows = RowCount;
            for (int i = 0; i < rows; i++)
            {
                Text text = OptionTextAt(i);
                if (text != null && text.text.Length > 0) text.text = "";
                SetOptionRowActive(i, false);
            }

            SetError("");
            SetPanelActive(false);
        }

        private int RowCount
        {
            get
            {
                int texts = optionTexts != null ? optionTexts.Length : 0;
                int buttons = optionButtons != null ? optionButtons.Length : 0;
                int rows = texts > buttons ? texts : buttons;
                return rows > DialogueFormat.MaxOptions ? DialogueFormat.MaxOptions : rows;
            }
        }

        private Text OptionTextAt(int index)
        {
            return optionTexts != null && index >= 0 && index < optionTexts.Length ? optionTexts[index] : null;
        }

        private Button OptionButtonAt(int index)
        {
            return optionButtons != null && index >= 0 && index < optionButtons.Length ? optionButtons[index] : null;
        }

        private void SetOptionRowActive(int index, bool visible)
        {
            Button button = OptionButtonAt(index);
            if (button != null && button.gameObject != null)
            {
                if (button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
                return;
            }
            Text text = OptionTextAt(index);
            if (text != null && text.gameObject != null && text.gameObject.activeSelf != visible)
            {
                text.gameObject.SetActive(visible);
            }
        }

        private int FirstAvailableIndex()
        {
            for (int i = 0; i < _optionCount; i++)
            {
                if (_available[i]) return i;
            }
            return _optionCount > 0 ? 0 : -1;
        }

        private void ShowError(string message)
        {
            SetError(DialogueFormat.ErrorLine(message));
        }

        private void SetError(string text)
        {
            if (errorText == null) return;
            string value = text ?? "";
            if (errorText.text != value) errorText.text = value;
            bool visible = value.Length > 0;
            if (errorText.gameObject != null && errorText.gameObject.activeSelf != visible)
            {
                errorText.gameObject.SetActive(visible);
            }
        }

        private void SetPanelActive(bool visible)
        {
            if (panelRoot == null) return;
            if (visible) UiTransition.Activate(panelRoot);
            else UiTransition.Deactivate(panelRoot);
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;

            string missing = "";
            if (runner == null) missing += " runner";
            if (panelRoot == null) missing += " panelRoot";
            if (speakerText == null) missing += " speakerText";
            if (lineText == null) missing += " lineText";
            if (optionTexts == null || optionTexts.Length == 0) missing += " optionTexts";
            if (lockHintText == null) missing += " lockHintText";
            if (errorText == null) missing += " errorText";

            if (missing.Length > 0)
            {
                Debug.LogWarning("DialogueUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
