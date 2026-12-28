using System.Collections.Generic;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// Main-menu hygiene: while the Title screen is shown, every direct child of HUD_Canvas whose name starts with
    /// "HUD_" (cash, respect/heat, day clock, cycle strip, phase chip, story card, prompt, toast, keycap, hotbar,
    /// law chip, vehicle chip — prefab nodes and runtime-built widgets alike) is switched off, so the title sits on
    /// a clean screen instead of over the live-run HUD.
    /// The widgets are owned by components on HUD_Canvas root (HudController, WorldCycleHud, HotbarHudUI,
    /// LawStatusHudUI, VehicleHudUI, ...) that re-activate their widget in Update, so this gate runs in LateUpdate
    /// and switches them off again every frame before rendering. On the frame the title appears the active widgets
    /// are recorded; when the title is dismissed exactly those are switched back on and their owners take over
    /// again (owners that were collapsed stay collapsed).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    public sealed class HudTitleGate : MonoBehaviour
    {
        public const string WidgetPrefix = "HUD_";
        public const float DefaultPollSeconds = 0.15f;

        [Tooltip("Unscaled seconds between title-visibility polls (cheap: one property read when unchanged).")]
        [SerializeField] private float pollSeconds = DefaultPollSeconds;

        private readonly List<GameObject> _restoreOnShow = new List<GameObject>();
        private TitleScreenUI _title;
        private bool _hidden;
        private float _nextPoll;

        /// <summary>True while the gate is hiding the HUD widgets (title shown).</summary>
        public bool HudHidden { get { return _hidden; } }

        /// <summary>Number of widgets recorded when the title appeared (they are restored on dismiss).</summary>
        public int RestoreCount { get { return _restoreOnShow.Count; } }

        private void OnEnable()
        {
            if (_hidden) RestoreWidgets();
            _hidden = false;
            _title = null;
            _characterSelect = null;
            _nextPoll = 0f;
            _restoreOnShow.Clear();
        }

        private void OnDisable()
        {
            if (_hidden) RestoreWidgets();
            _hidden = false;
        }

        private void LateUpdate()
        {
            if (pollSeconds <= 0f) pollSeconds = DefaultPollSeconds;
            float now = Time.unscaledTime;
            if (now >= _nextPoll)
            {
                _nextPoll = now + pollSeconds;
                bool show = IsTitleShown();
                if (show != _hidden)
                {
                    _hidden = show;
                    if (!show) RestoreWidgets();
                }
            }
            if (_hidden) HideWidgets();
        }

        private bool IsTitleShown()
        {
            if (_title == null) _title = FindAnyObjectByType<TitleScreenUI>(FindObjectsInactive.Include);
            if (_title != null && _title.IsVisible) return true;
            // Main menu chain: New Game opens the Character Select screen (Layer 2) from the title; the live-run HUD
            // widgets stay hidden until the run actually starts.
            if (_characterSelect == null) _characterSelect = FindAnyObjectByType<CharacterSelectUI>(FindObjectsInactive.Include);
            return _characterSelect != null && _characterSelect.IsVisible;
        }

        private CharacterSelectUI _characterSelect;

        /// <summary>Switches off every active HUD_* direct child. On the first call for a title episode the active
        /// set is remembered for RestoreWidgets(). Public so harnesses can drive it without LateUpdate.</summary>
        public void HideWidgets()
        {
            bool first = _restoreOnShow.Count == 0 && !_captured;
            if (first) _captured = true;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || !child.name.StartsWith(WidgetPrefix, System.StringComparison.Ordinal)) continue;
                GameObject go = child.gameObject;
                if (!go.activeSelf) continue;
                if (first) _restoreOnShow.Add(go);
                go.SetActive(false);
            }
        }

        private bool _captured;

        /// <summary>Re-activates the widgets that were active when the title appeared. Public for harnesses.</summary>
        public void RestoreWidgets()
        {
            for (int i = 0; i < _restoreOnShow.Count; i++)
            {
                GameObject go = _restoreOnShow[i];
                if (go != null && !go.activeSelf) go.SetActive(true);
            }
            _restoreOnShow.Clear();
            _captured = false;
        }
    }
}
