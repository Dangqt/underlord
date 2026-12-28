using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Thin, read-only runtime facade over Core's economy (T-030). No economy rules live here:
    /// prices, sales, XP, the dirty-cash cap, laundering, Darlene's crate production, tribute and
    /// the bottle inventory are all Core (GameManager / MixCalculator / EconomySim / TributeRules)
    /// and already announce themselves on GameEvents. EconomySystem only keeps the latest values
    /// from those events so HUD/AI can query one scene reference, and answers two live
    /// read-only questions from state:
    ///
    ///   event mirrors:  OnCashChanged -> CleanCash, DirtyCash
    ///                   OnBottlesChanged -> CarriedBottles, CrateBottlesTotal
    ///                   OnTributeDue -> LastTributeDueQuota
    ///                   OnDayRolled -> LastDayRolled
    ///                   OnStateReplaced -> reset mirrors, re-read state
    ///                   salePoint.Sold (optional) -> LastSalePrice
    ///   live queries:   DirtyCapReached (dirtyCash >= Config.dirtyCap while no laundering front
    ///                   is owned, via GameManager.DirtyCashCap() which returns -1 when unlimited)
    ///                   CrateBottlesCurrentCity (GameManager.CrateBottleCount(currentCityId))
    ///
    /// It never mutates WorldState. Wire it on the CoreHost / root object; every member is
    /// null-safe (no GameManager or no State -> zeros / false).
    /// </summary>
    public sealed class EconomySystem : MonoBehaviour
    {
        [Tooltip("Optional SalePoint to mirror the last sale price from (subscribes to Sold).")]
        [SerializeField] private SalePoint salePoint;

        /// <summary>Last clean cash reported by OnCashChanged (seeded on enable / state replaced).</summary>
        public int CleanCash { get; private set; }

        /// <summary>Last dirty cash reported by OnCashChanged (seeded on enable / state replaced).</summary>
        public int DirtyCash { get; private set; }

        /// <summary>Bottles the player is carrying, from OnBottlesChanged (seeded on enable / state replaced).</summary>
        public int CarriedBottles { get; private set; }

        /// <summary>Bottles across every city's back-room crate, from OnBottlesChanged (seeded on enable / state replaced).</summary>
        public int CrateBottlesTotal { get; private set; }

        /// <summary>Quota from the last OnTributeDue (tick 166 and weekly; 0 after NewGame/LoadGame until the next due tick).</summary>
        public int LastTributeDueQuota { get; private set; }

        /// <summary>Day number from the last OnDayRolled (0 after NewGame/LoadGame until the next midnight).</summary>
        public int LastDayRolled { get; private set; }

        /// <summary>Price of the last successful SalePoint sale (0 before any sale / after state replaced).</summary>
        public int LastSalePrice { get; private set; }

        /// <summary>
        /// True when dirty cash has reached the cap currently in force (Config.dirtyCap while
        /// no laundering front is owned). False once a laundering front lifts the cap
        /// (GameManager.DirtyCashCap() returns -1). Live read of Core state.
        /// </summary>
        public bool DirtyCapReached
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.State == null || manager.State.player == null) return false;
                int cap = manager.DirtyCashCap(); // Config.dirtyCap, or -1 when unlimited
                if (cap < 0) return false;
                return manager.State.player.dirtyCash >= cap;
            }
        }

        /// <summary>Bottles in the back-room crate of the player's current city. Live read of Core state.</summary>
        public int CrateBottlesCurrentCity
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.State == null || manager.State.player == null) return 0;
                return manager.CrateBottleCount(manager.State.player.currentCityId ?? "");
            }
        }

        private SalePoint _subscribedSalePoint;

        private void OnEnable()
        {
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnTributeDue += HandleTributeDue;
            GameEvents.OnDayRolled += HandleDayRolled;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            SyncSalePointSubscription();
            SeedFromState();
        }

        private void OnDisable()
        {
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnTributeDue -= HandleTributeDue;
            GameEvents.OnDayRolled -= HandleDayRolled;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            UnsubscribeSalePoint();
        }

        private void Update()
        {
            // Picks up a SalePoint assigned/swapped after OnEnable (cheap reference compare).
            SyncSalePointSubscription();
        }

        // ------------------------------------------------------------------ GameEvents handlers

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            CleanCash = cleanCash;
            DirtyCash = dirtyCash;
        }

        private void HandleBottlesChanged(int carriedBottles, int crateBottles)
        {
            CarriedBottles = carriedBottles;
            CrateBottlesTotal = crateBottles;
        }

        private void HandleTributeDue(int quota)
        {
            LastTributeDueQuota = quota;
        }

        private void HandleDayRolled(int newDayNumber)
        {
            LastDayRolled = newDayNumber;
        }

        private void HandleStateReplaced()
        {
            LastTributeDueQuota = 0;
            LastDayRolled = 0;
            LastSalePrice = 0;
            SeedFromState();
        }

        private void SeedFromState()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                CleanCash = 0;
                DirtyCash = 0;
                CarriedBottles = 0;
                CrateBottlesTotal = 0;
                return;
            }
            CleanCash = manager.State.player.cleanCash;
            DirtyCash = manager.State.player.dirtyCash;
            CarriedBottles = manager.BottleCount;
            CrateBottlesTotal = TotalCrateBottles(manager);
        }

        private static int TotalCrateBottles(GameManager manager)
        {
            if (manager == null || manager.State == null) return 0;
            List<CityState> cities = manager.State.cities;
            if (cities == null) return 0;
            int total = 0;
            for (int i = 0; i < cities.Count; i++)
            {
                CityState city = cities[i];
                if (city != null) total += manager.CrateBottleCount(city.cityId);
            }
            return total;
        }

        // ------------------------------------------------------------------ optional SalePoint mirror

        private void SyncSalePointSubscription()
        {
            SalePoint wanted = salePoint != null ? salePoint : null;
            if (ReferenceEquals(_subscribedSalePoint, wanted)) return;
            UnsubscribeSalePoint();
            if (wanted == null) return;
            wanted.Sold += HandleSold;
            _subscribedSalePoint = wanted;
        }

        private void UnsubscribeSalePoint()
        {
            SalePoint subscribed = _subscribedSalePoint;
            _subscribedSalePoint = null;
            if (ReferenceEquals(subscribed, null)) return;
            if (subscribed == null) return; // destroyed Unity object: its events went with it
            subscribed.Sold -= HandleSold;
        }

        private void HandleSold(SaleResult sale)
        {
            if (sale != null && sale.success) LastSalePrice = sale.price;
        }
    }
}
