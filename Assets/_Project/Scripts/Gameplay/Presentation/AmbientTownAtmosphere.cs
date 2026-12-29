using System;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// AAA Wave 3 ambient dusk dressing (visual only, runtime-built, no assets on disk):
    ///   * 3 parked vehicle silhouettes in the kerbside lane of Main Street in front of the Rusty
    ///     Spur (x 24.0, 29.1) and the Hardware store (x 45.9): body box + cabin box + 2 dark wheel
    ///     axles + 2 warm emissive headlight spheres. Headlights fade in at dusk / night only.
    ///   * 2 distant passing "traffic" silhouettes on the same street (eastbound lane z = 27.6 at
    ///     9.6 m/s, westbound lane z = 32.4 at 11.4 m/s, 240 m loop x -60..180, staggered); they
    ///     are hidden in the daytime phase and move deterministically via AmbientTownRules.TrafficX.
    /// Placement / timing / dusk numbers all come from AmbientTownRules (pure, tested).
    ///
    /// Bootstrapped by CityRuntimeBinder (EnsureAmbientTown -> Build) when the gameplay scene is
    /// ready; also safe to call directly. Null-safe throughout: no GameManager / rig / shader
    /// simply skips what needs it (Build returns quietly).
    ///
    /// Constraints kept by construction:
    ///   * visual only - every primitive collider is disabled + destroyed (no physics, no hits),
    ///     no Light is ever added (DayNightLightingRig owns all lighting);
    ///   * one root (this GameObject's transform): every silhouette is a child, so destroying the
    ///     root / manager removes everything;
    ///   * runtime materials only (Underlord/EmissiveGlow, else URP Unlit, else Sprites/Default),
    ///     created once in Build, cached on this component and destroyed in OnDestroy;
    ///   * no per-frame allocations: Tick / Update / ApplyPhase only read cached arrays and write
    ///     transform positions + material colours. The only work in day phases is one phase
    ///     compare per frame (traffic is SetActive(false)).
    /// </summary>
    public sealed class AmbientTownAtmosphere : MonoBehaviour
    {
        public const string RootName = "AmbientTownAtmosphere";
        public const string ParkedNamePrefix = "AmbientTown_Parked_";
        public const string TrafficNamePrefix = "AmbientTown_Traffic_";
        public const string EmissiveShaderName = "Underlord/EmissiveGlow";
        public const string UnlitShaderName = "Universal Render Pipeline/Unlit";
        public const string FallbackShaderName = "Sprites/Default";

        /// <summary>Normalized time of day used when neither the lighting rig nor a game clock is available (rig day start).</summary>
        public const float DefaultPhaseFallback = 0.30f;
        /// <summary>Headlight intensity above which the parked headlights are shown.</summary>
        public const float HeadlightOnThreshold = 0.02f;
        /// <summary>Fraction of the headlight colour kept at intensity 0 (so the lamps still read as lamps by day).</summary>
        public const float GlowDayBase = 0.25f;
        /// <summary>HDR gain on the headlight emission at full intensity.</summary>
        public const float GlowHdrGain = 2.4f;
        /// <summary>Seconds between lighting-rig look-ups while the rig has not been found yet.</summary>
        public const float RigRetrySeconds = 1f;

        // Geometry (metres, vehicle local space: forward = +Z).
        public const float BodyHeight = 0.62f, BodyWidth = 1.78f, BodyLength = 4.20f, BodyCentreY = 0.66f;
        public const float CabinHeight = 0.50f, CabinWidth = 1.62f, CabinLength = 2.10f, CabinCentreY = 1.22f, CabinCentreZ = -0.25f;
        public const float WheelRadius = 0.32f, WheelWidth = 0.13f, WheelAxleZ = 1.35f;
        public const float HeadlightY = 0.72f, HeadlightX = 0.58f, HeadlightZ = 2.11f, HeadlightSize = 0.26f, HeadlightThickness = 0.16f;

        public static readonly Color BodyColor = new Color(0.045f, 0.05f, 0.07f, 1f);
        public static readonly Color WheelColor = new Color(0.015f, 0.015f, 0.02f, 1f);
        public static readonly Color GlowBaseColor = new Color(1f, 0.88f, 0.68f, 1f);
        public static readonly Color GlowEmissionColor = new Color(1f, 0.78f, 0.45f, 1f);

        private readonly Transform[] _parked = new Transform[AmbientTownRules.ParkedCount];
        private readonly Transform[] _traffic = new Transform[AmbientTownRules.TrafficCount];
        private readonly Transform[] _parkedHeadlights = new Transform[AmbientTownRules.ParkedCount * 2];

        private Material _glowMaterial;
        private Material _bodyMaterial;
        private Material _wheelMaterial;
        private DayNightLightingRig _rig;
        private float _nextRigLookupTime;
        private bool _built;
        private bool _failed;
        private bool _destroyed;
        private bool _headlightsOn;
        private bool _trafficVisible;
        private int _parkedHeadlightCount;
        private float _currentPhase = DefaultPhaseFallback;
        private float _headlightIntensity = -1f;

        /// <summary>True once Build created the materials (false when a shader was missing).</summary>
        public bool IsBuilt { get { return _built && !_failed && _glowMaterial != null; } }

        /// <summary>Number of parked silhouettes built (AmbientTownRules.ParkedCount when built).</summary>
        public int ParkedCount { get { int n = 0; for (int i = 0; i < _parked.Length; i++) if (_parked[i] != null) n++; return n; } }

        /// <summary>Number of passing traffic silhouettes built (AmbientTownRules.TrafficCount when built).</summary>
        public int TrafficCount { get { int n = 0; for (int i = 0; i < _traffic.Length; i++) if (_traffic[i] != null) n++; return n; } }

        /// <summary>Last applied normalized time of day.</summary>
        public float CurrentPhase01 { get { return _currentPhase; } }

        /// <summary>Last applied headlight intensity (0..1).</summary>
        public float CurrentHeadlightIntensity { get { return _headlightIntensity < 0f ? 0f : _headlightIntensity; } }

        /// <summary>True while the traffic silhouettes are shown (dusk / night).</summary>
        public bool TrafficVisible { get { return _trafficVisible; } }

        /// <summary>Runtime headlight material (null before Build / when no shader was found).</summary>
        public Material HeadlightMaterial { get { return _glowMaterial; } }

        /// <summary>Runtime dark silhouette body material.</summary>
        public Material BodyMaterial { get { return _bodyMaterial; } }

        /// <summary>Runtime wheel material.</summary>
        public Material WheelMaterial { get { return _wheelMaterial; } }

        /// <summary>Parked silhouette root by index (null when not built / wrong index).</summary>
        public Transform ParkedVehicle(int index)
        {
            if (index < 0 || index >= _parked.Length) return null;
            return _parked[index];
        }

        /// <summary>Traffic silhouette root by index (null when not built / wrong index).</summary>
        public Transform TrafficVehicle(int index)
        {
            if (index < 0 || index >= _traffic.Length) return null;
            return _traffic[index];
        }

        /// <summary>
        /// Builds the runtime silhouettes + materials once (idempotent). Safe to call at any time;
        /// without a usable shader it quietly leaves the atmosphere empty (IsBuilt false).
        /// </summary>
        public void Build()
        {
            if (_built || _destroyed) return;
            _built = true;
            Shader shader = FindUnlitShader();
            if (shader == null)
            {
                _failed = true;
                return;
            }
            try
            {
                Color white = new Color(1f, 1f, 1f, 1f);
                _bodyMaterial = CreateMaterial(shader, "AmbientTown_Body", BodyColor, white);
                _wheelMaterial = CreateMaterial(shader, "AmbientTown_Wheel", WheelColor, white);
                _glowMaterial = CreateMaterial(shader, "AmbientTown_Headlight", GlowBaseColor, GlowEmissionColor);
            }
            catch (Exception)
            {
                _bodyMaterial = null;
                _wheelMaterial = null;
                _glowMaterial = null;
            }
            if (_bodyMaterial == null || _wheelMaterial == null || _glowMaterial == null)
            {
                _failed = true;
                return;
            }

            for (int i = 0; i < _parked.Length; i++)
            {
                Transform root = BuildVehicle(ParkedNamePrefix + i, AmbientTownRules.ParkedX(i), AmbientTownRules.ParkedY, AmbientTownRules.ParkedZ, AmbientTownRules.ParkedYaw);
                _parked[i] = root;
                if (root == null) continue;
                Transform left = root.Find("Headlight_L");
                Transform right = root.Find("Headlight_R");
                if (left != null)
                {
                    left.gameObject.SetActive(false);
                    _parkedHeadlights[_parkedHeadlightCount++] = left;
                }
                if (right != null)
                {
                    right.gameObject.SetActive(false);
                    _parkedHeadlights[_parkedHeadlightCount++] = right;
                }
            }

            for (int i = 0; i < _traffic.Length; i++)
            {
                Transform root = BuildVehicle(TrafficNamePrefix + i, AmbientTownRules.TrafficX(0f, i), AmbientTownRules.TrafficY, AmbientTownRules.TrafficLaneZ(i), AmbientTownRules.TrafficYaw(i));
                _traffic[i] = root;
                if (root != null) root.gameObject.SetActive(false);
            }
            _trafficVisible = false;
            _headlightsOn = false;

            ApplyPhase(ResolvePhase());
        }

        /// <summary>
        /// Applies a normalized time of day (0..1): headlight colour/visibility and traffic
        /// visibility. NaN / Infinity fall back to DefaultPhaseFallback. Null-safe; no allocation.
        /// </summary>
        public void ApplyPhase(float phase01)
        {
            if (_destroyed) return;
            float phase;
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) phase = DefaultPhaseFallback;
            else phase = AmbientTownRules.Wrap01(phase01);
            _currentPhase = phase;

            float intensity = AmbientTownRules.HeadlightIntensity(phase);
            bool lightsOn = intensity > HeadlightOnThreshold;
            if (lightsOn != _headlightsOn)
            {
                _headlightsOn = lightsOn;
                for (int i = 0; i < _parkedHeadlightCount; i++)
                {
                    Transform t = _parkedHeadlights[i];
                    if (t != null) t.gameObject.SetActive(lightsOn);
                }
            }
            if (_glowMaterial != null && Math.Abs(intensity - _headlightIntensity) > 0.002f)
            {
                Color baseColor = ScaleColor(GlowBaseColor, GlowDayBase + (1f - GlowDayBase) * intensity);
                _glowMaterial.SetColor("_BaseColor", baseColor);
                _glowMaterial.SetColor("_Color", baseColor);
                _glowMaterial.SetColor("_EmissionColor", ScaleColor(GlowEmissionColor, GlowHdrGain * intensity));
            }
            _headlightIntensity = intensity;

            bool showTraffic = AmbientTownRules.IsDusk(phase);
            if (showTraffic != _trafficVisible)
            {
                _trafficVisible = showTraffic;
                for (int i = 0; i < _traffic.Length; i++)
                {
                    Transform t = _traffic[i];
                    if (t != null) t.gameObject.SetActive(showTraffic);
                }
            }
        }

        /// <summary>
        /// Per-frame upkeep (called by Update and directly by tests): re-applies the phase only
        /// when it moved, then slides the visible traffic silhouettes along their lanes with
        /// AmbientTownRules.TrafficX(time, index). No allocation; does nothing before Build.
        /// </summary>
        public void Tick(float deltaTime, float time)
        {
            if (!_built || _failed || _destroyed) return;
            float phase = ResolvePhase();
            if (Math.Abs(phase - _currentPhase) > 0.0005f) ApplyPhase(phase);
            if (!_trafficVisible) return;
            for (int i = 0; i < _traffic.Length; i++)
            {
                Transform t = _traffic[i];
                if (t == null) continue;
                t.position = new Vector3(AmbientTownRules.TrafficX(time, i), AmbientTownRules.TrafficY, AmbientTownRules.TrafficLaneZ(i));
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime, Time.time);
        }

        private void OnDestroy()
        {
            _destroyed = true;
            if (_glowMaterial != null)
            {
                Destroy(_glowMaterial);
                _glowMaterial = null;
            }
            if (_bodyMaterial != null)
            {
                Destroy(_bodyMaterial);
                _bodyMaterial = null;
            }
            if (_wheelMaterial != null)
            {
                Destroy(_wheelMaterial);
                _wheelMaterial = null;
            }
        }

        // ------------------------------------------------------------------ internals

        /// <summary>Current normalized time of day: lighting rig -> game clock -> DefaultPhaseFallback.</summary>
        private float ResolvePhase()
        {
            if (_rig == null && Time.time >= _nextRigLookupTime)
            {
                _nextRigLookupTime = Time.time + RigRetrySeconds;
                try
                {
                    _rig = UnityEngine.Object.FindAnyObjectByType<DayNightLightingRig>(FindObjectsInactive.Include);
                }
                catch (Exception)
                {
                    _rig = null;
                }
            }
            if (_rig != null) return AmbientTownRules.Wrap01(_rig.TimeOfDay01);

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.Config != null && gm.Config.hoursPerDay > 0)
            {
                int hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                return AmbientTownRules.Wrap01(hour / (float)gm.Config.hoursPerDay);
            }
            return DefaultPhaseFallback;
        }

        private Transform BuildVehicle(string name, float x, float y, float z, float yaw)
        {
            GameObject go = new GameObject(name);
            Transform root = go.transform;
            root.SetParent(transform, false);
            root.position = new Vector3(x, y, z);
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            Quaternion none = Quaternion.identity;
            Quaternion axle = Quaternion.Euler(0f, 0f, 90f);
            // Body box + cabin box.
            AddPrimitive(root, "Body", PrimitiveType.Cube, new Vector3(0f, BodyCentreY, 0f), new Vector3(BodyWidth, BodyHeight, BodyLength), none, _bodyMaterial);
            AddPrimitive(root, "Cabin", PrimitiveType.Cube, new Vector3(0f, CabinCentreY, CabinCentreZ), new Vector3(CabinWidth, CabinHeight, CabinLength), none, _bodyMaterial);
            // Two dark wheel axles (cylinder axis laid along X; one disc shows on each side per axle).
            Vector3 wheelScale = new Vector3(WheelRadius * 2f, WheelWidth, WheelRadius * 2f);
            AddPrimitive(root, "Wheel_Front", PrimitiveType.Cylinder, new Vector3(0f, WheelRadius, WheelAxleZ), wheelScale, axle, _wheelMaterial);
            AddPrimitive(root, "Wheel_Rear", PrimitiveType.Cylinder, new Vector3(0f, WheelRadius, -WheelAxleZ), wheelScale, axle, _wheelMaterial);
            // Warm emissive headlight pair on the front face (+Z).
            Vector3 lightScale = new Vector3(HeadlightSize, HeadlightThickness, HeadlightSize);
            AddPrimitive(root, "Headlight_L", PrimitiveType.Sphere, new Vector3(-HeadlightX, HeadlightY, HeadlightZ), lightScale, none, _glowMaterial);
            AddPrimitive(root, "Headlight_R", PrimitiveType.Sphere, new Vector3(HeadlightX, HeadlightY, HeadlightZ), lightScale, none, _glowMaterial);
            return root;
        }

        /// <summary>One unlit primitive child; any collider CreatePrimitive adds is disabled and destroyed.</summary>
        private static Transform AddPrimitive(Transform parent, string name, PrimitiveType kind, Vector3 localPos, Vector3 localScale, Quaternion localRotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            if (go == null) return null;
            go.name = name;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
            }
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRotation;
            t.localScale = localScale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return t;
        }

        private static Shader FindUnlitShader()
        {
            Shader shader = null;
            try { shader = Shader.Find(EmissiveShaderName); } catch (Exception) { shader = null; }
            if (shader == null) { try { shader = Shader.Find(UnlitShaderName); } catch (Exception) { shader = null; } }
            if (shader == null) { try { shader = Shader.Find(FallbackShaderName); } catch (Exception) { shader = null; } }
            return shader;
        }

        private static Material CreateMaterial(Shader shader, string name, Color baseColor, Color emission)
        {
            Material material = new Material(shader);
            material.name = name;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", baseColor);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", emission);
            return material;
        }

        private static Color ScaleColor(Color color, float scale)
        {
            return new Color(color.r * scale, color.g * scale, color.b * scale, color.a);
        }
    }
}
