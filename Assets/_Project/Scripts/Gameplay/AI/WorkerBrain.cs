using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Darlene / worker stub (plan.html section 07: "customers, Darlene, and the cop are
    /// configurations, not rewrites"). Presentation only - no production, no bottles, no
    /// WorldState: Darlene's 4 bottles/day is a Core/GameManager model that does not exist yet,
    /// so this brain only plays the back-room loop:
    ///
    ///   Idle   - stands at restPoint (if assigned) for idleDurationSec
    ///   Travel - walks to workPoint (the back-room crate) or back to restPoint
    ///   Work   - works for workDurationSec with animator bool workingBoolParam set
    ///   Idle   - ... and repeats
    ///
    /// Inspector wiring: attach where Spur_DarlenePoint is restPoint; workPoint = the spot in
    /// front of Spur_Crate_Prop (e.g. the Spur_BackRoomCrate anchor).
    ///
    /// Movement feel (NPC movement pass): walking is the NavMeshAgent's (smooth start / stop,
    /// faces its velocity). While Idle and standing still, the worker turns smoothly to face a
    /// nearby player (within facePlayerRange - Darlene looks at you when you walk up to talk) and
    /// otherwise plays the cheap idle look-around; in Work it faces workPoint.
    /// </summary>
    public sealed class WorkerBrain : NpcBrain
    {
        [Header("Darlene / worker loop")]
        [Tooltip("Where the worker works (back-room crate). Empty: the worker stays idle.")]
        [SerializeField] private Transform workPoint;
        [Tooltip("Where the worker idles between work bouts (Spur_DarlenePoint). Empty: stays put.")]
        [SerializeField] private Transform restPoint;
        [Tooltip("Seconds spent idling before walking to workPoint.")]
        [SerializeField] private float idleDurationSec = 6f;
        [Tooltip("Seconds spent in the Work state at workPoint.")]
        [SerializeField] private float workDurationSec = 4f;
        [Tooltip("Optional animator; workingBoolParam is true while in Work.")]
        [SerializeField] private Animator animator;
        [SerializeField] private string workingBoolParam = "Working";
        [Tooltip("While Idle and standing: planar distance (m) to the player within which the worker turns to face them.")]
        [SerializeField] private float facePlayerRange = 3.2f;

        private bool _returningToRest;

        /// <summary>True while the worker is in the Work state.</summary>
        public bool IsWorking { get { return State == NpcState.Work; } }

        protected override void OnAwake()
        {
            ChangeState(NpcState.Idle);
        }

        /// <summary>
        /// Cold-load deferred agent is ready again (T-058): re-issue the destination of the
        /// current state, because the SetDestination from OnStateEnter was ignored while the
        /// agent was disabled. Idle -> restPoint, Travel -> workPoint / restPoint. Work and
        /// Leave stand still.
        /// </summary>
        protected override void OnAgentReady()
        {
            if (State == NpcState.Idle)
            {
                if (restPoint != null) SetDestination(restPoint.position);
            }
            else if (State == NpcState.Travel)
            {
                Transform target = _returningToRest ? restPoint : workPoint;
                if (target != null) SetDestination(target.position);
            }
        }

        protected override void OnStateEnter(NpcState state)
        {
            switch (state)
            {
                case NpcState.Idle:
                    if (restPoint != null) SetDestination(restPoint.position);
                    break;

                case NpcState.Travel:
                    Transform target = _returningToRest ? restPoint : workPoint;
                    if (target != null) SetDestination(target.position);
                    break;

                case NpcState.Work:
                    SetWorkingAnimation(true);
                    break;

                case NpcState.Leave:
                    StopMoving();
                    break;
            }
        }

        protected override void OnStateExit(NpcState state)
        {
            if (state == NpcState.Work) SetWorkingAnimation(false);
        }

        protected override void OnStateUpdate(NpcState state)
        {
            switch (state)
            {
                case NpcState.Idle:
                    UpdateStandingPresence();
                    if (StateTime < idleDurationSec) break;
                    if (workPoint == null) break;
                    if (restPoint != null && !HasArrived()) break;
                    _returningToRest = false;
                    ChangeState(NpcState.Travel);
                    break;

                case NpcState.Travel:
                    if (!HasArrived()) break;
                    if (_returningToRest)
                    {
                        _returningToRest = false;
                        ChangeState(NpcState.Idle);
                    }
                    else
                    {
                        ChangeState(NpcState.Work);
                    }
                    break;

                case NpcState.Work:
                    FacePoint(WorkFacingPoint(), TickDelta);
                    if (StateTime < workDurationSec) break;
                    if (restPoint != null)
                    {
                        _returningToRest = true;
                        ChangeState(NpcState.Travel);
                    }
                    else
                    {
                        ChangeState(NpcState.Idle);
                    }
                    break;
            }
        }

        /// <summary>Idle presence while standing: face a nearby player, else the cheap idle look-around. Both no-op while walking.</summary>
        private void UpdateStandingPresence()
        {
            Transform player = NpcPlayerProbe.Player;
            if (player != null && FlatDistance(player.position, transform.position) <= facePlayerRange)
            {
                FacePoint(player.position, TickDelta);
                return;
            }
            IdleLookAround(TickDelta);
        }

        private Vector3 WorkFacingPoint()
        {
            return workPoint != null ? workPoint.position : transform.position + transform.forward;
        }

        private void SetWorkingAnimation(bool value)
        {
            if (animator != null && !string.IsNullOrEmpty(workingBoolParam)) animator.SetBool(workingBoolParam, value);
        }
    }
}
