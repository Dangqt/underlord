using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// HUD hygiene: while a screen that owns the whole view is up, every direct child of HUD_Canvas whose
    /// name starts with "HUD_" (cash, respect/heat, day clock, cycle strip, phase chip, story card, prompt,
    /// toast, keycap badge, hotbar + its pouch child, law chip, vehicle chip, minimap — prefab nodes and
    /// runtime-built widgets alike) is faded out (CanvasGroup alpha 0, interactable / blocksRaycasts off)
    /// so it neither draws over the open panel nor catches pointer input.
    ///
    /// Hidden while EITHER condition holds:
    ///   * the Title screen or Character Select is visible (throttled scan, pollSeconds — main-menu
    ///     hygiene, also covers frames where the screen stack has not polled yet); OR
    ///   * UIScreenStack.CurrentLayer >= UILayer.LiveOverlay and the top screen is NOT a minigame screen
    ///     (HidesForScreen; top screen id "minigame" / "minigame_template"). That is every open screen:
    ///     phone, phone tabs, dialogue, world map, container, vendor, recipe bench, vehicle panel, war
    ///     room, crisis, sit-down, ending, away digest, run outcome, world report, sleep summary,
    ///     busted, tribute, reading, charter, dossier, clipboard, credits, pause, settings, save/load,
    ///     confirm, boot / loading — plus any future IScreen at LiveOverlay or above. The minigame keeps
    ///     the live HUD: its own panels (prefab MG_Panel, runtime DEF_Panel) are not "HUD_*" nodes, and
    ///     the minigame screen ids are excluded so the still HUD stays visible during pour/shake.
    ///
    /// Why CanvasGroup and not SetActive: the widget owners (HudController, WorldCycleHud,
    /// HotbarHudUI, LawStatusHudUI, VehicleHudUI, MinimapHudUI, HudToastUI, StoryTrackerUI, ...) keep
    /// calling SetActive on their own roots on their own schedule (every refresh / on events) and the
    /// gate must neither fight them nor remember and restore their active state: a widget that was
    /// legitimately inactive before a screen opened (HUD_Prompt with no prompt, HUD_Toast after it
    /// expired, HUD_LawChip with no warrant, HUD_Pouch with an empty pouch, ...) must stay inactive, and
    /// a widget an owner switches off while the screen is open must stay off afterwards. So the gate
    /// only records the CanvasGroup values of the active HUD_* children it fades (adding a default
    /// CanvasGroup when the node has none, reusing the owner's when it has one — HotbarHudUI /
    /// VehicleHudUI) and re-applies alpha 0 every LateUpdate. Execution order 10000 runs after every
    /// owner's Update/LateUpdate and before rendering, so a widget an owner re-activates or re-fades
    /// mid-episode stays hidden. When neither condition holds any more the recorded values are written
    /// back and the record cleared. activeSelf is never modified by the gate.
    ///
    /// LateUpdate walks HUD_Canvas' direct children every frame while hidden, so HUD_* roots created
    /// lazily after the gate started (HUD_Hotbar, HUD_LawChip, HUD_VehicleChip, HUD_Minimap, HUD_Keycap,
    /// ...) are picked up and recorded the same frame. No per-frame allocations (one small record per
    /// widget per hidden episode; no LINQ / strings built; ordinal StartsWith on child.name). The screen
    /// condition is read every frame (two cached static property reads — no poll-time modal lag); only
    /// the Title / CharacterSelect object scan is throttled by pollSeconds. Purely presentational:
    /// read-only, never writes WorldState, reads no input, never touches Time.timeScale or registers
    /// with UIScreenStack / WorldTicker.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    public sealed class HudTitleGate : MonoBehaviour
    {
        public const string WidgetPrefix = "HUD_";
        public const float DefaultPollSeconds = 0.15f;

        /// <summary>Screen id of the still minigame (MinigameProbeScreen / MinigameHudController adapter): keeps the HUD.</summary>
        public const string MinigameScreenId = "minigame";

        /// <summary>Screen id of the template minigame (MinigameTemplateHud adapter): keeps the HUD.</summary>
        public const string MinigameTemplateScreenId = "minigame_template";

        [Tooltip("Unscaled seconds between title / character-select visibility scans (cheap: one property read when unchanged).")]
        [SerializeField] private float pollSeconds = DefaultPollSeconds;

        /// <summary>One faded widget: what the gate overwrote so RestoreWidgets can put it back.</summary>
        private sealed class HiddenWidget
        {
            public GameObject Go;
            public CanvasGroup Group;
            public float Alpha;
            public bool Interactable;
            public bool BlocksRaycasts;
        }

        private readonly List<HiddenWidget> _hiddenWidgets = new List<HiddenWidget>();
        private TitleScreenUI _title;
        private CharacterSelectUI _characterSelect;
        private bool _titleShown;
        private bool _hidden;
        private float _nextPoll;

        /// <summary>True while the gate is holding the HUD widgets hidden (title, character select or a non-minigame screen at LiveOverlay+).</summary>
        public bool HudHidden { get { return _hidden; } }

        /// <summary>True while the last Title / Character Select scan saw either screen visible.</summary>
        public bool TitleGateActive { get { return _titleShown; } }

        /// <summary>True when the screen stack currently has a non-minigame screen at UILayer.LiveOverlay or above.</summary>
        public static bool ScreenGateActive { get { return HidesForScreen(UIScreenStack.CurrentLayer, UIScreenStack.TopScreenId); } }

        /// <summary>Number of HUD widgets currently faded out by the gate (0 when restored / disabled).</summary>
        public int RestoreCount { get { return _hiddenWidgets.Count; } }

        /// <summary>
        /// Pure decision: hide the world HUD when the top screen's layer is LiveOverlay or above,
        /// except while a minigame screen is on top (the still HUD and its minigame widgets stay up).
        /// </summary>
        public static bool HidesForScreen(UILayer layer, string topScreenId)
        {
            if ((int)layer < (int)UILayer.LiveOverlay) return false;
            return !IsMinigameScreen(topScreenId);
        }

        /// <summary>True for the minigame screen ids ("minigame", "minigame_template") that keep the live HUD.</summary>
        public static bool IsMinigameScreen(string screenId)
        {
            if (string.IsNullOrEmpty(screenId)) return false;
            return string.Equals(screenId, MinigameScreenId, StringComparison.Ordinal)
                || string.Equals(screenId, MinigameTemplateScreenId, StringComparison.Ordinal);
        }

        private void OnEnable()
        {
            if (_hidden) RestoreWidgets();
            _hidden = false;
            _titleShown = false;
            _title = null;
            _characterSelect = null;
            _nextPoll = 0f;
            _hiddenWidgets.Clear();
        }

        private void OnDisable()
        {
            if (_hidden) RestoreWidgets();
            _hidden = false;
            _titleShown = false;
            _hiddenWidgets.Clear();
        }

        private void LateUpdate()
        {
            if (pollSeconds <= 0f) pollSeconds = DefaultPollSeconds;
            float now = Time.unscaledTime;
            if (now >= _nextPoll)
            {
                _nextPoll = now + pollSeconds;
                _titleShown = IsTitleShown();
            }
            // Screen stack condition is re-read every frame: CurrentLayer / TopScreenId are cached field
            // reads on the stack core, and LateUpdate (order 10000) runs after the stack driver's Update
            // (-1000) and after any panel's Show()/Close() Sync in its own Update.
            bool screenShown = HidesForScreen(UIScreenStack.CurrentLayer, UIScreenStack.TopScreenId);
            bool hide = _titleShown || screenShown;
            if (hide != _hidden)
            {
                _hidden = hide;
                if (!hide) RestoreWidgets();
            }
            if (_hidden) HideWidgets();
        }

        private bool IsTitleShown()
        {
            if (_title == null) _title = FindAnyObjectByType<TitleScreenUI>(FindObjectsInactive.Include);
            if (_title != null && _title.IsVisible) return true;
            // Main menu chain: New Game opens the Character Select screen from the title; the live-run HUD
            // widgets stay hidden until the run actually starts.
            if (_characterSelect == null) _characterSelect = FindAnyObjectByType<CharacterSelectUI>(FindObjectsInactive.Include);
            return _characterSelect != null && _characterSelect.IsVisible;
        }

        /// <summary>
        /// Fades out every ACTIVE "HUD_*" direct child (CanvasGroup alpha 0, interactable / blocksRaycasts
        /// off) and records the values it overwrote for RestoreWidgets(). Widgets that are already inactive
        /// are left alone and never recorded. Idempotent while hidden: an already-recorded widget that an
        /// owner re-activated (or re-faded) is faded again without a second record. Public so harnesses can
        /// drive it without LateUpdate.
        /// </summary>
        public void HideWidgets()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || !child.name.StartsWith(WidgetPrefix, StringComparison.Ordinal)) continue;
                GameObject go = child.gameObject;
                if (go == null || !go.activeSelf) continue;

                HiddenWidget record = FindRecord(go);
                CanvasGroup group;
                if (record == null)
                {
                    group = go.GetComponent<CanvasGroup>();
                    if (group == null) group = go.AddComponent<CanvasGroup>();
                    if (group == null) continue;
                    record = new HiddenWidget();
                    record.Go = go;
                    record.Group = group;
                    record.Alpha = group.alpha;
                    record.Interactable = group.interactable;
                    record.BlocksRaycasts = group.blocksRaycasts;
                    _hiddenWidgets.Add(record);
                }
                else
                {
                    group = record.Group;
                    if (group == null)
                    {
                        group = go.GetComponent<CanvasGroup>();
                        if (group == null) group = go.AddComponent<CanvasGroup>();
                        record.Group = group;
                    }
                    if (group == null) continue;
                }

                if (group.alpha != 0f) group.alpha = 0f;
                if (group.interactable) group.interactable = false;
                if (group.blocksRaycasts) group.blocksRaycasts = false;
            }
        }

        /// <summary>
        /// Writes back the CanvasGroup values of every widget the gate faded and clears the record.
        /// activeSelf is never modified: widgets that were inactive before, or that their owner switched
        /// off while the gate was holding, stay switched off; widgets the owner kept active get their
        /// recorded alpha / interactable / blocksRaycasts back. Public for harnesses.
        /// </summary>
        public void RestoreWidgets()
        {
            for (int i = 0; i < _hiddenWidgets.Count; i++)
            {
                HiddenWidget record = _hiddenWidgets[i];
                if (record == null || record.Go == null) continue;
                CanvasGroup group = record.Group != null ? record.Group : record.Go.GetComponent<CanvasGroup>();
                if (group == null) continue;
                group.alpha = record.Alpha;
                group.interactable = record.Interactable;
                group.blocksRaycasts = record.BlocksRaycasts;
            }
            _hiddenWidgets.Clear();
        }

        private HiddenWidget FindRecord(GameObject go)
        {
            for (int i = 0; i < _hiddenWidgets.Count; i++)
            {
                HiddenWidget record = _hiddenWidgets[i];
                if (record != null && ReferenceEquals(record.Go, go)) return record;
            }
            return null;
        }
    }
}
