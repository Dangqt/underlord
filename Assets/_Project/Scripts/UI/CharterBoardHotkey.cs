using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// [J] opens the Charter &amp; Evidence Board while no UI screen blocks world input
    /// (UIScreenRules.WorldInputBlocked false), a CharterBoardUI instance exists on the HUD canvas
    /// and a GameManager run is active (same pattern as StaffClipboardHotkey). Legacy Input only
    /// (compiled out without ENABLE_LEGACY_INPUT_MANAGER).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Charter Board Hotkey")]
    public sealed class CharterBoardHotkey : MonoBehaviour
    {
        [Tooltip("Key that opens the Charter board while the world is live and a run is active (default J).")]
        [SerializeField] private KeyCode openKey = KeyCode.J;

        public KeyCode OpenKey { get { return openKey; } }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!Input.GetKeyDown(openKey)) return;
            if (UIScreenRules.WorldInputBlocked) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            CharterBoardUI.OpenIfAvailable();
#endif
        }
    }
}
