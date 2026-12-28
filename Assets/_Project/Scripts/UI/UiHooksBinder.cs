using System;
using Underlord.Core;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// Runtime UI hooks binder (Phase 1): connects the static hooks of the title menu and the
    /// pause menu to the Settings and Save/Load screens. Zero serialized fields — main adds one
    /// UiHooksBinder to HUD_Canvas (SceneWiringBuilder.Add&lt;UiHooksBinder&gt;(hud)); nothing else
    /// is required, and it is safe to add twice (hooks are plain static assignments, the last
    /// Wire() wins and each binder only clears the delegates that are still its own).
    ///
    /// Wires (OnEnable / Start, and every Wire()):
    ///   PauseMenuUI.SettingsHandler  = HandleSettings   (SettingsUI.Open() via Instance or FindAnyObjectByType)
    ///   PauseMenuUI.LoadHandler      = HandleLoad       (SaveLoadUI.OpenLoad() != null)
    ///   TitleScreenUI.SettingsHandler = HandleSettings
    ///   TitleScreenUI.LoadHandler     = HandleLoad
    ///   TitleScreenUI.ContinueHandler = HandleContinue  (Slots.LatestSlot/legacy "save" -> gm.LoadGame(slot) -> dismiss title)
    ///   TitleScreenUI.CreditsHandler  = HandleCredits   (CreditsUI.OpenIfAvailable() != null)
    /// Unwire (OnDisable / OnDestroy) clears a hook only when it is still this binder's delegate.
    ///
    /// The handlers resolve their targets without relying on a static Instance: SettingsUI is
    /// looked up through SettingsUI.Instance and then FindAnyObjectByType (Unity 6: FindFirstObjectByType
    /// is deprecated); SaveLoadUI.OpenLoad()
    /// itself finds or creates the screen. No panels besides the binder's own callbacks are touched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiHooksBinder : MonoBehaviour
    {
        private Func<bool> _settingsHook;
        private Func<bool> _loadHook;
        private Func<bool> _continueHook;
        private Func<bool> _creditsHook;
        private bool _wired;

        /// <summary>True while this binder's delegates are installed on the hooks.</summary>
        public bool Wired { get { return _wired; } }

        private void OnEnable()
        {
            Wire();
        }

        private void Start()
        {
            Wire();
        }

        private void OnDisable()
        {
            Unwire();
        }

        private void OnDestroy()
        {
            Unwire();
        }

        /// <summary>Installs the binder's delegates on PauseMenuUI / TitleScreenUI hooks (idempotent).</summary>
        public void Wire()
        {
            if (_settingsHook == null) _settingsHook = HandleSettings;
            if (_loadHook == null) _loadHook = HandleLoad;
            if (_continueHook == null) _continueHook = HandleContinue;
            if (_creditsHook == null) _creditsHook = HandleCredits;
            PauseMenuUI.SettingsHandler = _settingsHook;
            PauseMenuUI.LoadHandler = _loadHook;
            TitleScreenUI.SettingsHandler = _settingsHook;
            TitleScreenUI.LoadHandler = _loadHook;
            TitleScreenUI.ContinueHandler = _continueHook;
            TitleScreenUI.CreditsHandler = _creditsHook;
            _wired = true;
        }

        /// <summary>Clears the hooks this binder installed (only where the delegate is still ours).</summary>
        public void Unwire()
        {
            if (!_wired) return;
            if (_settingsHook != null && ReferenceEquals(PauseMenuUI.SettingsHandler, _settingsHook)) PauseMenuUI.SettingsHandler = null;
            if (_loadHook != null && ReferenceEquals(PauseMenuUI.LoadHandler, _loadHook)) PauseMenuUI.LoadHandler = null;
            if (_settingsHook != null && ReferenceEquals(TitleScreenUI.SettingsHandler, _settingsHook)) TitleScreenUI.SettingsHandler = null;
            if (_loadHook != null && ReferenceEquals(TitleScreenUI.LoadHandler, _loadHook)) TitleScreenUI.LoadHandler = null;
            if (_continueHook != null && ReferenceEquals(TitleScreenUI.ContinueHandler, _continueHook)) TitleScreenUI.ContinueHandler = null;
            if (_creditsHook != null && ReferenceEquals(TitleScreenUI.CreditsHandler, _creditsHook)) TitleScreenUI.CreditsHandler = null;
            _wired = false;
        }

        // ------------------------------------------------------------------ handlers (static, also callable from tests)

        /// <summary>Opens the credits: CreditsUI.OpenIfAvailable() != null (TitleScreenUI.CreditsHandler, [C] on the title).</summary>
        public static bool HandleCredits()
        {
            try { return CreditsUI.OpenIfAvailable() != null; }
            catch (Exception) { return false; }
        }

        /// <summary>Opens the Settings modal: SettingsUI.Instance, else the first SettingsUI in the scene; false when none.</summary>
        public static bool HandleSettings()
        {
            SettingsUI ui = SettingsUI.Instance;
            if (ui == null) ui = FindAnyObjectByType<SettingsUI>(FindObjectsInactive.Include);
            if (ui == null) return false;
            return ui.Open();
        }

        /// <summary>Opens the Save/Load screen in Load mode; true when it opened.</summary>
        public static bool HandleLoad()
        {
            return SaveLoadUI.OpenLoad() != null;
        }

        /// <summary>Continue: newest save (Slots.LatestSlot, else the legacy "save" slot) -> gm.LoadGame(slot) -> dismiss the title.</summary>
        public static bool HandleContinue()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            string slot = "";
            if (gm.Slots != null) slot = gm.Slots.LatestSlot();
            else if (gm.SaveSystem != null && gm.SaveSystem.HasSave()) slot = SaveSystem.DefaultSlot;
            if (string.IsNullOrEmpty(slot)) return false;
            SaveLoadResult result = null;
            try { result = gm.LoadGame(slot); }
            catch (Exception) { result = null; }
            if (result == null || !result.success || result.state == null) return false;
            TitleScreenUI[] titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            for (int i = 0; i < titles.Length; i++)
            {
                if (titles[i] != null && titles[i].IsShown) titles[i].Dismiss();
            }
            return true;
        }
    }
}
