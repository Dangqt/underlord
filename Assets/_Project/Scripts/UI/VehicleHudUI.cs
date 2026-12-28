using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// System 9 vehicles — the HUD fuel chip (runtime-built uGUI, zero serialized fields). One
    /// component on the always-active HUD_Canvas root next to HudController / WorldCycleHud /
    /// HotbarHudUI (SceneWiringBuilder: Add&lt;VehicleHudUI&gt;(hud, ctx)); when it has no Canvas
    /// ancestor it builds its own ScreenSpaceOverlay canvas child (sort 100, 1920×1080, match
    /// 0.5) like HotbarHudUI.
    ///
    /// Shows `HUD_VehicleChip` — a ui_pill bottom-left above the hotbar baseline (anchor (0,0)
    /// pivot (0,0) at (24, 124), 200 x 44): optional "your_car" icon (IconSprites, hidden when
    /// missing), the label "SEDAN 60" (VehicleFormat.HudChip: short vehicle label + fuel), and a
    /// 148 x 6 ui_round_8 fuel bar filled to FuelFill01 with the fuel tone colour (green Normal /
    /// amber Low &lt;= 25 % / red Critical &lt;= 10 % / empty).
    ///
    /// Visibility: shown only while a run is active, the player's car exists and is parked in the
    /// player's current city (VehicleActions.HudVisible) — hidden when there is no car, the car
    /// was left in another city (after a drive the HUD updates from the new city), or no run
    /// (title screen). Does NOT change cursor / timeScale / input and never joins
    /// WorldTicker.pauseWhileOpen (pure Layer 0 HUD).
    ///
    /// Refresh: RefreshNow() pulls the view-model once (VehicleActions.HudVisible / HudChip); Update
    /// throttles a data refresh to RefreshInterval (0.25 s, unscaled time); OnEnable subscribes
    /// GameEvents.OnStateReplaced / OnWorldEvent / OnCashChanged -> immediate refresh (OnDisable
    /// unsubscribes and collapses). Read-only: never writes WorldState, never calls Core verbs.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Vehicle HUD")]
    public sealed class VehicleHudUI : MonoBehaviour
    {
        public const float RefreshInterval = 0.25f;
        public const float AnchorX = 24f;
        public const float AnchorY = 124f;
        public const float ChipWidth = 200f;
        public const float ChipHeight = 44f;
        public const float IconSize = 24f;
        public const float IconX = 10f;
        public const float IconY = 10f;
        public const float TextX = 42f;
        public const float TextY = 13f;
        public const float TextWidth = 148f;
        public const float TextHeight = 22f;
        public const float BarX = 42f;
        public const float BarY = 8f;
        public const float BarWidth = 148f;
        public const float BarHeight = 6f;

        public const string RootName = "HUD_VehicleChip";
        public const string IconName = "HUD_VehicleChip_Icon";
        public const string TextName = "HUD_VehicleChip_Text";
        public const string BarName = "HUD_VehicleChip_Bar";
        public const string FillName = "HUD_VehicleChip_Fill";
        public const string OwnCanvasName = "HUD_VehicleChip_Canvas";

        private RectTransform _root;
        private CanvasGroup _group;
        private Image _icon;
        private Text _text;
        private Image _bar;
        private Image _fill;
        private float _timer;
        private bool _built;
        private bool _visible;
        private bool _subscribed;

        /// <summary>True while the fuel chip is shown (car present in the current city + active run).</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>Root of the runtime-built chip (HUD_VehicleChip; null before the first build).</summary>
        public RectTransform Root { get { return _root; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            EnsureBuilt();
            RefreshNow();
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshNow();
        }

        private void OnDisable()
        {
            Unsubscribe();
            SetVisible(false);
        }

        private void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer >= RefreshInterval) RefreshNow();
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnCashChanged += HandleCashChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnCashChanged -= HandleCashChanged;
        }

        private void HandleStateReplaced()
        {
            RefreshNow();
        }

        private void HandleWorldEvent(WorldEvent worldEvent)
        {
            RefreshNow();
        }

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            // Cash does not change fuel, but a refuel raises both; refreshing keeps the chip current.
            RefreshNow();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Re-reads the vehicle view-model (VehicleActions.HudVisible / HudChip) and repaints the
        /// chip: text "SEDAN 60", fuel bar fill + tone colour, icon (when the "your_car" sprite
        /// exists). Collapses when there is no run / no car / the car is not in the current city.
        /// Never throws; resets the 0.25 s refresh timer.
        /// </summary>
        public void RefreshNow()
        {
            _timer = 0f;
            EnsureBuilt();
            GameManager gm = GameManager.Instance;
            if (!VehicleActions.HudVisible(gm))
            {
                SetVisible(false);
                return;
            }
            VehicleState vehicle = gm.CurrentVehicle;
            if (vehicle == null)
            {
                SetVisible(false);
                return;
            }
            int cap = VehicleRules.TankCapacity(gm.Config);
            int fuel = vehicle.fuel;

            SetVisible(true);
            if (_text != null)
            {
                string text = VehicleActions.HudChip(gm);
                if (_text.text != text) _text.text = text;
            }
            float fill01 = VehicleFormat.FuelFill01(fuel, cap);
            float width = BarWidth * fill01;
            if (width > 0f && width < 1f) width = 1f;
            bool showFill = width >= 1f;
            if (_fill != null)
            {
                if (_fill.gameObject.activeSelf != showFill) _fill.gameObject.SetActive(showFill);
                if (showFill)
                {
                    RectTransform rt = UiKit.RectOf(_fill.gameObject);
                    if (rt != null) rt.sizeDelta = new Vector2(width, BarHeight);
                    _fill.color = ToneColor(VehicleFormat.FuelTone(fuel, cap));
                }
            }
        }

        // ------------------------------------------------------------------ build

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Transform parent = transform;
            if (parent.GetComponentInParent<Canvas>() == null)
            {
                // No Canvas ancestor: own ScreenSpaceOverlay canvas (sort 100, 1920x1080, match 0.5) like HotbarHudUI.
                GameObject canvasGo = new GameObject(OwnCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(parent, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 100;
                }
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                parent = canvasGo.transform;
            }

            Image chip = UiKit.MakeSizedImage(parent, RootName, UiKit.Pill(), new Color(UiKit.Panel2.r, UiKit.Panel2.g, UiKit.Panel2.b, 0.92f),
                0f, 0f, 0f, 0f, AnchorX, AnchorY, ChipWidth, ChipHeight, false);
            _root = UiKit.RectOf(chip.gameObject);
            _group = chip.gameObject.AddComponent<CanvasGroup>();
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.interactable = false;
                _group.blocksRaycasts = false;
            }

            _icon = UiKit.MakeSizedImage(chip.transform, IconName, null, IconSprites.Cream,
                0f, 0f, 0f, 0f, IconX, IconY, IconSize, IconSize, false);
            if (_icon != null)
            {
                Sprite sprite = IconSprites.Get("your_car");
                _icon.sprite = sprite;
                _icon.color = IconSprites.Cream;
                _icon.gameObject.SetActive(sprite != null);
            }

            _text = UiKit.MakeText(chip.transform, TextName, "", 17, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, TextX, TextY, TextWidth, TextHeight);
            _bar = UiKit.MakeSizedImage(chip.transform, BarName, UiKit.Round8(), new Color(UiKit.Bg.r, UiKit.Bg.g, UiKit.Bg.b, 0.85f),
                0f, 0f, 0f, 0f, BarX, BarY, BarWidth, BarHeight, false);
            _fill = UiKit.MakeSizedImage(chip.transform, FillName, UiKit.Round8(), UiKit.Green,
                0f, 0f, 0f, 0f, BarX, BarY, BarWidth, BarHeight, false);
            if (_fill != null) _fill.gameObject.SetActive(false);
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            if (_group != null) _group.alpha = visible ? 1f : 0f;
            if (_root != null && _root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
        }

        private static Color ToneColor(VehicleFuelTone tone)
        {
            switch (tone)
            {
                case VehicleFuelTone.Critical: return UiKit.Red;
                case VehicleFuelTone.Low: return UiKit.Amber;
                default: return UiKit.Green;
            }
        }
    }
}
