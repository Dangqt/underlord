using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Wave D (v9) — a world-bound container (no teleporting global stash). Saved in
    /// PlayerProgress.containers (flat list, string ids only):
    ///   id        "container_01", "container_02", ...
    ///   kind      ContainerKinds.Rack / Safe / Trunk / Dealer / Pallet ("hotbar" and "crate" are
    ///             virtual legacy views and are never stored here)
    ///   cityId    CityData.id the container sits in
    ///   siteId    optional business site id (rack / safe on a property; "" = loose / vehicle)
    ///   ownerId   OwnerIds.Player or another owner id
    ///   maxSlots  slots (BalanceConfig containerSlots* by kind: rack small/medium/large 6/12/20,
    ///             safe 8, trunk 16, dealer pouch 5, pallet 20)
    ///   stacks    List&lt;ItemStack&gt; (one stack per slot; strict keys, per-slot pack limit
    ///             BalanceConfig.itemStackLimit 20 via ContainerRules)
    /// </summary>
    [Serializable]
    public class ContainerState
    {
        public string id = "";
        public string kind = "";
        public string cityId = "";
        public string siteId = "";
        public string ownerId = "";
        public int maxSlots = 0;
        public List<ItemStack> stacks = new List<ItemStack>();
    }

    /// <summary>Wave D — container kind ids (generic words). Hotbar and crate are legacy views on
    /// PlayerProgress.bottles / CityState.crate and are not created as ContainerState entries.</summary>
    public static class ContainerKinds
    {
        public const string Hotbar = "hotbar";
        public const string Crate = "crate";
        public const string Rack = "rack";
        public const string Safe = "safe";
        public const string Trunk = "trunk";
        public const string Dealer = "dealer";
        public const string Pallet = "pallet";

        public static bool IsKnown(string kind)
        {
            return kind == Hotbar || kind == Crate || kind == Rack || kind == Safe || kind == Trunk || kind == Dealer || kind == Pallet;
        }

        /// <summary>True for the kinds stored in PlayerProgress.containers (rack / safe / trunk / dealer / pallet).</summary>
        public static bool IsStored(string kind)
        {
            return kind == Rack || kind == Safe || kind == Trunk || kind == Dealer || kind == Pallet;
        }
    }
}
