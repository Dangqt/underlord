using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// T-52 — The Reading entry point: [V] ("vote / council") opens the council when
    /// GameManager.CanHoldReading is true (and closes it when it is already open); an optional
    /// auto-offer opens The Reading once per run as soon as the board becomes ready.
    ///
    /// Put it on the HUD_Canvas next to ReadingUI / PhoneController (SceneWiringBuilder:
    /// Add&lt;ReadingHotkey&gt;(hud, ctx)). One serialized tunable: toggleKey (KeyCode.V default;
    /// legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER — the Input System map is not routed,
    /// known gap) + autoOpenWhenReady (default true: opens once when gm.CanHoldReading first
    /// turns true and The Reading has not been offered this run; reset on OnStateReplaced).
    ///
    /// Key ownership: the key and the auto-offer only fire while nothing is on top of the HUD
    /// (UIScreenStack.CurrentLayer == UILayer.WorldHud) — Pause / a vendor screen / the phone /
    /// Save-Load / a Reading already up keeps its keys; [V] closes an open Reading from inside
    /// ReadingUI's own Esc/toggle handling? No: while the Reading is open this component toggles
    /// it closed only when the Reading is the top screen (UIScreenStack.IsTop(reading)).
    ///
    /// Keys already taken elsewhere (not reused): [K] clipboard, [J] charter, [O] contacts,
    /// [M] map, [Tab] phone, [Esc] pause, [F9] dev, [E] interact, [R]/[F]/[G] law actions near
    /// checkpoints, [N] recipe naming, [C] crew page. [V] was unused.
    ///
    /// Read-outs: ReadyNow (gm != null &amp;&amp; gm.CanHoldReading), AutoOfferedOnce (the auto-offer
    /// already fired this run), ToggleKey, AutoOpenWhenReady. Public methods for tests / input
    /// glue: TryToggle() (true when it opened or closed the Reading) and TryAutoOffer() (true
    /// when it opened the Reading).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Reading Hotkey")]
    public sealed class ReadingHotkey : MonoBehaviour
    {
        public const float PollInterval = 0.25f;

        [Tooltip("Legacy Input key that opens The Reading when the board is ready (default V: vote / council).")]
        [SerializeField] private KeyCode toggleKey = KeyCode.V;

        [Tooltip("Auto-open The Reading once per run the moment GameManager.CanHoldReading turns true.")]
        [SerializeField] private bool autoOpenWhenReady = true;

        private bool _subscribed;
        private bool _autoOffered;
        private bool _ready;
        private float _timer;

        /// <summary>Key that toggles The Reading (default V).</summary>
        public KeyCode ToggleKey { get { return toggleKey; } }

        /// <summary>True while GameManager.CanHoldReading is true (the board is ready for the council).</summary>
        public bool ReadyNow { get { return _ready; } }

        /// <summary>True once the auto-offer opened The Reading this run (reset on OnStateReplaced).</summary>
        public bool AutoOfferedOnce { get { return _autoOffered; } }

        /// <summary>Auto-offer switch (serialized, default true).</summary>
        public bool AutoOpenWhenReady { get { return autoOpenWhenReady; } set { autoOpenWhenReady = value; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Subscribe();
            RefreshReady();
            _timer = 0f;
        }

        private void OnDisable()
        {
            Unsubscribe();
            _ready = false;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer >= PollInterval)
            {
                _timer = 0f;
                RefreshReady();
                if (autoOpenWhenReady && _ready && !_autoOffered && !UIScreenRules.FrontMenuActive && !UIScreenRules.WorldInputBlocked) TryAutoOffer();
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(toggleKey) && UIScreenStack.ClosedThisFrame == false) TryToggle();
#endif
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnReturnTrackChanged += HandleReturnTrackChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnReturnTrackChanged -= HandleReturnTrackChanged;
        }

        private void HandleStateReplaced()
        {
            // New run / load: the auto-offer may fire again.
            _autoOffered = false;
            RefreshReady();
        }

        private void HandleReturnTrackChanged()
        {
            RefreshReady();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Re-reads GameManager.CanHoldReading (false without a game / state).</summary>
        public void RefreshReady()
        {
            GameManager gm = GameManager.Instance;
            bool ready = false;
            if (gm != null && gm.State != null && gm.State.player != null && gm.Config != null)
            {
                try { ready = gm.CanHoldReading; }
                catch (Exception) { ready = false; }
            }
            _ready = ready;
        }

        /// <summary>
        /// [V]: closes The Reading when it is the top screen; else opens it when
        /// GameManager.CanHoldReading is true and the HUD is unobstructed (CurrentLayer == WorldHud).
        /// Returns true when it opened or closed the council.
        /// </summary>
        public bool TryToggle()
        {
            ReadingUI open = ReadingUI.Instance;
            if (open != null && open.IsVisible)
            {
                if (!UIScreenStack.IsTop(open)) return false;
                open.Close();
                return true;
            }
            RefreshReady();
            if (!_ready) return false;
            if (UIScreenStack.CurrentLayer != UILayer.WorldHud) return false;
            ReadingUI ui = ReadingUI.OpenReading();
            if (ui == null) return false;
            _autoOffered = true;
            return true;
        }

        /// <summary>
        /// Auto-offer: opens The Reading once per run when the board is ready and nothing else is
        /// on screen. Returns true when it opened. Callers polling for a HUD prompt read ReadyNow.
        /// </summary>
        public bool TryAutoOffer()
        {
            RefreshReady();
            if (_autoOffered || !_ready) return false;
            if (UIScreenStack.CurrentLayer != UILayer.WorldHud) return false;
            ReadingUI ui = ReadingUI.OpenReading();
            if (ui == null) return false;
            _autoOffered = true;
            return true;
        }
    }
}
