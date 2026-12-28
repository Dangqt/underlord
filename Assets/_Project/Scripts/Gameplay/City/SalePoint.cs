using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>Why the last ServeNext() call did or did not sell a bottle.</summary>
    public enum ServeStatus
    {
        None = 0,
        Served = 1,
        Unaffordable = 2,
        NoCustomer = 3,
        NotReady = 4,
        NoStock = 5,
        NoManager = 6,
        InvalidBatch = 7,
        SaleFailed = 8
    }

    /// <summary>Why a customer was removed from the sale queue.</summary>
    public enum CustomerLeaveReason
    {
        Served = 0,
        Unaffordable = 1,
        SaleFailed = 2,
        Removed = 3
    }

    /// <summary>
    /// The sale counter in front of the Rusty Spur till (anchor `Spur_SaleCounter`,
    /// ashford-greybox.md section 7). It is a scene mediator, not a wallet and not a stock:
    /// it holds no cash, no XP, no WorldState and no bottles of its own. Every bottle comes
    /// from the player's carried Core inventory (GameManager.Bottles, front = first stack in
    /// acquisition order) and every sale goes through GameManager:
    ///
    ///   ServeNext():
    ///     gm.TryTakeBottle(out BottleStock bottle)   - front carried bottle, keeps its recipe
    ///     MixedBatch batch = bottle.ToMixedBatch()   - product + ingredient ids + quality
    ///     MixCalculator.EvaluateAtTick(batch, gm.Config, gm.Catalog, gm.State.tickIndex)
    ///     price <= customer.Budget -> gm.Sell(batch)  (bottle stays sold, dirty cash via Core)
    ///     price >  customer.Budget -> gm.AddBottle(bottle) back, customer walks off (Leave)
    ///     invalid batch / Sell refused -> gm.AddBottle(bottle) back, customer walks off
    ///   No carried bottle -> nothing happens, the customer keeps waiting at the counter.
    ///
    /// Queue: customers register in order (RegisterCustomer). A customer walks to
    /// queueSlots[min(index, last)] and, once it is index 0, steps onto servePoint (or stays on
    /// slot 0 when no servePoint is assigned); then CustomerBrain.ReadyToServe is true and
    /// ServeNext() (or Update() when autoServe is on) presents the front carried bottle.
    /// Every removal from the queue raises CustomerLeft(customer, reason) and re-slots the line.
    ///
    /// Bottle helpers: StockCount = GameManager.BottleCount; PeekBottle() = the bottle ServeNext
    /// will offer next as a MixedBatch; EnqueueBottle(batch) is kept for compatibility only and
    /// simply puts the bottle into the carried inventory via GameManager.AddBottle(batch)
    /// (validated there: unknown product / bad quality / capacity are rejected).
    ///
    /// Inspector wiring: put this component on/next to Spur_SaleCounter, assign queueSlots
    /// (front of line first) and servePoint. No bottle stock is assigned in the scene.
    /// </summary>
    public sealed class SalePoint : MonoBehaviour
    {
        [Header("Wiring (Spur_SaleCounter)")]
        [Tooltip("Queue positions, front of the line first. Extra customers share the last slot.")]
        [SerializeField] private Transform[] queueSlots = new Transform[0];
        [Tooltip("Where the front customer stands to be served. Empty: the front customer is served on queueSlots[0].")]
        [SerializeField] private Transform servePoint;
        [Tooltip("Serve automatically in Update() whenever the front customer is ready and the player carries a bottle.")]
        [SerializeField] private bool autoServe = true;

        private readonly List<CustomerBrain> _queue = new List<CustomerBrain>();

        /// <summary>Raised once per completed sale, after the customer has been told.</summary>
        public event Action<SaleResult> Sold;

        /// <summary>Raised when a customer is removed from the queue (served, declined, sale failed, or removed).</summary>
        public event Action<CustomerBrain, CustomerLeaveReason> CustomerLeft;

        /// <summary>Customers in line, front first (read-only view; do not mutate).</summary>
        public IReadOnlyList<CustomerBrain> Queue { get { return _queue; } }

        public int QueueLength { get { return _queue.Count; } }

        /// <summary>Bottles the player is carrying (GameManager.BottleCount); 0 without a GameManager.</summary>
        public int StockCount
        {
            get
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null) return 0;
                return gm.BottleCount;
            }
        }

        public CustomerBrain FrontCustomer { get { return _queue.Count > 0 ? _queue[0] : null; } }

        /// <summary>Outcome of the most recent ServeNext() call.</summary>
        public ServeStatus LastStatus { get; private set; } = ServeStatus.None;

        /// <summary>True when a servePoint transform is assigned.</summary>
        public bool HasServePoint { get { return servePoint != null; } }

        /// <summary>Auto-serve in Update(). Tests and scripted flows can turn it off and call ServeNext() themselves.</summary>
        public bool AutoServe
        {
            get { return autoServe; }
            set { autoServe = value; }
        }

        /// <summary>World position of the spot the front customer is served on.</summary>
        public Vector3 ServePosition
        {
            get
            {
                if (servePoint != null) return servePoint.position;
                return QueueSlotPosition(0, transform.position);
            }
        }

        /// <summary>Programmatic wiring (spawner / tests); the Inspector fields are what Mika assigns.</summary>
        public void Configure(Transform[] slots, Transform serve, bool autoServeEnabled = true)
        {
            queueSlots = slots ?? new Transform[0];
            servePoint = serve;
            autoServe = autoServeEnabled;
        }

        /// <summary>World position of queue slot `index` (clamped to the last slot). Falls back to servePoint or `fallback`.</summary>
        public Vector3 QueueSlotPosition(int index, Vector3 fallback)
        {
            if (queueSlots != null && queueSlots.Length > 0)
            {
                int i = index < 0 ? 0 : (index >= queueSlots.Length ? queueSlots.Length - 1 : index);
                Transform slot = queueSlots[i];
                if (slot != null) return slot.position;
                return fallback;
            }
            if (servePoint != null) return servePoint.position;
            return fallback;
        }

        /// <summary>Adds a customer to the back of the line and tells it its queue index. False for null / duplicates.</summary>
        public bool RegisterCustomer(CustomerBrain customer)
        {
            if (customer == null) return false;
            if (_queue.Contains(customer)) return false;
            _queue.Add(customer);
            customer.OnQueueAssigned(this, _queue.Count - 1);
            return true;
        }

        /// <summary>Removes a waiting customer without serving it (despawn / cleanup). Re-slots the line.</summary>
        public bool UnregisterCustomer(CustomerBrain customer)
        {
            if (customer == null) return false;
            int index = _queue.IndexOf(customer);
            if (index < 0) return false;
            _queue.RemoveAt(index);
            customer.DetachFromSalePoint();
            ReassignSlots();
            CustomerLeft?.Invoke(customer, CustomerLeaveReason.Removed);
            return true;
        }

        /// <summary>
        /// Compatibility helper: puts a bottle into the player's carried inventory via
        /// GameManager.AddBottle(batch) (Core validates product, quality, ingredients and the
        /// carry cap). Returns true when Core stored it. The sale counter itself needs no
        /// enqueue call - bottles mixed at the still or bought at the store are already in the
        /// carried inventory.
        /// </summary>
        public bool EnqueueBottle(MixedBatch batch)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || batch == null) return false;
            CoreResult result = gm.AddBottle(batch);
            return result.success;
        }

        /// <summary>The bottle ServeNext() will offer next (front carried bottle as a MixedBatch); null when none.</summary>
        public MixedBatch PeekBottle()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) return null;
            IReadOnlyList<BottleStock> bottles = gm.Bottles;
            if (bottles == null) return null;
            for (int i = 0; i < bottles.Count; i++)
            {
                BottleStock stock = bottles[i];
                if (stock != null && stock.count > 0) return stock.ToMixedBatch();
            }
            return null;
        }

        private void Update()
        {
            if (!autoServe) return;
            CustomerBrain front = FrontCustomer;
            if (front != null && front.ReadyToServe) ServeNext();
        }

        /// <summary>
        /// Serves the front customer with the front carried bottle when both are ready.
        /// Returns the SaleResult of GameManager.Sell on a sale; a failed SaleResult (success
        /// false, price set) when the price is above the customer's budget, the batch is invalid
        /// or Sell refused it; null when nothing could be attempted (see LastStatus).
        /// </summary>
        public SaleResult ServeNext()
        {
            PruneQueue();
            if (_queue.Count == 0)
            {
                LastStatus = ServeStatus.NoCustomer;
                return null;
            }

            CustomerBrain customer = _queue[0];
            if (customer == null || !customer.ReadyToServe)
            {
                LastStatus = ServeStatus.NotReady;
                return null;
            }

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null || gm.Catalog == null || gm.State.player == null)
            {
                LastStatus = ServeStatus.NoManager;
                return null;
            }

            // Read-only state access: tick + catalog + config, evaluated by Core's MixCalculator.
            BottleStock bottle;
            if (!gm.TryTakeBottle(out bottle).success || bottle == null)
            {
                LastStatus = ServeStatus.NoStock;
                return null;
            }

            MixedBatch batch = bottle.ToMixedBatch();
            MixResult mix = MixCalculator.EvaluateAtTick(batch, gm.Config, gm.Catalog, gm.State.tickIndex);
            if (!mix.valid)
            {
                // Defensive: Core validates bottles on AddBottle, so only a stale/corrupt save
                // reaches this branch. Try to put the bottle back; drop it if Core refuses.
                PutBottleBack(gm, bottle);
                LastStatus = ServeStatus.InvalidBatch;
                return FailedSale(gm, mix.error, 0, mix.quality, mix.dominantIngredientId, mix.dominantEffectId);
            }

            int price = mix.price;
            int budget = customer.Budget;

            if (!CustomerDecision.CanAfford(price, budget))
            {
                // Price above budget: the bottle returns to the carried inventory, the customer walks off.
                PutBottleBack(gm, bottle);
                DequeueFront(customer);
                LastStatus = ServeStatus.Unaffordable;
                customer.OnSaleDeclined(price);
                CustomerLeft?.Invoke(customer, CustomerLeaveReason.Unaffordable);
                return FailedSale(gm, "price $" + price + " is above budget $" + budget, price, mix.quality, mix.dominantIngredientId, mix.dominantEffectId);
            }

            SaleResult sale = gm.Sell(batch);
            if (sale == null || !sale.success)
            {
                // Core refused the sale: return the bottle, the customer walks off.
                PutBottleBack(gm, bottle);
                DequeueFront(customer);
                LastStatus = ServeStatus.SaleFailed;
                customer.OnSaleDeclined(price);
                CustomerLeft?.Invoke(customer, CustomerLeaveReason.SaleFailed);
                return sale ?? FailedSale(gm, "sale failed", price, mix.quality, mix.dominantIngredientId, mix.dominantEffectId);
            }

            DequeueFront(customer);
            LastStatus = ServeStatus.Served;
            customer.OnSaleCompleted(sale);
            Sold?.Invoke(sale);
            CustomerLeft?.Invoke(customer, CustomerLeaveReason.Served);
            return sale;
        }

        private static void PutBottleBack(GameManager gm, BottleStock bottle)
        {
            if (bottle == null) return;
            CoreResult result = gm.AddBottle(bottle);
            if (!result.success)
            {
                Debug.LogWarning("Underlord: SalePoint could not return a bottle to the carried inventory: " + result.error);
            }
        }

        private static SaleResult FailedSale(GameManager gm, string error, int price, float quality, string dominantIngredientId, string dominantEffectId)
        {
            SaleResult result = new SaleResult();
            result.success = false;
            result.error = error ?? "";
            result.price = price;
            result.paid = 0;
            result.quality = quality;
            result.dominantIngredientId = dominantIngredientId ?? "";
            result.dominantEffectId = dominantEffectId ?? "";
            result.dirtyCash = gm.State.player.dirtyCash;
            result.cleanCash = gm.State.player.cleanCash;
            result.level = gm.State.player.level;
            return result;
        }

        private void DequeueFront(CustomerBrain customer)
        {
            int index = _queue.IndexOf(customer);
            if (index >= 0) _queue.RemoveAt(index);
            customer.DetachFromSalePoint();
            ReassignSlots();
        }

        private void ReassignSlots()
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                CustomerBrain customer = _queue[i];
                if (customer != null) customer.OnQueueAssigned(this, i);
            }
        }

        private void PruneQueue()
        {
            bool removed = false;
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                if (_queue[i] == null)
                {
                    _queue.RemoveAt(i);
                    removed = true;
                }
            }
            if (removed) ReassignSlots();
        }
    }
}
