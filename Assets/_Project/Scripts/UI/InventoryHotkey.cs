using Underlord.Core;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// [I] entry point for the Inventory screen ("DUFFEL BAG"). Own file because a MonoBehaviour
    /// that main wires in a scene must live in the file named after the class (InventoryUI.cs
    /// holds only InventoryUI; SceneWiringBuilder: Add&lt;InventoryUI&gt;(hud, ctx);
    /// Add&lt;InventoryHotkey&gt;(hud, ctx) on HUD_Canvas).
    ///
    /// One serialized tunable: toggleKey (KeyCode.I default; legacy Input under
    /// #if ENABLE_LEGACY_INPUT_MANAGER — the Input System map is not routed, same known gap as the
    /// other *Hotkey components).
    ///
    /// Key ownership (Ada audit rule): [I] toggles the inventory only when
    ///   - the inventory is open and it is the top screen (UIScreenStack.IsTop — closes it), or
    ///   - nothing else is on screen (UIScreenStack.CurrentLayer == UILayer.WorldHud) — opens it
    ///     when there is an active game and an InventoryUI exists in the scene.
    /// Any other open screen (pause, phone, map, vendor, reading, ...) keeps its keys; the key
    /// press is ignored and never toggles the inventory behind another panel. ClosedThisFrame
    /// guards the frame another screen closed with the same press.
    ///
    /// Keys already taken elsewhere (not reused): [E] interact, [Tab] phone, [M] map, [R] war
    /// room, [J] charter, [O] contacts, [K] clipboard, [V] reading, [C] crew, [Esc] pause.
    /// [I] was unused.
    ///
    /// Read-outs: ToggleKey. Public method for tests / input glue: TryToggle() -> true when it
    /// opened or closed the inventory.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Inventory Hotkey")]
    public sealed class InventoryHotkey : MonoBehaviour
    {
        [Tooltip("Legacy Input key that toggles the Inventory screen (default I: inventory).")]
        [SerializeField] private KeyCode toggleKey = KeyCode.I;

        /// <summary>Key that toggles the inventory (default I).</summary>
        public KeyCode ToggleKey { get { return toggleKey; } }

        // ------------------------------------------------------------------ legacy input

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(toggleKey) && !UIScreenStack.ClosedThisFrame) TryToggle();
#endif
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// [I]: closes the inventory when it is open and top of the stack; otherwise opens it
        /// when nothing else is on screen (CurrentLayer == WorldHud) and an active game exists.
        /// Returns true when it opened or closed the inventory.
        /// </summary>
        public bool TryToggle()
        {
            InventoryUI open = InventoryUI.Instance;
            if (open != null && open.IsVisible)
            {
                if (!UIScreenStack.IsTop(open)) return false;
                open.Close();
                return true;
            }
            if (UIScreenStack.CurrentLayer != UILayer.WorldHud) return false;
            InventoryUI ui = InventoryUI.OpenIfAvailable();
            return ui != null;
        }
    }
}
