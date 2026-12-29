using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// The Rusty Spur till (anchor `Spur_SaleCounter`; put it on `Spur_BarCounter_Top` /
    /// `Spur_Till_Prop` with the collider on the Interactable layer).
    ///
    /// Wired to Frankie's landed Core-inventory SalePoint (City/SalePoint.cs, 21:42): the sale
    /// counter holds no bottle stock of its own any more. SalePoint.ServeNext() takes the front
    /// carried bottle from GameManager.Bottles (TryTakeBottle), prices it with
    /// MixCalculator.EvaluateAtTick, sells it through GameManager.Sell when the front customer
    /// can afford it, and puts the bottle back with GameManager.AddBottle when the customer
    /// walks off. This interactable therefore never takes, moves or sells a bottle itself:
    ///
    ///   GetPromptText(): the next carried bottle (front of GameManager.Bottles, the same bottle
    ///     SalePoint.PeekBottle() returns) priced at the current tick (day x1.0 / night x1.5)
    ///     -> "Stock bottle for sale — $X"; nothing carried -> "Bring a bottle to stock".
    ///   Interact(): requires a carried bottle, then "notifies" the counter by calling
    ///     salePoint.ServeNext() so a ready customer at the bar is served immediately. The
    ///     bottle is only consumed when the sale actually succeeds; on a decline or with no
    ///     ready customer nothing is consumed and the bottle stays carried for SalePoint's own
    ///     Update (autoServe) to sell once a customer is ready. LastStatus (ServeStatus from
    ///     the landed SalePoint) and LastError describe the outcome.
    ///   Optional audioSource + soldClip: plays a one-shot clip on SalePoint.Sold (null = silent).
    ///
    /// Null-safe: no GameManager -> prompt "" and Interact() sets LastError "no active game".
    /// No WorldState field is written here; the only mutation is SalePoint.ServeNext() -> Core.
    /// </summary>
    public sealed class SaleCounterInteractable : MonoBehaviour, IInteractable
    {
        [Header("Wiring (Spur_SaleCounter)")]
        [Tooltip("SalePoint at the till. Assign it in the scene (Spur_SaleCounter).")]
        [SerializeField] private SalePoint salePoint;

        [Header("Audio (optional; clip null = silent)")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Optional one-shot on SalePoint.Sold (SFX_CashRegister when the clip exists).")]
        [SerializeField] private AudioClip soldClip;

        [Header("Sale VFX (optional; Resources/VFX/VFX_CashBurst)")]
        [Tooltip("Where the cash burst plays (the register / till). Empty: this transform.")]
        [SerializeField] private Transform fxAnchor;
        [Tooltip("Metres above the anchor where the cash burst plays (a slight lift over the counter top).")]
        [SerializeField] private float cashBurstHeight = 1f;

        /// <summary>Why the last Interact did not sell ("" after a completed sale).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>SalePoint.LastStatus of the last Interact (ServeStatus.None before the first call).</summary>
        public ServeStatus LastStatus { get; private set; } = ServeStatus.None;

        /// <summary>Price of the last completed sale seen by this counter (0 before any sale).</summary>
        public int LastSoldPrice { get; private set; }

        private SalePoint _subscribedSalePoint;
        private int _lastFxFrame = -1;

        public string GetPromptText()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Config == null || manager.Catalog == null)
            {
                return "";
            }

            int onBar = salePoint != null ? salePoint.CounterStockCount : 0;
            MixedBatch next = NextCarriedBatch(manager);
            if (next == null)
            {
                return onBar > 0
                    ? "Bar stocked (" + onBar.ToString(CultureInfo.InvariantCulture) + " on counter)"
                    : "Bring a bottle to put on counter";
            }

            MixResult mix = MixCalculator.EvaluateAtTick(next, manager.Config, manager.Catalog, manager.State.tickIndex);
            if (!mix.valid) return "Bring a bottle to put on counter";
            return "Put bottle on counter (" + onBar.ToString(CultureInfo.InvariantCulture) + ") — $" + mix.price.ToString(CultureInfo.InvariantCulture);
        }

        public void Interact()
        {
            LastStatus = ServeStatus.None;
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                LastError = "no active game";
                return;
            }
            if (salePoint == null)
            {
                LastError = "no SalePoint assigned";
                return;
            }
            if (NextCarriedBatch(manager) == null)
            {
                LastError = "no bottles to stock";
                return;
            }

            // Place 1 carried bottle onto the bar counter (visible 3D bottle on bar top).
            // Customers buy directly from the counter stock (immediately if one is already waiting).
            string stockErr;
            if (!salePoint.StockOneFromPlayer(out stockErr))
            {
                LastError = string.IsNullOrEmpty(stockErr) ? "could not stock counter" : stockErr;
                GameEvents.RaiseInteractionPrompt(LastError);
                return;
            }

            GameEvents.RaiseInteractionPrompt("Placed bottle on bar counter (" + salePoint.CounterStockCount.ToString(CultureInfo.InvariantCulture) + " stocked)");

            SaleResult sale = salePoint.ServeNext();
            LastStatus = salePoint.LastStatus;
            if (sale != null && sale.success)
            {
                LastError = "";
                LastSoldPrice = sale.price;
                return;
            }
            LastError = "";
        }

        // ------------------------------------------------------------------ SalePoint.Sold (optional audio)

        private void OnEnable()
        {
            SyncSalePointSubscription();
        }

        private void OnDisable()
        {
            UnsubscribeSalePoint();
        }

        private void Update()
        {
            // Picks up a SalePoint assigned/swapped after OnEnable (cheap reference compare).
            SyncSalePointSubscription();
        }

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
            if (sale == null || !sale.success) return;
            LastSoldPrice = sale.price;
            if (audioSource != null && soldClip != null) audioSource.PlayOneShot(soldClip);
            PlaySaleFx();
        }

        /// <summary>
        /// One cash burst per completed sale (SalePoint.Sold fires once per sale, whether it was
        /// completed by Interact or by SalePoint's autoServe). The frame guard stops a second
        /// burst if the same sale is ever reported twice in one frame. VfxSpawner.Play is a
        /// silent no-op when the prefab is missing, so no null check is needed here.
        /// </summary>
        private void PlaySaleFx()
        {
            int frame = Time.frameCount;
            if (frame == _lastFxFrame) return;
            _lastFxFrame = frame;
            Transform anchor = fxAnchor != null ? fxAnchor : transform;
            VfxSpawner.Play("VFX_CashBurst", anchor.position + Vector3.up * cashBurstHeight);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The bottle SalePoint.ServeNext() will offer next: front of the carried inventory as a MixedBatch.</summary>
        private static MixedBatch NextCarriedBatch(GameManager manager)
        {
            if (manager == null || manager.State == null || manager.State.player == null) return null;
            IReadOnlyList<BottleStock> bottles = manager.Bottles;
            if (bottles == null) return null;
            for (int i = 0; i < bottles.Count; i++)
            {
                BottleStock stock = bottles[i];
                if (stock != null && stock.count > 0) return stock.ToMixedBatch();
            }
            return null;
        }

        private static string StatusMessage(ServeStatus status)
        {
            switch (status)
            {
                case ServeStatus.NoCustomer: return "no customer at the counter";
                case ServeStatus.NotReady: return "customer is not at the counter yet";
                case ServeStatus.NoStock: return "no bottles to stock";
                case ServeStatus.NoManager: return "no active game";
                case ServeStatus.InvalidBatch: return "bottle could not be priced";
                case ServeStatus.Unaffordable: return "customer cannot afford it";
                case ServeStatus.SaleFailed: return "sale failed";
                default: return "nothing to serve";
            }
        }
    }
}
