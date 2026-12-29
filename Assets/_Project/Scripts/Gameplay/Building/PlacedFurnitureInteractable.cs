using System;
using System.Collections.Generic;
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
                    string containerSite = SiteId == FurnitureCatalog.MotelRoomSiteId ? "" : SiteId;
                    CoreResult cr = gm.TryCreateContainer(ContainerKinds.Rack, gm.State.player.currentCityId ?? "", containerSite, out string createdId, def.ContainerSlots > 0 ? def.ContainerSlots : 4);
                    if (cr.success && !string.IsNullOrEmpty(createdId))
                    {
                        ContainerId = createdId;
                        PersistContainerId(gm, createdId);
                    }
                }
                if (!string.IsNullOrEmpty(ContainerId)) TryOpenContainerScreen(ContainerId);
                return;
            }

            if (TryOpenCraftingWorkbench(ResolveProductId(def)))
                return;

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

        private void PersistContainerId(GameManager gm, string containerId)
        {
            if (gm == null || gm.State == null || string.IsNullOrEmpty(InstanceId)) return;
            List<PlacedFurniture> list = gm.GetPlacedFurnitureList(SiteId);
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                PlacedFurniture pf = list[i];
                if (pf != null && string.Equals(pf.instanceId, InstanceId, StringComparison.Ordinal))
                {
                    pf.containerId = containerId;
                    return;
                }
            }
        }

        private static bool TryOpenCraftingWorkbench(string productId)
        {
            if (!Application.isPlaying) return false;
            try
            {
                MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return false;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.ScheduleCraftingWorkbench") continue;
                    MethodInfo open = mb.GetType().GetMethod("OpenForProduct", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                    if (open == null) continue;
                    object result = open.Invoke(mb, new object[] { productId ?? "" });
                    if (result is bool && (bool)result) return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static void TryOpenContainerScreen(string containerId)
        {
            try
            {
                MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.ContainerScreenUI") continue;
                    MethodInfo open = mb.GetType().GetMethod("OpenForContainer", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                    if (open != null)
                    {
                        open.Invoke(mb, new object[] { containerId });
                        return;
                    }
                }
            }
            catch (Exception)
            {
                // Ignore if ContainerScreenUI is unavailable in headless/test contexts.
            }
        }
    }
}
