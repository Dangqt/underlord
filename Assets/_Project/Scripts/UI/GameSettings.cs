using System;
using UnityEngine;


namespace Underlord.UI
{
    /// <summary>Audio channel for the per-channel volume settings (Master is also live through AudioListener.volume).</summary>
    public enum AudioChannel
    {
        Master = 0,
        Sfx = 1,
        Music = 2,
        Ambience = 3
    }

    /// <summary>
    /// Phase 1 settings store (Settings menu, shared with the HUD/Player): the persisted values + their
    /// application to Unity. Static, no scene object required. Pure ranges/defaults/step rules live in
    /// GameSettingsRules / SettingsFormat (Scripts/Gameplay/Economy/SettingsFormat.cs, UL.Gameplay) so the
    /// EditMode tests can exercise them without ul.UI; this class only adds PlayerPrefs persistence and the
    /// engine calls.
    ///
    /// PlayerPrefs keys ("UL.Settings." prefix):
    ///   UL.Settings.ResolutionWidth / ResolutionHeight  int, 0 = native
    ///   UL.Settings.Fullscreen      int 1/0 (default 1)
    ///   UL.Settings.FpsCap          int 0/30/60/120/144 (default 60; 0 = Unlimited)
    ///   UL.Settings.Ps1Crunch       int 1/0 (default 0)
    ///   UL.Settings.MasterVolume / SfxVolume / MusicVolume / AmbienceVolume   float 0..1 (default 1)
    ///   UL.Settings.MouseSensitivity float 0.2..5 (default 1)
    ///   UL.Settings.InvertY         int 1/0 (default 0)
    ///   UL.Settings.Fov             float 60..110 (default 80)
    ///   UL.Settings.SubtitleScale   float 0.8..1.5 (default 1; snapped to 0.8 / 1 / 1.25 / 1.5)   — Phase 4 Access tab
    ///   UL.Settings.HudScale        float 0.8..1.2 (default 1; snapped to 0.8 / 0.9 / 1 / 1.1 / 1.2)
    ///   UL.Settings.CameraBob       int 1/0 (default 1)
    ///   UL.Settings.Subtitles       int 1/0 (default 1; persisted + mirrored, no row in the 4-row Access tab)
    ///   UL.Settings.SweetSpotMode   int 0..2 (0 Standard, 1 High contrast, 2 Blue-yellow; default 0)
    ///
    /// Apply(): sanitizes, then
    ///   - AudioListener.volume = MasterVolume (live); Sfx/Music/Ambience are stored and pushed to the opt-in
    ///     ChannelAppliers[1..3] (there are no mixer groups in the project; any AudioSource can opt in through
    ///     ChannelAppliers[(int)channel] or the helper Apply(AudioSource, AudioChannel));
    ///   - QualitySettings.vSyncCount = 0 and Application.targetFrameRate = FpsCap (0 = Unlimited -> -1);
    ///   - Screen.SetResolution(w, h, Fullscreen) only in player builds (#if !UNITY_EDITOR), not in batch mode,
    ///     and only when the resolution/fullscreen values changed since the last applied call (0 x 0 = native ->
    ///     Screen.currentResolution); the Editor never resizes its Game view;
    ///   - PS1 Crunch: a persisted flag + global shader value "_Ps1Crunch" (1/0), global keyword "_PS1_CRUNCH"
    ///     on/off, and the Ps1CrunchApplier hook. No visual effect ships here: the URP volume / full-screen pass
    ///     that reads it is a handoff (assign Ps1CrunchApplier or read GameSettings.Ps1Crunch);
    ///   - publishes MouseSensitivity / InvertY / Fov to GameSettingsState and the Access-tab values
    ///     (SubtitleScale / HudScale / CameraBob / SweetSpotMode / SubtitlesOn) to AccessibilityState
    ///     (UL.Gameplay mirrors that PlayerController, DialogueUI, HotbarHudUI, HudController and the
    ///     minigame HUDs read — UL.Gameplay cannot reference UL.UI) and raises Changed (UI-side listeners);
    ///     Access-tab values have no engine call of their own beyond the publications.
    ///
    /// Load() reads PlayerPrefs (missing keys -> defaults), sanitizes, then Apply(). Save() writes every key
    /// (bools as 1/0) and PlayerPrefs.Save(). ResetDefaults() writes the defaults and applies them (call
    /// Save() to persist). Nothing here touches WorldState/GameManager.
    /// </summary>
    public static class GameSettings
    {
        // ---- PlayerPrefs keys ----
        public const string PrefsPrefix = "UL.Settings.";
        public const string PrefsResolutionWidth = PrefsPrefix + "ResolutionWidth";
        public const string PrefsResolutionHeight = PrefsPrefix + "ResolutionHeight";
        public const string PrefsFullscreen = PrefsPrefix + "Fullscreen";
        public const string PrefsFpsCap = PrefsPrefix + "FpsCap";
        public const string PrefsPs1Crunch = PrefsPrefix + "Ps1Crunch";
        public const string PrefsMasterVolume = PrefsPrefix + "MasterVolume";
        public const string PrefsSfxVolume = PrefsPrefix + "SfxVolume";
        public const string PrefsMusicVolume = PrefsPrefix + "MusicVolume";
        public const string PrefsAmbienceVolume = PrefsPrefix + "AmbienceVolume";
        public const string PrefsMouseSensitivity = PrefsPrefix + "MouseSensitivity";
        public const string PrefsInvertY = PrefsPrefix + "InvertY";
        public const string PrefsFov = PrefsPrefix + "Fov";
        // Phase 4 — Access tab
        public const string PrefsSubtitleScale = PrefsPrefix + "SubtitleScale";
        public const string PrefsHudScale = PrefsPrefix + "HudScale";
        public const string PrefsCameraBob = PrefsPrefix + "CameraBob";
        public const string PrefsSubtitles = PrefsPrefix + "Subtitles";
        public const string PrefsSweetSpotMode = PrefsPrefix + "SweetSpotMode";

        /// <summary>Global shader float the PS1 Crunch look reads (0/1); the URP pass is a handoff.</summary>
        public const string Ps1CrunchGlobal = "_Ps1Crunch";
        /// <summary>Global shader keyword toggled with PS1 Crunch.</summary>
        public const string Ps1CrunchKeyword = "_PS1_CRUNCH";
        /// <summary>Test seam: invoked with (isFullscreen, width, height) after Screen.SetResolution is called in a player build; null in normal runs.</summary>
        public static Action<bool, int, int> ResolutionCallObserver;

        // ---- live values (defaults until Load / ResetDefaults) ----
        private static int _resolutionWidth = GameSettingsRules.DefaultResolutionWidth;
        private static int _resolutionHeight = GameSettingsRules.DefaultResolutionHeight;
        private static bool _fullscreen = GameSettingsRules.DefaultFullscreen;
        private static int _fpsCap = GameSettingsRules.DefaultFpsCap;
        private static bool _ps1Crunch = GameSettingsRules.DefaultPs1Crunch;
        private static float _masterVolume = GameSettingsRules.DefaultVolume;
        private static float _sfxVolume = GameSettingsRules.DefaultVolume;
        private static float _musicVolume = GameSettingsRules.DefaultVolume;
        private static float _ambienceVolume = GameSettingsRules.DefaultVolume;
        private static float _mouseSensitivity = GameSettingsRules.DefaultMouseSensitivity;
        private static bool _invertY = GameSettingsRules.DefaultInvertY;
        private static float _fov = GameSettingsRules.DefaultFov;
        private static float _subtitleScale = GameSettingsRules.DefaultSubtitleScale;
        private static float _hudScale = GameSettingsRules.DefaultHudScale;
        private static bool _cameraBob = GameSettingsRules.DefaultCameraBob;
        private static bool _subtitlesOn = GameSettingsRules.DefaultSubtitlesOn;
        private static int _sweetSpotMode = GameSettingsRules.DefaultSweetSpotMode;

        // last values pushed to Screen.SetResolution (so unchanged values are not re-applied every Apply)
        private static bool _hasAppliedResolution;
        private static int _appliedWidth = -1;
        private static int _appliedHeight = -1;
        private static bool _appliedFullscreen;

        // ---- hooks / events ----
        /// <summary>
        /// Raised at the end of Apply() after every value + engine call is in place. PlayerController / the
        /// player camera can read GameSettings.MouseSensitivity / InvertY / Fov here (or every frame).
        /// </summary>
        public static event Action Changed;

        /// <summary>
        /// Optional PS1 Crunch applier: called with the new flag from Apply(). Assign the render hook (URP
        /// volume / renderer feature toggle) here; null = flag + globals only (no visual).
        /// </summary>
        public static Action<bool> Ps1CrunchApplier;

        /// <summary>
        /// Opt-in per-channel volume appliers indexed by (int)AudioChannel (Master 0, Sfx 1, Music 2,
        /// Ambience 3). Apply() calls each non-null entry with the new channel volume (0..1). Master is also
        /// live through AudioListener.volume. No mixer groups exist in the project: sources opt in here.
        /// </summary>
        public static readonly Action<float>[] ChannelAppliers = new Action<float>[4];

        // ---- properties ----
        public static int ResolutionWidth { get { return _resolutionWidth; } set { _resolutionWidth = value; } }
        public static int ResolutionHeight { get { return _resolutionHeight; } set { _resolutionHeight = value; } }
        public static bool Fullscreen { get { return _fullscreen; } set { _fullscreen = value; } }
        public static int FpsCap { get { return _fpsCap; } set { _fpsCap = value; } }
        public static bool Ps1Crunch { get { return _ps1Crunch; } set { _ps1Crunch = value; } }
        public static float MasterVolume { get { return _masterVolume; } set { _masterVolume = value; } }
        public static float SfxVolume { get { return _sfxVolume; } set { _sfxVolume = value; } }
        public static float MusicVolume { get { return _musicVolume; } set { _musicVolume = value; } }
        public static float AmbienceVolume { get { return _ambienceVolume; } set { _ambienceVolume = value; } }
        public static float MouseSensitivity { get { return _mouseSensitivity; } set { _mouseSensitivity = value; } }
        public static bool InvertY { get { return _invertY; } set { _invertY = value; } }
        public static float Fov { get { return _fov; } set { _fov = value; } }
        /// <summary>Dialogue/option text scale 0.8..1.5 (default 1; Access tab "Subtitle Size").</summary>
        public static float SubtitleScale { get { return _subtitleScale; } set { _subtitleScale = value; } }
        /// <summary>HUD widget scale 0.8..1.2 (default 1; Access tab "HUD Scale").</summary>
        public static float HudScale { get { return _hudScale; } set { _hudScale = value; } }
        /// <summary>Camera head bob on/off (default true; Access tab "Camera Bob").</summary>
        public static bool CameraBob { get { return _cameraBob; } set { _cameraBob = value; } }
        /// <summary>Subtitles on/off (default true; persisted + mirrored; no row in the 4-row Access tab yet).</summary>
        public static bool SubtitlesOn { get { return _subtitlesOn; } set { _subtitlesOn = value; } }
        /// <summary>Sweet-spot marker palette: 0 Standard, 1 High contrast, 2 Blue-yellow (Access tab "Sweet-Spot Mode").</summary>
        public static int SweetSpotMode { get { return _sweetSpotMode; } set { _sweetSpotMode = value; } }

        /// <summary>Current values as a pure snapshot (not sanitized; Apply/Sanitize clamp).</summary>
        public static SettingsSnapshot Snapshot
        {
            get
            {
                SettingsSnapshot s = new SettingsSnapshot();
                s.ResolutionWidth = _resolutionWidth;
                s.ResolutionHeight = _resolutionHeight;
                s.Fullscreen = _fullscreen;
                s.FpsCap = _fpsCap;
                s.Ps1Crunch = _ps1Crunch;
                s.MasterVolume = _masterVolume;
                s.SfxVolume = _sfxVolume;
                s.MusicVolume = _musicVolume;
                s.AmbienceVolume = _ambienceVolume;
                s.MouseSensitivity = _mouseSensitivity;
                s.InvertY = _invertY;
                s.Fov = _fov;
                s.SubtitleScale = _subtitleScale;
                s.HudScale = _hudScale;
                s.CameraBob = _cameraBob;
                s.SubtitlesOn = _subtitlesOn;
                s.SweetSpotMode = _sweetSpotMode;
                return s;
            }
            set { WriteSnapshot(value); }
        }

        /// <summary>Channel volume 0..1 for an AudioChannel (Master/Sfx/Music/Ambience).</summary>
        public static float VolumeFor(AudioChannel channel)
        {
            switch (channel)
            {
                case AudioChannel.Sfx: return _sfxVolume;
                case AudioChannel.Music: return _musicVolume;
                case AudioChannel.Ambience: return _ambienceVolume;
                default: return _masterVolume;
            }
        }

        /// <summary>Writes the channel volume onto an AudioSource (opt-in helper: src.volume = channel volume). Null-safe.</summary>
        public static void Apply(AudioSource source, AudioChannel channel)
        {
            if (source != null) source.volume = VolumeFor(channel);
        }

        /// <summary>True once Screen.SetResolution has been called in this run (player builds only).</summary>
        public static bool HasAppliedResolution { get { return _hasAppliedResolution; } }

        // ---- persistence ----

        /// <summary>
        /// Reads every UL.Settings.* key from PlayerPrefs (missing keys keep the defaults), sanitizes the values
        /// (clamps + choice snaps) and calls Apply(). Returns false only if PlayerPrefs throws; never throws.
        /// </summary>
        public static bool Load()
        {
            bool ok = true;
            try
            {
                SettingsSnapshot d = GameSettingsRules.Defaults();
                SettingsSnapshot s = d;
                s.ResolutionWidth = PlayerPrefs.GetInt(PrefsResolutionWidth, d.ResolutionWidth);
                s.ResolutionHeight = PlayerPrefs.GetInt(PrefsResolutionHeight, d.ResolutionHeight);
                s.Fullscreen = PlayerPrefs.GetInt(PrefsFullscreen, d.Fullscreen ? 1 : 0) != 0;
                s.FpsCap = PlayerPrefs.GetInt(PrefsFpsCap, d.FpsCap);
                s.Ps1Crunch = PlayerPrefs.GetInt(PrefsPs1Crunch, d.Ps1Crunch ? 1 : 0) != 0;
                s.MasterVolume = PlayerPrefs.GetFloat(PrefsMasterVolume, d.MasterVolume);
                s.SfxVolume = PlayerPrefs.GetFloat(PrefsSfxVolume, d.SfxVolume);
                s.MusicVolume = PlayerPrefs.GetFloat(PrefsMusicVolume, d.MusicVolume);
                s.AmbienceVolume = PlayerPrefs.GetFloat(PrefsAmbienceVolume, d.AmbienceVolume);
                s.MouseSensitivity = PlayerPrefs.GetFloat(PrefsMouseSensitivity, d.MouseSensitivity);
                s.InvertY = PlayerPrefs.GetInt(PrefsInvertY, d.InvertY ? 1 : 0) != 0;
                s.Fov = PlayerPrefs.GetFloat(PrefsFov, d.Fov);
                s.SubtitleScale = PlayerPrefs.GetFloat(PrefsSubtitleScale, d.SubtitleScale);
                s.HudScale = PlayerPrefs.GetFloat(PrefsHudScale, d.HudScale);
                s.CameraBob = PlayerPrefs.GetInt(PrefsCameraBob, d.CameraBob ? 1 : 0) != 0;
                s.SubtitlesOn = PlayerPrefs.GetInt(PrefsSubtitles, d.SubtitlesOn ? 1 : 0) != 0;
                s.SweetSpotMode = PlayerPrefs.GetInt(PrefsSweetSpotMode, d.SweetSpotMode);
                WriteSnapshot(GameSettingsRules.Sanitize(s));
            }
            catch (Exception)
            {
                ok = false;
                WriteSnapshot(GameSettingsRules.Defaults());
            }
            Apply();
            return ok;
        }

        /// <summary>Writes every value to PlayerPrefs (bools as 1/0) and calls PlayerPrefs.Save(). Sanitizes first.</summary>
        public static void Save()
        {
            SettingsSnapshot s = GameSettingsRules.Sanitize(Snapshot);
            WriteSnapshot(s);
            try
            {
                PlayerPrefs.SetInt(PrefsResolutionWidth, s.ResolutionWidth);
                PlayerPrefs.SetInt(PrefsResolutionHeight, s.ResolutionHeight);
                PlayerPrefs.SetInt(PrefsFullscreen, s.Fullscreen ? 1 : 0);
                PlayerPrefs.SetInt(PrefsFpsCap, s.FpsCap);
                PlayerPrefs.SetInt(PrefsPs1Crunch, s.Ps1Crunch ? 1 : 0);
                PlayerPrefs.SetFloat(PrefsMasterVolume, s.MasterVolume);
                PlayerPrefs.SetFloat(PrefsSfxVolume, s.SfxVolume);
                PlayerPrefs.SetFloat(PrefsMusicVolume, s.MusicVolume);
                PlayerPrefs.SetFloat(PrefsAmbienceVolume, s.AmbienceVolume);
                PlayerPrefs.SetFloat(PrefsMouseSensitivity, s.MouseSensitivity);
                PlayerPrefs.SetInt(PrefsInvertY, s.InvertY ? 1 : 0);
                PlayerPrefs.SetFloat(PrefsFov, s.Fov);
                PlayerPrefs.SetFloat(PrefsSubtitleScale, s.SubtitleScale);
                PlayerPrefs.SetFloat(PrefsHudScale, s.HudScale);
                PlayerPrefs.SetInt(PrefsCameraBob, s.CameraBob ? 1 : 0);
                PlayerPrefs.SetInt(PrefsSubtitles, s.SubtitlesOn ? 1 : 0);
                PlayerPrefs.SetInt(PrefsSweetSpotMode, s.SweetSpotMode);
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
                // PlayerPrefs unavailable (headless / sandbox): values stay applied in memory.
            }
        }

        /// <summary>Writes the defaults into the live values and calls Apply() (does not save; call Save() to persist).</summary>
        public static void ResetDefaults()
        {
            WriteSnapshot(GameSettingsRules.Defaults());
            Apply();
        }

        // ---- apply ----

        /// <summary>
        /// Sanitizes the live values and pushes them to the engine: AudioListener.volume (Master) +
        /// ChannelAppliers, vSyncCount 0 + Application.targetFrameRate, Screen.SetResolution (player builds
        /// only, when resolution/fullscreen changed), the PS1 Crunch global float/keyword + applier, then
        /// raises Changed.
        /// </summary>
        public static void Apply()
        {
            SettingsSnapshot s = GameSettingsRules.Sanitize(Snapshot);
            WriteSnapshot(s);

            // Audio: Master is live, every channel is pushed to its opt-in applier.
            AudioListener.volume = s.MasterVolume;
            InvokeChannelApplier(AudioChannel.Master, s.MasterVolume);
            InvokeChannelApplier(AudioChannel.Sfx, s.SfxVolume);
            InvokeChannelApplier(AudioChannel.Music, s.MusicVolume);
            InvokeChannelApplier(AudioChannel.Ambience, s.AmbienceVolume);

            // Frame rate: vSync off so the cap is honoured; 0 (Unlimited) -> -1 (platform default).
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = s.FpsCap > 0 ? s.FpsCap : -1;

            ApplyResolution(s);

            // PS1 Crunch: persisted flag + global shader value/keyword + applier hook (no visual ships here).
            Shader.SetGlobalFloat(Ps1CrunchGlobal, s.Ps1Crunch ? 1f : 0f);
            if (s.Ps1Crunch) Shader.EnableKeyword(Ps1CrunchKeyword);
            else Shader.DisableKeyword(Ps1CrunchKeyword);
            Action<bool> ps1 = Ps1CrunchApplier;
            if (ps1 != null) ps1(s.Ps1Crunch);

            // Publish the three control settings for UL.Gameplay readers (PlayerController): GameSettings lives
            // in UL.UI which gameplay assemblies cannot reference, so the gameplay-side mirror is GameSettingsState.
            GameSettingsState.Publish(s.MouseSensitivity, s.InvertY, s.Fov);

            // Publish the Access-tab settings for the gameplay/UI hooks (PlayerController camera bob, DialogueUI
            // subtitle size, HotbarHudUI / HudController HUD scale, minigame sweet-spot palette).
            AccessibilityState.Publish(s.SubtitleScale, s.HudScale, s.CameraBob, s.SweetSpotMode, s.SubtitlesOn);

            Action changed = Changed;
            if (changed != null) changed();
        }

        private static void InvokeChannelApplier(AudioChannel channel, float volume)
        {
            int index = (int)channel;
            Action<float> applier = ChannelAppliers != null && index >= 0 && index < ChannelAppliers.Length ? ChannelAppliers[index] : null;
            if (applier != null) applier(volume);
        }

        private static void ApplyResolution(SettingsSnapshot s)
        {
            bool changed = !_hasAppliedResolution || s.ResolutionWidth != _appliedWidth || s.ResolutionHeight != _appliedHeight || s.Fullscreen != _appliedFullscreen;
            if (!changed) return;

            int width = s.ResolutionWidth > 0 ? s.ResolutionWidth : Screen.currentResolution.width;
            int height = s.ResolutionHeight > 0 ? s.ResolutionHeight : Screen.currentResolution.height;
            if (width <= 0 || height <= 0) return;

            _hasAppliedResolution = true;
            _appliedWidth = s.ResolutionWidth;
            _appliedHeight = s.ResolutionHeight;
            _appliedFullscreen = s.Fullscreen;

#if !UNITY_EDITOR
            if (!Application.isBatchMode)
            {
                Screen.SetResolution(width, height, s.Fullscreen);
                Action<bool, int, int> observer = ResolutionCallObserver;
                if (observer != null) observer(s.Fullscreen, width, height);
            }
#endif
        }

        private static void WriteSnapshot(SettingsSnapshot s)
        {
            _resolutionWidth = s.ResolutionWidth;
            _resolutionHeight = s.ResolutionHeight;
            _fullscreen = s.Fullscreen;
            _fpsCap = s.FpsCap;
            _ps1Crunch = s.Ps1Crunch;
            _masterVolume = s.MasterVolume;
            _sfxVolume = s.SfxVolume;
            _musicVolume = s.MusicVolume;
            _ambienceVolume = s.AmbienceVolume;
            _mouseSensitivity = s.MouseSensitivity;
            _invertY = s.InvertY;
            _fov = s.Fov;
            _subtitleScale = s.SubtitleScale;
            _hudScale = s.HudScale;
            _cameraBob = s.CameraBob;
            _subtitlesOn = s.SubtitlesOn;
            _sweetSpotMode = s.SweetSpotMode;
        }

        /// <summary>
        /// Domain-reload-disabled safety: before the first scene loads, clear the static hooks / event and the
        /// applied-resolution cache and reset the live values to defaults (scripts re-subscribe in Awake/OnEnable).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            ResetRuntimeState();
        }

        /// <summary>
        /// Applies the persisted settings once after the first scene loads (AudioListener.volume, vSync off +
        /// FPS cap, resolution in player builds, PS1 Crunch globals) so saved values are live without any scene
        /// wiring; SettingsUI.Open() loads again when the menu opens.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LoadOnBoot()
        {
            Load();
        }

        /// <summary>Forget the last resolution pushed to Screen.SetResolution, drop hooks/Changed and reset the live values to defaults (boot reset / tests).</summary>
        public static void ResetRuntimeState()
        {
            _hasAppliedResolution = false;
            _appliedWidth = -1;
            _appliedHeight = -1;
            _appliedFullscreen = false;
            ResolutionCallObserver = null;
            Ps1CrunchApplier = null;
            for (int i = 0; i < ChannelAppliers.Length; i++) ChannelAppliers[i] = null;
            Changed = null;
            WriteSnapshot(GameSettingsRules.Defaults());
            GameSettingsState.Reset();
            AccessibilityState.Reset();
        }
    }
}
