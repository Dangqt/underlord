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
    ///
    /// Player clearance (NPC movement pass): customers must never shove the player's
    /// CharacterController off the till anchor. Every private field above keeps its name and
    /// meaning; the tunables below only have safe defaults:
    ///   * Front customer side-step: when the player stands within playerClearance metres of the
    ///     serve lane (segment queueSlots[0] -> servePoint), TryGetServeStand(playerPos, fromPos)
    ///     returns a stand spot laterally offset from the lane (NpcMovementRules.SideStepOffset:
    ///     away from the player, clamped to 0.75..0.9 m) and sideStepBackOff metres back toward
    ///     the queue, plus a lateral "corner" waypoint at the customer's own depth on the
    ///     side-step line: the customer walks from -> corner (sideways) -> stand (parallel to the
    ///     lane), a dog-leg that never crosses the lane where the player stands. The corridor
    ///     trigger is latched with playerClearanceHysteresis so a player hovering on the edge
    ///     does not flip it every frame. ReadyToServe / ServeNext / autoServe semantics are
    ///     unchanged - the customer simply becomes ready at the side-step spot.
    ///   * Queue gap: waiting customers (index > 0) stop queueGap metres short of their slot on
    ///     the approach side (QueueStandPosition), extras sharing the last slot line up one gap
    ///     deeper each. QueueSlotPosition keeps returning the authored slot position.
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

        [Header("Player clearance / queue etiquette (movement pass)")]
        [Tooltip("Planar distance (m) from the player to the serve lane (queueSlots[0] -> servePoint) that makes the front customer step aside to serve.")]
        [SerializeField] private float playerClearance = 1.1f;
        [Tooltip("Extra corridor distance (m) kept before an active side-step is released (stops side flip at the edge).")]
        [SerializeField] private float playerClearanceHysteresis = 0.2f;
        [Tooltip("Lateral offset (m) of the side-step serve spot, away from the player; clamped to 0.75..0.9.")]
        [SerializeField] private float sideStepOffset = 0.85f;
        [Tooltip("How far (m) the side-step serve spot sits back toward the queue from servePoint.")]
        [SerializeField] private float sideStepBackOff = 0.35f;
        [Tooltip("When the player is not next to the served customer it faces servePoint pushed this many metres further toward the till along the lane.")]
        [SerializeField] private float serveFacingReach = 0.8f;
        [Tooltip("Waiting customers (index > 0) stop this many metres short of their queue slot on the approach side. 0 = on the slot.")]
        [SerializeField] private float queueGap = 0.8f;

        private readonly List<CustomerBrain> _queue = new List<CustomerBrain>();
        private bool _standIsSideStep;
        private Transform _playerOverride;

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

        /// <summary>Authored queue slot count (0 when no slots are assigned).</summary>
        public int QueueSlotCount { get { return queueSlots != null ? queueSlots.Length : 0; } }

        /// <summary>Queue gap in metres (0 = waiting customers stand on their slot).</summary>
        public float QueueGap { get { return queueGap; } }

        /// <summary>
        /// Optional player override (tests / scripted flows). Null falls back to the cached
        /// Camera.main parent lookup (NpcPlayerProbe.Player).
        /// </summary>
        public Transform PlayerOverride
        {
            get { return _playerOverride; }
            set { _playerOverride = value; }
        }

        /// <summary>True when the last TryGetServeStand / FrontStandPosition call chose a side-step spot.</summary>
        public bool FrontStandIsSideStep { get { return _standIsSideStep; } }

        /// <summary>
        /// Point the served front customer looks at when the player is not next to it: servePoint
        /// pushed serveFacingReach metres toward the till along the lane (servePoint without a lane).
        /// </summary>
        public Vector3 ServeFacingPoint
        {
            get
            {
                Vector3 serve = ServePosition;
                if (servePoint == null) return serve;
                Vector3 slot0 = QueueSlotPosition(0, serve);
                float fx = serve.x - slot0.x, fz = serve.z - slot0.z;
                float len = (float)Math.Sqrt(fx * fx + fz * fz);
                if (len < 0.05f) return serve;
                return new Vector3(serve.x + fx / len * serveFacingReach, serve.y, serve.z + fz / len * serveFacingReach);
            }
        }

        /// <summary>
        /// Where the served front customer should stand right now for the resolved player
        /// (PlayerOverride, else the Camera.main parent, else the plain ServePosition).
        /// </summary>
        public Vector3 FrontStandPosition
        {
            get
            {
                Transform player = ResolvePlayer();
                Vector3 from = QueueSlotPosition(0, ServePosition);
                if (player == null)
                {
                    Vector3 stand0, corner0;
                    TryGetServeStand(ServePosition + new Vector3(1000f, 0f, 1000f), from, out stand0, out corner0);
                    return stand0;
                }
                Vector3 stand, corner;
                TryGetServeStand(player.position, from, out stand, out corner);
                return stand;
            }
        }

        /// <summary>
        /// Serve stand for the front customer given the player position and where the customer
        /// is coming from (<paramref name="fromPosition"/>, normally its position when it starts
        /// the serve approach, ~0.4 m short of queueSlots[0]). Returns true when the player
        /// stands in the serve lane corridor and the customer should serve from the side-step:
        ///   stand  = lateral side-step (+-0.75..0.9 m away from the player) + sideStepBackOff
        ///            back toward the queue, beside servePoint;
        ///   corner = <paramref name="fromPosition"/> shifted sideways onto the parallel line at
        ///            the side-step offset (same depth as the customer) - the customer walks
        ///            from -> corner (pure lateral) -> stand (parallel to the lane), so it never
        ///            cuts diagonally across the lane where the player stands.
        /// Returns false with both = ServePosition when the lane is clear, no servePoint is
        /// assigned, or the lane has no length.
        /// </summary>
        public bool TryGetServeStand(Vector3 playerPosition, Vector3 fromPosition, out Vector3 stand, out Vector3 corner)
        {
            Vector3 serve = ServePosition;
            stand = serve;
            corner = serve;
            if (servePoint == null || queueSlots == null || queueSlots.Length == 0)
            {
                _standIsSideStep = false;
                return false;
            }
            Vector3 slot0 = QueueSlotPosition(0, serve);
            float fx = serve.x - slot0.x, fz = serve.z - slot0.z;
            float len = (float)Math.Sqrt(fx * fx + fz * fz);
            if (len < 0.25f)
            {
                _standIsSideStep = false;
                return false;
            }
            fx /= len;
            fz /= len;
            float rx = fz, rz = -fx;                     // right of the lane direction (slot0 -> serve)
            float px = playerPosition.x, pz = playerPosition.z;
            float distLane = NpcMovementRules.DistanceToSegment(px, pz, slot0.x, slot0.z, serve.x, serve.z);
            float trigger = playerClearance + (_standIsSideStep ? playerClearanceHysteresis : 0f);
            if (float.IsNaN(distLane) || distLane > trigger)
            {
                _standIsSideStep = false;
                return false;
            }
            float lateral = (px - serve.x) * rx + (pz - serve.z) * rz;
            float offset = NpcMovementRules.SideStepOffset(lateral, sideStepOffset);
            stand = new Vector3(serve.x + rx * offset - fx * sideStepBackOff, serve.y, serve.z + rz * offset - fz * sideStepBackOff);
            float fromLateral = (fromPosition.x - serve.x) * rx + (fromPosition.z - serve.z) * rz;
            if (float.IsNaN(fromLateral) || float.IsInfinity(fromLateral)) fromLateral = 0f;
            float shift = offset - fromLateral;
            corner = new Vector3(fromPosition.x + rx * shift, fromPosition.y, fromPosition.z + rz * shift);
            _standIsSideStep = true;
            return true;
        }

        /// <summary>
        /// Standing point for queue index <paramref name="index"/>: the slot pulled back
        /// <see cref="queueGap"/> metres (deeper for extras sharing the last slot) toward
        /// <paramref name="from"/>. Index 0, no gap or a coincident position returns the slot.
        /// </summary>
        public Vector3 QueueStandPosition(int index, Vector3 slot, Vector3 from)
        {
            if (index <= 0 || !(queueGap > 0f)) return slot;
            int last = queueSlots != null && queueSlots.Length > 0 ? queueSlots.Length - 1 : 0;
            float gap = NpcMovementRules.QueueGapFor(queueGap, index, last);
            float sx, sz;
            if (!NpcMovementRules.QueueStandPoint(slot.x, slot.z, from.x, from.z, gap, out sx, out sz)) return slot;
            return new Vector3(sx, slot.y, sz);
        }

        private Transform ResolvePlayer()
        {
            if (_playerOverride != null) return _playerOverride;
            return NpcPlayerProbe.Player;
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
        [Header("Counter stock (bar display)")]
        [Tooltip("True: customers only buy bottles placed onto the bar counter via StockOneFromPlayer(). False: legacy direct-from-hotbar serving.")]
        [SerializeField] private bool requireCounterStock = true;
        [Tooltip("Optional counter surface anchor where stocked 3D bottles line up. Empty = servePoint or this transform.")]
        [SerializeField] private Transform counterBottleAnchor;
        [Tooltip("Max bottles that can be stocked on the bar counter at once (up to 12 visible 3D props on the bar top).")]
        [SerializeField] private int maxCounterBottles = 99;

        private readonly List<BottleStock> _fallbackCounterStock = new List<BottleStock>();
        private readonly List<GameObject> _counterBottleProps = new List<GameObject>();
        private Material _fallbackBottleGlassMat;
        private Material _fallbackBottleCapMat;

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            SyncCounterBottleProps();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void OnDestroy()
        {
            if (_fallbackBottleGlassMat != null) Destroy(_fallbackBottleGlassMat);
            if (_fallbackBottleCapMat != null) Destroy(_fallbackBottleCapMat);
            _fallbackBottleGlassMat = null;
            _fallbackBottleCapMat = null;
        }

        private void HandleStateReplaced()
        {
            _fallbackCounterStock.Clear();
            SyncCounterBottleProps();
        }

        /// <summary>Number of bottles currently sitting on the bar counter ready for customers to buy (persisted in WorldState).</summary>
        public int CounterStockCount
        {
            get
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.State != null && gm.State.player != null)
                    return gm.BarCounterBottleCount;
                return _fallbackCounterStock.Count;
            }
        }

        /// <summary>
        /// Moves 1 bottle from the player's carried Hotbar onto the bar counter (persisted in
        /// WorldState so saves keep bar contents) and spawns a visible 3D bottle prop on the bar top.
        /// </summary>
        public bool StockOneFromPlayer(out string error)
        {
            error = "";
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                error = "no active game";
                return false;
            }
            if (CounterStockCount >= maxCounterBottles)
            {
                error = "counter is full (" + maxCounterBottles + " bottles)";
                return false;
            }
            BottleStock taken;
            CoreResult res = gm.TryTakeBottle(out taken);
            if (!res.success || taken == null)
            {
                error = "no bottles in inventory";
                return false;
            }
            gm.AddBarCounterBottle(taken);
            SyncCounterBottleProps();
            return true;
        }

        private void SyncCounterBottleProps()
        {
            int target = Mathf.Min(12, Mathf.Max(0, CounterStockCount));
            while (_counterBottleProps.Count > target)
            {
                RemoveFrontCounterBottleProp();
            }
            while (_counterBottleProps.Count < target)
            {
                SpawnCounterBottleProp(_counterBottleProps.Count);
            }
        }

        private void SpawnCounterBottleProp(int slotIndex)
        {
            Transform anchor = counterBottleAnchor != null ? counterBottleAnchor : transform;
            Vector3 basePos = anchor.position;
            // Ensure bottles sit flush on the Rusty Spur bar counter top (y = 1.28) rather than
            // floating or sitting on the floor if the anchor transform is at floor height.
            float counterTopY = basePos.y < 0.6f ? 1.28f : basePos.y;
            float offsetX = ((slotIndex % 6) - 2.5f) * 0.24f;
            float offsetZ = (slotIndex / 6) * 0.22f;
            Vector3 worldPos = new Vector3(basePos.x + offsetX, counterTopY, basePos.z + offsetZ);

            GameObject prefab = Resources.Load<GameObject>("Props/Bar/Prop_Bottle_Bourbon");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, worldPos, Quaternion.Euler(0f, (slotIndex * 37f) % 360f, 0f));
                Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
                if (rs != null && rs.Length > 0)
                {
                    float minY = float.PositiveInfinity;
                    for (int i = 0; i < rs.Length; i++)
                        if (rs[i] != null && rs[i].bounds.min.y < minY) minY = rs[i].bounds.min.y;
                    if (!float.IsInfinity(minY))
                        go.transform.position += new Vector3(0f, counterTopY - minY, 0f);
                }
            }
            else
            {
                // High-poly fallback bottle (TownMeshKit smooth cylinders / tapered shoulder; no colliders):
                // 0.28 m tall, 0.085 m dia, pivot at the same centre (worldPos + 0.14 y) as the old primitive.
                go = new GameObject("BarCounter_Bottle_" + slotIndex);
                go.transform.position = worldPos + new Vector3(0f, 0.14f, 0f);
                go.transform.rotation = Quaternion.identity;
                Material glass = EnsureFallbackBottleMaterial(ref _fallbackBottleGlassMat, new Color(0.306f, 0.231f, 0.173f, 1f), 0.20f, 0.82f);
                Material cap = EnsureFallbackBottleMaterial(ref _fallbackBottleCapMat, new Color(0.169f, 0.180f, 0.192f, 1f), 0.15f, 0.45f);
                AddFallbackBottlePart(go.transform, "Body", TownMeshKit.SmoothCylinder(24), new Vector3(0f, -0.05f, 0f), new Vector3(0.085f, 0.18f, 0.085f), glass);
                AddFallbackBottlePart(go.transform, "Shoulder", TownMeshKit.TaperedCylinder(20, 0.42f), new Vector3(0f, 0.0625f, 0f), new Vector3(0.085f, 0.045f, 0.085f), glass);
                AddFallbackBottlePart(go.transform, "Neck", TownMeshKit.SmoothCylinder(24), new Vector3(0f, 0.105f, 0f), new Vector3(0.034f, 0.04f, 0.034f), glass);
                AddFallbackBottlePart(go.transform, "Cap", TownMeshKit.SmoothCylinder(24), new Vector3(0f, 0.1325f, 0f), new Vector3(0.040f, 0.015f, 0.040f), cap);
            }
            go.name = "BarCounter_Bottle_" + slotIndex;
            go.transform.SetParent(transform, true);
            _counterBottleProps.Add(go);
        }

        private static void AddFallbackBottlePart(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject part = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (part == null) return;
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
        }

        private static Material EnsureFallbackBottleMaterial(ref Material slot, Color color, float metallic, float smoothness)
        {
            if (slot != null) return slot;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            slot = m;
            return m;
        }

        private void RemoveFrontCounterBottleProp()
        {
            if (_counterBottleProps.Count == 0) return;
            GameObject go = _counterBottleProps[0];
            _counterBottleProps.RemoveAt(0);
            if (go != null) Destroy(go);
        }

        public void ClearCounterStock()
        {
            _fallbackCounterStock.Clear();
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.ClearBarCounterBottles();
            for (int i = 0; i < _counterBottleProps.Count; i++)
            {
                if (_counterBottleProps[i] != null) Destroy(_counterBottleProps[i]);
            }
            _counterBottleProps.Clear();
        }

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

            // Take a bottle from the persisted bar counter stock (or legacy hotbar fallback if requireCounterStock is off).
            BottleStock bottle = null;
            bool fromCounter = false;
            if (gm.TryTakeBarCounterBottle(out bottle) && bottle != null)
            {
                SyncCounterBottleProps();
                fromCounter = true;
            }
            else if (!requireCounterStock)
            {
                if (!gm.TryTakeBottle(out bottle).success || bottle == null)
                {
                    LastStatus = ServeStatus.NoStock;
                    return null;
                }
            }
            else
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
                if (fromCounter) { gm.AddBarCounterBottle(bottle); SyncCounterBottleProps(); }
                else PutBottleBack(gm, bottle);
                LastStatus = ServeStatus.InvalidBatch;
                return FailedSale(gm, mix.error, 0, mix.quality, mix.dominantIngredientId, mix.dominantEffectId);
            }

            int price = mix.price;
            int budget = customer.Budget;

            if (!CustomerDecision.CanAfford(price, budget))
            {
                // Price above budget: the bottle stays on the counter / inventory, the customer walks off.
                if (fromCounter) { gm.AddBarCounterBottle(bottle); SyncCounterBottleProps(); }
                else PutBottleBack(gm, bottle);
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
                if (fromCounter) { gm.AddBarCounterBottle(bottle); SyncCounterBottleProps(); }
                else PutBottleBack(gm, bottle);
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
