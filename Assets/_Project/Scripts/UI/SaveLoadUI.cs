using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 1 Save/Load screen (the Phase 4 slot manager shares it): a runtime-built uGUI modal
    /// (UiKit tokens/sprites, no prefab nodes required) that lists the six save slots in fixed
    /// order — Autosave, Slot 1..Slot 5 — in either LOAD GAME or SAVE GAME mode, with a detail
    /// pane, a feedback line and a footer hint. All copy comes from the pure SaveLoadFormat.
    ///
    /// Screen contract: IScreen, ScreenId "save_load", Layer System (cursor free, UI_System),
    /// SortOrder 5, id "save_load". Registered with UIScreenStack in OnEnable/Awake/Open and
    /// unregistered in OnDisable/OnDestroy. Time.timeScale is held at 0 through _ownsTimeScale
    /// + UIScreenStack.ExternalTimeScaleOwner: on Open the previous ExternalTimeScaleOwner value
    /// is remembered (_inheritedExternalOwner); on Close the stack flag + timeScale are restored
    /// only when this screen introduced the freeze — when opened over PauseMenuUI (which already
    /// owns the pause) closing back to the pause keeps the freeze with the pause menu.
    ///
    /// Modes:
    ///   Load — Enter on a readable, non-empty slot calls GameManager.LoadGame(slotId) (the real
    ///          apply path: SaveSystem load + state swap + events; Slots.Load is the low-level
    ///          no-swap read). Success: feedback "Loaded Slot 2 — Day 3, 07:00.", Close(),
    ///          PauseMenuUI closed when open, TitleScreenUI dismissed when shown. Failure: red
    ///          "Load failed — …", stays open. Empty slot -> muted "No save in Slot 2."; corrupt
    ///          -> red "Slot 2 is unreadable.". X / Delete -> two-step delete: first press arms
    ///          ("Press X again to delete Slot 2."), second on the same slot calls Slots.Delete
    ///          ("Deleted Slot 2." / "Delete failed — …"); empty slot -> "No save in Slot 2.",
    ///          Save mode -> "Delete is only available when loading.".
    ///   Save — Enter on an empty Slot 1..5 saves directly through DoSave(slotId) (Slots.Save,
    ///          "Saved to Slot 2." and the rows refresh). Enter on an existing non-empty (or
    ///          corrupt) slot opens ConfirmModalUI.Ask (T-56): "Overwrite slot?" / "Slot 2 holds
    ///          Day 3 · 07:00 — this cannot be undone." / "Overwrite", danger: true, default
    ///          Cancel — confirming runs DoSave(slotId), cancelling writes nothing. Autosave row
    ///          -> muted "Autosave is automatic.". Slot 0..5 are never written by Delete in Save
    ///          mode. While a ConfirmModalUI is open (or closed this frame) this screen ignores
    ///          legacy keys so Esc/Enter never double-handle the press.
    ///
    /// Null-safety: without a GameManager / state -> "No run active."; with a GameManager but no
    /// Slots (no SaveSystem) -> rows read empty and actions show "No save system attached.".
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER): W/S or Up/Down move (wrap),
    /// Enter / KeypadEnter / Space / E confirm, X or Delete delete (Load mode, two-step), Esc
    /// back/close. Mouse: hover selects (SaveLoadRowHover), click selects; clicking the selected
    /// row confirms (SaveLoadRowClick through Button.onClick).
    ///
    /// Runtime nodes (under SAVELOAD_Panel): SAVELOAD_Dimmer, SAVELOAD_Frame (+ SAVELOAD_Outline),
    /// SAVELOAD_Title, SAVELOAD_Row_1..6 (+ _Label), SAVELOAD_Detail, SAVELOAD_Feedback,
    /// SAVELOAD_DeleteHint, SAVELOAD_Hint.
    /// </summary>
    public sealed class SaveLoadUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "SAVELOAD_Panel";
        public const string SaveLoadScreenId = "save_load";

        [Tooltip("Set Time.timeScale = 0 while open (restored on close / disable / destroy unless an underlying owner still holds it).")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Live instance (set in Awake/OnEnable/Open, cleared in OnDisable when still this).</summary>
        public static SaveLoadUI Instance { get; private set; }

        private readonly List<string> _rowLines = new List<string>();
        private SaveSlotView[] _rows = new SaveSlotView[SaveLoadFormat.RowCount];
        private int _selected;
        private SaveLoadMode _mode = SaveLoadMode.Load;
        private string _feedback = "";
        private bool _feedbackOk = true;
        private bool _feedbackMuted = false;
        private bool _deleteArmed;
        private int _deleteRow = -1;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _runtimeBuilt;
        private GameObject _panelRoot;
        private Text _titleText;
        private Text _detailText;
        private Text _feedbackText;
        private Text _hintText;
        private Text _deleteHintText;
        private Text[] _rowTexts;
        private Image[] _rowImages;
        private Button[] _rowButtons;
        private UnityAction[] _rowActions;
        private bool _buttonsBound;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the screen is showing.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen / WorldTicker.pauseWhileOpen read-out: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>Current mode (Load or Save).</summary>
        public SaveLoadMode Mode { get { return _mode; } }

        /// <summary>Selected row 0..5 (0 Autosave, 1..5 Slot 1..Slot 5).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Slot id of the selected row ("autosave", "slot1".."slot5").</summary>
        public string SelectedSlotId { get { return SaveLoadFormat.RowSlotId(_selected); } }

        /// <summary>Row text lines last painted (6 entries; SaveLoadFormat.RowText).</summary>
        public IReadOnlyList<string> Rows { get { return _rowLines; } }

        /// <summary>Last feedback line ("Saved to Slot 2." / "No save in Slot 2." / "Load failed — …").</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback is a red error.</summary>
        public bool FeedbackIsError { get { return _feedback.Length > 0 && !_feedbackOk && !_feedbackMuted; } }

        /// <summary>True when the feedback is a muted info note (empty slot, delete armed, autosave locked, ...).</summary>
        public bool FeedbackIsMuted { get { return _feedback.Length > 0 && _feedbackMuted; } }

        /// <summary>True when the first Delete press armed the selected slot (second press deletes).</summary>
        public bool DeleteArmed { get { return _deleteArmed; } }

        /// <summary>True while this component holds Time.timeScale at 0.</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>True when the runtime panel was built in code.</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>SAVELOAD_Panel root (null before the first Open).</summary>
        public GameObject PanelRoot { get { return _panelRoot; } }

        /// <summary>Title copy currently painted ("LOAD GAME" / "SAVE GAME").</summary>
        public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }

        /// <summary>Detail pane copy for the selected slot.</summary>
        public string DetailText { get { return _detailText != null ? _detailText.text : ""; } }

        /// <summary>Footer hint copy for the mode.</summary>
        public string HintText { get { return _hintText != null ? _hintText.text : ""; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 3 System)

        public string ScreenId { get { return SaveLoadScreenId; } }
        public UILayer Layer { get { return UILayer.System; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_System; } }
        /// <summary>Sort order 5 — above PauseMenuUI (0), below SettingsUI (10) inside the System layer.</summary>
        public int SortOrder { get { return 5; } }

        // ------------------------------------------------------------------ static openers

        /// <summary>Opens the screen in Load mode on the scene's SaveLoadUI (creates one if none exists). Returns null when it could not open.</summary>
        public static SaveLoadUI OpenLoad()
        {
            return OpenOrCreate(SaveLoadMode.Load);
        }

        /// <summary>Opens the screen in Save mode on the scene's SaveLoadUI (creates one if none exists). Returns null when it could not open.</summary>
        public static SaveLoadUI OpenSave()
        {
            return OpenOrCreate(SaveLoadMode.Save);
        }

        private static SaveLoadUI OpenOrCreate(SaveLoadMode mode)
        {
            SaveLoadUI ui = Instance;
            if (ui == null) ui = FindAnyObjectByType<SaveLoadUI>(FindObjectsInactive.Include);
            if (ui == null)
            {
                // Fallback only: host the panel under the HUD canvas so it can actually render / take clicks.
                // Never create a bare root object without a Canvas (invisible screen that still paused time).
                Transform host = null;
                GameObject hud = GameObject.Find("HUD_Canvas");
                if (hud != null) host = hud.transform;
                if (host == null)
                {
                    Canvas canvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
                    if (canvas != null) host = canvas.transform;
                }
                if (host == null) return null;
                GameObject go = new GameObject("SaveLoadUI", typeof(SaveLoadUI));
                go.transform.SetParent(host, false);
                ui = go.GetComponent<SaveLoadUI>();
                if (ui == null) ui = go.AddComponent<SaveLoadUI>();
                if (ui == null) return null;
                UIScreenStack.RequestBuiltInsRefresh();
            }
            if (!ui.Open(mode)) return null;
            return ui;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            UIScreenStack.Register(this);
            if (!IsVisible && _panelRoot != null) UiTransition.Deactivate(_panelRoot);
        }

        private void OnDisable()
        {
            IsVisible = false;
            _deleteArmed = false;
            _deleteRow = -1;
            UnbindButtons();
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)) { Confirm(); return; }
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete)) { DeleteSelected(); return; }
#endif
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Opens the screen in Load mode (same as Open(SaveLoadMode.Load)).</summary>
        public bool Open()
        {
            return Open(SaveLoadMode.Load);
        }

        /// <summary>
        /// Opens the screen in the given mode: builds the runtime panel if needed, reads the six
        /// slots, selects the default row (Load: newest readable slot, else Autosave; Save:
        /// Slot 1), freezes time (owned) and shows the card. Returns false only when no panel
        /// could be built.
        /// </summary>
        public bool Open(SaveLoadMode mode)
        {
            Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panelRoot == null) return false;
            _mode = mode;
            _feedback = "";
            _feedbackOk = true;
            _feedbackMuted = false;
            _deleteArmed = false;
            _deleteRow = -1;
            _rows = ReadSlots();
            _selected = DefaultSelection(mode);
            IsVisible = true;
            AcquireTimeScale();
            UiTransition.Activate(_panelRoot);
            ApplyTexts();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Closes the screen (back): hides the card, clears feedback/delete-armed, releases the timeScale hold (unless inherited) and syncs UIScreenStack.</summary>
        public void Close()
        {
            CloseInternal(false);
        }

        private void CloseInternal(bool keepFeedback)
        {
            IsVisible = false;
            if (!keepFeedback)
            {
                _feedback = "";
                _feedbackOk = true;
                _feedbackMuted = false;
            }
            _deleteArmed = false;
            _deleteRow = -1;
            ReleaseTimeScale();
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            UIScreenStack.Sync(this);
        }

        // ------------------------------------------------------------------ selection

        /// <summary>Selects row `index` (clamped 0..5); clears the feedback and the delete arm when the row changes.</summary>
        public void Select(int index)
        {
            int max = SaveLoadFormat.RowCount - 1;
            int next = index < 0 ? 0 : (index > max ? max : index);
            if (next != _selected)
            {
                _selected = next;
                _feedback = "";
                _feedbackOk = true;
                _feedbackMuted = false;
                _deleteArmed = false;
                _deleteRow = -1;
            }
            if (IsVisible) ApplyTexts();
        }

        /// <summary>Moves the selection by delta with wrap-around (W/S, Up/Down, hover).</summary>
        public void MoveSelection(int delta)
        {
            int count = SaveLoadFormat.RowCount;
            int next = ((_selected + delta) % count + count) % count;
            if (next == _selected) return;
            _selected = next;
            _feedback = "";
            _feedbackOk = true;
            _feedbackMuted = false;
            _deleteArmed = false;
            _deleteRow = -1;
            if (IsVisible) ApplyTexts();
        }

        // ------------------------------------------------------------------ actions

        /// <summary>
        /// Enter / click on the selected row. Load: loads a readable slot through
        /// GameManager.LoadGame(slotId); on success closes this screen, closes PauseMenuUI when
        /// open and dismisses the title, with Feedback "Loaded Slot N — Day M, HH:00.". Save:
        /// empty Slot 1..5 writes directly through DoSave(slotId) ("Saved to Slot N."); an existing
        /// (or corrupt) slot first opens ConfirmModalUI.Ask (T-56, danger: true, default Cancel)
        /// and returns true while the question is open — the confirm callback calls DoSave(slotId),
        /// cancelling writes nothing. Returns false when refused (autosave, no game, no saves, no
        /// panel).
        /// </summary>
        public bool Confirm()
        {
            if (!IsVisible) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) { SetFeedback(SaveLoadFormat.NoRunLine, false, true); return false; }
            if (gm.Slots == null) { SetFeedback(SaveLoadFormat.NoSaveSystemLine, false, true); return false; }
            _deleteArmed = false;
            _deleteRow = -1;
            int index = ClampSelected();
            SaveSlotView slot = _rows[index];
            string label = SaveLoadFormat.SlotLabel(slot.slotId);
            if (_mode == SaveLoadMode.Save)
            {
                if (SaveLoadFormat.IsAutosave(slot.slotId)) { SetFeedback(SaveLoadFormat.AutosaveLockedLine, false, true); return false; }
                if (SaveLoadFormat.NeedsOverwriteConfirm(slot))
                {
                    string slotId = slot.slotId;
                    bool asked = ConfirmModalUI.Ask(SaveLoadFormat.OverwriteTitle, SaveLoadFormat.OverwriteMessage(slot),
                        SaveLoadFormat.OverwriteConfirmLabel, delegate { DoSave(slotId); }, true);
                    return asked;
                }
                return DoSave(slot.slotId);
            }
            if (slot.corrupt) { SetFeedback(SaveLoadFormat.UnreadableLine(label), false, false); return false; }
            if (!slot.exists) { SetFeedback(SaveLoadFormat.EmptySlotLine(label), false, true); return false; }
            SaveLoadResult result = null;
            try { result = gm.LoadGame(slot.slotId); }
            catch (Exception ex) { result = new SaveLoadResult(); result.error = ex.Message; }
            if (result == null || !result.success || result.state == null)
            {
                SetFeedback(SaveLoadFormat.LoadFailedLine(result != null ? result.error : ""), false, false);
                return false;
            }
            string loadedLine = SaveLoadFormat.LoadedLine(label, slot.timeText);
            _feedback = loadedLine;
            _feedbackOk = true;
            _feedbackMuted = false;
            CloseInternal(true);
            CloseHostPanels();
            return true;
        }

        /// <summary>
        /// T-56: writes Slot 1..5 through Slots.Save(slotId, gm.State, gm) ("Saved to Slot N." /
        /// "Save failed — …", refreshing the rows). Called directly for an empty slot and from the
        /// overwrite confirm callback for an existing one. Never runs while a confirm is pending
        /// (only the confirmed callback calls it). Returns false without a game / Slots.
        /// </summary>
        public bool DoSave(string slotId)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) { SetFeedback(SaveLoadFormat.NoRunLine, false, true); return false; }
            if (gm.Slots == null) { SetFeedback(SaveLoadFormat.NoSaveSystemLine, false, true); return false; }
            string label = SaveLoadFormat.SlotLabel(slotId);
            bool saved = false;
            string saveError = "";
            try { saved = gm.Slots.Save(slotId, gm.State, gm); if (!saved) saveError = gm.Slots.LastError; }
            catch (Exception ex) { saved = false; saveError = ex.Message; }
            if (!saved) { SetFeedback(SaveLoadFormat.SaveFailedLine(saveError), false, false); return false; }
            SetFeedback(SaveLoadFormat.SavedLine(label), true, false);
            return true;
        }

        /// <summary>
        /// X / Delete (Load mode): two-step delete of the selected save. First press arms
        /// ("Press X again to delete Slot 2."); a second press on the same slot calls
        /// Slots.Delete(slotId) ("Deleted Slot 2." / "Delete failed — …"). Returns true only when
        /// a slot was deleted. Empty slot -> "No save in Slot 2."; Save mode -> "Delete is only
        /// available when loading.".
        /// </summary>
        public bool DeleteSelected()
        {
            if (!IsVisible) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) { SetFeedback(SaveLoadFormat.NoRunLine, false, true); return false; }
            if (gm.Slots == null) { SetFeedback(SaveLoadFormat.NoSaveSystemLine, false, true); return false; }
            if (_mode != SaveLoadMode.Load)
            {
                DisarmDelete();
                SetFeedback(SaveLoadFormat.DeleteOnlyLoadLine, false, true);
                return false;
            }
            int index = ClampSelected();
            SaveSlotView slot = _rows[index];
            string label = SaveLoadFormat.SlotLabel(slot.slotId);
            if (!SaveLoadFormat.CanDelete(slot))
            {
                DisarmDelete();
                SetFeedback(SaveLoadFormat.EmptySlotLine(label), false, true);
                return false;
            }
            if (!_deleteArmed || _deleteRow != index)
            {
                _deleteArmed = true;
                _deleteRow = index;
                SetFeedback(SaveLoadFormat.DeleteConfirmLine(label), false, true);
                return false;
            }
            DisarmDelete();
            bool deleted = false;
            string deleteError = "";
            try { deleted = gm.Slots.Delete(slot.slotId); if (!deleted) deleteError = gm.Slots.LastError; }
            catch (Exception ex) { deleted = false; deleteError = ex.Message; }
            if (!deleted) { SetFeedback(SaveLoadFormat.DeleteFailedLine(deleteError), false, false); return false; }
            SetFeedback(SaveLoadFormat.DeletedLine(label), true, false);
            return true;
        }

        /// <summary>Re-reads the six slots from Core (Slots.ListSlots) and repaints rows, detail pane and feedback.</summary>
        public void Refresh()
        {
            EnsureUi();
            _rows = ReadSlots();
            if (_deleteArmed && _deleteRow != _selected) DisarmDelete();
            ApplyTexts();
        }

        // ------------------------------------------------------------------ internals

        private void DisarmDelete()
        {
            _deleteArmed = false;
            _deleteRow = -1;
        }

        private int ClampSelected()
        {
            int max = SaveLoadFormat.RowCount - 1;
            if (_selected < 0) { _selected = 0; }
            else if (_selected > max) { _selected = max; }
            return _selected;
        }

        private int DefaultSelection(SaveLoadMode mode)
        {
            if (mode == SaveLoadMode.Save) return 1; // Slot 1 (Autosave is not manually writable)
            for (int i = 0; i < _rows.Length; i++)
            {
                if (_rows[i].exists && !_rows[i].corrupt) return i;
            }
            return 0;
        }

        private void SetFeedback(string message, bool ok, bool muted)
        {
            _feedback = message ?? "";
            _feedbackOk = ok;
            _feedbackMuted = muted;
            _rows = ReadSlots();
            if (IsVisible) ApplyTexts();
        }

        private SaveSlotView[] ReadSlots()
        {
            SaveSlotView[] views = new SaveSlotView[SaveLoadFormat.RowCount];
            for (int i = 0; i < views.Length; i++) views[i] = SaveLoadFormat.EmptyView(SaveLoadFormat.RowSlotId(i));
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Slots == null) return views;
            List<SaveSlotInfo> infos = null;
            try { infos = gm.Slots.ListSlots(); }
            catch (Exception) { infos = null; }
            if (infos == null) return views;
            for (int i = 0; i < infos.Count; i++)
            {
                SaveSlotInfo info = infos[i];
                if (info == null) continue;
                int row = SaveLoadFormat.RowOfSlot(info.slotId);
                if (row < 0 || row >= views.Length) continue;
                views[row] = ToView(info);
            }
            return views;
        }

        /// <summary>Maps a Core SaveSlotInfo onto the pure SaveSlotView (null-safe).</summary>
        public static SaveSlotView ToView(SaveSlotInfo info)
        {
            SaveSlotView v = SaveLoadFormat.EmptyView(info != null ? info.slotId : "");
            if (info == null) return v;
            v.exists = info.exists;
            v.corrupt = info.corrupt;
            v.legacy = info.legacy;
            v.error = info.error ?? "";
            v.characterName = info.characterName ?? "";
            v.cityName = info.cityName ?? "";
            v.timeText = info.timeText ?? "";
            v.day = info.day;
            v.hour = info.hour;
            v.level = info.level;
            v.xp = info.xp;
            v.respect = info.respect;
            v.cleanCash = info.cleanCash;
            v.dirtyCash = info.dirtyCash;
            v.schemaVersion = info.schemaVersion;
            v.sizeBytes = info.sizeBytes;
            v.savedAtText = info.savedAtUtcText ?? "";
            return v;
        }

        // ------------------------------------------------------------------ timeScale ownership

        private void AcquireTimeScale()
        {
            if (!freezeTimeWhileOpen || _ownsTimeScale) return;
            _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
            _ownsTimeScale = true;
            UIScreenStack.ExternalTimeScaleOwner = true;
            Time.timeScale = 0f;
        }

        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            bool inherited = _inheritedExternalOwner;
            _inheritedExternalOwner = false;
            if (inherited && UIScreenStack.ExternalTimeScaleOwner && UIScreenStack.AnyOtherPausingScreen(this))
            {
                // The owner this hold was inherited from (PauseMenuUI / SettingsUI) is still open: leave
                // the flag + Time.timeScale to it (it restores 1 when it closes).
                return;
            }
            // Own hold, or the inherited owner already closed first: clear the flag and hand timeScale
            // back (CloseInternal's Sync(this) re-applies 0 if a stack-driven pausing screen remains).
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        private static void CloseHostPanels()
        {
            PauseMenuUI pause = PauseMenuUI.Instance;
            if (pause == null) pause = FindAnyObjectByType<PauseMenuUI>(FindObjectsInactive.Include);
            if (pause != null && pause.IsVisible) pause.Close();
            TitleScreenUI[] titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            for (int i = 0; i < titles.Length; i++)
            {
                if (titles[i] != null && titles[i].IsShown) titles[i].Dismiss();
            }
        }

        // ------------------------------------------------------------------ rendering

        private void ApplyTexts()
        {
            if (_panelRoot == null) return;
            int sel = ClampSelected();
            if (_titleText != null) _titleText.text = SaveLoadFormat.Title(_mode);
            if (_hintText != null) _hintText.text = SaveLoadFormat.Hint(_mode);
            if (_deleteHintText != null)
            {
                string deleteHint = _mode == SaveLoadMode.Load ? SaveLoadFormat.DeleteHint : "";
                _deleteHintText.text = deleteHint;
                SetActiveSafe(_deleteHintText.gameObject, deleteHint.Length > 0);
            }
            _rowLines.Clear();
            for (int i = 0; i < SaveLoadFormat.RowCount; i++)
            {
                bool selected = i == sel;
                SaveSlotTone tone = SaveLoadFormat.ToneOf(_rows[i]);
                string line = SaveLoadFormat.RowText(_rows[i], selected);
                _rowLines.Add(line);
                Text label = _rowTexts != null && i < _rowTexts.Length ? _rowTexts[i] : null;
                if (label != null)
                {
                    if (label.text != line) label.text = line;
                    label.color = RowTextColor(tone, selected);
                }
                Image img = _rowImages != null && i < _rowImages.Length ? _rowImages[i] : null;
                if (img != null) UiKit.Style(img, UiKit.Round8(), selected ? UiKit.Amber : UiKit.Panel2, true);
            }
            if (_detailText != null) _detailText.text = SaveLoadFormat.DetailText(_rows[sel]);
            if (_feedbackText != null)
            {
                _feedbackText.text = _feedback;
                _feedbackText.color = _feedbackMuted ? UiKit.Muted : (_feedbackOk ? UiKit.Green : UiKit.Red);
                SetActiveSafe(_feedbackText.gameObject, _feedback.Length > 0);
            }
        }

        private static Color RowTextColor(SaveSlotTone tone, bool selected)
        {
            if (selected) return UiKit.Ink;
            switch (tone)
            {
                case SaveSlotTone.Corrupt: return UiKit.Red;
                case SaveSlotTone.Empty: return UiKit.Muted;
                case SaveSlotTone.Legacy: return UiKit.Muted;
                default: return UiKit.Cream;
            }
        }

        /// <summary>Builds SAVELOAD_Panel in code under this transform (idempotent).</summary>
        public void BuildRuntimePanel()
        {
            if (_runtimeBuilt && _panelRoot != null) return;
            GameObject panel = UiKit.NewUiObject(RuntimePanelName, transform);
            _panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            UiKit.MakeStretchedImage(panel.transform, "SAVELOAD_Dimmer", null, UiKit.Dim, true);
            Image frame = UiKit.MakeSizedImage(panel.transform, "SAVELOAD_Frame", UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1040f, 700f, true);
            UiKit.EnsureMask(frame);
            Transform ft = frame.transform;
            UiKit.MakeSizedImage(ft, "SAVELOAD_Outline", UiKit.Outline16(), UiKit.Line, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1040f, 700f, false);

            _titleText = UiKit.MakeText(ft, "SAVELOAD_Title", SaveLoadFormat.LoadTitle, 30, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -22f, 960f, 40f);

            _rowTexts = new Text[SaveLoadFormat.RowCount];
            _rowImages = new Image[SaveLoadFormat.RowCount];
            _rowButtons = new Button[SaveLoadFormat.RowCount];
            for (int i = 0; i < SaveLoadFormat.RowCount; i++)
            {
                string node = "SAVELOAD_Row_" + (i + 1);
                Image img = UiKit.MakeSizedImage(ft, node, UiKit.Round8(), UiKit.Panel2, 0.5f, 1f, 0.5f, 1f, 0f, -72f - i * 58f, 960f, 52f, true);
                Button btn = img.gameObject.AddComponent<Button>();
                Text label = UiKit.MakeText(img.transform, node + "_Label", "", 17, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 16f, 4f, 16f, 4f);
                SaveLoadRowHover hover = img.gameObject.AddComponent<SaveLoadRowHover>();
                hover.owner = this;
                hover.index = i;
                _rowImages[i] = img;
                _rowButtons[i] = btn;
                _rowTexts[i] = label;
            }

            _detailText = UiKit.MakeText(ft, "SAVELOAD_Detail", "", 16, UiKit.Muted, false, TextAnchor.UpperLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -432f, 960f, 124f, true);
            _feedbackText = UiKit.MakeText(ft, "SAVELOAD_Feedback", "", 18, UiKit.Green, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -562f, 960f, 28f);
            _deleteHintText = UiKit.MakeText(ft, "SAVELOAD_DeleteHint", SaveLoadFormat.DeleteHint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 42f, 960f, 24f);
            _hintText = UiKit.MakeText(ft, "SAVELOAD_Hint", SaveLoadFormat.LoadHint, 18, UiKit.Cream, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 16f, 960f, 24f);

            _runtimeBuilt = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panelRoot);
        }

        private void EnsureUi()
        {
            if (_panelRoot != null) { BindButtons(); return; }
            BuildRuntimePanel();
        }

        private void OnRowClicked(int index)
        {
            if (!IsVisible) return;
            if (index == _selected) Confirm();
            else Select(index);
        }

        private void BindButtons()
        {
            if (_buttonsBound || _rowButtons == null) return;
            if (_rowActions == null || _rowActions.Length != _rowButtons.Length) _rowActions = new UnityAction[_rowButtons.Length];
            for (int i = 0; i < _rowButtons.Length; i++)
            {
                Button b = _rowButtons[i];
                if (b == null) continue;
                if (_rowActions[i] == null)
                {
                    int index = i;
                    _rowActions[i] = delegate { OnRowClicked(index); };
                }
                b.onClick.RemoveListener(_rowActions[i]);
                b.onClick.AddListener(_rowActions[i]);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_rowButtons == null || _rowActions == null) return;
            for (int i = 0; i < _rowButtons.Length && i < _rowActions.Length; i++)
            {
                if (_rowButtons[i] != null && _rowActions[i] != null) _rowButtons[i].onClick.RemoveListener(_rowActions[i]);
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Pointer hover on a SAVELOAD_Row_n pill selects that row (EventSystem). Added by SaveLoadUI.BuildRuntimePanel.</summary>
    public sealed class SaveLoadRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public SaveLoadUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.Select(index);
        }
    }
}
