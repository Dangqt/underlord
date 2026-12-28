using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 3 (PM T-53) — Contacts &amp; Web Dossier: the compact in-game view of the contact
    /// graph (68 contacts on the seeded catalog: 20 mains · 16 bonds · 26 crew · 6 rivals).
    /// Runtime-built legacy uGUI via UiKit (no prefab, no TextMeshPro): one component under the
    /// HUD Canvas (the canvas needs a GraphicRaycaster + the scene an EventSystem for row / tab
    /// clicks).
    ///
    /// IScreen: Layer Meta (2, timeScale 0 owned by UIScreenStack, input map UI_Modal,
    /// SortOrder 23), ScreenId "contacts_dossier", BlocksWorldInput true, PausesTime true.
    /// Registered in OnEnable / unregistered in OnDisable, synced on Open/Close. IsVisible
    /// mirrors IsOpen.
    ///
    /// Card `DOSSIER_Panel` 1120 x 700 centred: title CONTACTS &amp; THE WEB, subtitle
    /// "68 contacts · 5 friendly · 2 bought · 1 guarded · 0 flipped", five filter tabs
    /// All / Mains / Bonds / Crew / Rivals (with counts, selected tab amber, click or Q/E),
    /// paged list window (12 rows: kind glyph/icon, name, family tag · city, status word in its
    /// tone colour, favour/debt extras and bond memory pips ①②○), window counter
    /// ("Contacts 1–12 of 68"), right detail pane (name, kind · family · city, status line
    /// "Flipped — your side of the table.", bond memory "Bond memory 2 / 3 — The Favour (bought
    /// in)", favour/debt links, "Last seen: day N") and the keycap hint.
    ///
    /// Read-only: never writes WorldState / Core state; renders gm.Contacts (a read-only Core
    /// view) through the pure ContactsDossierFormat view-model. Refresh on
    /// GameEvents.OnContactsChanged / OnStateReplaced while open.
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER; ContactsDossierFormat.KeyAction):
    /// W/S (or Up/Down) move the selection (wraps, page follows), Q/Left previous filter,
    /// E/Right/Tab next filter, Esc close. Mouse: click a row to select it, click a tab to
    /// switch filter. Hotkey: ContactsDossierHotkey ([O]) opens the dossier when no UI screen
    /// blocks world input and a run is active.
    ///
    /// Null-safe: with no active run the dossier opens with "No run active." in the empty row
    /// and empty detail.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ContactsDossierUI : MonoBehaviour, IScreen
    {
        public const string RuntimeScreenId = "contacts_dossier";
        public const int SortOrderValue = 23;
        public const float PanelWidth = 1120f;
        public const float PanelHeight = 700f;
        public const float RowX = 28f;
        public const float RowWidth = 620f;
        public const float RowTop = -128f;
        public const float RowHeight = 36f;
        public const float RowStep = 40f;

        // node names (main / Mika / tests can Find() them under the panel)
        public const string PanelNodeName = ContactsDossierFormat.PanelName;
        public const string FrameNodeName = "DOSSIER_Frame";
        public const string TitleNodeName = "DOSSIER_Title";
        public const string SubtitleNodeName = "DOSSIER_Subtitle";
        public const string TabPrefix = "DOSSIER_Tab_";
        public const string TabLabelPrefix = "DOSSIER_TabLabel_";
        public const string RowPrefix = "DOSSIER_Row_";
        public const string RowSelPrefix = "DOSSIER_RowSel_";
        public const string RowGlyphPrefix = "DOSSIER_RowGlyph_";
        public const string RowNamePrefix = "DOSSIER_RowName_";
        public const string RowMetaPrefix = "DOSSIER_RowMeta_";
        public const string RowStatusPrefix = "DOSSIER_RowStatus_";
        public const string RowExtrasPrefix = "DOSSIER_RowExtras_";
        public const string EmptyNodeName = "DOSSIER_Empty";
        public const string WindowNodeName = "DOSSIER_Window";
        public const string DetailPaneNodeName = "DOSSIER_DetailPane";
        public const string DetailNameNodeName = "DOSSIER_DetailName";
        public const string DetailKindNodeName = "DOSSIER_DetailKind";
        public const string DetailStatusNodeName = "DOSSIER_DetailStatus";
        public const string DetailPipsNodeName = "DOSSIER_DetailPips";
        public const string DetailMemoryNodeName = "DOSSIER_DetailMemory";
        public const string DetailLinksNodeName = "DOSSIER_DetailLinks";
        public const string DetailSeenNodeName = "DOSSIER_DetailSeen";
        public const string HintNodeName = "DOSSIER_Hint";

        private static readonly KeyCode[] ScreenKeys = new KeyCode[]
        {
            KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow,
            KeyCode.Q, KeyCode.LeftArrow, KeyCode.E, KeyCode.RightArrow, KeyCode.Tab, KeyCode.Escape
        };

        private sealed class RowCell
        {
            public GameObject root;
            public Image background;
            public Image selection;
            public Text glyph;
            public Text name;
            public Text meta;
            public Text status;
            public Text extras;
            public ContactsRowPointer pointer;
        }

        private sealed class TabCell
        {
            public Image background;
            public Text label;
            public ContactsTabPointer pointer;
        }

        // ------------------------------------------------------------------ statics

        /// <summary>The live dossier in the scene (null when none is enabled).</summary>
        public static ContactsDossierUI Instance { get; private set; }

        /// <summary>Raised after the dossier closes from an open state.</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ state

        private readonly List<RowCell> _rowCells = new List<RowCell>();
        private readonly List<TabCell> _tabCells = new List<TabCell>();
        private GameObject _panel;
        private Text _titleText;
        private Text _subtitleText;
        private Text _emptyText;
        private Text _windowText;
        private Text _detailName;
        private Text _detailKind;
        private Text _detailStatus;
        private Text _detailPips;
        private Text _detailMemory;
        private Text _detailLinks;
        private Text _detailSeen;
        private GameObject _detailPane;
        private Text _hintText;
        private ContactsDossierView _view;
        private ContactFilter _filter = ContactFilter.All;
        private int _selectedIndex;
        private bool _uiReady;
        private bool _subscribed;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;

        /// <summary>True while the dossier is shown.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Same as IsOpen — public visibility flag for WorldTicker.pauseWhileOpen / UIScreenStack (reflection).</summary>
        public bool IsVisible { get { return IsOpen; } }

        /// <summary>Last built view-model (null before the first refresh).</summary>
        public ContactsDossierView View { get { return _view; } }

        /// <summary>Active filter tab.</summary>
        public ContactFilter Filter { get { return _filter; } }

        /// <summary>Selected absolute index in the filtered list (0 when empty).</summary>
        public int SelectedIndex { get { return _view != null && _view.filteredTotal > 0 ? _view.selectedIndex : 0; } }

        /// <summary>True while this panel holds Time.timeScale at 0 (its own freeze, or inherited from a pausing owner it was opened over).</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        // ------------------------------------------------------------------ IScreen (Meta, timeScale 0)

        public string ScreenId { get { return RuntimeScreenId; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Instance = this;
            Subscribe();
            UIScreenStack.Register(this);
            if (!IsOpen) SetActiveSafe(_panel, false);
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (IsOpen) CloseInternal(false);
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnContactsChanged += HandleContactsChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnContactsChanged -= HandleContactsChanged;
            _subscribed = false;
        }

        private void HandleStateReplaced()
        {
            if (IsOpen) Refresh();
        }

        private void HandleContactsChanged()
        {
            if (IsOpen) Refresh();
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Finds the dossier in the scene (Instance, else any ContactsDossierUI including inactive) and opens it; null when the scene has none.</summary>
        public static ContactsDossierUI OpenIfAvailable()
        {
            ContactsDossierUI ui = Instance;
            if (ui == null) ui = FindAnyObjectByType<ContactsDossierUI>(FindObjectsInactive.Include);
            if (ui == null) return null;
            return ui.Open() ? ui : null;
        }

        /// <summary>Opens the dossier on the All tab with the first row selected and refreshes from Core.</summary>
        public bool Open()
        {
            EnsureUi();
            _filter = ContactFilter.All;
            _selectedIndex = 0;
            IsOpen = true;
            AcquireTimeScale();
            SetActiveSafe(_panel, true);
            UIScreenStack.Sync(this);
            Refresh();
            return true;
        }

        /// <summary>Closes the dossier (hides the panel, syncs the stack, raises OnClosed).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            CloseInternal(true);
        }

        private void CloseInternal(bool raiseClosed)
        {
            IsOpen = false;
            ReleaseTimeScale();
            SetActiveSafe(_panel, false);
            UIScreenStack.Sync(this);
            if (raiseClosed)
            {
                Action handler = OnClosed;
                if (handler != null) handler();
            }
        }

        // ------------------------------------------------------------------ selection / filters

        /// <summary>Moves the selection by delta over the filtered list (wraps; the window page follows). Returns true when it changed.</summary>
        public bool MoveSelection(int delta)
        {
            if (!IsOpen) return false;
            int count = _view != null ? _view.filteredTotal : 0;
            int next = ContactsDossierFormat.WrapSelection(SelectedIndex, count, delta);
            if (next < 0) return false;
            bool changed = next != SelectedIndex;
            _selectedIndex = next;
            Refresh();
            return changed;
        }

        /// <summary>Selects the contact at an absolute index of the filtered list (clamped).</summary>
        public void SelectRow(int absoluteIndex)
        {
            if (!IsOpen) return;
            int count = _view != null ? _view.filteredTotal : 0;
            if (count <= 0)
            {
                _selectedIndex = 0;
                Refresh();
                return;
            }
            if (absoluteIndex < 0) absoluteIndex = 0;
            if (absoluteIndex > count - 1) absoluteIndex = count - 1;
            _selectedIndex = absoluteIndex;
            Refresh();
        }

        /// <summary>Switches the filter tab and resets the selection to the first row of that tab.</summary>
        public void SetFilter(ContactFilter filter)
        {
            if (!IsOpen) return;
            _filter = ContactsDossierFormat.FilterAt(ContactsDossierFormat.FilterIndex(filter));
            _selectedIndex = 0;
            Refresh();
        }

        /// <summary>Cycles the filter tab by delta (wraps over the five tabs) and resets the selection.</summary>
        public void CycleFilter(int delta)
        {
            if (!IsOpen) return;
            SetFilter(ContactsDossierFormat.NextFilter(_filter, delta));
        }

        /// <summary>Mouse click on a row: selects that filtered-list index.</summary>
        public void HandleRowClick(int absoluteIndex)
        {
            if (!IsOpen) return;
            SelectRow(absoluteIndex);
        }

        /// <summary>Mouse click on a tab: switches filter.</summary>
        public void HandleTabClick(int filterIndex)
        {
            if (!IsOpen) return;
            SetFilter(ContactsDossierFormat.FilterAt(filterIndex));
        }

        // ------------------------------------------------------------------ update (keys)

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsOpen) return;
            // Legacy-key ownership: ignore keys while another screen ranks above this one
            // (e.g. a System/Meta confirmation over this panel); pointer clicks are already
            // blocked by the top panel's raycast target.
            if (!UIScreenStack.IsTop(this)) return;
            for (int i = 0; i < ScreenKeys.Length; i++)
            {
                KeyCode key = ScreenKeys[i];
                if (Input.GetKeyDown(key) && HandleKey(key)) return;
            }
#endif
        }

        private bool HandleKey(KeyCode key)
        {
            ContactsDossierKey action = ContactsDossierFormat.KeyAction(key.ToString(), false);
            switch (action)
            {
                case ContactsDossierKey.Up: MoveSelection(-1); return true;
                case ContactsDossierKey.Down: MoveSelection(1); return true;
                case ContactsDossierKey.PrevFilter: CycleFilter(-1); return true;
                case ContactsDossierKey.NextFilter: CycleFilter(1); return true;
                case ContactsDossierKey.Close: Close(); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ ui build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) return;
            BuildRuntime();
            _uiReady = true;
        }

        private void BuildRuntime()
        {
            Image bg = UiKit.MakeSizedImage(transform, PanelNodeName, UiKit.Round16(), UiKit.Panel,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelWidth, PanelHeight, true);
            _panel = bg.gameObject;
            UiKit.MakeImage(_panel.transform, FrameNodeName, UiKit.Outline16(), UiKit.Line,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);

            _titleText = UiKit.MakeText(_panel.transform, TitleNodeName, ContactsDossierFormat.Title, 28, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -16f, 760f, 38f);
            _subtitleText = UiKit.MakeText(_panel.transform, SubtitleNodeName, "", 15, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -54f, 1064f, 22f);

            // filter tabs
            for (int i = 0; i < ContactsDossierFormat.FilterCount; i++)
            {
                int n = i + 1;
                Image tab = UiKit.MakeSizedImage(_panel.transform, TabPrefix + n, UiKit.Pill(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, 28f + i * 158f, -84f, 150f, 32f, true);
                TabCell cell = new TabCell();
                cell.background = tab;
                cell.label = UiKit.MakeText(tab.transform, TabLabelPrefix + n, "", 15, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 150f, 32f);
                UiKit.Stretch(UiKit.RectOf(cell.label.gameObject));
                cell.pointer = tab.gameObject.AddComponent<ContactsTabPointer>();
                cell.pointer.owner = this;
                cell.pointer.index = i;
                _tabCells.Add(cell);
            }

            // paged list rows (12)
            for (int i = 0; i < ContactsDossierFormat.PageSize; i++)
            {
                _rowCells.Add(CreateRowCell(_panel.transform, i));
            }
            _emptyText = UiKit.MakeText(_panel.transform, EmptyNodeName, "", 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -140f, 620f, 26f);
            _emptyText.gameObject.SetActive(false);
            _windowText = UiKit.MakeText(_panel.transform, WindowNodeName, "", 12, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -612f, 400f, 18f);

            // detail pane
            Image pane = UiKit.MakeSizedImage(_panel.transform, DetailPaneNodeName, UiKit.Round16(), UiKit.Panel,
                0f, 1f, 0f, 1f, 668f, -124f, 424f, 492f, false);
            _detailPane = pane.gameObject;
            _detailName = UiKit.MakeText(pane.transform, DetailNameNodeName, "", 22, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -14f, 392f, 30f);
            _detailKind = UiKit.MakeText(pane.transform, DetailKindNodeName, "", 13, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -46f, 392f, 20f);
            _detailStatus = UiKit.MakeText(pane.transform, DetailStatusNodeName, "", 16, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -76f, 392f, 24f);
            _detailPips = UiKit.MakeText(pane.transform, DetailPipsNodeName, "", 20, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -112f, 392f, 28f);
            _detailMemory = UiKit.MakeText(pane.transform, DetailMemoryNodeName, "", 14, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -144f, 392f, 22f);
            _detailLinks = UiKit.MakeText(pane.transform, DetailLinksNodeName, "", 15, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -178f, 392f, 22f);
            _detailSeen = UiKit.MakeText(pane.transform, DetailSeenNodeName, "", 14, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -210f, 392f, 22f);

            _hintText = UiKit.MakeText(_panel.transform, HintNodeName, ContactsDossierFormat.Hint, 14, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -656f, 1064f, 20f);

            SetActiveSafe(_panel, false);
        }

        private RowCell CreateRowCell(Transform parent, int position)
        {
            int n = position + 1;
            float y = RowTop - position * RowStep;
            Image rowBg = UiKit.MakeSizedImage(parent, RowPrefix + n, UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, RowX, y, RowWidth, RowHeight, true);
            RowCell cell = new RowCell();
            cell.root = rowBg.gameObject;
            cell.background = rowBg;
            cell.selection = UiKit.MakeImage(rowBg.transform, RowSelPrefix + n, UiKit.Outline16(), UiKit.Amber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            cell.selection.gameObject.SetActive(false);
            cell.glyph = UiKit.MakeText(rowBg.transform, RowGlyphPrefix + n, "", 15, UiKit.Amber, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, 4f, -5f, 24f, 24f);
            cell.name = UiKit.MakeText(rowBg.transform, RowNamePrefix + n, "", 15, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 32f, -2f, 250f, 20f);
            cell.meta = UiKit.MakeText(rowBg.transform, RowMetaPrefix + n, "", 11, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 32f, -18f, 280f, 16f);
            cell.status = UiKit.MakeText(rowBg.transform, RowStatusPrefix + n, "", 14, UiKit.Muted, true, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -10f, -3f, 130f, 20f);
            cell.extras = UiKit.MakeText(rowBg.transform, RowExtrasPrefix + n, "", 11, UiKit.Amber, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -10f, -18f, 240f, 16f);
            cell.pointer = rowBg.gameObject.AddComponent<ContactsRowPointer>();
            cell.pointer.owner = this;
            cell.pointer.index = 0;
            SetActiveSafe(cell.root, false);
            return cell;
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads gm.Contacts (+ catalog city names) and repaints the tabs, the list window, the counter and the detail pane.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null || !IsOpen) return;
            GameManager gm = GameManager.Instance;
            bool runActive = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            List<ContactInput> inputs = new List<ContactInput>();
            int ticksPerDay = 24;
            if (runActive)
            {
                BalanceConfig cfg = gm.Config;
                int tph = cfg.ticksPerHour > 0 ? cfg.ticksPerHour : 1;
                int hpd = cfg.hoursPerDay > 0 ? cfg.hoursPerDay : 24;
                ticksPerDay = tph * hpd > 0 ? tph * hpd : 24;
                IReadOnlyList<ContactState> contacts = gm.Contacts;
                if (contacts != null)
                {
                    for (int i = 0; i < contacts.Count; i++)
                    {
                        ContactState c = contacts[i];
                        if (c == null) continue;
                        ContactInput input = new ContactInput();
                        input.contactId = c.contactId ?? "";
                        input.npcId = c.npcId ?? "";
                        input.name = c.name ?? "";
                        input.kind = c.kind ?? "";
                        input.familyTag = c.familyTag ?? "";
                        input.cityId = c.cityId ?? "";
                        string cityName = input.cityId;
                        if (!string.IsNullOrEmpty(input.cityId) && gm.Catalog != null)
                        {
                            CityData city = gm.Catalog.FindCity(input.cityId);
                            if (city != null && !string.IsNullOrEmpty(city.displayName)) cityName = city.displayName;
                        }
                        input.cityName = cityName;
                        input.status = c.status ?? "";
                        input.debt = c.debt;
                        input.favor = c.favor;
                        input.bondMemory = c.bondMemory;
                        input.lastTick = c.lastTick;
                        inputs.Add(input);
                    }
                }
            }

            _view = ContactsDossierFormat.BuildView(inputs, _filter, _selectedIndex, ticksPerDay);
            _selectedIndex = _view.filteredTotal > 0 ? _view.selectedIndex : 0;

            _titleText.text = ContactsDossierFormat.Title;
            _subtitleText.text = runActive ? _view.subtitle : "";
            _hintText.text = ContactsDossierFormat.Hint;

            // filter tabs
            for (int i = 0; i < _tabCells.Count; i++)
            {
                TabCell cell = _tabCells[i];
                bool active = i == _view.filterIndex;
                cell.background.color = active ? UiKit.Amber : UiKit.Panel2;
                cell.label.text = i < _view.tabs.Count ? _view.tabs[i] : "";
                cell.label.color = active ? UiKit.Ink : UiKit.Cream;
                cell.pointer.owner = this;
                cell.pointer.index = i;
            }

            // list rows (window)
            for (int p = 0; p < _rowCells.Count; p++)
            {
                RowCell cell = _rowCells[p];
                if (p >= _view.rows.Count)
                {
                    SetActiveSafe(cell.root, false);
                    continue;
                }
                ContactRowView row = _view.rows[p];
                SetActiveSafe(cell.root, true);
                cell.background.color = row.selected ? UiKit.Panel2 : UiKit.Panel;
                SetActiveSafe(cell.selection.gameObject, row.selected);
                cell.pointer.owner = this;
                cell.pointer.index = row.index;
                cell.glyph.text = row.kindGlyph;
                cell.glyph.color = row.selected ? UiKit.Amber : UiKit.Muted;
                cell.name.text = row.name;
                cell.name.color = UiKit.Cream;
                string meta = row.familyTag != ContactsDossierFormat.EmptyLine && !string.IsNullOrEmpty(row.familyTag)
                    ? row.familyTag + (string.IsNullOrEmpty(row.cityName) ? "" : ContactsDossierFormat.Dot + row.cityName)
                    : (row.cityName ?? "");
                cell.meta.text = ContactsDossierFormat.Clip(meta, ContactsDossierFormat.RowMaxChars);
                cell.status.text = row.statusWord;
                cell.status.color = ToneColor(row.tone);
                string extras = (row.pips.Length > 0 && row.extras.Length > 0) ? row.pips + " " + row.extras
                    : (row.pips.Length > 0 ? row.pips : row.extras);
                cell.extras.text = extras;
                cell.extras.color = row.pips.Length > 0 ? UiKit.Cream : UiKit.Amber;
            }

            // empty state / window counter
            string empty = runActive ? _view.emptyLine : ContactsDossierFormat.NoRunActive;
            _emptyText.text = empty;
            SetActiveSafe(_emptyText.gameObject, !string.IsNullOrEmpty(empty));
            _windowText.text = _view.filteredTotal > 0 ? ContactsDossierFormat.WindowLine(_view.windowStart, _view.windowEnd, _view.filteredTotal) : "";
            if (_emptyText.gameObject.activeSelf)
            {
                // keep the empty line on the first row's slot, hide it once rows exist
                SetActiveSafe(_emptyText.gameObject, _view.rows.Count == 0);
            }

            // detail pane
            ContactDetailView d = _view.detail;
            if (d == null)
            {
                _detailName.text = runActive ? "" : ContactsDossierFormat.NoRunActive;
                _detailKind.text = "";
                _detailStatus.text = "";
                _detailPips.text = "";
                _detailMemory.text = "";
                _detailLinks.text = "";
                _detailSeen.text = "";
                _detailStatus.color = UiKit.Muted;
            }
            else
            {
                _detailName.text = d.name;
                _detailKind.text = d.kindLine;
                _detailStatus.text = d.statusLine;
                _detailStatus.color = ToneColor(d.tone);
                _detailPips.text = d.pips;
                _detailPips.color = UiKit.Cream;
                _detailMemory.text = d.bondMemoryLine;
                _detailLinks.text = d.linksLine;
                _detailSeen.text = d.lastSeenLine;
            }
        }

        private static Color ToneColor(ContactStatusTone tone)
        {
            switch (tone)
            {
                case ContactStatusTone.Green: return UiKit.Green;
                case ContactStatusTone.Amber: return UiKit.Amber;
                case ContactStatusTone.Red: return UiKit.Red;
                default: return UiKit.Muted;
            }
        }

        // ------------------------------------------------------------------ timeScale ownership (SaveLoadUI / ConfirmModalUI pattern)

        private void AcquireTimeScale()
        {
            if (_ownsTimeScale) return;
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
                // The owner this hold was inherited from (PauseMenuUI / SettingsUI / SaveLoadUI / ...) is
                // still open: leave the flag + Time.timeScale to it (it restores 1 when it closes).
                return;
            }
            // Own hold, or the inherited owner already closed first: clear the flag and hand timeScale
            // back (CloseInternal's Sync(this) re-applies 0 if a stack-driven pausing screen remains).
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Mouse click on one dossier list row (uGUI EventSystem): selects that contact.</summary>
    public sealed class ContactsRowPointer : MonoBehaviour, IPointerClickHandler
    {
        public ContactsDossierUI owner;
        public int index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner != null) owner.HandleRowClick(index);
        }
    }

    /// <summary>Mouse click on one filter tab pill: switches the dossier filter.</summary>
    public sealed class ContactsTabPointer : MonoBehaviour, IPointerClickHandler
    {
        public ContactsDossierUI owner;
        public int index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner != null) owner.HandleTabClick(index);
        }
    }

    /// <summary>
    /// [O] opens the Contacts &amp; Web Dossier while no UI screen blocks world input
    /// (UIScreenRules.WorldInputBlocked false), a ContactsDossierUI instance exists on the HUD
    /// canvas and a GameManager run is active (same pattern as StaffClipboardHotkey). Legacy
    /// Input only (compiled out without ENABLE_LEGACY_INPUT_MANAGER).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Contacts Dossier Hotkey")]
    public sealed class ContactsDossierHotkey : MonoBehaviour
    {
        [Tooltip("Key that opens the Contacts dossier while the world is live and a run is active (default O).")]
        [SerializeField] private KeyCode openKey = KeyCode.O;

        public KeyCode OpenKey { get { return openKey; } }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!Input.GetKeyDown(openKey)) return;
            if (UIScreenRules.WorldInputBlocked) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            ContactsDossierUI.OpenIfAvailable();
#endif
        }
    }
}
