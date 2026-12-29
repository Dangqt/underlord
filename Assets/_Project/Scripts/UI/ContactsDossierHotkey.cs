using UnityEngine;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.UI
{
    /// <summary>
    /// [O] opens the Contacts &amp; Web Dossier while no UI screen blocks world input
    /// (UIScreenRules.WorldInputBlocked false), a ContactsDossierUI instance exists on the HUD
    /// canvas and a GameManager run is active (same pattern as StaffClipboardHotkey). Legacy
    /// Input only (compiled out without ENABLE_LEGACY_INPUT_MANAGER).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Contacts Dossier Hotkey")]
    public sealed class ContactsDossierHotkey : MonoBehaviour
    {
        [Tooltip("Key that opens the Contacts dossier while the world is live and a run is active (default O).")]
        [SerializeField] private KeyCode openKey = KeyCode.O;

        public KeyCode OpenKey { get { return openKey; } }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!Input.GetKeyDown(openKey)) return;
            if (UIScreenRules.WorldInputBlocked) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            ContactsDossierUI.OpenIfAvailable();
#endif
        }
    }
}
