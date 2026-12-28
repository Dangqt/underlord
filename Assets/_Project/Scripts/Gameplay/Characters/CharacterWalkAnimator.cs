using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Procedural walk cycle for the limb-split Blender character models (T-077). Lives on the
    /// character root next to <see cref="ProceduralCharacter"/>; has NO skeleton, bones or clips:
    /// the exported FBX carries separate child meshes whose origins are the joints —
    /// "LegL" / "LegR" (hip pivots) on Darlene and "LegL" / "LegR" / "ArmL" / "ArmR" (hip / shoulder
    /// pivots) on CustomerA, CustomerB and Cop. Player, Randy and Shopkeeper have no limb meshes
    /// (static poses / first-person body) and never get this component.
    ///
    /// <see cref="Configure"/> stores the rest pose (child local rotations + the "Model" wrapper's
    /// local position / rotation) and the limb transforms. <see cref="Step"/> is the pure, testable
    /// core: given dt and planar speed (m/s) it drives
    ///   amplitude  _amp -> MoveTowards(moving ? 1 : 0, dt * 6)        moving = speed > 0.08 m/s
    ///   phase      _phase += dt * GaitRate * clamp(speed / 1.3, 0.55, 1.5)   while moving
    ///   angle      a = 28 deg * _amp * sin(_phase)
    ///   legs       LegL = rest * Euler(+a, 0, 0), LegR = rest * Euler(-a, 0, 0)
    ///   arms       ArmL = rest * Euler(-0.65a, 0, 0), ArmR = rest * Euler(+0.65a, 0, 0)
    ///   body       Model.localPosition = rest + up * (0.035 * _amp * (0.5 - 0.5 cos 2*_phase)
    ///                                                   + (1 - _amp) * 0.006 * sin(_time * 1.6))
    ///              Model.localRotation = rest * Euler(3.5 deg * _amp, 0, 0)      (slight forward lean)
    /// With HasLimbs == false (no leg transforms) Step does nothing at all: no bob, no breath.
    ///
    /// <see cref="LateUpdate"/> measures planar speed (XZ) per frame: a NavMeshAgent on this
    /// GameObject or a parent (enabled and on the navmesh) supplies its velocity; otherwise the
    /// character root's position delta divided by dt. dt is clamped to 0.05 s.
    ///
    /// Presentation only: no WorldState / GameManager access, no per-frame allocations, no
    /// exceptions when limbs or the model root are missing. Safe with or without Configure
    /// (a disabled / not-configured animator is inert).
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): LateUpdate timing, NavMeshAgent.velocity
    /// behaviour, and the visual look of the swing axis/sign on the imported FBX (seen in reviews).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterWalkAnimator : MonoBehaviour
    {
        public const string LegLName = "LegL";
        public const string LegRName = "LegR";
        public const string ArmLName = "ArmL";
        public const string ArmRName = "ArmR";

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
        /// <summary>Idle breathing rise/fall at zero amplitude (metres).</summary>
        public const float IdleBreathMeters = 0.006f;
        /// <summary>Idle breathing angular rate (rad/s).</summary>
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

        private float _phase;
        private float _amplitude;
        private float _time;
        private float _currentSpeed;
        private Vector3 _lastPosition;
        private bool _hasLastPosition;

        /// <summary>True when at least one leg transform (LegL or LegR) is configured — the gate for Step.</summary>
        public bool HasLimbs { get { return _legL != null || _legR != null; } }

        /// <summary>Number of limb transforms found by the last Configure (0, 2 or 4).</summary>
        public int LimbCount { get { return _limbCount; } }

        /// <summary>Comma-separated names of the limb transforms found by the last Configure ("LegL,LegR,ArmL,ArmR"); empty when none.</summary>
        public string LimbNames { get { return _limbNames; } }

        /// <summary>Current walk phase in radians (advances only while moving).</summary>
        public float Phase { get { return _phase; } }

        /// <summary>Current swing amplitude 0..1 (ramps at 6/s toward 1 while moving, 0 while idle).</summary>
        public float Amplitude { get { return _amplitude; } }

        /// <summary>Planar speed (m/s) used by the last Step / LateUpdate.</summary>
        public float CurrentSpeed { get { return _currentSpeed; } }

        /// <summary>The "Model" wrapper transform this animator poses (null when not configured / detached).</summary>
        public Transform ModelRoot { get { return _modelRoot; } }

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
        /// Binds the animator to a model instance: finds LegL / LegR / ArmL / ArmR below
        /// <paramref name="modelRoot"/> (case-insensitive) and stores their rest local rotations
        /// plus the model root's rest local position / rotation. Idempotent: every call re-reads the
        /// rest pose and resets the phase / amplitude. Null detaches (HasLimbs false, pose state
        /// cleared) — used when a character is rebuilt without limb meshes.
        /// </summary>
        public void Configure(Transform modelRoot)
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
            _phase = 0f;
            _amplitude = 0f;
            _time = 0f;
            _currentSpeed = 0f;
            _lastPosition = Vector3.zero;
            _hasLastPosition = false;

            if (modelRoot == null) return;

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

        /// <summary>
        /// Advances the walk pose by <paramref name="dt"/> seconds at <paramref name="planarSpeed"/>
        /// metres/second (pure core of LateUpdate — call it directly from tests). Does nothing at
        /// all when HasLimbs is false. Negative / NaN inputs are treated as zero.
        /// </summary>
        public void Step(float dt, float planarSpeed)
        {
            if (!HasLimbs || _modelRoot == null) return;
            if (!(dt > 0f) || float.IsInfinity(dt)) dt = 0f;
            if (!(planarSpeed > 0f) || float.IsInfinity(planarSpeed)) planarSpeed = 0f;

            _currentSpeed = planarSpeed;
            bool moving = planarSpeed > MoveThreshold;
            _amplitude = Mathf.MoveTowards(_amplitude, moving ? 1f : 0f, dt * AmplitudeRampPerSecond);
            if (moving)
            {
                float gaitScale = Mathf.Clamp(planarSpeed / ReferenceSpeed, MinGaitScale, MaxGaitScale);
                _phase += dt * GaitRate * gaitScale;
            }
            _time += dt;

            float swing = LegSwingDegrees * _amplitude * Mathf.Sin(_phase);
            if (_legL != null) _legL.localRotation = _baseLegL * Quaternion.Euler(swing, 0f, 0f);
            if (_legR != null) _legR.localRotation = _baseLegR * Quaternion.Euler(-swing, 0f, 0f);
            float armSwing = swing * ArmSwingRatio;
            if (_armL != null) _armL.localRotation = _baseArmL * Quaternion.Euler(-armSwing, 0f, 0f);
            if (_armR != null) _armR.localRotation = _baseArmR * Quaternion.Euler(armSwing, 0f, 0f);

            float bob = BobMeters * _amplitude * (0.5f - 0.5f * Mathf.Cos(2f * _phase));
            float breath = (1f - _amplitude) * IdleBreathMeters * Mathf.Sin(_time * IdleBreathRate);
            _modelRoot.localPosition = _baseRootPosition + new Vector3(0f, bob + breath, 0f);
            _modelRoot.localRotation = _baseRootRotation * Quaternion.Euler(LeanDegrees * _amplitude, 0f, 0f);
        }

        /// <summary>
        /// Restores the rest pose (limb rotations, model root position / rotation) and clears the
        /// walk state (phase, amplitude, speed, last position). Safe at any time.
        /// </summary>
        public void ResetPose()
        {
            if (_legL != null) _legL.localRotation = _baseLegL;
            if (_legR != null) _legR.localRotation = _baseLegR;
            if (_armL != null) _armL.localRotation = _baseArmL;
            if (_armR != null) _armR.localRotation = _baseArmR;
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
            if (!HasLimbs || _modelRoot == null) return;

            float dt = Time.deltaTime;
            if (!(dt > 0f)) dt = 0f;
            if (dt > MaxDeltaTime) dt = MaxDeltaTime;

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
