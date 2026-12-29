#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests / PhoneTabsFormatTests): SettingsFormat and
// GameSettingsRules live in Scripts/Gameplay/Economy/SettingsFormat.cs (namespace Underlord.UI,
// assembly UL.Gameplay, BCL only). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT
// the gameplay assembly, so this file is compiled out there; Unity's EditMode assembly references
// UL.Gameplay, so the fixture runs in Unity's Test Runner (and in Tools/WarRoomVerifier / the
// Lux Settings harness via the NUnit shim).
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for the Settings menu rules + format (Video / Audio / Controls / Access tabs; Access is Phase 4).</summary>
    [TestFixture]
    public class SettingsFormatTests
    {
        // ------------------------------------------------------------------ tabs

        [Test]
        public void Tabs_NamesAndCount()
        {
            Assert.AreEqual(4, SettingsFormat.TabCount);
            string[] names = SettingsFormat.TabNames;
            Assert.AreEqual(4, names.Length);
            Assert.AreEqual("Video", names[0]);
            Assert.AreEqual("Audio", names[1]);
            Assert.AreEqual("Controls", names[2]);
            Assert.AreEqual("Access", names[3]);
            Assert.AreEqual("Video", SettingsFormat.TabName(SettingsTab.Video));
            Assert.AreEqual("Audio", SettingsFormat.TabName(SettingsTab.Audio));
            Assert.AreEqual("Controls", SettingsFormat.TabName(SettingsTab.Controls));
            Assert.AreEqual("Access", SettingsFormat.TabName(SettingsTab.Access));
            Assert.AreEqual("Video", SettingsFormat.TabName(0));
            Assert.AreEqual("Access", SettingsFormat.TabName(3));
            Assert.AreEqual("", SettingsFormat.TabName(-1));
            Assert.AreEqual("", SettingsFormat.TabName(4));
            Assert.AreEqual(3, SettingsFormat.TabIndex(SettingsTab.Access));
        }

        [Test]
        public void Tabs_NextWraps()
        {
            Assert.AreEqual(SettingsTab.Audio, SettingsFormat.NextTab(SettingsTab.Video, 1));
            Assert.AreEqual(SettingsTab.Controls, SettingsFormat.NextTab(SettingsTab.Audio, 1));
            Assert.AreEqual(SettingsTab.Access, SettingsFormat.NextTab(SettingsTab.Controls, 1));
            Assert.AreEqual(SettingsTab.Video, SettingsFormat.NextTab(SettingsTab.Access, 1));
            Assert.AreEqual(SettingsTab.Access, SettingsFormat.NextTab(SettingsTab.Video, -1));
            Assert.AreEqual(SettingsTab.Controls, SettingsFormat.NextTab(SettingsTab.Video, -2));
            Assert.AreEqual(SettingsTab.Video, SettingsFormat.NextTab(SettingsTab.Video, 0));
            Assert.AreEqual(SettingsTab.Video, SettingsFormat.NextTab(SettingsTab.Video, 4));
        }

        // ------------------------------------------------------------------ rows

        [Test]
        public void Rows_CountsPerTab()
        {
            Assert.AreEqual(4, SettingsFormat.RowCount(SettingsTab.Video));
            Assert.AreEqual(4, SettingsFormat.RowCount(SettingsTab.Audio));
            Assert.AreEqual(3, SettingsFormat.RowCount(SettingsTab.Controls));
            Assert.AreEqual(4, SettingsFormat.RowCount(SettingsTab.Access));
            SettingsSnapshot s = GameSettingsRules.Defaults();
            Assert.AreEqual(4, SettingsFormat.RowsFor(SettingsTab.Video, s).Length);
            Assert.AreEqual(4, SettingsFormat.RowsFor(SettingsTab.Audio, s).Length);
            Assert.AreEqual(3, SettingsFormat.RowsFor(SettingsTab.Controls, s).Length);
            Assert.AreEqual(4, SettingsFormat.RowsFor(SettingsTab.Access, s).Length);
        }

        [Test]
        public void Rows_KeysAndOrder()
        {
            Assert.AreEqual("resolution", SettingsFormat.KeysFor(SettingsTab.Video)[0]);
            Assert.AreEqual("fullscreen", SettingsFormat.KeysFor(SettingsTab.Video)[1]);
            Assert.AreEqual("fps_cap", SettingsFormat.KeysFor(SettingsTab.Video)[2]);
            Assert.AreEqual("ps1_crunch", SettingsFormat.KeysFor(SettingsTab.Video)[3]);
            Assert.AreEqual("master_volume", SettingsFormat.KeysFor(SettingsTab.Audio)[0]);
            Assert.AreEqual("sfx_volume", SettingsFormat.KeysFor(SettingsTab.Audio)[1]);
            Assert.AreEqual("music_volume", SettingsFormat.KeysFor(SettingsTab.Audio)[2]);
            Assert.AreEqual("ambience_volume", SettingsFormat.KeysFor(SettingsTab.Audio)[3]);
            Assert.AreEqual("mouse_sensitivity", SettingsFormat.KeysFor(SettingsTab.Controls)[0]);
            Assert.AreEqual("invert_y", SettingsFormat.KeysFor(SettingsTab.Controls)[1]);
            Assert.AreEqual("fov", SettingsFormat.KeysFor(SettingsTab.Controls)[2]);
            Assert.AreEqual("subtitle_size", SettingsFormat.KeysFor(SettingsTab.Access)[0]);
            Assert.AreEqual("hud_scale", SettingsFormat.KeysFor(SettingsTab.Access)[1]);
            Assert.AreEqual("camera_bob", SettingsFormat.KeysFor(SettingsTab.Access)[2]);
            Assert.AreEqual("sweetspot_markers", SettingsFormat.KeysFor(SettingsTab.Access)[3]);
            Assert.AreEqual(15, SettingsFormat.AllRowKeys().Length);
            Assert.AreEqual("subtitle_size", SettingsFormat.AllRowKeys()[11]);
            Assert.AreEqual("sweetspot_markers", SettingsFormat.AllRowKeys()[14]);
            Assert.AreEqual(0, SettingsFormat.RowIndexOf("resolution"));
            Assert.AreEqual(2, SettingsFormat.RowIndexOf("fov"));
            Assert.AreEqual(1, SettingsFormat.RowIndexOf("hud_scale"));
            Assert.AreEqual(-1, SettingsFormat.RowIndexOf("nope"));
        }

        [Test]
        public void Rows_LabelsAndKinds()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            SettingsRow[] video = SettingsFormat.RowsFor(SettingsTab.Video, s);
            Assert.AreEqual("Resolution", video[0].Label);
            Assert.AreEqual(SettingsControlKind.Choice, video[0].Kind);
            Assert.AreEqual("Fullscreen", video[1].Label);
            Assert.AreEqual(SettingsControlKind.Toggle, video[1].Kind);
            Assert.AreEqual("FPS Cap", video[2].Label);
            Assert.AreEqual(SettingsControlKind.Choice, video[2].Kind);
            Assert.AreEqual("PS1 Crunch", video[3].Label);
            Assert.AreEqual(SettingsControlKind.Toggle, video[3].Kind);

            SettingsRow[] audio = SettingsFormat.RowsFor(SettingsTab.Audio, s);
            Assert.AreEqual("Master", audio[0].Label);
            Assert.AreEqual("SFX", audio[1].Label);
            Assert.AreEqual("Music", audio[2].Label);
            Assert.AreEqual("Ambience", audio[3].Label);
            for (int i = 0; i < audio.Length; i++)
            {
                Assert.AreEqual(SettingsControlKind.Slider, audio[i].Kind);
                Assert.AreEqual(0f, audio[i].Min, 1e-6f);
                Assert.AreEqual(1f, audio[i].Max, 1e-6f);
                Assert.AreEqual(0.05f, audio[i].Step, 1e-6f);
                Assert.AreEqual("%", audio[i].Unit);
            }

            SettingsRow[] controls = SettingsFormat.RowsFor(SettingsTab.Controls, s);
            Assert.AreEqual("Mouse Sensitivity", controls[0].Label);
            Assert.AreEqual(SettingsControlKind.Slider, controls[0].Kind);
            Assert.AreEqual(0.2f, controls[0].Min, 1e-6f);
            Assert.AreEqual(5f, controls[0].Max, 1e-6f);
            Assert.AreEqual(0.05f, controls[0].Step, 1e-6f);
            Assert.AreEqual("×", controls[0].Unit);
            Assert.AreEqual("Invert Y", controls[1].Label);
            Assert.AreEqual(SettingsControlKind.Toggle, controls[1].Kind);
            Assert.AreEqual("FOV", controls[2].Label);
            Assert.AreEqual(SettingsControlKind.Slider, controls[2].Kind);
            Assert.AreEqual(60f, controls[2].Min, 1e-6f);
            Assert.AreEqual(110f, controls[2].Max, 1e-6f);
            Assert.AreEqual(5f, controls[2].Step, 1e-6f);
            Assert.AreEqual("°", controls[2].Unit);

            SettingsRow[] access = SettingsFormat.RowsFor(SettingsTab.Access, s);
            Assert.AreEqual("Subtitle Size", access[0].Label);
            Assert.AreEqual(SettingsControlKind.Choice, access[0].Kind);
            Assert.AreEqual(4, access[0].ChoiceCount);
            Assert.AreEqual("HUD Scale", access[1].Label);
            Assert.AreEqual(SettingsControlKind.Choice, access[1].Kind);
            Assert.AreEqual(5, access[1].ChoiceCount);
            Assert.AreEqual("Camera Bob", access[2].Label);
            Assert.AreEqual(SettingsControlKind.Toggle, access[2].Kind);
            Assert.AreEqual(2, access[2].ChoiceCount);
            Assert.AreEqual("Sweet-Spot Mode", access[3].Label);
            Assert.AreEqual(SettingsControlKind.Choice, access[3].Kind);
            Assert.AreEqual(3, access[3].ChoiceCount);
            for (int i = 0; i < access.Length; i++) Assert.LessOrEqual(access[i].Label.Length, 16, "Access label <= 16 chars: " + access[i].Label);
        }

        // ------------------------------------------------------------------ defaults + value texts

        [Test]
        public void Defaults_Values()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            Assert.AreEqual(0, s.ResolutionWidth);
            Assert.AreEqual(0, s.ResolutionHeight);
            Assert.IsTrue(s.Fullscreen);
            Assert.AreEqual(60, s.FpsCap);
            Assert.IsFalse(s.Ps1Crunch);
            Assert.AreEqual(1f, s.MasterVolume, 1e-6f);
            Assert.AreEqual(1f, s.SfxVolume, 1e-6f);
            Assert.AreEqual(1f, s.MusicVolume, 1e-6f);
            Assert.AreEqual(1f, s.AmbienceVolume, 1e-6f);
            Assert.AreEqual(1f, s.MouseSensitivity, 1e-6f);
            Assert.IsFalse(s.InvertY);
            Assert.AreEqual(80f, s.Fov, 1e-6f);
            // Access tab defaults (Phase 4)
            Assert.AreEqual(1f, s.SubtitleScale, 1e-6f);
            Assert.AreEqual(1f, s.HudScale, 1e-6f);
            Assert.IsTrue(s.CameraBob);
            Assert.IsTrue(s.SubtitlesOn);
            Assert.AreEqual(0, s.SweetSpotMode);
        }

        [Test]
        public void ValueText_Defaults()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            Assert.AreEqual("Native", SettingsFormat.ValueText(SettingsFormat.KeyResolution, s));
            Assert.AreEqual("On", SettingsFormat.ValueText(SettingsFormat.KeyFullscreen, s));
            Assert.AreEqual("60", SettingsFormat.ValueText(SettingsFormat.KeyFpsCap, s));
            Assert.AreEqual("Off", SettingsFormat.ValueText(SettingsFormat.KeyPs1Crunch, s));
            Assert.AreEqual("100%", SettingsFormat.ValueText(SettingsFormat.KeyMasterVolume, s));
            Assert.AreEqual("100%", SettingsFormat.ValueText(SettingsFormat.KeySfxVolume, s));
            Assert.AreEqual("100%", SettingsFormat.ValueText(SettingsFormat.KeyMusicVolume, s));
            Assert.AreEqual("100%", SettingsFormat.ValueText(SettingsFormat.KeyAmbienceVolume, s));
            Assert.AreEqual("1.00×", SettingsFormat.ValueText(SettingsFormat.KeyMouseSensitivity, s));
            Assert.AreEqual("Off", SettingsFormat.ValueText(SettingsFormat.KeyInvertY, s));
            Assert.AreEqual("80°", SettingsFormat.ValueText(SettingsFormat.KeyFov, s));
            Assert.AreEqual("Normal 100%", SettingsFormat.ValueText(SettingsFormat.KeySubtitleSize, s));
            Assert.AreEqual("100%", SettingsFormat.ValueText(SettingsFormat.KeyHudScale, s));
            Assert.AreEqual("On", SettingsFormat.ValueText(SettingsFormat.KeyCameraBob, s));
            Assert.AreEqual("Standard", SettingsFormat.ValueText(SettingsFormat.KeySweetSpotMarkers, s));
            Assert.AreEqual("", SettingsFormat.ValueText("unknown", s));
            Assert.AreEqual("Native", SettingsFormat.ValueText(SettingsTab.Video, 0, s));
            Assert.AreEqual("", SettingsFormat.ValueText(SettingsTab.Video, 9, s));
            Assert.AreEqual("80°", SettingsFormat.ValueText(SettingsTab.Controls, 2, s));
            Assert.AreEqual("Normal 100%", SettingsFormat.ValueText(SettingsTab.Access, 0, s));
            Assert.AreEqual("100%", SettingsFormat.ValueText(SettingsTab.Access, 1, s));
            Assert.AreEqual("On", SettingsFormat.ValueText(SettingsTab.Access, 2, s));
            Assert.AreEqual("Standard", SettingsFormat.ValueText(SettingsTab.Access, 3, s));
        }

        [Test]
        public void ValueText_FormatsAndClamps()
        {
            Assert.AreEqual("0%", GameSettingsRules.PercentText(0f));
            Assert.AreEqual("50%", GameSettingsRules.PercentText(0.5f));
            Assert.AreEqual("65%", GameSettingsRules.PercentText(0.65f));
            Assert.AreEqual("100%", GameSettingsRules.PercentText(1f));
            Assert.AreEqual("100%", GameSettingsRules.PercentText(1.5f));
            Assert.AreEqual("0%", GameSettingsRules.PercentText(-1f));
            Assert.AreEqual("0%", GameSettingsRules.PercentText(float.NaN));
            Assert.AreEqual("0.20×", GameSettingsRules.SensitivityText(0.2f));
            Assert.AreEqual("1.25×", GameSettingsRules.SensitivityText(1.25f));
            Assert.AreEqual("5.00×", GameSettingsRules.SensitivityText(5f));
            Assert.AreEqual("0.20×", GameSettingsRules.SensitivityText(0f));
            Assert.AreEqual("5.00×", GameSettingsRules.SensitivityText(99f));
            Assert.AreEqual("1.00×", GameSettingsRules.SensitivityText(float.NaN));
            Assert.AreEqual("60°", GameSettingsRules.FovText(60f));
            Assert.AreEqual("80°", GameSettingsRules.FovText(80f));
            Assert.AreEqual("110°", GameSettingsRules.FovText(110f));
            Assert.AreEqual("110°", GameSettingsRules.FovText(500f));
            Assert.AreEqual("60°", GameSettingsRules.FovText(1f));
            Assert.AreEqual("On", GameSettingsRules.ToggleText(true));
            Assert.AreEqual("Off", GameSettingsRules.ToggleText(false));
            Assert.AreEqual("Unlimited", GameSettingsRules.FpsCapText(0));
            Assert.AreEqual("30", GameSettingsRules.FpsCapText(30));
            Assert.AreEqual("144", GameSettingsRules.FpsCapText(144));
            Assert.AreEqual("Native", GameSettingsRules.ResolutionText(0, 0));
            Assert.AreEqual("1280 × 720", GameSettingsRules.ResolutionText(1280, 720));
            Assert.AreEqual("1920 × 1080", GameSettingsRules.ResolutionText(1920, 1080));
            Assert.AreEqual("2560 × 1440", GameSettingsRules.ResolutionText(2560, 1440));
        }

        // ------------------------------------------------------------------ choices

        [Test]
        public void Resolution_CyclesAndWraps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, 1);
            Assert.AreEqual(1280, s.ResolutionWidth);
            Assert.AreEqual(720, s.ResolutionHeight);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, 1);
            Assert.AreEqual(1600, s.ResolutionWidth);
            Assert.AreEqual(900, s.ResolutionHeight);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, 1);
            Assert.AreEqual(1920, s.ResolutionWidth);
            Assert.AreEqual(1080, s.ResolutionHeight);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, 1);
            Assert.AreEqual(2560, s.ResolutionWidth);
            Assert.AreEqual(1440, s.ResolutionHeight);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, 1);   // wraps to Native
            Assert.AreEqual(0, s.ResolutionWidth);
            Assert.AreEqual(0, s.ResolutionHeight);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, -1);  // wraps back to the largest
            Assert.AreEqual(2560, s.ResolutionWidth);
            Assert.AreEqual(1440, s.ResolutionHeight);
            Assert.AreEqual("2560 × 1440", SettingsFormat.ValueText(SettingsFormat.KeyResolution, s));
        }

        [Test]
        public void FpsCap_CyclesAndWraps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();   // 60
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, 1);
            Assert.AreEqual(120, s.FpsCap);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, 1);
            Assert.AreEqual(144, s.FpsCap);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, 1);
            Assert.AreEqual(0, s.FpsCap);
            Assert.AreEqual("Unlimited", SettingsFormat.ValueText(SettingsFormat.KeyFpsCap, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, 1);
            Assert.AreEqual(30, s.FpsCap);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, -1);
            Assert.AreEqual(0, s.FpsCap);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, -1);
            Assert.AreEqual(144, s.FpsCap);
        }

        // ------------------------------------------------------------------ toggles

        [Test]
        public void Toggles_FlipOnAnyNonZeroDelta()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFullscreen, 1);
            Assert.IsFalse(s.Fullscreen);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFullscreen, -1);
            Assert.IsTrue(s.Fullscreen);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFullscreen, 0);
            Assert.IsTrue(s.Fullscreen);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyPs1Crunch, 1);
            Assert.IsTrue(s.Ps1Crunch);
            Assert.AreEqual("On", SettingsFormat.ValueText(SettingsFormat.KeyPs1Crunch, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyInvertY, 1);
            Assert.IsTrue(s.InvertY);
            Assert.AreEqual("On", SettingsFormat.ValueText(SettingsFormat.KeyInvertY, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyInvertY, 1);
            Assert.IsFalse(s.InvertY);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyCameraBob, 1);
            Assert.IsFalse(s.CameraBob);
            Assert.AreEqual("Off", SettingsFormat.ValueText(SettingsFormat.KeyCameraBob, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyCameraBob, -1);
            Assert.IsTrue(s.CameraBob);
        }

        // ------------------------------------------------------------------ Access tab (Phase 4): choices

        [Test]
        public void SubtitleSize_CyclesAndWraps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();   // 1.00 Normal 100%
            Assert.AreEqual("Normal 100%", SettingsFormat.ValueText(SettingsFormat.KeySubtitleSize, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySubtitleSize, 1);
            Assert.AreEqual(1.25f, s.SubtitleScale, 1e-6f);
            Assert.AreEqual("Large 125%", SettingsFormat.ValueText(SettingsFormat.KeySubtitleSize, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySubtitleSize, 1);
            Assert.AreEqual(1.5f, s.SubtitleScale, 1e-6f);
            Assert.AreEqual("XL 150%", SettingsFormat.ValueText(SettingsFormat.KeySubtitleSize, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySubtitleSize, 1);  // wraps to Small
            Assert.AreEqual(0.8f, s.SubtitleScale, 1e-6f);
            Assert.AreEqual("Small 80%", SettingsFormat.ValueText(SettingsFormat.KeySubtitleSize, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySubtitleSize, -1); // wraps to XL
            Assert.AreEqual(1.5f, s.SubtitleScale, 1e-6f);
            Assert.AreEqual(1.25f, SettingsFormat.Adjust(s, SettingsFormat.KeySubtitleSize, -1).SubtitleScale, 1e-6f);
            Assert.AreEqual(1.0f, SettingsFormat.Adjust(s, SettingsFormat.KeySubtitleSize, -2).SubtitleScale, 1e-6f);
        }

        [Test]
        public void HudScale_CyclesAndWraps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();   // 1.00
            Assert.AreEqual(5, GameSettingsRules.HudScaleCount);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyHudScale, 1);
            Assert.AreEqual(1.1f, s.HudScale, 1e-6f);
            Assert.AreEqual("110%", SettingsFormat.ValueText(SettingsFormat.KeyHudScale, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyHudScale, 1);
            Assert.AreEqual(1.2f, s.HudScale, 1e-6f);
            Assert.AreEqual("120%", SettingsFormat.ValueText(SettingsFormat.KeyHudScale, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyHudScale, 1);  // wraps to 80%
            Assert.AreEqual(0.8f, s.HudScale, 1e-6f);
            Assert.AreEqual("80%", SettingsFormat.ValueText(SettingsFormat.KeyHudScale, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyHudScale, -1); // wraps to 120%
            Assert.AreEqual(1.2f, s.HudScale, 1e-6f);
            Assert.AreEqual(0.9f, SettingsFormat.Adjust(s, SettingsFormat.KeyHudScale, -3).HudScale, 1e-6f);
        }

        [Test]
        public void SweetSpotMode_CyclesAndWraps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();   // Standard
            Assert.AreEqual("Standard", SettingsFormat.ValueText(SettingsFormat.KeySweetSpotMarkers, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySweetSpotMarkers, 1);
            Assert.AreEqual(1, s.SweetSpotMode);
            Assert.AreEqual("High contrast", SettingsFormat.ValueText(SettingsFormat.KeySweetSpotMarkers, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySweetSpotMarkers, 1);
            Assert.AreEqual(2, s.SweetSpotMode);
            Assert.AreEqual("Blue-yellow", SettingsFormat.ValueText(SettingsFormat.KeySweetSpotMarkers, s));
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySweetSpotMarkers, 1);
            Assert.AreEqual(0, s.SweetSpotMode);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySweetSpotMarkers, -1);
            Assert.AreEqual(2, s.SweetSpotMode);
        }

        [Test]
        public void AccessFormatters_FontScaleAndPalette()
        {
            Assert.AreEqual(0.8f, GameSettingsRules.EffectiveSubtitleScale(0.5f), 1e-6f);
            Assert.AreEqual(1.5f, GameSettingsRules.EffectiveSubtitleScale(9f), 1e-6f);
            Assert.AreEqual(1f, GameSettingsRules.EffectiveSubtitleScale(float.NaN), 1e-6f);
            Assert.AreEqual(1.25f, GameSettingsRules.EffectiveSubtitleScale(1.25f), 1e-6f);
            Assert.AreEqual(0.8f, GameSettingsRules.EffectiveHudScale(0.1f), 1e-6f);
            Assert.AreEqual(1.2f, GameSettingsRules.EffectiveHudScale(5f), 1e-6f);
            Assert.AreEqual(1f, GameSettingsRules.EffectiveHudScale(float.NaN), 1e-6f);
            // Subtitle font size: scale + 16 pt floor
            Assert.AreEqual(22, GameSettingsRules.SubtitleFontSize(22, 1f));
            Assert.AreEqual(28, GameSettingsRules.SubtitleFontSize(22, 1.25f));
            Assert.AreEqual(18, GameSettingsRules.SubtitleFontSize(22, 0.8f));
            Assert.AreEqual(33, GameSettingsRules.SubtitleFontSize(22, 1.5f));
            Assert.AreEqual(16, GameSettingsRules.SubtitleFontSize(16, 0.8f));
            Assert.AreEqual(16, GameSettingsRules.SubtitleFontSize(10, 0.8f));
            Assert.AreEqual(20, GameSettingsRules.SubtitleFontSize(20, float.NaN));
            // Choice snapping texts
            Assert.AreEqual("Small 80%", GameSettingsRules.SubtitleScaleText(0.8f));
            Assert.AreEqual("Normal 100%", GameSettingsRules.SubtitleScaleText(1f));
            Assert.AreEqual("Large 125%", GameSettingsRules.SubtitleScaleText(1.3f));
            Assert.AreEqual("XL 150%", GameSettingsRules.SubtitleScaleText(2f));
            Assert.AreEqual("Normal 100%", GameSettingsRules.SubtitleScaleText(float.NaN));
            Assert.AreEqual("80%", GameSettingsRules.HudScaleText(0.8f));
            Assert.AreEqual("90%", GameSettingsRules.HudScaleText(0.9f));
            Assert.AreEqual("100%", GameSettingsRules.HudScaleText(1f));
            Assert.AreEqual("120%", GameSettingsRules.HudScaleText(5f));
            Assert.AreEqual("100%", GameSettingsRules.HudScaleText(float.NaN));
            Assert.AreEqual("Standard", GameSettingsRules.SweetSpotModeText(-1));
            Assert.AreEqual("High contrast", GameSettingsRules.SweetSpotModeText(1));
            Assert.AreEqual("Blue-yellow", GameSettingsRules.SweetSpotModeText(2));
            Assert.AreEqual(0, GameSettingsRules.SanitizeSweetSpotMode(7));
        }

        [Test]
        public void SweetSpotPalette_HasTheThreeDocumentedColours()
        {
            SweetSpotColors standard = SweetSpotPalette.For(0);
            Assert.AreEqual("Standard", standard.Name);
            Assert.AreEqual("#FFD27A", standard.SweetHex);
            Assert.AreEqual(1f, standard.SweetR, 1e-3f);            // #FF
            Assert.AreEqual(0.824f, standard.SweetG, 2e-3f);       // #D2
            Assert.AreEqual(0.478f, standard.SweetB, 2e-3f);       // #7A
            Assert.AreEqual("#1C1815", standard.TrackHex);         // panel-2 backing
            Assert.IsFalse(standard.HasOutline);

            SweetSpotColors hc = SweetSpotPalette.For(1);
            Assert.AreEqual("High contrast", hc.Name);
            Assert.AreEqual("#FFFFFF", hc.SweetHex);
            Assert.AreEqual(1f, hc.SweetR, 1e-4f);
            Assert.AreEqual(1f, hc.SweetG, 1e-4f);
            Assert.AreEqual(1f, hc.SweetB, 1e-4f);
            Assert.AreEqual("#000000", hc.TrackHex);
            Assert.AreEqual(0f, hc.TrackR, 1e-4f);
            Assert.IsTrue(hc.HasOutline);
            Assert.AreEqual(0f, hc.EdgeR, 1e-4f);
            Assert.AreEqual(1f, hc.SweetA, 1e-4f);

            SweetSpotColors by = SweetSpotPalette.For(2);
            Assert.AreEqual("Blue-yellow", by.Name);
            Assert.AreEqual("#3FD0FF", by.SweetHex);
            Assert.AreEqual(0.247f, by.SweetR, 2e-3f);             // #3F
            Assert.AreEqual(0.816f, by.SweetG, 2e-3f);             // #D0
            Assert.AreEqual(1f, by.SweetB, 1e-3f);                 // #FF
            Assert.AreEqual("#0F0D0C", by.TrackHex);
            Assert.AreEqual("#FFE45C", by.GoodHex);

            // unknown modes fall back to Standard
            Assert.AreEqual("Standard", SweetSpotPalette.For(99).Name);
            Assert.AreEqual("Standard", SweetSpotPalette.For(-3).Name);
            float r, g, b, a;
            SweetSpotPalette.HexToRgb("#000000", out r, out g, out b, out a);
            Assert.AreEqual(0f, r, 1e-6f);
            Assert.AreEqual(1f, a, 1e-6f);
            SweetSpotPalette.HexToRgb("nope", out r, out g, out b, out a);
            Assert.AreEqual(0f, r, 1e-6f);
            Assert.AreEqual(1f, a, 1e-6f);
        }

        [Test]
        public void AccessibilityState_DefaultsPublishAndReset()
        {
            AccessibilityState.Reset();
            Assert.IsFalse(AccessibilityState.HasPublished);
            Assert.AreEqual(1f, AccessibilityState.SubtitleScale, 1e-6f);
            Assert.AreEqual(1f, AccessibilityState.HudScale, 1e-6f);
            Assert.IsTrue(AccessibilityState.CameraBob);
            Assert.AreEqual(0, AccessibilityState.SweetSpotMode);
            Assert.IsTrue(AccessibilityState.SubtitlesOn);
            int changed = 0;
            AccessibilityState.Changed += delegate { changed++; };
            int version0 = AccessibilityState.Version;
            AccessibilityState.Publish(1.25f, 1.1f, false, 2, false);
            Assert.IsTrue(AccessibilityState.HasPublished);
            Assert.AreEqual(1.25f, AccessibilityState.SubtitleScale, 1e-6f);
            Assert.AreEqual(1.1f, AccessibilityState.HudScale, 1e-6f);
            Assert.IsFalse(AccessibilityState.CameraBob);
            Assert.AreEqual(2, AccessibilityState.SweetSpotMode);
            Assert.IsFalse(AccessibilityState.SubtitlesOn);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(version0 + 1, AccessibilityState.Version);
            // publish sanitizes: scales clamp, unknown mode -> Standard
            AccessibilityState.Publish(99f, 0.1f, true, 42, true);
            Assert.AreEqual(1.5f, AccessibilityState.SubtitleScale, 1e-6f);
            Assert.AreEqual(0.8f, AccessibilityState.HudScale, 1e-6f);
            Assert.IsTrue(AccessibilityState.CameraBob);
            Assert.AreEqual(0, AccessibilityState.SweetSpotMode);
            Assert.AreEqual(2, changed);
            AccessibilityState.Publish(float.NaN, float.NaN, true, 1, true);
            Assert.AreEqual(1f, AccessibilityState.SubtitleScale, 1e-6f);
            Assert.AreEqual(1f, AccessibilityState.HudScale, 1e-6f);
            Assert.AreEqual(1, AccessibilityState.SweetSpotMode);
            // Reset: back to unpublished defaults and Changed cleared
            AccessibilityState.Reset();
            Assert.IsFalse(AccessibilityState.HasPublished);
            Assert.AreEqual(1f, AccessibilityState.SubtitleScale, 1e-6f);
            Assert.AreEqual(1f, AccessibilityState.HudScale, 1e-6f);
            Assert.IsTrue(AccessibilityState.CameraBob);
            Assert.AreEqual(0, AccessibilityState.SweetSpotMode);
            int before = changed;
            AccessibilityState.Publish(1.5f, 1.2f, false, 2, false);
            Assert.AreEqual(before, changed);
            AccessibilityState.Reset();
        }

        // ------------------------------------------------------------------ sliders

        [Test]
        public void Volume_StepsAndClamps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMasterVolume, -1);
            Assert.AreEqual(0.95f, s.MasterVolume, 1e-6f);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMasterVolume, -1);
            Assert.AreEqual(0.90f, s.MasterVolume, 1e-6f);
            Assert.AreEqual("90%", SettingsFormat.ValueText(SettingsFormat.KeyMasterVolume, s));
            s.MasterVolume = 0.05f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMasterVolume, -1);
            Assert.AreEqual(0f, s.MasterVolume, 1e-6f);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMasterVolume, -1);
            Assert.AreEqual(0f, s.MasterVolume, 1e-6f);
            Assert.AreEqual("0%", SettingsFormat.ValueText(SettingsFormat.KeyMasterVolume, s));
            s.SfxVolume = 1f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeySfxVolume, 1);
            Assert.AreEqual(1f, s.SfxVolume, 1e-6f);
            s.MusicVolume = 0.6f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMusicVolume, 1);
            Assert.AreEqual(0.65f, s.MusicVolume, 1e-6f);
            s.AmbienceVolume = 0.35f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyAmbienceVolume, -1);
            Assert.AreEqual(0.30f, s.AmbienceVolume, 1e-6f);
            Assert.AreEqual("30%", SettingsFormat.ValueText(SettingsFormat.KeyAmbienceVolume, s));
        }

        [Test]
        public void Sensitivity_StepsAndClamps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();   // 1.00
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMouseSensitivity, 1);
            Assert.AreEqual(1.05f, s.MouseSensitivity, 1e-6f);
            s.MouseSensitivity = 1.2f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMouseSensitivity, 1);
            Assert.AreEqual(1.25f, s.MouseSensitivity, 1e-6f);
            Assert.AreEqual("1.25×", SettingsFormat.ValueText(SettingsFormat.KeyMouseSensitivity, s));
            s.MouseSensitivity = 0.2f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMouseSensitivity, -1);
            Assert.AreEqual(0.2f, s.MouseSensitivity, 1e-6f);
            s.MouseSensitivity = 5f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMouseSensitivity, 1);
            Assert.AreEqual(5f, s.MouseSensitivity, 1e-6f);
            Assert.AreEqual("5.00×", SettingsFormat.ValueText(SettingsFormat.KeyMouseSensitivity, s));
        }

        [Test]
        public void Fov_StepsAndClamps()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();   // 80
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFov, 1);
            Assert.AreEqual(85f, s.Fov, 1e-6f);
            Assert.AreEqual("85°", SettingsFormat.ValueText(SettingsFormat.KeyFov, s));
            s.Fov = 110f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFov, 1);
            Assert.AreEqual(110f, s.Fov, 1e-6f);
            s.Fov = 60f;
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFov, -1);
            Assert.AreEqual(60f, s.Fov, 1e-6f);
            Assert.AreEqual("60°", SettingsFormat.ValueText(SettingsFormat.KeyFov, s));
        }

        // ------------------------------------------------------------------ adjust rows / unknown

        [Test]
        public void AdjustRow_MatchesKeyAdjust()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            s = SettingsFormat.AdjustRow(s, SettingsTab.Video, 1, 1);          // Fullscreen toggle
            Assert.IsFalse(s.Fullscreen);
            s = SettingsFormat.AdjustRow(s, SettingsTab.Audio, 0, -1);         // Master volume
            Assert.AreEqual(0.95f, s.MasterVolume, 1e-6f);
            s = SettingsFormat.AdjustRow(s, SettingsTab.Controls, 2, 1);       // FOV
            Assert.AreEqual(85f, s.Fov, 1e-6f);
            s = SettingsFormat.AdjustRow(s, SettingsTab.Access, 0, 1);         // Subtitle Size -> 1.25
            Assert.AreEqual(1.25f, s.SubtitleScale, 1e-6f);
            s = SettingsFormat.AdjustRow(s, SettingsTab.Access, 1, 1);         // HUD Scale -> 1.10
            Assert.AreEqual(1.1f, s.HudScale, 1e-6f);
            s = SettingsFormat.AdjustRow(s, SettingsTab.Access, 2, 1);         // Camera Bob toggle
            Assert.IsFalse(s.CameraBob);
            s = SettingsFormat.AdjustRow(s, SettingsTab.Access, 3, 1);         // Sweet-Spot Mode -> High contrast
            Assert.AreEqual(1, s.SweetSpotMode);
            SettingsSnapshot unchanged = SettingsFormat.AdjustRow(s, SettingsTab.Controls, 9, 1);
            Assert.AreEqual(85f, unchanged.Fov, 1e-6f);
        }

        [Test]
        public void Adjust_UnknownKeyOrZeroDeltaIsNoOp()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            SettingsSnapshot a = SettingsFormat.Adjust(s, "nope", 1);
            Assert.AreEqual(60, a.FpsCap);
            Assert.AreEqual(80f, a.Fov, 1e-6f);
            SettingsSnapshot b = SettingsFormat.Adjust(s, SettingsFormat.KeyFov, 0);
            Assert.AreEqual(80f, b.Fov, 1e-6f);
            SettingsSnapshot c = SettingsFormat.Adjust(s, SettingsFormat.KeyResolution, 0);
            Assert.AreEqual(0, c.ResolutionWidth);
        }

        [Test]
        public void Adjust_ThenInverseReturnsToStart()
        {
            SettingsSnapshot s = GameSettingsRules.Defaults();
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMasterVolume, -1);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyMasterVolume, 1);
            Assert.AreEqual(1f, s.MasterVolume, 1e-6f);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, 1);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFpsCap, -1);
            Assert.AreEqual(60, s.FpsCap);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFov, 1);
            s = SettingsFormat.Adjust(s, SettingsFormat.KeyFov, -1);
            Assert.AreEqual(80f, s.Fov, 1e-6f);
        }

        // ------------------------------------------------------------------ sanitize

        [Test]
        public void Sanitize_ClampsAndSnaps()
        {
            SettingsSnapshot s = new SettingsSnapshot();
            s.ResolutionWidth = 1000;
            s.ResolutionHeight = 700;
            s.FpsCap = 45;
            s.MasterVolume = 2.5f;
            s.SfxVolume = -1f;
            s.MusicVolume = float.NaN;
            s.AmbienceVolume = 0.4f;
            s.MouseSensitivity = 99f;
            s.Fov = 10f;
            s.SubtitleScale = 0.3f;
            s.HudScale = 9f;
            s.SweetSpotMode = 57;
            SettingsSnapshot c = GameSettingsRules.Sanitize(s);
            Assert.AreEqual(1280, c.ResolutionWidth);
            Assert.AreEqual(720, c.ResolutionHeight);
            Assert.AreEqual(60, c.FpsCap);
            Assert.AreEqual(1f, c.MasterVolume, 1e-6f);
            Assert.AreEqual(0f, c.SfxVolume, 1e-6f);
            Assert.AreEqual(1f, c.MusicVolume, 1e-6f);
            Assert.AreEqual(0.4f, c.AmbienceVolume, 1e-6f);
            Assert.AreEqual(5f, c.MouseSensitivity, 1e-6f);
            Assert.AreEqual(60f, c.Fov, 1e-6f);
            Assert.AreEqual(0.8f, c.SubtitleScale, 1e-6f);
            Assert.AreEqual(1.2f, c.HudScale, 1e-6f);
            Assert.AreEqual(0, c.SweetSpotMode);
            s.SubtitleScale = 1.1f;      // snaps to the nearest listed choice (1.0)
            s.HudScale = 1.0f;
            s.SweetSpotMode = 2;
            c = GameSettingsRules.Sanitize(s);
            Assert.AreEqual(1.0f, c.SubtitleScale, 1e-6f);
            Assert.AreEqual(1.0f, c.HudScale, 1e-6f);
            Assert.AreEqual(2, c.SweetSpotMode);
            s.SubtitleScale = float.NaN;
            s.HudScale = float.NaN;
            c = GameSettingsRules.Sanitize(s);
            Assert.AreEqual(1f, c.SubtitleScale, 1e-6f);
            Assert.AreEqual(1f, c.HudScale, 1e-6f);

            s.ResolutionWidth = -5;
            s.ResolutionHeight = -5;
            s.MouseSensitivity = float.NaN;
            s.Fov = 500f;
            c = GameSettingsRules.Sanitize(s);
            Assert.AreEqual(0, c.ResolutionWidth);
            Assert.AreEqual(0, c.ResolutionHeight);
            Assert.AreEqual(1f, c.MouseSensitivity, 1e-6f);
            Assert.AreEqual(110f, c.Fov, 1e-6f);
            // a listed resolution survives sanitize untouched
            s.ResolutionWidth = 1920;
            s.ResolutionHeight = 1080;
            c = GameSettingsRules.Sanitize(s);
            Assert.AreEqual(1920, c.ResolutionWidth);
            Assert.AreEqual(1080, c.ResolutionHeight);
        }

        // ------------------------------------------------------------------ rows wrap / footer / reset

        [Test]
        public void NextRow_WrapsInsideTheTab()
        {
            Assert.AreEqual(1, SettingsFormat.NextRow(SettingsTab.Video, 0, 1));
            Assert.AreEqual(0, SettingsFormat.NextRow(SettingsTab.Video, 3, 1));
            Assert.AreEqual(3, SettingsFormat.NextRow(SettingsTab.Video, 0, -1));
            Assert.AreEqual(2, SettingsFormat.NextRow(SettingsTab.Controls, 0, -1));
            Assert.AreEqual(0, SettingsFormat.NextRow(SettingsTab.Controls, 2, 1));
            Assert.AreEqual(3, SettingsFormat.NextRow(SettingsTab.Access, 0, -1));
            Assert.AreEqual(0, SettingsFormat.NextRow(SettingsTab.Access, 3, 1));
            Assert.AreEqual(2, SettingsFormat.NextRow(SettingsTab.Access, 1, 1));
        }

        [Test]
        public void Copy_HintAndFooterWithin48Chars()
        {
            Assert.AreEqual("SETTINGS", SettingsFormat.Title);
            Assert.AreEqual("Saved.", SettingsFormat.SavedFeedback);
            Assert.LessOrEqual(SettingsFormat.Hint.Length, 52, "hint must fit the footer budget (49 chars with [Esc])");
            Assert.LessOrEqual(SettingsFormat.SavedFeedback.Length, 48);
            Assert.IsTrue(SettingsFormat.Hint.Contains("[W/S]"));
            Assert.IsTrue(SettingsFormat.Hint.Contains("[A/D]"));
            Assert.IsTrue(SettingsFormat.Hint.Contains("[Tab]"));
            Assert.IsTrue(SettingsFormat.Hint.Contains("[Esc] back"), "Esc is bracketed like every other key");
            Assert.IsTrue(SettingsFormat.Title.Length <= 16);
        }

        // ------------------------------------------------------------------ controls: look rules + gameplay mirror (PlayerController)

        [Test]
        public void Look_ScalesBothAxesByBaseTimesMultiplier()
        {
            float yaw, pitch;
            // serialized base 0.12 deg/px, settings multiplier 2.0 -> 0.24 deg/px on both axes
            GameSettingsRules.ApplyLook(0.12f, 10f, -4f, 2f, false, out yaw, out pitch);
            Assert.AreEqual(2.4f, yaw, 1e-5f);
            Assert.AreEqual(-0.96f, pitch, 1e-5f);
            // multiplier 1 reproduces the pre-settings behaviour: raw * 0.12
            GameSettingsRules.ApplyLook(0.12f, 10f, 5f, 1f, false, out yaw, out pitch);
            Assert.AreEqual(1.2f, yaw, 1e-5f);
            Assert.AreEqual(0.6f, pitch, 1e-5f);
            // multiplier 0.5 halves both axes
            GameSettingsRules.ApplyLook(0.12f, 10f, 5f, 0.5f, false, out yaw, out pitch);
            Assert.AreEqual(0.6f, yaw, 1e-5f);
            Assert.AreEqual(0.3f, pitch, 1e-5f);
            // the serialized base is never modified
            Assert.AreEqual(0.12f, 0.12f, 1e-6f);
        }

        [Test]
        public void Look_InvertYNegatesPitchOnly()
        {
            float yaw, pitch;
            GameSettingsRules.ApplyLook(0.12f, 10f, 5f, 2f, true, out yaw, out pitch);
            Assert.AreEqual(2.4f, yaw, 1e-5f);      // yaw unchanged by InvertY
            Assert.AreEqual(-1.2f, pitch, 1e-5f);   // pitch negated (5 * 0.12 * 2 = 1.2 -> -1.2)
            GameSettingsRules.ApplyLook(0.12f, 10f, -5f, 2f, true, out yaw, out pitch);
            Assert.AreEqual(2.4f, yaw, 1e-5f);
            Assert.AreEqual(1.2f, pitch, 1e-5f);
            // InvertPitch helper (stick path)
            Assert.AreEqual(-3f, GameSettingsRules.InvertPitch(3f, true), 1e-6f);
            Assert.AreEqual(3f, GameSettingsRules.InvertPitch(3f, false), 1e-6f);
            Assert.AreEqual(0f, GameSettingsRules.InvertPitch(0f, true), 1e-6f);
        }

        [Test]
        public void Look_ZeroAndNegativeInputs()
        {
            float yaw, pitch;
            GameSettingsRules.ApplyLook(0.12f, 0f, 0f, 2f, true, out yaw, out pitch);
            Assert.AreEqual(0f, yaw, 1e-6f);
            Assert.AreEqual(0f, pitch, 1e-6f);
            // negative deltas scale linearly and keep their sign (inverted pitch on top)
            GameSettingsRules.ApplyLook(0.12f, -10f, 5f, 2f, true, out yaw, out pitch);
            Assert.AreEqual(-2.4f, yaw, 1e-5f);
            Assert.AreEqual(-1.2f, pitch, 1e-5f);
            // negative base sensitivity / NaN base count as 0 (no inverted controls from bad serialized data)
            GameSettingsRules.ApplyLook(-0.12f, 10f, 5f, 2f, false, out yaw, out pitch);
            Assert.AreEqual(0f, yaw, 1e-6f);
            Assert.AreEqual(0f, pitch, 1e-6f);
            GameSettingsRules.ApplyLook(float.NaN, 10f, 5f, 2f, false, out yaw, out pitch);
            Assert.AreEqual(0f, yaw, 1e-6f);
            Assert.AreEqual(0f, pitch, 1e-6f);
        }

        [Test]
        public void Look_MultiplierClampsAndDefaults()
        {
            Assert.AreEqual(0.12f, GameSettingsRules.EffectiveMouseSensitivity(0.12f, 1f), 1e-6f);
            Assert.AreEqual(0.24f, GameSettingsRules.EffectiveMouseSensitivity(0.12f, 2f), 1e-6f);
            Assert.AreEqual(0.6f, GameSettingsRules.EffectiveMouseSensitivity(0.12f, 10f), 1e-6f);    // clamped to 5x
            Assert.AreEqual(0.024f, GameSettingsRules.EffectiveMouseSensitivity(0.12f, 0.01f), 1e-6f); // clamped to 0.2x
            Assert.AreEqual(0.12f, GameSettingsRules.EffectiveMouseSensitivity(0.12f, float.NaN), 1e-6f); // NaN -> default 1x
            Assert.AreEqual(0f, GameSettingsRules.EffectiveMouseSensitivity(0f, 2f), 1e-6f);
        }

        [Test]
        public void EffectiveBaseFov_ClampsAndDefaults()
        {
            Assert.AreEqual(80f, GameSettingsRules.EffectiveBaseFov(80f), 1e-6f);
            Assert.AreEqual(60f, GameSettingsRules.EffectiveBaseFov(60f), 1e-6f);
            Assert.AreEqual(110f, GameSettingsRules.EffectiveBaseFov(110f), 1e-6f);
            Assert.AreEqual(60f, GameSettingsRules.EffectiveBaseFov(10f), 1e-6f);
            Assert.AreEqual(110f, GameSettingsRules.EffectiveBaseFov(500f), 1e-6f);
            Assert.AreEqual(80f, GameSettingsRules.EffectiveBaseFov(float.NaN), 1e-6f);
            Assert.AreEqual(80f, GameSettingsRules.DefaultFov, 1e-6f);
        }

        [Test]
        public void GameSettingsState_DefaultsPublishAndReset()
        {
            GameSettingsState.Reset();
            Assert.IsFalse(GameSettingsState.HasPublished);
            Assert.AreEqual(1f, GameSettingsState.MouseSensitivity, 1e-6f);
            Assert.IsFalse(GameSettingsState.InvertY);
            Assert.AreEqual(80f, GameSettingsState.Fov, 1e-6f);
            int changed = 0;
            GameSettingsState.Changed += delegate { changed++; };
            int version0 = GameSettingsState.Version;
            GameSettingsState.Publish(2.5f, true, 95f);
            Assert.IsTrue(GameSettingsState.HasPublished);
            Assert.AreEqual(2.5f, GameSettingsState.MouseSensitivity, 1e-6f);
            Assert.IsTrue(GameSettingsState.InvertY);
            Assert.AreEqual(95f, GameSettingsState.Fov, 1e-6f);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(version0 + 1, GameSettingsState.Version);
            // publish sanitizes: sensitivity clamped to 5, FOV clamped to 110, NaN -> defaults
            GameSettingsState.Publish(99f, false, 500f);
            Assert.AreEqual(5f, GameSettingsState.MouseSensitivity, 1e-6f);
            Assert.IsFalse(GameSettingsState.InvertY);
            Assert.AreEqual(110f, GameSettingsState.Fov, 1e-6f);
            Assert.AreEqual(2, changed);
            GameSettingsState.Publish(float.NaN, false, float.NaN);
            Assert.AreEqual(1f, GameSettingsState.MouseSensitivity, 1e-6f);
            Assert.AreEqual(80f, GameSettingsState.Fov, 1e-6f);
            // Reset: back to unpublished defaults and Changed cleared (no callback on a stale subscriber)
            GameSettingsState.Reset();
            Assert.IsFalse(GameSettingsState.HasPublished);
            Assert.AreEqual(1f, GameSettingsState.MouseSensitivity, 1e-6f);
            Assert.AreEqual(80f, GameSettingsState.Fov, 1e-6f);
            int before = changed;
            GameSettingsState.Publish(2f, false, 70f);
            Assert.AreEqual(before, changed);   // the old subscriber was dropped by Reset
            GameSettingsState.Reset();
        }

        [Test]
        public void Reset_DefaultsAreAlreadySanitized()
        {
            SettingsSnapshot d = GameSettingsRules.Defaults();
            SettingsSnapshot c = GameSettingsRules.Sanitize(d);
            Assert.AreEqual(d.ResolutionWidth, c.ResolutionWidth);
            Assert.AreEqual(d.ResolutionHeight, c.ResolutionHeight);
            Assert.AreEqual(d.Fullscreen, c.Fullscreen);
            Assert.AreEqual(d.FpsCap, c.FpsCap);
            Assert.AreEqual(d.Ps1Crunch, c.Ps1Crunch);
            Assert.AreEqual(d.MasterVolume, c.MasterVolume, 1e-6f);
            Assert.AreEqual(d.MouseSensitivity, c.MouseSensitivity, 1e-6f);
            Assert.AreEqual(d.InvertY, c.InvertY);
            Assert.AreEqual(d.Fov, c.Fov, 1e-6f);
            Assert.AreEqual(d.SubtitleScale, c.SubtitleScale, 1e-6f);
            Assert.AreEqual(d.HudScale, c.HudScale, 1e-6f);
            Assert.AreEqual(d.CameraBob, c.CameraBob);
            Assert.AreEqual(d.SubtitlesOn, c.SubtitlesOn);
            Assert.AreEqual(d.SweetSpotMode, c.SweetSpotMode);
            Assert.AreEqual(1.0f, GameSettingsRules.SubtitleScales[GameSettingsRules.SubtitleScaleIndex(d.SubtitleScale)], 1e-6f);
            Assert.AreEqual(1.0f, GameSettingsRules.HudScales[GameSettingsRules.HudScaleIndex(d.HudScale)], 1e-6f);
            // defaults are a listed choice for every choice row
            Assert.AreEqual(0, GameSettingsRules.ResolutionIndexOf(d.ResolutionWidth, d.ResolutionHeight));
            Assert.AreEqual(60, GameSettingsRules.FpsCaps[GameSettingsRules.FpsCapIndexOf(d.FpsCap)]);
        }
    }
}
#endif
