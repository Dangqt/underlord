using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Four-phase UI screen stack (Unity shell over the engine-free UIScreenRules /
    /// UIScreenStackCore in Scripts/Gameplay/Economy/UIScreenRules.cs). One stack decides
    /// cursor, timeScale and the concept of the active input map from the top-most OPEN screen:
    ///
    ///   Layer 0 WorldHud     cursor locked + hidden, timeScale 1.0, map Gameplay  (nothing open)
    ///   Layer 1 LiveOverlay  cursor free,            timeScale 1.0, map UI_Live (Minigame for minigame panels)
    ///                        phone, phone tabs, dialogue, minigame HUD/template, world map, title screen
    ///   Layer 2 Meta         cursor free,            timeScale 0.0, map UI_Modal
    ///                        War Room, Crisis, Character Select, Sit-Down, Ending, Away Digest,
    ///                        Run Outcome, cycle report
    ///   Layer 3 System       cursor free,            timeScale 0.0, map UI_System
    ///                        Pause, Settings, Save/Load, Confirm
    ///
    /// Registration: Register(IScreen) / Unregister(IScreen) for new screens (any MonoBehaviour can
    /// implement IScreen — PauseMenuUI does and registers itself in OnEnable/OnDisable). Existing
    /// panels that do NOT implement IScreen are adapted automatically: the driver's Poll() scans
    /// the scene (one FindObjectsByType<MonoBehaviour> every BuiltInsRefreshIntervalFrames frames,
    /// forced on scene load and by RequestBuiltInsRefresh() when a panel is created at runtime),
    /// classifies each known panel type by name through a cached Type -> bool map (no per-object
    /// string allocation; UIScreenRules.LayerFor / ScreenIdFor / InputMapForType), reads its
    /// public bool open flag (IsVisible / IsOpen / IsShowing / IsPresenting / IsShown) through a
    /// cached PropertyInfo and registers a BuiltInScreenAdapter; adapters whose panel disappears
    /// are unregistered. Open states of all registered screens are still re-read every Poll.
    /// The static minigame probe ("minigame", MinigameDirector.IsActive) is registered once alongside them.
    ///
    /// Push / Pop is auto-detected from IsOpen: SyncAll re-reads every screen each Poll. Top =
    /// highest (Layer, SortOrder, OpenSequence, RegisterOrder); OpenScreens is ordered bottom->top.
    /// WorldInputBlocked = CurrentLayer >= LiveOverlay (or the top screen declares it). TimePaused
    /// = CurrentLayer >= Meta. CursorFree = CurrentLayer >= LiveOverlay (layer policy is
    /// authoritative over per-screen declarations).
    ///
    /// Apply(): sets Cursor.lockState / Cursor.visible from CursorFree and sets Time.timeScale = 0 / 1
    /// from TimePaused — EXCEPT while ExternalTimeScaleOwner is true (the legacy owner, PauseMenuUI,
    /// holds Time.timeScale through its own _ownsTimeScale flag and sets ExternalTimeScaleOwner
    /// around its hold). When the stack is not paused it only restores 1 when it previously wrote
    /// 0 (or a stale 0 is left with no external owner) — it never leaves the game frozen.
    /// ResetOnSubsystemRegistration (RuntimeInitializeOnLoadMethod(SubsystemRegistration))
    /// clears every static and restores Time.timeScale = 1 (domain-reload-disabled safety).
    ///
    /// Driver: UIScreenStackDriver (hidden, DontDestroyOnLoad) is created from
    /// [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] and calls Poll() every Update; Poll() is
    /// idempotent and safe to call manually (tests). On driver destroy the stack restores
    /// Time.timeScale = 1. Scene unload: adapters whose panels vanished drop out on the next poll
    /// and the stack un-pauses.
    ///
    /// Input: CurrentInputMap is the single source of truth for which map should read input.
    /// Legacy keys: KeyDown(UIInputMap map, KeyCode key) is true only when CurrentInputMap == map;
    /// LegacyKeyDown(KeyCode key) is false while WorldInputBlocked (for player/gameplay code —
    /// PlayerController / PlayerInteractor also read UIScreenRules.WorldInputBlocked directly
    /// because UL.Gameplay cannot reference UL.UI). The Input System (com.unity.inputsystem 6.7.0 is
    /// installed; Active Input Handling = Both) has no InputActionMap wiring in this pass: the
    /// codebase reads legacy Input and the Input System actions are not routed by map yet — known
    /// gap, documented in the notebook handoff.
    /// </summary>
    public static class UIScreenStack
    {
        public const string DriverName = "UIScreenStackDriver";

        /// <summary>Discover and adapt built-in panels during Poll() (default true; tests may switch it off).</summary>
        public static bool BuiltInsEnabled { get; set; } = true;

        /// <summary>
        /// True while a legacy owner (PauseMenuUI) already holds Time.timeScale itself. While set,
        /// Apply() never writes Time.timeScale (cursor is still applied).
        /// </summary>
        public static bool ExternalTimeScaleOwner { get; set; }

        private static UIScreenStackDriver _driver;
        private static int _seenCloseCounter;
        private static bool _stackAppliedPaused;
        private static bool _minigameProbeRegistered;
        private static readonly MinigameProbeScreen MinigameProbe = new MinigameProbeScreen();
        private static readonly Dictionary<MonoBehaviour, IScreen> BuiltIns = new Dictionary<MonoBehaviour, IScreen>();
        private static readonly HashSet<MonoBehaviour> Seen = new HashSet<MonoBehaviour>();
        private static readonly List<MonoBehaviour> Stale = new List<MonoBehaviour>();
        // Type -> IsKnownScreenType result: classifying a type name allocates (ToLowerInvariant), so it is
        // done once per component type instead of once per component per scan.
        private static readonly Dictionary<Type, bool> KnownScreenTypeCache = new Dictionary<Type, bool>(64);
        private static int _lastBuiltInsRefreshFrame = -1000000;
        private static bool _builtInsRefreshRequested = true;

        /// <summary>Frames between built-in panel discovery scans. Open states are polled every frame regardless;
        /// this only bounds how often the scene is searched for panels that appeared / disappeared. Panels created
        /// at runtime call RequestBuiltInsRefresh() so they are discovered on the very next Poll.</summary>
        public const int BuiltInsRefreshIntervalFrames = 15;

        /// <summary>Forces the next Poll() to re-scan the scene for built-in panels (call after creating a screen).</summary>
        public static void RequestBuiltInsRefresh()
        {
            _builtInsRefreshRequested = true;
        }

        // ------------------------------------------------------------------ read-only state

        private static UIScreenStackCore Core { get { return UIScreenStackCore.Shared; } }

        /// <summary>Open screens, bottom -> top (last = TopScreen).</summary>
        public static IReadOnlyList<IScreen> OpenScreens { get { return Core.OpenScreens; } }

        /// <summary>The top-most open screen, or null when only the HUD (WorldHud) is up.</summary>
        public static IScreen TopScreen { get { return Core.TopScreen; } }

        /// <summary>Screen id of the top-most open screen ("" when none).</summary>
        public static string TopScreenId { get { return Core.TopEntry != null ? (Core.TopEntry.ScreenId ?? "") : ""; } }

        /// <summary>Layer of the top open screen, or WorldHud when nothing is open.</summary>
        public static UILayer CurrentLayer { get { return Core.CurrentLayer; } }

        /// <summary>Input map of the top open screen, or Gameplay when nothing is open.</summary>
        public static UIInputMap CurrentInputMap { get { return Core.CurrentInputMap; } }

        /// <summary>True while the top layer is >= LiveOverlay (world move / look / interact is blocked).</summary>
        public static bool WorldInputBlocked { get { return Core.WorldInputBlocked; } }

        /// <summary>True while the top layer is >= Meta (timeScale 0 policy).</summary>
        public static bool TimePaused { get { return Core.TimePaused; } }

        /// <summary>True while the top layer is >= LiveOverlay (cursor free + visible).</summary>
        public static bool CursorFree { get { return Core.CursorFree; } }

        /// <summary>Policy timeScale: 0 when TimePaused, else 1.</summary>
        public static float TimeScale { get { return Core.TimeScale; } }

        /// <summary>Increments whenever the resolved top state changes.</summary>
        public static int StateVersion { get { return Core.StateVersion; } }

        /// <summary>True while this stack itself set Time.timeScale = 0 (and has not restored it yet).</summary>
        public static bool StackAppliedPause { get { return _stackAppliedPaused; } }

        /// <summary>Number of auto-discovered built-in adapters currently tracked (test / debug read-out).</summary>
        public static int BuiltInCount { get { return BuiltIns.Count; } }

        /// <summary>Time.frameCount of the last open -> closed transition seen by Sync/Poll (-1 before any).</summary>
        public static int LastClosedFrame { get; private set; } = -1;

        /// <summary>True on the frame a screen closed (synced via Sync/Poll), so host panels skip legacy keys that frame.</summary>
        public static bool ClosedThisFrame { get { return LastClosedFrame >= 0 && LastClosedFrame == Time.frameCount; } }

        /// <summary>
        /// True when `screen` is the top-most open screen or nothing is open (Core.IsTop). Panels
        /// whose Open()/Close() call Sync(this) use this as their legacy-input ownership gate:
        /// a screen with another screen above it ignores keys. Null -> false.
        /// </summary>
        public static bool IsTop(IScreen screen)
        {
            return Core.IsTop(screen);
        }

        /// <summary>True when some open screen ranks above `screen` (Core.AnyScreenAbove).</summary>
        public static bool AnyScreenAbove(IScreen screen)
        {
            return Core.AnyScreenAbove(screen);
        }

        /// <summary>True when any open screen other than `screen` pauses time (PausesTime) — e.g. Pause closing while Settings/Tribute is still up.</summary>
        public static bool AnyOtherPausingScreen(IScreen screen)
        {
            return Core.AnyOpenPausingOtherThan(screen);
        }

        // ------------------------------------------------------------------ registry

        /// <summary>Registers a screen with the live stack. Null / duplicate instance -> false.</summary>
        public static bool Register(IScreen screen)
        {
            return Core.Register(screen);
        }

        /// <summary>Unregisters a screen by reference (the screen's own teardown path).</summary>
        public static bool Unregister(IScreen screen)
        {
            return Core.Unregister(screen);
        }

        /// <summary>Tears down every registered screen with this id. Returns true when any was removed.</summary>
        public static bool Unregister(string screenId)
        {
            return Core.Unregister(screenId);
        }

        /// <summary>True when at least one screen with this id is registered and open.</summary>
        public static bool IsOpen(string screenId)
        {
            return Core.IsOpen(screenId);
        }

        /// <summary>The top-most open screen with this id, or null when none is open.</summary>
        public static IScreen Open(string screenId)
        {
            return Core.Open(screenId);
        }

        /// <summary>Teardown helper: unregisters every screen with this id; true when any was removed. (Screens close themselves by hiding + Poll.)</summary>
        public static bool Close(string screenId)
        {
            bool removed = Core.Unregister(screenId);
            if (removed) Apply(false);
            return removed;
        }

        /// <summary>Re-reads one screen (push/pop from its IsOpen) and applies cursor / timeScale. Null / unregistered -> false.</summary>
        public static bool Sync(IScreen screen)
        {
            bool changed = Core.Sync(screen);
            NoteTransitions();
            Apply(false);
            return changed;
        }

        private static void NoteTransitions()
        {
            int counter = Core.CloseCounter;
            if (counter == _seenCloseCounter) return;
            _seenCloseCounter = counter;
            LastClosedFrame = Time.frameCount;
        }

        // ------------------------------------------------------------------ polling + apply

        /// <summary>
        /// One poll: discover / adapt built-in panels (when BuiltInsEnabled), re-read every
        /// registered screen (push / pop), then Apply(). The driver calls this once per Update;
        /// tests call it directly.
        /// </summary>
        public static void Poll()
        {
            EnsureDriver();
            if (BuiltInsEnabled) RefreshBuiltIns();
            Core.SyncAll();
            NoteTransitions();
            Apply(false);
        }

        /// <summary>
        /// Applies the current policy to Unity: cursor (locked + hidden at WorldHud, free from
        /// LiveOverlay) and Time.timeScale (0 while TimePaused, 1 otherwise) unless
        /// ExternalTimeScaleOwner is set. Never writes timeScale while an external owner holds it.
        /// </summary>
        public static void Apply(bool force = false)
        {
            UIScreenStackCore core = Core;
            bool cursorFree = core.CursorFree;
            CursorLockMode wantLock = cursorFree ? CursorLockMode.None : CursorLockMode.Locked;
            if (force || Cursor.lockState != wantLock) Cursor.lockState = wantLock;
            if (force || Cursor.visible != cursorFree) Cursor.visible = cursorFree;

            if (ExternalTimeScaleOwner) return;

            if (core.TimePaused)
            {
                if (Time.timeScale != 0f) Time.timeScale = 0f;
                _stackAppliedPaused = true;
                return;
            }

            if (_stackAppliedPaused || Time.timeScale == 0f)
            {
                if (Time.timeScale != 1f) Time.timeScale = 1f;
            }
            _stackAppliedPaused = false;
        }

        // ------------------------------------------------------------------ legacy key helpers

        /// <summary>Legacy Input guard for gameplay code: never true while a UI screen blocks world input.</summary>
        public static bool LegacyKeyDown(KeyCode key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return !WorldInputBlocked && Input.GetKeyDown(key);
#else
            return false;
#endif
        }

        /// <summary>Legacy Input routed by map: true only when CurrentInputMap == map and the key went down this frame.</summary>
        public static bool KeyDown(UIInputMap map, KeyCode key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return CurrentInputMap == map && Input.GetKeyDown(key);
#else
            return false;
#endif
        }

        // ------------------------------------------------------------------ driver + reset

        /// <summary>Creates the hidden DontDestroyOnLoad driver when none exists (called from AfterSceneLoad and Poll).</summary>
        public static void EnsureDriver()
        {
            if (_driver != null) return;
            UIScreenStackDriver[] found = null;
            try { found = UnityEngine.Object.FindObjectsByType<UIScreenStackDriver>(FindObjectsInactive.Include); }
            catch (Exception) { found = null; }
            if (found != null)
            {
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] != null) { _driver = found[i]; return; }
                }
            }
            GameObject go = new GameObject(DriverName, typeof(UIScreenStackDriver));
            try { UnityEngine.Object.DontDestroyOnLoad(go); } catch (Exception) { }
            _driver = go.GetComponent<UIScreenStackDriver>();
        }

        /// <summary>Clears every static (registry, built-ins, external owner, driver) and restores Time.timeScale = 1.</summary>
        public static void ResetAll()
        {
            Core.Clear();
            _seenCloseCounter = Core.CloseCounter;
            LastClosedFrame = -1;
            BuiltIns.Clear();
            Seen.Clear();
            Stale.Clear();
            KnownScreenTypeCache.Clear();
            _lastBuiltInsRefreshFrame = -1000000;
            _builtInsRefreshRequested = true;
            UIScreenStackDriver.InvalidateSceneCache();
            _minigameProbeRegistered = false;
            BuiltInsEnabled = true;
            ExternalTimeScaleOwner = false;
            _driver = null;
            _stackAppliedPaused = false;
            Time.timeScale = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            // Domain reload disabled: statics survive between play sessions — start every run clean and unfrozen.
            ResetAll();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallDriverAfterSceneLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedStatic;
            SceneManager.sceneLoaded += OnSceneLoadedStatic;
            UIScreenStackDriver.InvalidateSceneCache();
            RequestBuiltInsRefresh();
            EnsureDriver();
        }

        private static void OnSceneLoadedStatic(Scene scene, LoadSceneMode mode)
        {
            UIScreenStackDriver.InvalidateSceneCache();
            RequestBuiltInsRefresh();
        }

        internal static void OnDriverDestroyed()
        {
            _driver = null;
            if (_stackAppliedPaused)
            {
                _stackAppliedPaused = false;
                Time.timeScale = 1f;
            }
        }

        // ------------------------------------------------------------------ built-in discovery

        private static void RefreshBuiltIns()
        {
            if (!_minigameProbeRegistered)
            {
                Core.Register(MinigameProbe);
                _minigameProbeRegistered = true;
            }

            // Discovery is the only expensive part of Poll (FindObjectsByType over every MonoBehaviour + a type
            // test per component); throttle it. Open/close changes of already discovered panels are read every
            // Poll by Core.SyncAll() through the cached adapters.
            int frame = Time.frameCount;
            if (!_builtInsRefreshRequested && frame - _lastBuiltInsRefreshFrame < BuiltInsRefreshIntervalFrames) return;
            _builtInsRefreshRequested = false;
            _lastBuiltInsRefreshFrame = frame;

            MonoBehaviour[] all = null;
            try { all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include); }
            catch (Exception) { all = null; }
            if (all == null) return;

            Seen.Clear();
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null) continue;
                Type type = mb.GetType();
                bool known;
                if (!KnownScreenTypeCache.TryGetValue(type, out known))
                {
                    known = UIScreenRules.IsKnownScreenType(type.Name);
                    KnownScreenTypeCache[type] = known;
                }
                if (!known) continue;
                Seen.Add(mb);

                IScreen existing;
                if (BuiltIns.TryGetValue(mb, out existing)) continue;

                IScreen asScreen = mb as IScreen;
                if (asScreen != null)
                {
                    // A panel that implements IScreen is its own screen (explicit Register in OnEnable wins; this
                    // auto-registers it if it forgot, and tracks it for teardown either way).
                    if (Core.FindEntry(asScreen) == null) Core.Register(asScreen);
                    BuiltIns[mb] = asScreen;
                    continue;
                }

                BuiltInScreenAdapter adapter = new BuiltInScreenAdapter(mb, type.Name);
                BuiltIns[mb] = adapter;
                Core.Register(adapter);
            }

            if (BuiltIns.Count == 0) return;
            Stale.Clear();
            foreach (KeyValuePair<MonoBehaviour, IScreen> kv in BuiltIns)
            {
                if (kv.Key == null || !Seen.Contains(kv.Key)) Stale.Add(kv.Key);
            }
            for (int i = 0; i < Stale.Count; i++)
            {
                MonoBehaviour key = Stale[i];
                IScreen screen;
                if (BuiltIns.TryGetValue(key, out screen))
                {
                    BuiltIns.Remove(key);
                    Core.Unregister(screen);
                }
            }
        }
    }

    /// <summary>
    /// Hidden DontDestroyOnLoad driver: Poll()s the stack once per Update. Created from
    /// UIScreenStack's [RuntimeInitializeOnLoadMethod(AfterSceneLoad)].
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class UIScreenStackDriver : MonoBehaviour
    {
        // The front-end panel lookups (title / character select / boot splash) are cached per scene: scanning three
        // component types with FindObjectsByType every frame allocated three arrays per frame for nothing. The caches
        // are invalidated on scene load and whenever a cached element was destroyed (null).
        private static TitleScreenUI[] _titles;
        private static CharacterSelectUI[] _selects;
        private static BootSplashUI[] _boots;

        internal static void InvalidateSceneCache()
        {
            _titles = null;
            _selects = null;
            _boots = null;
        }

        private static bool NeedsRescan<T>(T[] arr) where T : UnityEngine.Object
        {
            if (arr == null) return true;
            for (int i = 0; i < arr.Length; i++) if (arr[i] == null) return true;
            return false;
        }

        private void Update()
        {
            UIScreenRules.FrontMenuActive = ComputeFrontMenuActive();
            UIScreenStack.Poll();
        }

        /// <summary>Title visible or boot/splash playing -> the front-end owns the screen this frame.</summary>
        private static bool ComputeFrontMenuActive()
        {
            if (NeedsRescan(_titles)) _titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            TitleScreenUI[] titles = _titles;
            for (int i = 0; i < titles.Length; i++) if (titles[i] != null && titles[i].IsVisible) return true;
            if (NeedsRescan(_selects)) _selects = FindObjectsByType<CharacterSelectUI>(FindObjectsInactive.Include);
            CharacterSelectUI[] selects = _selects;
            for (int i = 0; i < selects.Length; i++) if (selects[i] != null && selects[i].IsVisible) return true;
            if (NeedsRescan(_boots)) _boots = FindObjectsByType<BootSplashUI>(FindObjectsInactive.Include);
            BootSplashUI[] boots = _boots;
            for (int i = 0; i < boots.Length; i++) if (boots[i] != null && (boots[i].IsVisible || boots[i].IsPlaying)) return true;
            return false;
        }

        private void OnDestroy()
        {
            UIScreenStack.OnDriverDestroyed();
        }
    }

    /// <summary>
    /// Static probe for the minigame phase (MinigameDirector.IsActive — the minigame panels
    /// themselves expose no public open flag): LiveOverlay, input map Minigame, SortOrder 10 so
    /// it wins over same-layer panels while a minigame runs.
    /// </summary>
    public sealed class MinigameProbeScreen : IScreen
    {
        public string ScreenId { get { return "minigame"; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return MinigameDirector.IsActive; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.Minigame; } }
        public int SortOrder { get { return 10; } }
    }

    /// <summary>
    /// Adapts an existing panel MonoBehaviour that does not implement IScreen: classifies it by
    /// type name (UIScreenRules) and reads its open state from the first public bool property in
    /// the order IsVisible, IsOpen, IsShowing, IsPresenting, IsShown (cached PropertyInfo; a
    /// panel with none of them — MinigameHudController, DialogueUI — reads as always closed and
    /// is covered by the minigame probe / DialogueRunner adapters instead). Null-safe: a destroyed
    /// target reads closed, a throwing getter reads closed.
    /// </summary>
    public sealed class BuiltInScreenAdapter : IScreen
    {
        private static readonly string[] ProbeNames = { "IsVisible", "IsOpen", "IsShowing", "IsPresenting", "IsShown" };

        private readonly MonoBehaviour _target;
        private readonly PropertyInfo _probe;

        public BuiltInScreenAdapter(MonoBehaviour target, string typeName)
        {
            _target = target;
            string shortName = UIScreenRules.ShortTypeName(typeName);
            ScreenId = UIScreenRules.ScreenIdFor(shortName);
            Layer = UIScreenRules.LayerFor(shortName);
            InputMap = UIScreenRules.InputMapForType(shortName);
            SortOrder = 0;
            _probe = FindProbe(target != null ? target.GetType() : null);
        }

        /// <summary>The adapted panel (null when destroyed).</summary>
        public MonoBehaviour Target { get { return _target; } }

        /// <summary>True when the panel exposes one of the known public bool open flags.</summary>
        public bool ProbeAvailable { get { return _probe != null; } }

        public string ScreenId { get; private set; }
        public UILayer Layer { get; private set; }
        public UIInputMap InputMap { get; private set; }
        public int SortOrder { get; private set; }

        public bool BlocksWorldInput { get { return UIScreenRules.BlocksWorldInputFor(Layer); } }
        public bool PausesTime { get { return UIScreenRules.PausesTime(Layer); } }

        public bool IsOpen
        {
            get
            {
                if (_target == null || _probe == null) return false;
                try
                {
                    object value = _probe.GetValue(_target, null);
                    return value is bool && (bool)value;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        private static PropertyInfo FindProbe(Type type)
        {
            if (type == null) return null;
            for (int i = 0; i < ProbeNames.Length; i++)
            {
                PropertyInfo p = type.GetProperty(ProbeNames[i], BindingFlags.Instance | BindingFlags.Public);
                if (p != null && p.PropertyType == typeof(bool) && p.CanRead && p.GetIndexParameters().Length == 0) return p;
            }
            return null;
        }
    }
}
