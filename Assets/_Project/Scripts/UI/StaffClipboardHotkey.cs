using UnityEngine;
using Underlord.UI;

namespace Underlord.UI
{
    /// <summary>
    /// [K] opens the Property &amp; Handler Clipboard while no UI screen blocks world input
    /// (UIScreenRules.WorldInputBlocked false), a StaffClipboardUI instance exists on the HUD canvas and
    /// a GameManager run is active. Legacy Input only (compiled out without ENABLE_LEGACY_INPUT_MANAGER).
    /// </summary>
    public sealed class StaffClipboardHotkey : MonoBehaviour
    {
        [Tooltip("Key that opens the clipboard while the world is live and a run is active.")]
        [SerializeField] private KeyCode openKey = KeyCode.K;

        public KeyCode OpenKey { get { return openKey; } }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!Input.GetKeyDown(openKey)) return;
            if (UIScreenRules.WorldInputBlocked) return;
            StaffClipboardUI.OpenIfAvailable();
#endif
        }
    }
}
