using System;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Interactable attached to grid-placed Storage furniture (shelves, lockers, crate racks) and
    /// Scheme Tools (grow pots, grow tents, chemistry stations, brick presses). Storage opens the
    /// real ContainerScreenUI bound to the furniture's persisted ContainerState.id; scheme tools
    /// brew/grow/produce batches directly into carried inventory.
    /// </summary>
    public sealed class PlacedFurnitureInteractable : MonoBehaviour, IInteractable
    {
        public string SiteId { get; private set; } = "";
        public string InstanceId { get; private set; } = "";
        public string FurnitureId { get; private set; } = "";
        public string ContainerId { get; private set; } = "";

        private long _readyTick;
        private bool _batchActive;

        public void Configure(string siteId, PlacedFurniture placed)
        {
            SiteId = siteId ?? "";
            InstanceId = placed != null ? (placed.instanceId ?? "") : "";
            FurnitureId = placed != null ? (placed.furnitureId ?? "") : "";
            ContainerId = placed != null ? (placed.containerId ?? "") : "";
        }

        public string GetPromptText()
        {
            FurnitureItemDef def = FurnitureCatalog.Find(FurnitureId);
            if (def == null) return "";
            if (def.FunctionKind == FurnitureFunctionKind.Storage)
                return "Open " + def.DisplayName;
            GameManager gm = GameManager.Instance;
            long now = gm != null && gm.State != null ? gm.State.tickIndex : 0L;
            if (_batchActive)
            {
                if (now >= _readyTick) return "Harvest " + def.DisplayName;
                long left = _readyTick - now;
                return def.DisplayName + " — ready in " + left + "h";
            }
            return "Use " + def.DisplayName;
        }

        public void Interact()
        {
            FurnitureItemDef def = FurnitureCatalog.Find(FurnitureId);
            if (def == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;

            if (def.FunctionKind == FurnitureFunctionKind.Storage)
            {
                if (string.IsNullOrEmpty(ContainerId))
                {
                    CoreResult cr = gm.TryCreateContainer(ContainerKinds.Rack, gm.State.player.currentCityId ?? "", SiteId, out string createdId, def.ContainerSlots > 0 ? def.ContainerSlots : 4);
                    if (cr.success && !string.IsNullOrEmpty(createdId))
                    {
                        ContainerId = createdId;
                    }
                }
                if (!string.IsNullOrEmpty(ContainerId)) TryOpenContainerScreen(ContainerId);
                return;
            }

            long now = gm.State.tickIndex;
            if (!_batchActive)
            {
                _batchActive = true;
                _readyTick = now + (def.FunctionKind == FurnitureFunctionKind.GrowPot ? 2L : 1L);
                GameEvents.RaiseInteractionPrompt(def.DisplayName + " started — ready in " + (_readyTick - now) + "h");
                return;
            }

            if (now < _readyTick)
            {
                GameEvents.RaiseInteractionPrompt(def.DisplayName + " still working (" + (_readyTick - now) + "h left)");
                return;
            }

            string prodId = ResolveProductId(def);
            int yieldCount = def.FootprintW * def.FootprintD >= 4 ? 3 : 1;
            int addedCount = 0;
            for (int i = 0; i < yieldCount; i++)
            {
                CoreResult res = gm.AddBottle(prodId, 1.0f);
                if (res.success) addedCount++;
                else break;
            }
            if (addedCount > 0)
            {
                _batchActive = false;
                GameEvents.RaiseInteractionPrompt("Collected " + addedCount + "x " + prodId + " from " + def.DisplayName);
            }
            else
            {
                GameEvents.RaiseInteractionPrompt("Inventory full — store bottles in a shelf or locker first.");
            }
        }

        private static string ResolveProductId(FurnitureItemDef def)
        {
            if (def == null) return "bourbon";
            if (!string.IsNullOrEmpty(def.ProductionProductId)) return def.ProductionProductId;
            if (def.FunctionKind == FurnitureFunctionKind.GrowPot) return "herb";
            if (def.Id == "chem_station") return "elixir";
            if (def.Id == "brick_press") return "blocks";
            return "bourbon";
        }

        private static void TryOpenContainerScreen(string containerId)
        {
            try
            {
                Type uiType = Type.GetType("Underlord.UI.ContainerScreenUI, UL.UI");
                if (uiType == null) uiType = Type.GetType("Underlord.UI.ContainerScreenUI");
                if (uiType == null) return;
                UnityEngine.Object found = UnityEngine.Object.FindAnyObjectByType(uiType, FindObjectsInactive.Include);
                if (found == null) return;
                MethodInfo open = uiType.GetMethod("Open", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                if (open != null) open.Invoke(found, new object[] { containerId });
            }
            catch (Exception)
            {
                // Ignore if ContainerScreenUI is unavailable in headless/test contexts.
            }
        }
    }
}
