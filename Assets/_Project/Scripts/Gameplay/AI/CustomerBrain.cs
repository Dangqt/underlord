using System;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// One bar customer (plan.html section 05/07). Pure presentation + the shared NpcBrain FSM:
    ///
    ///   Idle   - pooled / freshly spawned, waiting for a SalePoint queue position
    ///   Travel - walking to its queue slot (queueSlots[min(index, last)] on the SalePoint,
    ///            pulled back by the SalePoint's queue gap for index > 0 so waiting customers keep
    ///            a gap to their slot and to the customer in front)
    ///   Buy    - waiting for its turn; at index 0 it steps onto the SalePoint's serve spot.
    ///            Once ReadyToServe is true the SalePoint presents the front bottle: it decides
    ///            afford / walk-off from the customer's rolled Budget (CustomerDecision.CanAfford),
    ///            calls GameManager.Sell itself, then tells this brain the outcome:
    ///              OnSaleCompleted(sale) -> plays the bought bottle's EffectData through
    ///                                       CustomerEffects, then Leave
    ///              OnSaleDeclined(price) -> no effect, bottle stays, Leave
    ///   Leave  - walking to the spawner's exit transform; LeaveCompleted fires on arrival so
    ///            the spawner can park the customer back in its pool.
    ///
    /// Serve spot (NPC movement pass): the serve destination is the SalePoint's
    /// TryGetServeStand(player position, own position): the plain servePoint when the lane is
    /// clear, or the side-step beside the lane (plus a lateral corner waypoint at the customer's
    /// own depth on the side-step line, walked as a dog-leg entry -> corner -> stand) when the
    /// player stands in the serve lane. The customer therefore never walks through or stops on
    /// the player at the till. If the player steps into or out of the lane while the customer
    /// waits at the spot, the stand spot moves and the customer steps over once. While standing
    /// in the queue it plays the cheap idle look-around; at the serve spot it turns smoothly to
    /// face the player (or the till when the player is far).
    ///
    /// Ambient idle clusters (AAA Wave 3, additive, only when there is NO shopping goal):
    /// CustomerSpawner.SpawnIdleClusterOne hands a pooled customer to BeginIdleCluster(spot,
    /// facePoint, leavePoint, hash, hasPeer). The customer walks to the cluster anchor outside
    /// the Rusty Spur / Hardware front in the otherwise unused Work state, dwells there for
    /// AmbientTownRules.ClusterDwellSeconds (8..20 s) facing a clustered peer or the venue door,
    /// plays the character's public "talk" gesture on the AmbientTownRules.ClusterTalkInterval
    /// cadence (3..5 s) while a peer stands within ClusterPeerRange, then ChangeState(Leave)
    /// walks it out through the normal Leave path (LeaveCompleted -> spawner idle pool).
    /// While dwelling with a peer in the evening social hour a patron may also take part in a
    /// bar toast beat (AAA Wave 5): CustomerSpawner calls TryPlayToastLead() on one patron
    /// ("sale" raised glass) and ScheduleToastReply() on the other clustered patrons, who answer
    /// "acknowledge" 0.35 s later (AmbientTownRules.BarToast*); both gestures are skipped while
    /// the body is already gesturing / talking / reacting.
    /// _salePoint stays null and _queueIndex stays -1 for the whole cluster stay, so the
    /// shopping flow (Idle -> Travel -> Buy -> Leave, queue registration, serve side-step,
    /// ReadyToServe, Sell) is untouched; Work is never entered by the shopping flow and the
    /// cluster branch is guarded by (_clusterPhase != 0) everywhere it hooks into the FSM.
    ///
    /// The customer never rolls dice, never touches WorldState / CityState and never calls Sell:
    /// the budget is rolled by the spawner through CustomerDecision.RollBudget (Core
    /// CustomerRules.RollBudget with WorldState.tickIndex) and handed in via PrepareForVisit.
    /// </summary>
    public sealed class CustomerBrain : NpcBrain
    {
        [Header("Customer")]
        [Tooltip("Optional. Resolved from this GameObject or its children when left empty.")]
        [SerializeField] private CustomerEffects effects;
        [Tooltip("Planar distance (m) to the player within which the served customer turns to face them (else faces the till).")]
        [SerializeField] private float facePlayerRange = 3f;

        private SalePoint _salePoint;
        private Transform _leavePoint;
        private int _queueIndex = -1;
        private int _slotTargetIndex = -1;
        private bool _atServePoint;
        private bool _headingToServe;
        private bool _saleSettled;
        private bool _leaveReached;
        private bool _leaveUnreachable;
        private int _budget;

        // Serve approach (movement pass): 0 = none, 1 = walking to the lateral corner, 2 = walking to the stand spot.
        private int _serveLeg;
        private Vector3 _serveStand;
        private bool _hasServeTarget;

        // Ambient idle cluster (AAA Wave 3): 0 = off, 1 = walking to the cluster spot, 2 = dwelling.
        private int _clusterPhase;
        private int _clusterHash;
        private int _clusterTalkIndex;
        private bool _clusterHasPeer;
        private Vector3 _clusterSpot;
        private Vector3 _clusterFacePoint;
        private float _clusterDwellLeft;
        private float _clusterTalkLeft;
        private float _toastReplyLeft;
        private ProceduralCharacter _clusterVisual;
        private bool _clusterVisualResolved;

        /// <summary>True while this customer is in an ambient idle cluster (walking to or standing at a cluster spot).</summary>
        public bool IsIdleClustered { get { return _clusterPhase != 0; } }

        /// <summary>True once the clustered customer arrived at its cluster spot and is dwelling there.</summary>
        public bool IsClusterDwelling { get { return _clusterPhase == 2; } }

        /// <summary>Cluster anchor spot assigned by BeginIdleCluster (world position on the sidewalk).</summary>
        public Vector3 ClusterSpot { get { return _clusterSpot; } }

        /// <summary>True when a clustered peer stood within AmbientTownRules.ClusterPeerRange at assignment (talk + face peer).</summary>
        public bool ClusterHasPeer { get { return _clusterHasPeer; } }

        /// <summary>Dwell seconds left at the cluster spot (0 when not dwelling).</summary>
        public float ClusterDwellRemaining { get { return _clusterPhase == 2 ? _clusterDwellLeft : 0f; } }

        /// <summary>Budget in whole dollars rolled for this visit (read-only).</summary>
        public int Budget { get { return _budget; } }

        /// <summary>The SalePoint this customer is queued at; null before registration and after leaving.</summary>
        public SalePoint SalePoint { get { return _salePoint; } }

        /// <summary>Position in the SalePoint queue (0 = front); -1 when not queued.</summary>
        public int QueueIndex { get { return _queueIndex; } }

        /// <summary>True once the front customer has reached the serve spot (or needs no separate spot).</summary>
        public bool IsAtServePoint { get { return _atServePoint; } }

        /// <summary>True when the last serve approach is a side-step beside the player (read-only).</summary>
        public bool IsSideStepping { get { return _serveLeg != 0 || (_atServePoint && _hasServeTarget && _salePoint != null && _salePoint.FrontStandIsSideStep); } }

        /// <summary>True when SalePoint.ServeNext() may present the front bottle to this customer.</summary>
        public bool ReadyToServe
        {
            get { return State == NpcState.Buy && !_saleSettled && _salePoint != null && _queueIndex == 0 && _atServePoint; }
        }

        /// <summary>The SaleResult of the resolved purchase (null when nothing was bought).</summary>
        public SaleResult LastSale { get; private set; }

        /// <summary>Price the front bottle was declined at (-1 when no bottle was declined).</summary>
        public int LastDeclinedPrice { get; private set; } = -1;

        /// <summary>Presentation effects component (may be null on a prefab without one).</summary>
        public CustomerEffects Effects { get { return effects; } }

        /// <summary>Raised once when the customer reaches its exit target (or cannot walk) and should be pooled.</summary>
        public event Action<CustomerBrain> LeaveCompleted;

        protected override void OnAwake()
        {
            ResolveEffects();
            ChangeState(NpcState.Idle);
        }

        /// <summary>
        /// Cold-load deferred agent is ready again (T-058): re-issue the destination of the
        /// current state (ignored while the agent was disabled). Travel -> queue slot,
        /// Buy -> serve position when front, Leave -> exit point.
        /// </summary>
        protected override void OnAgentReady()
        {
            if (State == NpcState.Travel)
            {
                GoToSlot(_queueIndex);
            }
            else if (State == NpcState.Buy)
            {
                if (_queueIndex == 0 && !_atServePoint && !_headingToServe) BeginServingPosition();
            }
            else if (State == NpcState.Work && _clusterPhase == 1)
            {
                EnterIdleClusterWalk();
            }
            else if (State == NpcState.Leave && !_leaveReached)
            {
                _leaveUnreachable = _leavePoint == null || !SetDestination(_leavePoint.position);
            }
        }

        /// <summary>
        /// Spawner hook: assigns the rolled budget and the exit target before the customer is
        /// registered at a SalePoint. Resets the previous visit (pool reuse).
        /// </summary>
        public void PrepareForVisit(int budget, Transform leavePoint)
        {
            ResolveEffects();
            if (effects != null) effects.RestoreNow();
            _budget = budget < 0 ? 0 : budget;
            _leavePoint = leavePoint;
            _salePoint = null;
            _queueIndex = -1;
            _slotTargetIndex = -1;
            _atServePoint = false;
            _headingToServe = false;
            _serveLeg = 0;
            _hasServeTarget = false;
            _saleSettled = false;
            _leaveReached = false;
            _leaveUnreachable = false;
            ResetClusterState();
            LastSale = null;
            LastDeclinedPrice = -1;
            ResetIdleLook();
            ChangeState(NpcState.Idle);
        }

        /// <summary>
        /// Ambient idle layer entry (CustomerSpawner idle clusters): walks to <paramref name="spot"/>
        /// (the cluster anchor outside a venue), dwells AmbientTownRules.ClusterDwellSeconds (rolled
        /// from <paramref name="hash"/>) facing <paramref name="facePoint"/> (a clustered peer or
        /// the venue door), then leaves through <paramref name="leavePoint"/> via the normal Leave
        /// path. Only for customers with no shopping goal: clears the SalePoint references and
        /// never registers at a SalePoint. Uses the Work state (unused by the shopping flow).
        /// </summary>
        public void BeginIdleCluster(Vector3 spot, Vector3 facePoint, Transform leavePoint, int hash, bool hasPeer)
        {
            ResolveEffects();
            _salePoint = null;
            _queueIndex = -1;
            _slotTargetIndex = -1;
            _atServePoint = false;
            _headingToServe = false;
            _serveLeg = 0;
            _hasServeTarget = false;
            _saleSettled = true;
            _leavePoint = leavePoint;
            _leaveReached = false;
            _leaveUnreachable = false;
            _clusterSpot = spot;
            _clusterFacePoint = facePoint;
            _clusterHash = hash;
            _clusterHasPeer = hasPeer;
            _clusterPhase = 1;
            _clusterTalkIndex = 0;
            _clusterDwellLeft = AmbientTownRules.ClusterDwellSeconds(hash);
            _clusterTalkLeft = AmbientTownRules.ClusterTalkLeadSeconds(hash);
            _toastReplyLeft = 0f;
            ResetIdleLook();
            ChangeState(NpcState.Work);
        }

        /// <summary>
        /// Bar toast beat (AAA Wave 5), lead side: a dwelling clustered patron raises its glass
        /// with AmbientTownRules.BarToastLeadGestureKind ("sale": arm raise, 0.9 s). Only from the
        /// living cluster dwell, and only when the character body exists and is not already
        /// playing a gesture (dialogue / reaction / talk / acknowledge all go through the same
        /// body animator, so a busy body is never interrupted). Returns true when the gesture was
        /// accepted by the body; never throws, never touches state.
        /// </summary>
        public bool TryPlayToastLead()
        {
            if (_clusterPhase != 2) return false;
            return PlayClusterGesture(AmbientTownRules.BarToastLeadGestureKind);
        }

        /// <summary>
        /// Bar toast beat (AAA Wave 5), neighbour side: schedules the "acknowledge" cheer reply
        /// AmbientTownRules.BarToastReplyDelay (0.35 s) later while the patron keeps dwelling.
        /// Ignored when not dwelling at a cluster spot.
        /// </summary>
        public void ScheduleToastReply()
        {
            if (_clusterPhase != 2) return;
            _toastReplyLeft = AmbientTownRules.BarToastReplyDelay;
        }

        /// <summary>
        /// SalePoint hook: called when this customer joins the line or its index shifts.
        /// Idle -> Travel starts the walk; an already travelling customer re-targets its new slot;
        /// a customer in Buy picks the change up in its next update.
        /// </summary>
        public void OnQueueAssigned(SalePoint salePoint, int queueIndex)
        {
            _salePoint = salePoint;
            _queueIndex = queueIndex;
            if (salePoint == null) return;
            if (State == NpcState.Idle)
            {
                ChangeState(NpcState.Travel);
            }
            else if (State == NpcState.Travel)
            {
                GoToSlot(queueIndex);
            }
        }

        /// <summary>SalePoint hook: this customer is no longer queued (served, declined or removed).</summary>
        public void DetachFromSalePoint()
        {
            _salePoint = null;
            _queueIndex = -1;
            _slotTargetIndex = -1;
            _serveLeg = 0;
            _hasServeTarget = false;
            ResetIdleLook();
            if (State == NpcState.Travel || State == NpcState.Buy) ChangeState(NpcState.Leave);
        }

        /// <summary>SalePoint hook: GameManager.Sell succeeded. Play the bottle's effect, then walk off.</summary>
        public void OnSaleCompleted(SaleResult sale)
        {
            if (_saleSettled) return;
            _saleSettled = true;
            LastSale = sale;
            PlayBoughtEffect(sale != null ? sale.dominantEffectId : "");
            ChangeState(NpcState.Leave);
        }

        /// <summary>SalePoint hook: price was above the budget (or the sale failed). Walk off, no effect.</summary>
        public void OnSaleDeclined(int price)
        {
            if (_saleSettled) return;
            _saleSettled = true;
            LastDeclinedPrice = price;
            ChangeState(NpcState.Leave);
        }

        /// <summary>Spawner hook: park this customer for reuse (restores effects and deactivates the object).</summary>
        public void ReturnToPool()
        {
            if (effects != null) effects.RestoreNow();
            _salePoint = null;
            _queueIndex = -1;
            _slotTargetIndex = -1;
            _atServePoint = false;
            _headingToServe = false;
            _serveLeg = 0;
            _hasServeTarget = false;
            _leavePoint = null;
            ResetClusterState();
            ResetIdleLook();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        protected override void OnStateEnter(NpcState state)
        {
            switch (state)
            {
                case NpcState.Travel:
                    ResetIdleLook();
                    GoToSlot(_queueIndex);
                    break;

                case NpcState.Buy:
                    _slotTargetIndex = _queueIndex;
                    _headingToServe = false;
                    _atServePoint = false;
                    _serveLeg = 0;
                    _hasServeTarget = false;
                    ResetIdleLook();
                    if (_queueIndex == 0) BeginServingPosition();
                    break;

                case NpcState.Leave:
                    _atServePoint = false;
                    _headingToServe = false;
                    _serveLeg = 0;
                    _hasServeTarget = false;
                    _leaveReached = false;
                    _clusterPhase = 0;
                    ResetIdleLook();
                    if (_leavePoint != null) _leaveUnreachable = !SetDestination(_leavePoint.position);
                    else _leaveUnreachable = true;
                    break;

                case NpcState.Work:
                    // Only the ambient idle cluster uses Work; the shopping flow never enters it.
                    if (_clusterPhase != 0) EnterIdleClusterWalk();
                    break;
            }
        }

        protected override void OnStateUpdate(NpcState state)
        {
            switch (state)
            {
                case NpcState.Idle:
                    if (_salePoint != null) ChangeState(NpcState.Travel);
                    break;

                case NpcState.Travel:
                    if (HasArrived()) ChangeState(NpcState.Buy);
                    break;

                case NpcState.Buy:
                    UpdateBuy();
                    break;

                case NpcState.Leave:
                    if (_leaveReached) break;
                    if (_leaveUnreachable || _leavePoint == null || HasArrived()) FinishLeave();
                    break;

                case NpcState.Work:
                    if (_clusterPhase != 0) UpdateIdleCluster();
                    break;
            }
        }

        private void UpdateBuy()
        {
            if (_saleSettled) return;
            if (_salePoint == null)
            {
                ChangeState(NpcState.Leave);
                return;
            }
            if (_queueIndex < 0) return;

            if (_queueIndex == 0)
            {
                UpdateServingPosition();
                return;
            }

            // Waiting behind the front customer: shuffle forward when the line moves, then idle-look.
            if (_slotTargetIndex != _queueIndex)
            {
                ResetIdleLook();
                GoToSlot(_queueIndex);
                return;
            }
            if (HasArrived()) IdleLookAround(TickDelta);
        }

        // ------------------------------------------------------------------ serving (front of the queue)

        private void UpdateServingPosition()
        {
            Vector3 stand, corner;
            if (_atServePoint)
            {
                // Already serving: if the player stepped into (or out of) the lane the stand spot
                // moved -> step over once. The latch in SalePoint keeps the side from flipping.
                if (TryGetStand(out stand, out corner))
                {
                    Vector3 sampled;
                    SampleNavMesh(stand, out sampled, 1.2f);
                    if (_hasServeTarget && FlatDistance(sampled, _serveStand) > 0.25f)
                    {
                        _atServePoint = false;
                        _headingToServe = false;
                        _hasServeTarget = false;
                        BeginServingPosition();
                        return;
                    }
                }
                FaceWhileServing();
                return;
            }

            if (!_headingToServe)
            {
                BeginServingPosition();
                return;
            }

            // Respected while walking (not on the lateral leg): the stand spot moved -> re-plan.
            if (_serveLeg != 1 && _hasServeTarget && TryGetStand(out stand, out corner))
            {
                Vector3 sampled;
                SampleNavMesh(stand, out sampled, 1.2f);
                if (FlatDistance(sampled, _serveStand) > 0.3f)
                {
                    _headingToServe = false;
                    _hasServeTarget = false;
                    BeginServingPosition();
                    return;
                }
            }

            if (_serveLeg == 1)
            {
                if (HasArrived())
                {
                    _serveLeg = 2;
                    _headingToServe = SetDestination(_serveStand);
                }
                return;
            }

            if (HasArrived())
            {
                _headingToServe = false;
                _hasServeTarget = false;
                _serveLeg = 0;
                _atServePoint = true;
                StopMoving();
                ResetIdleLook();
            }
        }

        private void BeginServingPosition()
        {
            if (_salePoint == null)
            {
                _atServePoint = true;
                return;
            }
            if (!_salePoint.HasServePoint)
            {
                // No separate counter spot: the customer was served on queueSlots[0] already.
                _atServePoint = true;
                StopMoving();
                return;
            }

            Vector3 stand, corner;
            bool sideStep = TryGetStand(out stand, out corner);
            Vector3 sampledStand;
            SampleNavMesh(stand, out sampledStand, 1.2f);
            _serveStand = sampledStand;
            _hasServeTarget = true;
            _serveLeg = 0;
            Vector3 target = sampledStand;

            if (sideStep)
            {
                // Dog-leg: step sideways out of the lane at queue slot 0's depth first, then walk
                // beside the lane to the stand spot - never diagonally across the player's spot.
                Vector3 sampledCorner;
                if (SampleNavMesh(corner, out sampledCorner, 1.2f) &&
                    FlatDistance(sampledCorner, transform.position) > 0.35f &&
                    FlatDistance(sampledCorner, sampledStand) > 0.3f)
                {
                    _serveLeg = 1;
                    target = sampledCorner;
                }
            }
            _headingToServe = SetDestination(target);
        }

        private void FaceWhileServing()
        {
            if (_salePoint == null) return;
            Transform player = ResolvePlayer();
            if (player != null && FlatDistance(player.position, transform.position) <= facePlayerRange)
            {
                FacePoint(player.position, TickDelta);
                return;
            }
            FacePoint(_salePoint.ServeFacingPoint, TickDelta);
        }

        private bool TryGetStand(out Vector3 stand, out Vector3 corner)
        {
            stand = Vector3.zero;
            corner = Vector3.zero;
            if (_salePoint == null) return false;
            Transform player = ResolvePlayer();
            Vector3 playerPosition = player != null ? player.position : new Vector3(1e6f, 0f, 1e6f);
            return _salePoint.TryGetServeStand(playerPosition, transform.position, out stand, out corner);
        }

        private Transform ResolvePlayer()
        {
            if (_salePoint != null && _salePoint.PlayerOverride != null) return _salePoint.PlayerOverride;
            return NpcPlayerProbe.Player;
        }

        // ------------------------------------------------------------------ travel / queue

        private void GoToSlot(int index)
        {
            if (_salePoint == null) return;
            Vector3 slot = _salePoint.QueueSlotPosition(index, transform.position);
            _slotTargetIndex = index;
            Vector3 destination = slot;
            if (index > 0)
            {
                // Queue etiquette: stop queueGap metres short of the slot on the approach side.
                Vector3 gapped = _salePoint.QueueStandPosition(index, slot, transform.position);
                if (gapped.x != slot.x || gapped.z != slot.z)
                {
                    Vector3 sampled;
                    if (SampleNavMesh(gapped, out sampled, 1.2f)) destination = sampled;
                    Transform player = ResolvePlayer();
                    if (player != null && FlatDistance(player.position, destination) < 0.75f) destination = slot;
                }
            }
            if (!SetDestination(destination) && destination.x != slot.x)
            {
                // Gap spot refused by the agent (off the NavMesh / unreachable): fall back to the authored slot.
                SetDestination(slot);
            }
        }

        private void FinishLeave()
        {
            if (_leaveReached) return;
            _leaveReached = true;
            StopMoving();
            Action<CustomerBrain> handler = LeaveCompleted;
            if (handler != null) handler(this);
        }

        private void PlayBoughtEffect(string effectId)
        {
            if (effects == null || string.IsNullOrEmpty(effectId)) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Catalog == null) return;
            EffectData data = gm.Catalog.FindEffect(effectId);
            if (data != null) effects.Apply(data);
        }

        // ------------------------------------------------------------------ ambient idle cluster

        private void ResetClusterState()
        {
            _clusterPhase = 0;
            _clusterHash = 0;
            _clusterTalkIndex = 0;
            _clusterHasPeer = false;
            _clusterDwellLeft = 0f;
            _clusterTalkLeft = 0f;
            _toastReplyLeft = 0f;
            _clusterSpot = Vector3.zero;
            _clusterFacePoint = Vector3.zero;
        }

        /// <summary>Starts / re-issues the walk to the cluster spot (NavMesh-sampled; falls back to Leave when unreachable).</summary>
        private void EnterIdleClusterWalk()
        {
            _clusterPhase = 1;
            Vector3 sampled;
            Vector3 target = SampleNavMesh(_clusterSpot, out sampled, 1.2f) ? sampled : _clusterSpot;
            _clusterSpot = target;
            if (SetDestination(target)) return;
            // No usable agent yet (deferred at cold load): OnAgentReady re-issues. A usable agent
            // that refuses the destination means the spot is off the baked NavMesh -> walk off.
            if (agent != null && agent.enabled && agent.isOnNavMesh) ChangeState(NpcState.Leave);
        }

        private void UpdateIdleCluster()
        {
            if (_clusterPhase == 1)
            {
                if (!HasArrived()) return;
                _clusterPhase = 2;
                StopMoving();
                ResetIdleLook();
                _clusterTalkIndex = 0;
                _clusterDwellLeft = AmbientTownRules.ClusterDwellSeconds(_clusterHash);
                _clusterTalkLeft = AmbientTownRules.ClusterTalkLeadSeconds(_clusterHash);
                return;
            }
            if (_clusterPhase != 2) return;

            // Stand facing the clustered peer or the venue door; the player-facing look-at is the
            // NpcCharacterPresenter / CharacterWalkAnimator's own layer (3 m look-at).
            FacePoint(_clusterFacePoint, TickDelta);

            if (_clusterHasPeer)
            {
                _clusterTalkLeft -= TickDelta;
                if (_clusterTalkLeft <= 0f)
                {
                    _clusterTalkLeft = AmbientTownRules.ClusterTalkInterval(_clusterHash, _clusterTalkIndex);
                    _clusterTalkIndex++;
                    PlayClusterTalkGesture();
                }
            }

            if (_toastReplyLeft > 0f)
            {
                _toastReplyLeft -= TickDelta;
                if (_toastReplyLeft <= 0f)
                {
                    _toastReplyLeft = 0f;
                    PlayClusterGesture(AmbientTownRules.BarToastReplyGestureKind);
                }
            }

            _clusterDwellLeft -= TickDelta;
            if (_clusterDwellLeft <= 0f)
            {
                _clusterPhase = 0;
                _leaveReached = false;
                _leaveUnreachable = _leavePoint == null;
                ChangeState(NpcState.Leave);
            }
        }

        /// <summary>
        /// Plays the character body's public "talk" gesture (ProceduralCharacter.PlayGesture) on
        /// the clustered-peer cadence. NpcCharacterPresenter has no public PlayGesture path (its
        /// talk loop is dialogue-driven only), so the gesture goes straight to the body animator;
        /// cached, null-safe, never throws when the character is missing or already gesturing.
        /// </summary>
        private void PlayClusterTalkGesture()
        {
            if (!_clusterVisualResolved)
            {
                _clusterVisualResolved = true;
                _clusterVisual = GetComponentInChildren<ProceduralCharacter>(true);
            }
            if (_clusterVisual == null) return;
            if (_clusterVisual.IsPlayingGesture) return;
            _clusterVisual.PlayGesture(NpcPresenceRules.TalkGestureKind);
        }

        /// <summary>
        /// Toast-beat gesture helper (AAA Wave 5): plays <paramref name="kind"/> ("sale" raised
        /// glass / "acknowledge" cheer reply) through the cached public body animator. Null-safe
        /// and never interrupts a gesture already playing (talk, reaction, acknowledge, sale).
        /// Returns true only when the body accepted it. No allocations after the first lookup.
        /// </summary>
        private bool PlayClusterGesture(string kind)
        {
            if (!_clusterVisualResolved)
            {
                _clusterVisualResolved = true;
                _clusterVisual = GetComponentInChildren<ProceduralCharacter>(true);
            }
            if (_clusterVisual == null) return false;
            if (_clusterVisual.IsPlayingGesture) return false;
            return _clusterVisual.PlayGesture(kind);
        }

        private void ResolveEffects()
        {
            if (effects != null) return;
            effects = GetComponent<CustomerEffects>();
            if (effects == null) effects = GetComponentInChildren<CustomerEffects>();
        }
    }
}
