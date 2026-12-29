using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Procedural motion for the runtime characters (limb-split Blender models, static FBX models and the
    /// procedural kit fallback). Lives on the character root next to <see cref="ProceduralCharacter"/>; has
    /// NO skeleton, bones or clips — the exported FBX carries separate child meshes whose origins are the
    /// joints ("LegL" / "LegR" hip pivots, "ArmL" / "ArmR" shoulder pivots) and a "Head" child at the neck.
    /// There are three additive layers, all applied to captured rest poses (base * offset, written each frame):
    ///
    /// 1. WALK (T-077, limb rigs only) — <see cref="Step"/> is the pure, testable gait core:
    ///   amplitude  _amp -> MoveTowards(moving ? 1 : 0, dt * 6)        moving = speed > 0.08 m/s
    ///   phase      _phase += dt * GaitRate * clamp(speed / 1.3, 0.55, 1.5)   while moving
    ///   angle      a = 28 deg * _amp * sin(_phase)
    ///   legs       LegL = rest * Euler(+a, 0, 0), LegR = rest * Euler(-a, 0, 0)
    ///   arms       ArmL = rest * Euler(-0.65a, 0, 0), ArmR = rest * Euler(+0.65a, 0, 0)
    ///   body       Model.localPosition = rest + up * 0.035 * _amp * (0.5 - 0.5 cos 2*_phase)
    ///              Model.localRotation = rest * Euler(3.5 deg * _amp, 0, 0)      (slight forward lean)
    ///   With HasLimbs == false the walk layer does nothing (no amplitude, no phase, no leg swing).
    ///
    /// 2. IDLE (every configured character: limb rigs, static FBX with root + Head, procedural fallback Head) —
    ///   deterministic per-character phase offset <see cref="CharacterAnimRules.PhaseFor(int,int,string)"/>
    ///   (0.25 Hz): chest breath on the Model wrapper (+0.010 m limbless / +0.006 m with limbs, scaled by
    ///   1 - amplitude), Head bob +0.004 m, micro sway on the chest (pitch/roll/yaw <= 0.7 deg), the Head
    ///   (<= 0.9 deg) and the arms (<= 2 deg). On top of the breath the idle layer carries a slow seeded
    ///   life term at 0.125 Hz (half the breath rate, phase-offset from it): a head roll (tilt) of
    ///   +-2.5 deg (<see cref="CharacterAnimRules.HeadTiltOffset"/>) and a lateral torso weight shift of
    ///   +-0.0035 m / +-0.5 deg roll (<see cref="CharacterAnimRules.TorsoShiftMeters"/> /
    ///   <see cref="CharacterAnimRules.TorsoShiftDeg"/>) on the Model wrapper's local X. All idle terms
    ///   are multiplied by (1 - amplitude), so at full walk amplitude the walk pose is exactly the old
    ///   T-077 pose. The procedural fallback has no Model wrapper (the body mesh sits on the root): only
    ///   its Head child is animated (breath bob + tilt).
    ///
    /// 3. LOOK-AT + GESTURES (additive on top of both layers) —
    ///   SetLookAtTarget(target, weight) / ClearLookAtTarget(): the Head turns toward the target's head
    ///   position (clamped yaw +-55 deg, pitch +-18 deg, pure <see cref="CharacterAnimRules.LookAtAngles"/>)
    ///   while the target is within range (5 m) and in front (95 deg half-angle gate); weight fades over
    ///   0.25 s, angles move at most 240 deg/s, shortest arc. When standing (amplitude 0) the Model wrapper
    ///   also takes up to +-20 deg of the yaw ("torso" turn), the Head carries the remainder; while walking
    ///   the torso yaw share is 0 so the body keeps facing the movement direction. Never touches the root.
    ///   PlayGesture(kind[, holdSeconds]) plays "sale" (right-hand offer + nod, 0.9 s), "talk" (head bob +
    ///   both-arm emphasis beats, 0.8 s cycle), "nod" (0.6 s), "wave" (right arm up + wave, 1.0 s),
    ///   "acknowledge" (short nod + head tilt, 0.55 s) or "react" (startle / flinch: head back/up, torso
    ///   back, arm guard, 0.5 s) as an additive pose from <see cref="CharacterAnimRules.GesturePose(CharacterGesture,float)"/>; arms move
    ///   around the shoulder pivots (ArmR / ArmL) when the rig has them, otherwise only the head/torso part
    ///   plays. Holds loop the cycle for holdSeconds; re-triggering restarts; unknown kinds are ignored.
    ///   IsPlayingGesture / CurrentGesture report the state.
    ///
    /// <see cref="LateUpdate"/> measures planar speed (XZ) per frame for the walk layer: a NavMeshAgent on
    /// this GameObject or a parent (enabled and on the navmesh) supplies its velocity; otherwise the
    /// character root's position delta divided by dt. dt = scaled Time.deltaTime clamped to 0.05 s (pauses
    /// with timeScale 0; never unscaled). No per-frame allocations, no exceptions when limbs, the model
    /// wrapper or the Head are missing. Safe with or without Configure (a disabled / not-configured animator
    /// is inert).
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): LateUpdate timing, NavMeshAgent.velocity behaviour,
    /// and the visual look of the swing axis/sign, head look-at and gestures on the imported FBX.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterWalkAnimator : MonoBehaviour
    {
        public const string LegLName = "LegL";
        public const string LegRName = "LegR";
        public const string ArmLName = "ArmL";
        public const string ArmRName = "ArmR";
        public const string HeadName = "Head";

        /// <summary>Gait speed at which the stride rate is nominal (m/s).</summary>
        public const float ReferenceSpeed = 1.3f;
        /// <summary>Nominal stride frequency (strides per second) at ReferenceSpeed.</summary>
        public const float StridesPerSecond = 1.75f;
        /// <summary>Phase rate in radians per second at ReferenceSpeed (2*pi*1.75 = ~11 rad/s).</summary>
        public const float GaitRate = 2f * Mathf.PI * StridesPerSecond;
        /// <summary>Planar speed above which the character counts as walking (m/s).</summary>
        public const float MoveThreshold = 0.08f;
        /// <summary>Stride-rate scale limits relative to ReferenceSpeed.</summary>
        public const float MinGaitScale = 0.55f;
        public const float MaxGaitScale = 1.5f;
        /// <summary>How fast the swing amplitude ramps between idle (0) and walking (1) per second.</summary>
        public const float AmplitudeRampPerSecond = 6f;
        /// <summary>Maximum hip swing in degrees at full amplitude.</summary>
        public const float LegSwingDegrees = 28f;
        /// <summary>Arm swing as a fraction of the leg swing (opposite phase to the same-side leg).</summary>
        public const float ArmSwingRatio = 0.65f;
        /// <summary>Vertical body bob peak-to-zero at full amplitude (metres).</summary>
        public const float BobMeters = 0.035f;
        /// <summary>Legacy idle breathing amplitude (metres): the limb-rig chest breath is now CharacterAnimRules.LimbedChestBreathMeters (same 0.006 m).</summary>
        public const float IdleBreathMeters = CharacterAnimRules.LimbedChestBreathMeters;
        /// <summary>Legacy idle breathing rate (rad/s); the live value is CharacterAnimRules.BreathOmega (2*pi*0.25 Hz).</summary>
        public const float IdleBreathRate = 1.6f;
        /// <summary>Forward lean of the body at full amplitude (degrees, +X).</summary>
        public const float LeanDegrees = 3.5f;
        /// <summary>Frame delta cap (seconds).</summary>
        public const float MaxDeltaTime = 0.05f;

        private Transform _modelRoot;
        private Vector3 _baseRootPosition = Vector3.zero;
        private Quaternion _baseRootRotation = Quaternion.identity;

        private Transform _legL;
        private Transform _legR;
        private Transform _armL;
        private Transform _armR;
        private Quaternion _baseLegL = Quaternion.identity;
        private Quaternion _baseLegR = Quaternion.identity;
        private Quaternion _baseArmL = Quaternion.identity;
        private Quaternion _baseArmR = Quaternion.identity;
        private int _limbCount;
        private string _limbNames = string.Empty;

        private Transform _head;
        private Quaternion _baseHeadRotation = Quaternion.identity;
        private Vector3 _baseHeadPosition = Vector3.zero;
        private float _phaseOffset;

        private float _phase;
        private float _amplitude;
        private float _time;
        private float _currentSpeed;
        private Vector3 _lastPosition;
        private bool _hasLastPosition;

        // look-at state
        private Transform _lookTarget;
        private float _lookWeight;
        private float _lookBlend;
        private float _lookYaw;
        private float _lookPitch;
        private float _lookTorso;

        // gesture state
        private CharacterGesture _gesture;
        private string _gestureName = string.Empty;
        private float _gestureTime;
        private float _gestureDuration;
        private GestureSample _gestureSample;

        /// <summary>True when at least one leg transform (LegL or LegR) is configured — the gate for the walk layer.</summary>
        public bool HasLimbs { get { return _legL != null || _legR != null; } }

        /// <summary>Number of limb transforms found by the last Configure (0, 2 or 4).</summary>
        public int LimbCount { get { return _limbCount; } }

        /// <summary>Comma-separated names of the limb transforms found by the last Configure ("LegL,LegR,ArmL,ArmR"); empty when none.</summary>
        public string LimbNames { get { return _limbNames; } }

        /// <summary>Current walk phase in radians (advances only while moving).</summary>
        public float Phase { get { return _phase; } }

        /// <summary>Current swing amplitude 0..1 (ramps at 6/s toward 1 while moving, 0 while idle).</summary>
        public float Amplitude { get { return _amplitude; } }

        /// <summary>Planar speed (m/s) used by the last Step / LateUpdate (limb rigs only).</summary>
        public float CurrentSpeed { get { return _currentSpeed; } }

        /// <summary>The "Model" wrapper transform this animator poses (null when not configured / detached, or on the procedural fallback which has no wrapper).</summary>
        public Transform ModelRoot { get { return _modelRoot; } }

        /// <summary>The Head transform this animator poses (the FBX "Head" child or the fallback head mesh; null when absent).</summary>
        public Transform HeadTransform { get { return _head; } }

        /// <summary>True when a model root and/or a head transform is bound (the animator has something to animate).</summary>
        public bool IsConfigured { get { return _modelRoot != null || _head != null; } }

        /// <summary>Deterministic per-character breathing phase offset in radians (0..2*pi).</summary>
        public float PhaseOffset { get { return _phaseOffset; } }

        /// <summary>Current look-at blend 0..1 (fades toward the requested weight over CharacterAnimRules.LookBlendSeconds).</summary>
        public float LookBlend { get { return _lookBlend; } }

        /// <summary>Current look-at yaw offset in degrees (+ = toward the character's right; +-LookHeadYawMaxDeg).</summary>
        public float LookYawDeg { get { return _lookYaw; } }

        /// <summary>Current look-at pitch offset in degrees (+ = looking down; +-LookHeadPitchMaxDeg).</summary>
        public float LookPitchDeg { get { return _lookPitch; } }

        /// <summary>Current torso share of the look-at yaw (Model wrapper yaw, +-LookTorsoYawMaxDeg; 0 while walking).</summary>
        public float LookTorsoYawDeg { get { return _lookTorso; } }

        /// <summary>The look-at target transform (null when cleared).</summary>
        public Transform LookTarget { get { return _lookTarget; } }

        /// <summary>True while a gesture is playing (one-shot cycle or hold window).</summary>
        public bool IsPlayingGesture { get { return _gesture != CharacterGesture.None; } }

        /// <summary>Name of the gesture being played ("sale" / "talk" / "nod" / "wave" / "acknowledge" / "react"); empty when none. Static string, no allocation.</summary>
        public string CurrentGesture { get { return _gestureName; } }

        /// <summary>Seconds elapsed in the current gesture cycle (0 when none).</summary>
        public float GestureTime { get { return _gestureTime; } }

        /// <summary>True for the four limb child names (case-insensitive).</summary>
        public static bool IsLimbName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            return string.Equals(objectName, LegLName, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(objectName, LegRName, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(objectName, ArmLName, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(objectName, ArmRName, System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when at least one of LegL / LegR / ArmL / ArmR exists below <paramref name="root"/> (case-insensitive).</summary>
        public static bool HasLimbChildren(Transform root)
        {
            if (root == null) return false;
            return FindDeep(root, LegLName) != null
                || FindDeep(root, LegRName) != null
                || FindDeep(root, ArmLName) != null
                || FindDeep(root, ArmRName) != null;
        }

        /// <summary>Depth-first search for a descendant transform by name (case-insensitive); the root itself is not matched.</summary>
        public static Transform FindDeep(Transform root, string objectName)
        {
            if (root == null || string.IsNullOrEmpty(objectName)) return null;
            int count = root.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                if (string.Equals(child.gameObject.name, objectName, System.StringComparison.OrdinalIgnoreCase)) return child;
                Transform nested = FindDeep(child, objectName);
                if (nested != null) return nested;
            }
            return null;
        }

        /// <summary>
        /// Returns the CharacterWalkAnimator of <paramref name="character"/> (adding and configuring one when
        /// missing). Never adds one to the playable body (ProceduralCharacter.IsPlayer) — returns null there.
        /// Prefer ProceduralCharacter.WalkAnimator / SetLookAtTarget / PlayGesture, which call this.
        /// </summary>
        public static CharacterWalkAnimator Ensure(GameObject character)
        {
            if (character == null) return null;
            ProceduralCharacter pc = character.GetComponent<ProceduralCharacter>();
            if (pc != null) return pc.EnsureWalkAnimator();
            CharacterWalkAnimator walk = character.GetComponent<CharacterWalkAnimator>();
            if (walk == null)
            {
                walk = character.AddComponent<CharacterWalkAnimator>();
                Transform model = character.transform.Find(ProceduralCharacter.ModelObjectName);
                walk.Configure(model, model != null ? FindDeep(model, HeadName) : FindDeep(character.transform, HeadName), 0f);
            }
            return walk;
        }

        /// <summary>
        /// Binds the animator to a model instance: finds LegL / LegR / ArmL / ArmR and "Head" below
        /// <paramref name="modelRoot"/> (case-insensitive) and stores their rest local rotations / positions
        /// plus the model root's rest local position / rotation. Idempotent: every call re-reads the rest
        /// pose and resets the phase / amplitude / time / look angles / gesture (the look-at target
        /// reference and the phase offset stay). Null detaches (HasLimbs false, pose state and look target
        /// cleared) — the animator becomes inert.
        /// </summary>
        public void Configure(Transform modelRoot)
        {
            ConfigureInternal(modelRoot, FindDeep(modelRoot, HeadName), _phaseOffset);
        }

        /// <summary>
        /// Extended binding: <paramref name="modelRoot"/> is the transform whose local position / rotation
        /// carries the whole-body motion (the "Model" wrapper; null on the procedural fallback, whose body
        /// mesh sits on the character root and must not move), <paramref name="head"/> the head transform
        /// (FBX "Head" child or fallback head mesh; null when the rig has none) and <paramref name="phaseOffset"/>
        /// the deterministic idle phase in radians (CharacterAnimRules.PhaseFor).
        /// </summary>
        public void Configure(Transform modelRoot, Transform head, float phaseOffset)
        {
            if (modelRoot == null && head == null)
            {
                ConfigureInternal(null, null, phaseOffset);
                return;
            }
            ConfigureInternal(modelRoot, head, float.IsNaN(phaseOffset) || float.IsInfinity(phaseOffset) ? 0f : phaseOffset);
        }

        private void ConfigureInternal(Transform modelRoot, Transform head, float phaseOffset)
        {
            _legL = null;
            _legR = null;
            _armL = null;
            _armR = null;
            _baseLegL = Quaternion.identity;
            _baseLegR = Quaternion.identity;
            _baseArmL = Quaternion.identity;
            _baseArmR = Quaternion.identity;
            _limbCount = 0;
            _limbNames = string.Empty;
            _modelRoot = modelRoot;
            _baseRootPosition = Vector3.zero;
            _baseRootRotation = Quaternion.identity;
            _head = head;
            _baseHeadRotation = Quaternion.identity;
            _baseHeadPosition = Vector3.zero;
            _phaseOffset = phaseOffset;
            _phase = 0f;
            _amplitude = 0f;
            _time = 0f;
            _currentSpeed = 0f;
            _lastPosition = Vector3.zero;
            _hasLastPosition = false;
            _lookBlend = 0f;
            _lookYaw = 0f;
            _lookPitch = 0f;
            _lookTorso = 0f;
            _gesture = CharacterGesture.None;
            _gestureName = string.Empty;
            _gestureTime = 0f;
            _gestureDuration = 0f;
            _gestureSample = default(GestureSample);

            if (modelRoot == null && head == null)
            {
                _lookTarget = null;
                _lookWeight = 0f;
                return;
            }

            if (modelRoot != null)
            {
                _baseRootPosition = modelRoot.localPosition;
                _baseRootRotation = modelRoot.localRotation;

                _legL = FindDeep(modelRoot, LegLName);
                _legR = FindDeep(modelRoot, LegRName);
                _armL = FindDeep(modelRoot, ArmLName);
                _armR = FindDeep(modelRoot, ArmRName);

                string names = string.Empty;
                if (_legL != null)
                {
                    _baseLegL = _legL.localRotation;
                    names = LegLName;
                }
                if (_legR != null)
                {
                    _baseLegR = _legR.localRotation;
                    names = AppendName(names, LegRName);
                }
                if (_armL != null)
                {
                    _baseArmL = _armL.localRotation;
                    names = AppendName(names, ArmLName);
                }
                if (_armR != null)
                {
                    _baseArmR = _armR.localRotation;
                    names = AppendName(names, ArmRName);
                }
                _limbNames = names;
                _limbCount = Count(_legL) + Count(_legR) + Count(_armL) + Count(_armR);
            }

            if (_head != null)
            {
                _baseHeadRotation = _head.localRotation;
                _baseHeadPosition = _head.localPosition;
            }
        }

        // ------------------------------------------------------------------ public animation API

        /// <summary>
        /// Makes the character look toward <paramref name="target"/> (its head position = target.position +
        /// up * CharacterAnimRules.LookTargetEyeHeight) while it stays within range and in front. The Head
        /// takes up to +-55 deg yaw / +-18 deg pitch; when standing the Model wrapper adds up to +-20 deg of
        /// the yaw ("torso" turn), while walking the body keeps facing the movement direction. The weight
        /// (0..1) fades in over 0.25 s; angles move at up to 240 deg/s. Null target behaves like ClearLookAtTarget.
        /// </summary>
        public void SetLookAtTarget(Transform target, float weight = 1f)
        {
            if (target == null)
            {
                ClearLookAtTarget();
                return;
            }
            _lookTarget = target;
            if (float.IsNaN(weight) || float.IsInfinity(weight)) weight = 0f;
            _lookWeight = CharacterAnimRules.Clamp01(weight);
        }

        /// <summary>Stops looking at the target; the head / torso ease back to neutral (240 deg/s, weight fades over 0.25 s).</summary>
        public void ClearLookAtTarget()
        {
            _lookTarget = null;
            _lookWeight = 0f;
        }

        /// <summary>Plays a gesture once: "sale" (0.9 s), "talk" (0.8 s), "nod" (0.6 s), "wave" (1.0 s), "acknowledge" (0.55 s) or "react" (0.5 s); case-insensitive. Returns false (ignored) for unknown names.</summary>
        public bool PlayGesture(string kind)
        {
            return PlayGesture(kind, 0f);
        }

        /// <summary>
        /// Plays (or re-triggers) a gesture. With <paramref name="holdSeconds"/> &gt; one cycle the cycle keeps
        /// looping for that many seconds (e.g. "talk" for the length of a dialogue line, "wave" while calling
        /// someone over). Re-triggering restarts the cycle and replaces the previous gesture. Returns false
        /// (state untouched) for unknown / empty names.
        /// </summary>
        public bool PlayGesture(string kind, float holdSeconds)
        {
            CharacterGesture g;
            if (!CharacterAnimRules.TryParseGesture(kind, out g) || g == CharacterGesture.None) return false;
            float cycle = CharacterAnimRules.GestureDuration(g);
            if (cycle <= 0f) return false;
            float hold = holdSeconds > 0f && !float.IsInfinity(holdSeconds) ? holdSeconds : 0f;
            _gesture = g;
            _gestureName = CharacterAnimRules.GestureName(g);
            _gestureTime = 0f;
            _gestureDuration = hold > cycle ? hold : cycle;
            _gestureSample = default(GestureSample);
            return true;
        }

        /// <summary>Stops the current gesture immediately (pose returns to the idle / walk layer).</summary>
        public void ClearGesture()
        {
            _gesture = CharacterGesture.None;
            _gestureName = string.Empty;
            _gestureTime = 0f;
            _gestureDuration = 0f;
            _gestureSample = default(GestureSample);
        }

        // ------------------------------------------------------------------ pure step core

        /// <summary>
        /// Advances all three layers (walk, idle, look-at, gesture) by <paramref name="dt"/> seconds at
        /// <paramref name="planarSpeed"/> metres/second (pure core of LateUpdate — call it directly from
        /// tests). Inert when nothing is configured (no model root and no head). The walk layer only runs
        /// with leg limbs; limbless rigs keep amplitude 0 and just breathe / look / gesture. Negative, NaN
        /// or infinite inputs are treated as zero.
        /// </summary>
        public void Step(float dt, float planarSpeed)
        {
            if (_modelRoot == null && _head == null) return;
            if (!(dt > 0f) || float.IsInfinity(dt)) dt = 0f;
            if (!(planarSpeed > 0f) || float.IsInfinity(planarSpeed)) planarSpeed = 0f;

            _time += dt;
            if (HasLimbs)
            {
                _currentSpeed = planarSpeed;
                bool moving = planarSpeed > MoveThreshold;
                _amplitude = Mathf.MoveTowards(_amplitude, moving ? 1f : 0f, dt * AmplitudeRampPerSecond);
                if (moving)
                {
                    float gaitScale = Mathf.Clamp(planarSpeed / ReferenceSpeed, MinGaitScale, MaxGaitScale);
                    _phase += dt * GaitRate * gaitScale;
                }
            }

            UpdateLookAt(dt);
            UpdateGesture(dt);
            ApplyPose();
        }

        /// <summary>
        /// Restores the rest pose (limb rotations, head rotation / position, model root position /
        /// rotation) and clears the walk, look-at and gesture state (phase, amplitude, speed, time, look
        /// angles &amp; blend, gesture). The look-at target reference and the phase offset stay so the next
        /// Step starts from the rest pose and looks again. Safe at any time.
        /// </summary>
        public void ResetPose()
        {
            if (_legL != null) _legL.localRotation = _baseLegL;
            if (_legR != null) _legR.localRotation = _baseLegR;
            if (_armL != null) _armL.localRotation = _baseArmL;
            if (_armR != null) _armR.localRotation = _baseArmR;
            if (_head != null)
            {
                _head.localRotation = _baseHeadRotation;
                _head.localPosition = _baseHeadPosition;
            }
            if (_modelRoot != null)
            {
                _modelRoot.localPosition = _baseRootPosition;
                _modelRoot.localRotation = _baseRootRotation;
            }
            _phase = 0f;
            _amplitude = 0f;
            _time = 0f;
            _currentSpeed = 0f;
            _hasLastPosition = false;
            _lookBlend = 0f;
            _lookYaw = 0f;
            _lookPitch = 0f;
            _lookTorso = 0f;
            _gesture = CharacterGesture.None;
            _gestureName = string.Empty;
            _gestureTime = 0f;
            _gestureDuration = 0f;
            _gestureSample = default(GestureSample);
        }

        // ------------------------------------------------------------------ layers

        private void UpdateLookAt(float dt)
        {
            bool hasTarget = _lookTarget != null && _lookWeight > 0f;
            float gate = 0f;
            float targetYaw = 0f;
            float targetPitch = 0f;
            if (hasTarget)
            {
                Vector3 eye;
                if (_head != null) eye = _head.position;
                else { eye = transform.position; eye.y += CharacterAnimRules.LookTargetEyeHeight; }
                Vector3 targetPoint = _lookTarget.position;
                targetPoint.y += CharacterAnimRules.LookTargetEyeHeight;
                float facing = transform.eulerAngles.y;
                float yaw;
                float pitch;
                CharacterAnimRules.LookAtAngles(eye, targetPoint, facing, CharacterAnimRules.LookHeadYawMaxDeg, CharacterAnimRules.LookHeadPitchMaxDeg, out yaw, out pitch);
                gate = CharacterAnimRules.LookAtGate(eye, targetPoint, facing, CharacterAnimRules.LookRangeMeters, CharacterAnimRules.LookFrontHalfAngleDeg);
                targetYaw = yaw;
                targetPitch = pitch;
            }

            float goalBlend = gate > 0f ? _lookWeight * gate : 0f;
            _lookBlend = CharacterAnimRules.MoveTowards(_lookBlend, goalBlend, dt / CharacterAnimRules.LookBlendSeconds);
            float maxStep = CharacterAnimRules.LookSpeedDegPerSecond * dt;
            _lookYaw = CharacterAnimRules.MoveTowards(_lookYaw, gate > 0f ? targetYaw : 0f, maxStep);
            _lookPitch = CharacterAnimRules.MoveTowards(_lookPitch, gate > 0f ? targetPitch : 0f, maxStep);
            float idleFactor = 1f - _amplitude;                          // torso turn only while standing
            // only the Model wrapper can carry the torso share; the procedural fallback (no wrapper) puts all of it on the Head
            float torsoCap = _modelRoot != null ? CharacterAnimRules.LookTorsoYawMaxDeg : 0f;
            float torsoTarget = Mathf.Clamp(_lookYaw, -torsoCap, torsoCap) * idleFactor;
            _lookTorso = CharacterAnimRules.MoveTowards(_lookTorso, torsoTarget, maxStep);
        }

        private void UpdateGesture(float dt)
        {
            if (_gesture == CharacterGesture.None) return;
            _gestureTime += dt;
            float cycle = CharacterAnimRules.GestureDuration(_gesture);
            if (cycle <= 0f || _gestureTime >= _gestureDuration)
            {
                _gesture = CharacterGesture.None;
                _gestureName = string.Empty;
                _gestureTime = 0f;
                _gestureDuration = 0f;
                _gestureSample = default(GestureSample);
                return;
            }
            float t01 = _gestureTime / cycle;
            if (_gestureDuration > cycle + 1e-4f) t01 -= (float)System.Math.Floor(t01);   // held: loop the cycle
            _gestureSample = CharacterAnimRules.GesturePose(_gesture, t01);
        }

        private void ApplyPose()
        {
            float amp = _amplitude;
            float idleW = 1f - amp;
            float theta = CharacterAnimRules.BreathOmega * _time + _phaseOffset;

            // ---- walk layer (limb rigs, amplitude-weighted; exactly the T-077 pose at amplitude 1) ----
            float swing = LegSwingDegrees * amp * Mathf.Sin(_phase);
            if (_legL != null) _legL.localRotation = _baseLegL * Quaternion.Euler(swing, 0f, 0f);
            if (_legR != null) _legR.localRotation = _baseLegR * Quaternion.Euler(-swing, 0f, 0f);
            float armSwing = swing * ArmSwingRatio;

            // ---- idle layer (all terms scaled by 1 - amplitude) ----
            float idleArm = CharacterAnimRules.ArmIdleSwayDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.ArmIdleLag);
            float idleArmOut = CharacterAnimRules.ArmIdleOutDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.ArmIdleLag);
            float chestAmp = HasLimbs ? CharacterAnimRules.LimbedChestBreathMeters : CharacterAnimRules.ChestBreathMeters;
            float breath = CharacterAnimRules.BreathOffset(_time, _phaseOffset, chestAmp) * idleW;
            float chestPitch = CharacterAnimRules.ChestPitchDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.ChestPitchPhase);
            float chestRoll = CharacterAnimRules.ChestRollDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.ChestRollPhase);
            float chestYaw = CharacterAnimRules.ChestYawDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.ChestYawPhase);
            float headBob = CharacterAnimRules.HeadBobMeters * idleW * Mathf.Sin(theta + CharacterAnimRules.HeadBobLag);
            float headPitchIdle = CharacterAnimRules.HeadPitchDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.HeadPitchPhase);
            float headRollIdle = CharacterAnimRules.HeadRollDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.HeadRollPhase);
            float headYawIdle = CharacterAnimRules.HeadYawDeg * idleW * Mathf.Sin(theta + CharacterAnimRules.HeadYawPhase);
            // slow idle life (0.125 Hz, phase-offset from the breath): seeded head tilt + lateral torso weight shift
            float headTiltIdle = CharacterAnimRules.HeadTiltOffset(_time, _phaseOffset, idleW);
            float torsoShift = CharacterAnimRules.TorsoShiftMeters(_time, _phaseOffset, idleW);
            float torsoShiftRoll = CharacterAnimRules.TorsoShiftDeg(_time, _phaseOffset, idleW);

            // ---- look-at + gesture (additive) ----
            float lookW = _lookBlend;
            float lookYawHead = (_lookYaw - _lookTorso) * lookW;
            float lookPitch = _lookPitch * lookW;
            float lookTorsoTurn = _lookTorso * lookW;
            float gRx = -_gestureSample.RightArmRaiseDeg;
            float gRz = _gestureSample.RightArmSpreadDeg + _gestureSample.RightArmRollDeg;
            float gLx = -_gestureSample.LeftArmRaiseDeg;
            float gLz = -_gestureSample.LeftArmSpreadDeg - _gestureSample.LeftArmRollDeg;

            if (_armL != null) _armL.localRotation = _baseArmL * Quaternion.Euler(-armSwing + idleArm + gLx, 0f, -idleArmOut + gLz);
            if (_armR != null) _armR.localRotation = _baseArmR * Quaternion.Euler(armSwing - idleArm + gRx, 0f, idleArmOut + gRz);

            if (_head != null)
            {
                _head.localRotation = _baseHeadRotation * Quaternion.Euler(
                    headPitchIdle + lookPitch + _gestureSample.HeadNodDeg,
                    headYawIdle + lookYawHead + _gestureSample.HeadYawDeg,
                    headRollIdle + headTiltIdle + _gestureSample.HeadTiltDeg);
                Vector3 headPos = _baseHeadPosition;
                headPos.y += headBob;
                _head.localPosition = headPos;
            }

            if (_modelRoot != null)
            {
                float bob = BobMeters * amp * (0.5f - 0.5f * Mathf.Cos(2f * _phase));
                Vector3 rootPos = _baseRootPosition;
                rootPos.x += torsoShift;
                rootPos.y += bob + breath + _gestureSample.LiftMeters;
                _modelRoot.localPosition = rootPos;
                _modelRoot.localRotation = _baseRootRotation * Quaternion.Euler(
                    LeanDegrees * amp + chestPitch + _gestureSample.TorsoLeanDeg,
                    chestYaw + lookTorsoTurn + _gestureSample.TorsoYawDeg,
                    chestRoll + torsoShiftRoll);
            }
        }

        // ------------------------------------------------------------------ Unity messages

        /// <summary>
        /// Self-configure hook: when something adds this component to a built character body without
        /// calling Configure (e.g. NpcCharacterPresenter's lazy AddComponent), bind it through the
        /// ProceduralCharacter on the same GameObject (Model wrapper + Head on the model path, Head only on
        /// the procedural fallback, deterministic idle phase). Harmless when already configured or when
        /// there is no ProceduralCharacter (the component simply stays inert until Configure is called).
        /// </summary>
        private void Awake()
        {
            if (_modelRoot != null || _head != null) return;
            ProceduralCharacter owner = GetComponent<ProceduralCharacter>();
            if (owner != null) owner.EnsureWalkAnimator();
        }

        private void OnEnable()
        {
            // do not derive a speed spike from a stale position after re-enabling
            _hasLastPosition = false;
        }

        private void OnDisable()
        {
            _hasLastPosition = false;
        }

        private void LateUpdate()
        {
            if (_modelRoot == null && _head == null) return;

            float dt = Time.deltaTime;
            if (!(dt > 0f)) dt = 0f;
            if (dt > MaxDeltaTime) dt = MaxDeltaTime;

            if (!HasLimbs)
            {
                Step(dt, 0f);
                return;
            }

            Vector3 position = transform.position;
            float speed = 0f;
            bool haveAgent = false;

            NavMeshAgent agent = GetComponentInParent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                Vector3 velocity = agent.velocity;
                speed = Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z);
                haveAgent = true;
            }
            if (!haveAgent && dt > 0f && _hasLastPosition)
            {
                float dx = position.x - _lastPosition.x;
                float dz = position.z - _lastPosition.z;
                speed = Mathf.Sqrt(dx * dx + dz * dz) / dt;
            }
            _lastPosition = position;
            _hasLastPosition = true;

            Step(dt, speed);
        }

        // ------------------------------------------------------------------ helpers

        private static int Count(Transform t)
        {
            return t != null ? 1 : 0;
        }

        private static string AppendName(string names, string name)
        {
            return names.Length == 0 ? name : names + "," + name;
        }
    }
}
