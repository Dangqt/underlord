using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>Settings menu tabs (Video, Audio, Controls) — display order.</summary>
    public enum SettingsTab
    {
        Video = 0,
        Audio = 1,
        Controls = 2
    }

    /// <summary>How a settings row is edited: cycling choice (◀ value ▶), On/Off toggle, or clamped slider.</summary>
    public enum SettingsControlKind
    {
        Choice = 0,
        Toggle = 1,
        Slider = 2
    }

    /// <summary>
    /// Engine-free snapshot of every persisted setting (the same fields GameSettings stores in PlayerPrefs).
    /// ResolutionWidth / ResolutionHeight of 0 mean "use native" (the current display resolution).
    /// </summary>
    public struct SettingsSnapshot
    {
        public int ResolutionWidth;
        public int ResolutionHeight;
        public bool Fullscreen;
        public int FpsCap;
        public bool Ps1Crunch;
        public float MasterVolume;
        public float SfxVolume;
        public float MusicVolume;
        public float AmbienceVolume;
        public float MouseSensitivity;
        public bool InvertY;
        public float Fov;
    }

    /// <summary>One rendered row of the settings list: label, formatted value text, control kind and limits.</summary>
    public sealed class SettingsRow
    {
        public string Key = "";
        public string Label = "";
        public string ValueText = "";
        public SettingsControlKind Kind = SettingsControlKind.Choice;
        public float Min;
        public float Max;
        public float Step;
        public string Unit = "";
        public int ChoiceCount;
    }

    /// <summary>
    /// Pure engine-free rules behind the settings menu (GameSettings / SettingsUI): defaults, clamping,
    /// choice cycles and step functions, plus value-text formatting. No UnityEngine, no PlayerPrefs —
    /// put in Scripts/Gameplay/Economy (assembly UL.Gameplay, namespace Underlord.UI) like PauseMenuFormat
    /// and the other *Format helpers so UL.Tests.EditMode can reference it (that assembly does not
    /// reference UL.UI).
    ///
    /// Ranges: volumes 0..1 step 0.05 (shown 0–100%); mouse sensitivity 0.2..5 step 0.05 (shown "1.25×");
    /// FOV 60..110 step 5 (shown "80°"); FPS cap one of 0 (Unlimited), 30, 60, 120, 144 (default 60);
    /// resolution one of Native (0×0), 1280×720, 1600×900, 1920×1080, 2560×1440.
    /// </summary>
    public static class GameSettingsRules
    {
        // ---- defaults ----
        public const int DefaultResolutionWidth = 0;      // 0 = use native
        public const int DefaultResolutionHeight = 0;
        public const bool DefaultFullscreen = true;
        public const int DefaultFpsCap = 60;
        public const bool DefaultPs1Crunch = false;
        public const float DefaultVolume = 1f;
        public const float DefaultMouseSensitivity = 1f;
        public const bool DefaultInvertY = false;
        public const float DefaultFov = 80f;

        // ---- limits ----
        public const float MinVolume = 0f;
        public const float MaxVolume = 1f;
        public const float VolumeStep = 0.05f;
        public const float MinMouseSensitivity = 0.2f;
        public const float MaxMouseSensitivity = 5f;
        public const float MouseSensitivityStep = 0.05f;
        public const float MinFov = 60f;
        public const float MaxFov = 110f;
        public const float FovStep = 5f;

        /// <summary>FPS cap choices in cycle order; 0 = Unlimited (Application.targetFrameRate = -1).</summary>
        public static readonly int[] FpsCaps = { 0, 30, 60, 120, 144 };

        // Resolution choices in cycle order; index 0 = Native (0 x 0 -> current display resolution).
        private static readonly int[] ResolutionWidths = { 0, 1280, 1600, 1920, 2560 };
        private static readonly int[] ResolutionHeights = { 0, 720, 900, 1080, 1440 };

        public static int ResolutionCount { get { return ResolutionWidths.Length; } }
        public static int FpsCapCount { get { return FpsCaps.Length; } }

        /// <summary>Fresh defaults snapshot (Native resolution, fullscreen on, FPS cap 60, PS1 crunch off, volumes 1, sensitivity 1, invert Y off, FOV 80).</summary>
        public static SettingsSnapshot Defaults()
        {
            SettingsSnapshot s = new SettingsSnapshot();
            s.ResolutionWidth = DefaultResolutionWidth;
            s.ResolutionHeight = DefaultResolutionHeight;
            s.Fullscreen = DefaultFullscreen;
            s.FpsCap = DefaultFpsCap;
            s.Ps1Crunch = DefaultPs1Crunch;
            s.MasterVolume = DefaultVolume;
            s.SfxVolume = DefaultVolume;
            s.MusicVolume = DefaultVolume;
            s.AmbienceVolume = DefaultVolume;
            s.MouseSensitivity = DefaultMouseSensitivity;
            s.InvertY = DefaultInvertY;
            s.Fov = DefaultFov;
            return s;
        }

        public static int ResolutionWidthAt(int index)
        {
            if (index < 0 || index >= ResolutionWidths.Length) return 0;
            return ResolutionWidths[index];
        }

        public static int ResolutionHeightAt(int index)
        {
            if (index < 0 || index >= ResolutionHeights.Length) return 0;
            return ResolutionHeights[index];
        }

        /// <summary>Index of a width/height pair in the resolution choices; unknown pairs resolve to the nearest listed resolution (native only for non-positive pairs).</summary>
        public static int ResolutionIndexOf(int width, int height)
        {
            if (width <= 0 || height <= 0) return 0;
            for (int i = 1; i < ResolutionWidths.Length; i++)
            {
                if (ResolutionWidths[i] == width && ResolutionHeights[i] == height) return i;
            }
            int best = 1;
            int bestDiff = int.MaxValue;
            for (int i = 1; i < ResolutionWidths.Length; i++)
            {
                int diff = Math.Abs(ResolutionWidths[i] - width) + Math.Abs(ResolutionHeights[i] - height);
                if (diff < bestDiff) { bestDiff = diff; best = i; }
            }
            return best;
        }

        /// <summary>Index of an FPS cap in <see cref="FpsCaps"/>; unknown values resolve to the default cap (60).</summary>
        public static int FpsCapIndexOf(int cap)
        {
            for (int i = 0; i < FpsCaps.Length; i++) if (FpsCaps[i] == cap) return i;
            for (int i = 0; i < FpsCaps.Length; i++) if (FpsCaps[i] == DefaultFpsCap) return i;
            return 0;
        }

        /// <summary>Index of the FPS cap after a delta step, wrapped over the choice list (Unlimited -> 30 -> 60 -> 120 -> 144 -> Unlimited).</summary>
        public static int StepFpsCapIndex(int currentCap, int delta)
        {
            return Cycle(FpsCapIndexOf(currentCap), delta, FpsCaps.Length);
        }

        /// <summary>Resolution index after a delta step, wrapped over the resolution choices.</summary>
        public static int StepResolutionIndex(int width, int height, int delta)
        {
            return Cycle(ResolutionIndexOf(width, height), delta, ResolutionWidths.Length);
        }

        /// <summary>Wraps current + delta into 0..count-1 (0 when count &lt;= 0).</summary>
        public static int Cycle(int current, int delta, int count)
        {
            if (count <= 0) return 0;
            int m = (current + delta) % count;
            return m < 0 ? m + count : m;
        }

        /// <summary>Volume stepped by delta * 0.05 and clamped to 0..1 (rounded to 2 decimals: 0.60, 0.65, ...).</summary>
        public static float StepVolume(float current, int delta)
        {
            return Round2(Clamp(current, MinVolume, MaxVolume) + delta * VolumeStep, MinVolume, MaxVolume);
        }

        /// <summary>Mouse sensitivity stepped by delta * 0.05 and clamped to 0.20..5.00 (rounded to 2 decimals).</summary>
        public static float StepMouseSensitivity(float current, int delta)
        {
            return Round2(Clamp(current, MinMouseSensitivity, MaxMouseSensitivity) + delta * MouseSensitivityStep, MinMouseSensitivity, MaxMouseSensitivity);
        }

        /// <summary>FOV stepped by delta * 5 and clamped to 60..110.</summary>
        public static float StepFov(float current, int delta)
        {
            float v = Clamp(current, MinFov, MaxFov) + delta * FovStep;
            if (v < MinFov) return MinFov;
            if (v > MaxFov) return MaxFov;
            return v;
        }

        /// <summary>Clamps every field into its valid range; unknown choice values snap to a listed choice; NaN volumes/sensitivity/FOV become the default.</summary>
        public static SettingsSnapshot Sanitize(SettingsSnapshot s)
        {
            int ri = ResolutionIndexOf(s.ResolutionWidth, s.ResolutionHeight);
            s.ResolutionWidth = ResolutionWidthAt(ri);
            s.ResolutionHeight = ResolutionHeightAt(ri);
            s.FpsCap = FpsCaps[FpsCapIndexOf(s.FpsCap)];
            s.MasterVolume = SanitizeVolume(s.MasterVolume);
            s.SfxVolume = SanitizeVolume(s.SfxVolume);
            s.MusicVolume = SanitizeVolume(s.MusicVolume);
            s.AmbienceVolume = SanitizeVolume(s.AmbienceVolume);
            s.MouseSensitivity = float.IsNaN(s.MouseSensitivity) ? DefaultMouseSensitivity : Clamp(s.MouseSensitivity, MinMouseSensitivity, MaxMouseSensitivity);
            s.Fov = float.IsNaN(s.Fov) ? DefaultFov : Clamp(s.Fov, MinFov, MaxFov);
            return s;
        }

        private static float SanitizeVolume(float v)
        {
            if (float.IsNaN(v)) return DefaultVolume;
            return Clamp(v, MinVolume, MaxVolume);
        }

        // ---- formatting ----

        /// <summary>Volume 0..1 as a whole percent: "0%" .. "100%" (e.g. 0.65 -> "65%").</summary>
        public static string PercentText(float volume01)
        {
            float v = float.IsNaN(volume01) ? 0f : Clamp(volume01, MinVolume, MaxVolume);
            return ((int)Math.Round(v * 100f)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Mouse sensitivity as a multiplier with two decimals: "0.20×" .. "5.00×" (e.g. 1.25 -> "1.25×").</summary>
        public static string SensitivityText(float sensitivity)
        {
            float v = float.IsNaN(sensitivity) ? DefaultMouseSensitivity : Clamp(sensitivity, MinMouseSensitivity, MaxMouseSensitivity);
            return v.ToString("0.00", CultureInfo.InvariantCulture) + "×";
        }

        /// <summary>FOV in whole degrees: "60°" .. "110°" (e.g. 80 -> "80°").</summary>
        public static string FovText(float fov)
        {
            float v = float.IsNaN(fov) ? DefaultFov : Clamp(fov, MinFov, MaxFov);
            return ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture) + "°";
        }

        /// <summary>"On" / "Off".</summary>
        public static string ToggleText(bool value)
        {
            return value ? "On" : "Off";
        }

        /// <summary>"Unlimited" for 0 and less, else the cap number ("30", "60", "120", "144").</summary>
        public static string FpsCapText(int cap)
        {
            return cap <= 0 ? "Unlimited" : cap.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"Native" for 0 x 0, else "1280 × 720" style ("\u00D7" multiplication sign).</summary>
        public static string ResolutionText(int width, int height)
        {
            if (width <= 0 || height <= 0) return "Native";
            return width.ToString(CultureInfo.InvariantCulture) + " × " + height.ToString(CultureInfo.InvariantCulture);
        }

        // ---- controls used by PlayerController (pure: the caller reads GameSettingsState) ----

        /// <summary>
        /// Effective mouse-look sensitivity: the serialized base sensitivity (degrees per pixel, e.g. 0.12)
        /// multiplied by the settings sensitivity (0.2..5; NaN -> default 1). The serialized value is never
        /// modified; a negative/NaN base counts as 0.
        /// </summary>
        public static float EffectiveMouseSensitivity(float baseSensitivity, float settingsMultiplier)
        {
            float mult = float.IsNaN(settingsMultiplier) ? DefaultMouseSensitivity : Clamp(settingsMultiplier, MinMouseSensitivity, MaxMouseSensitivity);
            if (float.IsNaN(baseSensitivity) || baseSensitivity < 0f) baseSensitivity = 0f;
            return baseSensitivity * mult;
        }

        /// <summary>
        /// Maps a mouse look delta (lookX = horizontal/yaw input, lookY = vertical/pitch input) to the deltas the
        /// player's look code applies (yaw += yawDelta, pitch -= pitchDelta): one scalar
        /// (baseSensitivity * sensitivityMultiplier) scales BOTH axes; invertY negates only the pitch axis.
        /// </summary>
        public static void ApplyLook(float baseSensitivity, float lookX, float lookY, float sensitivityMultiplier, bool invertY,
            out float yawDelta, out float pitchDelta)
        {
            float s = EffectiveMouseSensitivity(baseSensitivity, sensitivityMultiplier);
            yawDelta = lookX * s;
            pitchDelta = InvertPitch(lookY, invertY) * s;
        }

        /// <summary>Negates a vertical (pitch) look input when invertY is set; leaves horizontal input alone.</summary>
        public static float InvertPitch(float pitchInput, bool invertY)
        {
            return invertY ? -pitchInput : pitchInput;
        }

        /// <summary>Base camera FOV from the settings value: clamped 60..110, NaN -> default 80.</summary>
        public static float EffectiveBaseFov(float settingsFov)
        {
            if (float.IsNaN(settingsFov)) return DefaultFov;
            return Clamp(settingsFov, MinFov, MaxFov);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float Round2(float value, float min, float max)
        {
            double r = Math.Round((double)value, 2, MidpointRounding.AwayFromZero);
            float f = (float)r;
            if (f < min) return min;
            if (f > max) return max;
            return f;
        }
    }

    /// <summary>
    /// Gameplay-facing mirror of the three control settings: PlayerController lives in UL.Gameplay, which
    /// cannot reference UL.UI (where GameSettings / SettingsUI live), so GameSettings.Apply() publishes the
    /// sanitized MouseSensitivity / InvertY / Fov here on every apply (boot Load, every SettingsUI change,
    /// ResetDefaults). Pure BCL, no UnityEngine.
    ///
    /// Until the first Publish (HasPublished == false: EditMode / unit tests, or a scene played without a
    /// GameSettings.Load() — in the game the [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] boot Load covers it)
    /// the defaults are sensitivity 1, invertY false, FOV 80; readers that must keep their pre-settings
    /// behaviour before any publish (e.g. PlayerController keeping the camera's own serialized FOV) check
    /// HasPublished. Changed is raised after every Publish; Reset clears it (domain-reload safety).
    /// </summary>
    public static class GameSettingsState
    {
        /// <summary>Mouse sensitivity multiplier (0.2..5, default 1): scales both look axes; 1 = serialized base only.</summary>
        public static float MouseSensitivity { get; private set; } = GameSettingsRules.DefaultMouseSensitivity;
        /// <summary>True when the vertical (pitch) look input is negated.</summary>
        public static bool InvertY { get; private set; }
        /// <summary>Base camera field of view (60..110, default 80).</summary>
        public static float Fov { get; private set; } = GameSettingsRules.DefaultFov;
        /// <summary>False until the first Publish (GameSettings.Apply); readers can fall back to their own defaults.</summary>
        public static bool HasPublished { get; private set; }
        /// <summary>Incremented on every Publish / Reset.</summary>
        public static int Version { get; private set; }
        /// <summary>Raised after each Publish (the gameplay-side counterpart of GameSettings.Changed).</summary>
        public static event Action Changed;

        /// <summary>Publishes sanitized values (sensitivity clamped 0.2..5 / NaN -> 1, FOV clamped 60..110 / NaN -> 80) and raises Changed.</summary>
        public static void Publish(float mouseSensitivity, bool invertY, float fov)
        {
            MouseSensitivity = float.IsNaN(mouseSensitivity) ? GameSettingsRules.DefaultMouseSensitivity
                : (mouseSensitivity < GameSettingsRules.MinMouseSensitivity ? GameSettingsRules.MinMouseSensitivity
                    : (mouseSensitivity > GameSettingsRules.MaxMouseSensitivity ? GameSettingsRules.MaxMouseSensitivity : mouseSensitivity));
            InvertY = invertY;
            Fov = GameSettingsRules.EffectiveBaseFov(fov);
            HasPublished = true;
            Version++;
            Action changed = Changed;
            if (changed != null) changed();
        }

        /// <summary>Back to the unpublished defaults and drops Changed subscribers (boot reset before scene load / tests).</summary>
        public static void Reset()
        {
            MouseSensitivity = GameSettingsRules.DefaultMouseSensitivity;
            InvertY = false;
            Fov = GameSettingsRules.DefaultFov;
            HasPublished = false;
            Version++;
            Changed = null;
        }
    }

    /// <summary>
    /// Pure copy + row layout for the settings menu (Video / Audio / Controls tabs). No UnityEngine, no
    /// PlayerPrefs, no Core: SettingsUI renders exactly these rows and GameSettings owns persistence/apply.
    ///
    /// Tabs: Video (Resolution, Fullscreen, FPS Cap, PS1 Crunch), Audio (Master, SFX, Music, Ambience),
    /// Controls (Mouse Sensitivity, Invert Y, FOV). Row keys are stable ids ("resolution", "fullscreen",
    /// "fps_cap", "ps1_crunch", "master_volume", "sfx_volume", "music_volume", "ambience_volume",
    /// "mouse_sensitivity", "invert_y", "fov").
    /// </summary>
    public static class SettingsFormat
    {
        public const string Title = "SETTINGS";
        public const string SavedFeedback = "Saved.";
        public const string Hint = "[W/S] row · [A/D] adjust · [Tab] tab · Esc back";   // 47 chars (<= 48 footer budget; 49 with [Esc])

        // ---- row keys ----
        public const string KeyResolution = "resolution";
        public const string KeyFullscreen = "fullscreen";
        public const string KeyFpsCap = "fps_cap";
        public const string KeyPs1Crunch = "ps1_crunch";
        public const string KeyMasterVolume = "master_volume";
        public const string KeySfxVolume = "sfx_volume";
        public const string KeyMusicVolume = "music_volume";
        public const string KeyAmbienceVolume = "ambience_volume";
        public const string KeyMouseSensitivity = "mouse_sensitivity";
        public const string KeyInvertY = "invert_y";
        public const string KeyFov = "fov";

        // ---- labels ----
        public const string LabelResolution = "Resolution";
        public const string LabelFullscreen = "Fullscreen";
        public const string LabelFpsCap = "FPS Cap";
        public const string LabelPs1Crunch = "PS1 Crunch";
        public const string LabelMasterVolume = "Master";
        public const string LabelSfxVolume = "SFX";
        public const string LabelMusicVolume = "Music";
        public const string LabelAmbienceVolume = "Ambience";
        public const string LabelMouseSensitivity = "Mouse Sensitivity";
        public const string LabelInvertY = "Invert Y";
        public const string LabelFov = "FOV";

        public const int TabCount = 3;

        private static readonly string[] TabNameList = { "Video", "Audio", "Controls" };

        private static readonly string[] VideoKeys = { KeyResolution, KeyFullscreen, KeyFpsCap, KeyPs1Crunch };
        private static readonly string[] AudioKeys = { KeyMasterVolume, KeySfxVolume, KeyMusicVolume, KeyAmbienceVolume };
        private static readonly string[] ControlsKeys = { KeyMouseSensitivity, KeyInvertY, KeyFov };
        private static readonly string[] AllKeys =
        {
            KeyResolution, KeyFullscreen, KeyFpsCap, KeyPs1Crunch,
            KeyMasterVolume, KeySfxVolume, KeyMusicVolume, KeyAmbienceVolume,
            KeyMouseSensitivity, KeyInvertY, KeyFov
        };

        /// <summary>Tab display names: "Video", "Audio", "Controls" (index = (int)SettingsTab).</summary>
        public static string[] TabNames { get { return new string[] { TabNameList[0], TabNameList[1], TabNameList[2] }; } }

        /// <summary>Tab display name for 0..2 ("Video", "Audio", "Controls"); "" out of range.</summary>
        public static string TabName(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabNameList.Length) return "";
            return TabNameList[tabIndex];
        }

        public static int TabIndex(SettingsTab tab)
        {
            return (int)tab;
        }

        /// <summary>Tab name for a tab enum; never null.</summary>
        public static string TabName(SettingsTab tab)
        {
            return TabName((int)tab);
        }

        /// <summary>Tab after a delta step, wrapped 0..2 (Tab / Q / E).</summary>
        public static SettingsTab NextTab(SettingsTab current, int delta)
        {
            return (SettingsTab)GameSettingsRules.Cycle((int)current, delta, TabCount);
        }

        /// <summary>Row keys of a tab in display order (do not mutate the returned array).</summary>
        public static string[] KeysFor(SettingsTab tab)
        {
            switch (tab)
            {
                case SettingsTab.Audio: return AudioKeys;
                case SettingsTab.Controls: return ControlsKeys;
                default: return VideoKeys;
            }
        }

        /// <summary>Number of rows in a tab: Video 4, Audio 4, Controls 3.</summary>
        public static int RowCount(SettingsTab tab)
        {
            return KeysFor(tab).Length;
        }

        /// <summary>All 11 keys in tab order (fresh array).</summary>
        public static string[] AllRowKeys()
        {
            return new string[] { AllKeys[0], AllKeys[1], AllKeys[2], AllKeys[3], AllKeys[4], AllKeys[5], AllKeys[6], AllKeys[7], AllKeys[8], AllKeys[9], AllKeys[10] };
        }

        /// <summary>Row index of a key inside its tab, or -1 when the key is unknown.</summary>
        public static int RowIndexOf(string key)
        {
            for (int t = 0; t < TabCount; t++)
            {
                string[] keys = KeysFor((SettingsTab)t);
                for (int i = 0; i < keys.Length; i++) if (keys[i] == key) return i;
            }
            return -1;
        }

        public static string LabelFor(string key)
        {
            switch (key)
            {
                case KeyResolution: return LabelResolution;
                case KeyFullscreen: return LabelFullscreen;
                case KeyFpsCap: return LabelFpsCap;
                case KeyPs1Crunch: return LabelPs1Crunch;
                case KeyMasterVolume: return LabelMasterVolume;
                case KeySfxVolume: return LabelSfxVolume;
                case KeyMusicVolume: return LabelMusicVolume;
                case KeyAmbienceVolume: return LabelAmbienceVolume;
                case KeyMouseSensitivity: return LabelMouseSensitivity;
                case KeyInvertY: return LabelInvertY;
                case KeyFov: return LabelFov;
                default: return "";
            }
        }

        public static SettingsControlKind KindFor(string key)
        {
            switch (key)
            {
                case KeyFullscreen:
                case KeyPs1Crunch:
                case KeyInvertY:
                    return SettingsControlKind.Toggle;
                case KeyMasterVolume:
                case KeySfxVolume:
                case KeyMusicVolume:
                case KeyAmbienceVolume:
                case KeyMouseSensitivity:
                case KeyFov:
                    return SettingsControlKind.Slider;
                default:
                    return SettingsControlKind.Choice;
            }
        }

        /// <summary>Value text for a row key in the given snapshot ("Native", "On", "60", "65%", "1.25×", "80°"); "" for unknown keys.</summary>
        public static string ValueText(string key, SettingsSnapshot s)
        {
            switch (key)
            {
                case KeyResolution: return GameSettingsRules.ResolutionText(s.ResolutionWidth, s.ResolutionHeight);
                case KeyFullscreen: return GameSettingsRules.ToggleText(s.Fullscreen);
                case KeyFpsCap: return GameSettingsRules.FpsCapText(s.FpsCap);
                case KeyPs1Crunch: return GameSettingsRules.ToggleText(s.Ps1Crunch);
                case KeyMasterVolume: return GameSettingsRules.PercentText(s.MasterVolume);
                case KeySfxVolume: return GameSettingsRules.PercentText(s.SfxVolume);
                case KeyMusicVolume: return GameSettingsRules.PercentText(s.MusicVolume);
                case KeyAmbienceVolume: return GameSettingsRules.PercentText(s.AmbienceVolume);
                case KeyMouseSensitivity: return GameSettingsRules.SensitivityText(s.MouseSensitivity);
                case KeyInvertY: return GameSettingsRules.ToggleText(s.InvertY);
                case KeyFov: return GameSettingsRules.FovText(s.Fov);
                default: return "";
            }
        }

        /// <summary>Builds the rows of one tab from a snapshot (label, formatted value text, control kind, limits).</summary>
        public static SettingsRow[] RowsFor(SettingsTab tab, SettingsSnapshot s)
        {
            string[] keys = KeysFor(tab);
            SettingsRow[] rows = new SettingsRow[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                SettingsRow row = new SettingsRow();
                row.Key = key;
                row.Label = LabelFor(key);
                row.ValueText = ValueText(key, s);
                row.Kind = KindFor(key);
                switch (key)
                {
                    case KeyResolution:
                        row.ChoiceCount = GameSettingsRules.ResolutionCount;
                        row.Min = 0f; row.Max = GameSettingsRules.ResolutionCount - 1; row.Step = 1f; row.Unit = "";
                        break;
                    case KeyFpsCap:
                        row.ChoiceCount = GameSettingsRules.FpsCapCount;
                        row.Min = 0f; row.Max = GameSettingsRules.FpsCapCount - 1; row.Step = 1f; row.Unit = "";
                        break;
                    case KeyFullscreen:
                    case KeyPs1Crunch:
                    case KeyInvertY:
                        row.ChoiceCount = 2;
                        row.Min = 0f; row.Max = 1f; row.Step = 1f; row.Unit = "";
                        break;
                    case KeyMouseSensitivity:
                        row.ChoiceCount = 0;
                        row.Min = GameSettingsRules.MinMouseSensitivity; row.Max = GameSettingsRules.MaxMouseSensitivity;
                        row.Step = GameSettingsRules.MouseSensitivityStep; row.Unit = "×";
                        break;
                    case KeyFov:
                        row.ChoiceCount = 0;
                        row.Min = GameSettingsRules.MinFov; row.Max = GameSettingsRules.MaxFov;
                        row.Step = GameSettingsRules.FovStep; row.Unit = "°";
                        break;
                    default: // the four volumes
                        row.ChoiceCount = 0;
                        row.Min = GameSettingsRules.MinVolume; row.Max = GameSettingsRules.MaxVolume;
                        row.Step = GameSettingsRules.VolumeStep; row.Unit = "%";
                        break;
                }
                rows[i] = row;
            }
            return rows;
        }

        /// <summary>Value text for a row of a tab by index; "" out of range.</summary>
        public static string ValueText(SettingsTab tab, int rowIndex, SettingsSnapshot s)
        {
            string[] keys = KeysFor(tab);
            if (rowIndex < 0 || rowIndex >= keys.Length) return "";
            return ValueText(keys[rowIndex], s);
        }

        /// <summary>Row index after a delta step, wrapped inside the tab (W/S).</summary>
        public static int NextRow(SettingsTab tab, int rowIndex, int delta)
        {
            return GameSettingsRules.Cycle(rowIndex, delta, RowCount(tab));
        }

        /// <summary>
        /// Applies one adjustment step to a key and returns the new snapshot. Toggle: any non-zero delta flips
        /// the flag. Choice: cycles (wraps). Slider: steps and clamps. Unknown keys / delta 0 leave the snapshot
        /// unchanged. The result is sanitized.
        /// </summary>
        public static SettingsSnapshot Adjust(SettingsSnapshot s, string key, int delta)
        {
            s = GameSettingsRules.Sanitize(s);
            if (delta == 0) return s;
            switch (key)
            {
                case KeyResolution:
                {
                    int index = GameSettingsRules.StepResolutionIndex(s.ResolutionWidth, s.ResolutionHeight, delta);
                    s.ResolutionWidth = GameSettingsRules.ResolutionWidthAt(index);
                    s.ResolutionHeight = GameSettingsRules.ResolutionHeightAt(index);
                    return s;
                }
                case KeyFullscreen: s.Fullscreen = !s.Fullscreen; return s;
                case KeyFpsCap:
                {
                    int index = GameSettingsRules.StepFpsCapIndex(s.FpsCap, delta);
                    s.FpsCap = GameSettingsRules.FpsCaps[index];
                    return s;
                }
                case KeyPs1Crunch: s.Ps1Crunch = !s.Ps1Crunch; return s;
                case KeyMasterVolume: s.MasterVolume = GameSettingsRules.StepVolume(s.MasterVolume, delta); return s;
                case KeySfxVolume: s.SfxVolume = GameSettingsRules.StepVolume(s.SfxVolume, delta); return s;
                case KeyMusicVolume: s.MusicVolume = GameSettingsRules.StepVolume(s.MusicVolume, delta); return s;
                case KeyAmbienceVolume: s.AmbienceVolume = GameSettingsRules.StepVolume(s.AmbienceVolume, delta); return s;
                case KeyMouseSensitivity: s.MouseSensitivity = GameSettingsRules.StepMouseSensitivity(s.MouseSensitivity, delta); return s;
                case KeyInvertY: s.InvertY = !s.InvertY; return s;
                case KeyFov: s.Fov = GameSettingsRules.StepFov(s.Fov, delta); return s;
                default: return s;
            }
        }

        /// <summary>Applies one adjustment step to the row at rowIndex of a tab (A/D, arrows on the row).</summary>
        public static SettingsSnapshot AdjustRow(SettingsSnapshot s, SettingsTab tab, int rowIndex, int delta)
        {
            string[] keys = KeysFor(tab);
            if (rowIndex < 0 || rowIndex >= keys.Length) return GameSettingsRules.Sanitize(s);
            return Adjust(s, keys[rowIndex], delta);
        }
    }
}
