using System;
using System.Collections.Generic;
using Underlord.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ambient pumpjack nod (AAA Wave 4). A hidden, DontDestroyOnLoad singleton created
    /// automatically from [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    /// (Install) — no scene / prefab wiring; null-safe everywhere; on a tree with no pumpjack it is
    /// a silent no-op with PumpjackCount 0 / IsActive false.
    ///
    /// Two hierarchies are driven (see AmbientPumpjackRules for the axis table):
    ///   PRIMITIVE  the shipping-scene "Pumpjack_Prop" / "Pumpjack_Beam" (long axis X, pre-tilted
    ///              about Z): rocks about local Z (Vector3.forward). HorseHead / Counterweight / Rod
    ///              are siblings of the beam and stay untouched.
    ///   HERO       Antigravity's Wave 4 "Prop_Hero_Pumpjack*" with a WalkingBeam / Horsehead
    ///              child: rocks about local X (Vector3.right, pitch).
    /// When at least one hero root (named *Hero_Pumpjack* / *Hero Pumpjack*) with a beam-like child
    /// exists, ONLY hero roots are driven: the primitive Pumpjack_Prop is skipped (and any primitive
    /// record from an earlier rescan is restored to its base rotation and dropped) so the hidden
    /// primitive renderers left behind by the hero pass are never double-driven. Without a hero
    /// root the primitive is the pumpjack (main today: both scenes have one, PumpjackCount 1).
    ///
    /// Discovery (Rescan): every active Transform whose name contains "pumpjack" (case-insensitive,
    /// AmbientPumpjackRules.IsPumpjackName); its beam is the first direct child whose name contains
    /// "walkingbeam", "walking", "horsehead" or "beam" (case-insensitive). A pumpjack without such a
    /// child is skipped (static prop, never touched). Rescan runs on SceneManager.sceneLoaded, when
    /// the active scene name changes (checked at most every RescanIntervalSeconds = 0.1 s = 10 Hz —
    /// an active-scene-name check, not a periodic object scan, same as AtmosphereMoodRunner), and
    /// from the public Rescan(). Records are keyed by the beam transform and keep the base
    /// localRotation, rock axis and index across rescans (so our own offset is never baked into the
    /// base); records of destroyed transforms are pruned.
    ///
    /// Update (no allocations, no Find calls): accumulates the SCALED Time.deltaTime (the nod pauses
    /// at Time.timeScale 0), wraps the clock every AmbientPumpjackRules.ClockWrapSeconds, and for each
    /// record writes only the beam's localRotation:
    ///     beam.localRotation = baseRotation * Quaternion.AngleAxis(angle, axis)
    /// where axis comes from record.Axis (PumpjackRockAxis.Forward -> Vector3.forward, Right ->
    /// Vector3.right) and angle = AmbientPumpjackRules.AngleDegrees(clock, index,
    /// !AccessibilityState.CameraBob) (+-3 deg at 0.18 Hz, 0.37 rad per-index phase offset). The
    /// write is skipped when the angle equals the last applied one. Nothing else is touched: no
    /// root transform, no collider, no material / renderer / property block, no lights.
    /// AccessibilityState.CameraBob == false (reduced motion) -> amplitude 0: the beam is driven back
    /// to its base rotation and stays still (full stop, not a partial amplitude — motion comfort,
    /// same gate as camera / sway / flicker).
    ///
    /// Read-outs: Instance, PumpjackCount, IsActive, LastAngleDeg (angle of the last driven pumpjack
    /// this frame, 0 when none), LastRockAxis (its rock axis), Clock, RescanCount, ScannedScene.
    /// OnDisable / OnDestroy restore every beam to its base rotation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbientPumpjackMotion : MonoBehaviour
    {
        public const string RunnerObjectName = "AmbientPumpjackMotion";
        /// <summary>Scene-change check cadence: 10 Hz (0.1 s), scaled clock.</summary>
        public const float RescanIntervalSeconds = 0.1f;

        private sealed class BeamRecord
        {
            public Transform Root;
            public Transform Beam;
            public Quaternion BaseRotation;
            public PumpjackRockAxis Axis;
            public int Index;
            public float LastAngle;
            public bool Applied;
        }

        private static AmbientPumpjackMotion _instance;
        private readonly List<BeamRecord> _records = new List<BeamRecord>();
        private bool _rescanNeeded;
        private float _tickAccum;
        private float _clock;
        private int _nextIndex;
        private string _scannedScene;
        private float _lastAngleDeg;
        private PumpjackRockAxis _lastRockAxis;

        public static AmbientPumpjackMotion Instance { get { return _instance; } }
        /// <summary>Pumpjacks with a nodding beam child currently driven (0 on a tree without pumpjacks).</summary>
        public int PumpjackCount { get { return _records.Count; } }
        /// <summary>True while at least one pumpjack beam is driven.</summary>
        public bool IsActive { get { return _records.Count > 0; } }
        /// <summary>Angle (degrees) applied to the last driven beam this frame; 0 when none.</summary>
        public float LastAngleDeg { get { return _lastAngleDeg; } }
        /// <summary>Rock axis of the last driven beam this frame (Right = local X hero pitch, Forward = local Z primitive lean).</summary>
        public PumpjackRockAxis LastRockAxis { get { return _lastRockAxis; } }
        /// <summary>Scaled animation clock in seconds (pauses at Time.timeScale 0, wrapped at ClockWrapSeconds).</summary>
        public float Clock { get { return _clock; } }
        public int RescanCount { get; private set; }
        public string ScannedScene { get { return _scannedScene ?? ""; } }

        // =====================================================================================================
        //  BOOTSTRAP
        // =====================================================================================================

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        /// <summary>
        /// AfterSceneLoad hook + manual entry: creates the hidden DontDestroyOnLoad
        /// "AmbientPumpjackMotion" when none exists (or adopts an existing one). Idempotent.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static AmbientPumpjackMotion Install()
        {
            if (_instance != null) return _instance;
            AmbientPumpjackMotion existing = null;
            try { existing = FindAnyObjectByType<AmbientPumpjackMotion>(FindObjectsInactive.Include); }
            catch (Exception) { existing = null; }
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }
            GameObject go = new GameObject(RunnerObjectName);
            go.hideFlags = HideFlags.HideInHierarchy;
            _instance = go.AddComponent<AmbientPumpjackMotion>();
            try { DontDestroyOnLoad(go); } catch (Exception) { }
            return _instance;
        }

        /// <summary>Test seam: forgets the singleton reference (does not destroy the GameObject).</summary>
        public static void ResetForTests()
        {
            _instance = null;
        }

        // =====================================================================================================
        //  LIFECYCLE
        // =====================================================================================================

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            _rescanNeeded = true;
            _tickAccum = 0f;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            RestoreBase();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (ReferenceEquals(_instance, this)) _instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _rescanNeeded = true;
            _scannedScene = null;
            _tickAccum = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (float.IsNaN(dt) || dt < 0f) dt = 0f;
            _clock = AmbientPumpjackRules.WrapClock(_clock + dt);
            _tickAccum += dt;
            if (_rescanNeeded)
            {
                Rescan();
            }
            else if (_tickAccum >= RescanIntervalSeconds)
            {
                _tickAccum = 0f;
                string scene = SafeActiveSceneName();
                if (!string.Equals(scene, _scannedScene ?? "", StringComparison.Ordinal)) Rescan();
            }
            Apply(_clock);
        }

        private static string SafeActiveSceneName()
        {
            try { return SceneManager.GetActiveScene().name ?? ""; }
            catch (Exception) { return ""; }
        }

        // =====================================================================================================
        //  DISCOVERY
        // =====================================================================================================

        /// <summary>
        /// Rebuilds the cached pumpjack beam list from the active scene. When any hero pumpjack root
        /// (name contains hero_pumpjack / hero pumpjack, with a beam-like direct child) is present,
        /// ONLY hero roots are driven: primitive Pumpjack_Prop roots are skipped, and a primitive
        /// record from an earlier rescan is restored to its base rotation and dropped. Prunes records
        /// whose root or beam was destroyed (live records keep base rotation / axis / index), then
        /// adds every remaining pumpjack root that has a beam child. Never throws; a pumpjack without
        /// a matching child is left untouched.
        /// </summary>
        public void Rescan()
        {
            _rescanNeeded = false;
            _scannedScene = SafeActiveSceneName();
            _tickAccum = 0f;
            RescanCount++;

            Transform[] all;
            try { all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude); }
            catch (Exception) { all = new Transform[0]; }

            // Prefer hero roots: any active hero root with a beam-like child wins over the primitive Pumpjack_Prop.
            bool heroPresent = false;
            for (int i = 0; i < all.Length && !heroPresent; i++)
            {
                Transform candidate = all[i];
                if (candidate == null) continue;
                if (!AmbientPumpjackRules.IsHeroRootName(SafeName(candidate))) continue;
                if (FindBeamChild(candidate) == null) continue;
                heroPresent = true;
            }

            // prune destroyed records; primitive records are restored + dropped while a hero root exists
            for (int i = _records.Count - 1; i >= 0; i--)
            {
                BeamRecord record = _records[i];
                if (record == null || record.Beam == null || record.Root == null)
                {
                    _records.RemoveAt(i);
                    continue;
                }
                if (heroPresent && AmbientPumpjackRules.IsPrimitiveRootName(SafeName(record.Root)))
                {
                    RestoreRecord(record);
                    _records.RemoveAt(i);
                }
            }

            for (int i = 0; i < all.Length; i++)
            {
                Transform root = all[i];
                if (root == null) continue;
                string rootName = SafeName(root);
                if (!AmbientPumpjackRules.IsPumpjackName(rootName)) continue;
                if (heroPresent && AmbientPumpjackRules.IsPrimitiveRootName(rootName)) continue;
                Transform beam = FindBeamChild(root);
                if (beam == null) continue;
                if (FindRecord(beam) != null) continue;

                BeamRecord record = new BeamRecord();
                record.Root = root;
                record.Beam = beam;
                record.BaseRotation = beam.localRotation;
                record.Index = _nextIndex++;
                record.Axis = AmbientPumpjackRules.RockAxisFor(rootName, SafeName(beam));
                record.LastAngle = 0f;
                record.Applied = false;
                _records.Add(record);
            }
        }

        private static string SafeName(Transform t)
        {
            try { return t != null ? (t.name ?? "") : ""; }
            catch (Exception) { return ""; }
        }

        private static Transform FindBeamChild(Transform root)
        {
            if (root == null) return null;
            int count;
            try { count = root.childCount; }
            catch (Exception) { return null; }
            for (int i = 0; i < count; i++)
            {
                Transform child;
                try { child = root.GetChild(i); }
                catch (Exception) { continue; }
                if (child == null) continue;
                if (AmbientPumpjackRules.IsBeamName(SafeName(child))) return child;
            }
            return null;
        }

        private BeamRecord FindRecord(Transform beam)
        {
            for (int i = 0; i < _records.Count; i++)
            {
                BeamRecord record = _records[i];
                if (record != null && ReferenceEquals(record.Beam, beam)) return record;
            }
            return null;
        }

        // =====================================================================================================
        //  APPLY
        // =====================================================================================================

        private void Apply(float time)
        {
            bool reducedMotion = !AccessibilityState.CameraBob;
            float last = 0f;
            PumpjackRockAxis lastAxis = PumpjackRockAxis.Right;
            for (int i = 0; i < _records.Count; i++)
            {
                BeamRecord record = _records[i];
                if (record == null || record.Beam == null) continue;
                float angle = AmbientPumpjackRules.AngleDegrees(time, record.Index, reducedMotion);
                last = angle;
                lastAxis = record.Axis;
                if (!record.Applied || record.LastAngle != angle)
                {
                    Vector3 axis = record.Axis == PumpjackRockAxis.Forward ? Vector3.forward : Vector3.right;
                    record.Beam.localRotation = record.BaseRotation * Quaternion.AngleAxis(angle, axis);
                    record.LastAngle = angle;
                    record.Applied = true;
                }
            }
            _lastAngleDeg = last;
            _lastRockAxis = lastAxis;
        }

        /// <summary>Writes one live beam back to its captured base localRotation.</summary>
        private static void RestoreRecord(BeamRecord record)
        {
            if (record == null || record.Beam == null) return;
            try { record.Beam.localRotation = record.BaseRotation; }
            catch (Exception) { }
            record.LastAngle = 0f;
            record.Applied = false;
        }

        /// <summary>Writes every live beam back to its captured base localRotation (reduced motion, OnDisable).</summary>
        private void RestoreBase()
        {
            for (int i = 0; i < _records.Count; i++) RestoreRecord(_records[i]);
            _lastAngleDeg = 0f;
        }
    }
}
