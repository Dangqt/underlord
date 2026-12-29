using System;
using System.Collections;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Applies one EffectData (plan.html sections 05/06: Big Head, Neon Glow, Hoppy, and the Wave B
    /// mutation visuals anti_gravity / shrinking / explosive) to a customer's presentation for
    /// EffectData.durationSec and then undoes it:
    ///   headScale    - headTransform.localScale = base scale * headScale
    ///   glowEmission - swaps each glowRenderer's sharedMaterial to a cached shared emissive
    ///                  material variant (URP Lit, _EMISSION on, _EmissionColor = glowColor *
    ///                  glowEmission) for the duration, then restores the original sharedMaterial.
    ///                  Renderers with more than one shared material (procedural characters have
    ///                  one submesh per kit colour) get their whole sharedMaterials array swapped
    ///                  to the variant and restored afterwards. The variant is created ONCE per
    ///                  emission colour and shared by every renderer and customer: no per-renderer
    ///                  renderer.material instance clones and no MaterialPropertyBlock
    ///                  (kit-rules.md #4, palette.md "Renderer.sharedMaterial only").
    ///   hopHeight    - vertical hop of hopTransform over durationSec using EffectMotion.Hop
    ///
    /// Wave B mutation visuals (docs/design/hands-loop.md §2) - selected by EffectData.id string
    /// through EffectMotion.ClassifyEffect (no Core data dependency; an unknown id is None and
    /// falls back to the legacy channels above, i.e. a safe no-op when nothing is set):
    ///   "anti_gravity" - the character floats: hopTransform localPosition += up *
    ///                    EffectMotion.AntiGravityOffset (rise to 0.30 m + 0.05 m bob at a 4 s
    ///                    cycle, <= 0.35 m total) and a slow 360° yaw (AntiGravityYaw); both ease
    ///                    to rest at the end of the duration.
    ///   "shrinking"    - hopTransform.localScale = base * EffectMotion.ShrinkScale(t01):
    ///                    1.0 -> 0.62 -> 1.0 (sin² ease in/out). The CapsuleCollider on
    ///                    hopTransform (the spawned character child carries it) is compensated
    ///                    (radius / height divided by the same scale) so the world-space capsule
    ///                    is unchanged; the character's Nameplate child holds its own world scale
    ///                    (CharacterNameplate). The wrapper / NavMeshAgent root is never scaled.
    ///   "explosive"    - fuse (t01 < 0.70): character scale 1.0 -> 1.12 + <= 0.03 m horizontal
    ///                    jitter; pop (0.70..0.82): character squashes to 0.86 and springs back
    ///                    while a scale-out burst sphere (GameObject.CreatePrimitive(Sphere),
    ///                    collider removed, cached shared emissive material, 0.15 -> 2.20) appears
    ///                    at the torso; after (0.82..1): rest pose, normal motion resumes. The
    ///                    burst is non-damaging (no collider, no gameplay code) and is destroyed
    ///                    at the end of the pop and in RestoreNow / OnDisable (cleanup on despawn).
    /// Starting-effect VFX (VfxSpawner, Resources/VFX/*; silent no-op while a prefab is absent):
    /// a matching EffectData.id starts its prefab ONCE per Apply (never per frame):
    ///   "big_head"  -> one-shot VFX_Effect_BigHead at the head (parented to this customer
    ///                  root; headTransform.position, or root + 1.6 m when unwired)
    ///   "neon_glow" -> VFX_Effect_NeonGlow attached to this customer root at the torso offset
    ///                  NeonGlowOffset (0, 1.1, 0), lifetime NeonGlowLifetimeSeconds (6 s), and
    ///                  stopped in RestoreNow
    ///   "hoppy"     -> one-shot VFX_Effect_Hoppy at the feet (hopTransform.position, or root)
    /// The ids are the Core EffectData ids seeded by CoreDataSeeder (big_head / neon_glow / hoppy).
    /// Reaction beat (AAA Wave 4): the same three wild effects (AmbientTownRules.IsWildEffect /
    /// ShouldReactOnEffect) also make the affected body flinch ONCE per fresh Apply through
    /// ProceduralCharacter.PlayGesture("react") (AmbientTownRules.ReactGestureKind, 0.5 s
    /// startle) - called right after PlayEffectFx inside the durationSec &gt; 0 gate, so never
    /// per frame and never during RestoreNow. The body is the ProceduralCharacter handed to
    /// Bind (cached), or for prefab customers with no Bind the one on this GameObject / parent
    /// (GetComponentInParent, looked up once); null-safe (a customer with no body simply
    /// skips the gesture). The VFX hooks above and the MPB-free shared material / visual restore
    /// logic are unchanged.
    ///
    /// When a Wave B visual matches, it owns hopTransform's position / rotation / scale for the
    /// duration: a hopHeight on the same EffectData is ignored (the legacy Hoppy hop stays for
    /// every other id). headScale / glowEmission still apply alongside any effect.
    ///
    /// Bind(ProceduralCharacter) wires the targets from a generated character (T-022):
    /// headTransform = character.HeadTransform (the "Head" child, scaled from the neck pivot),
    /// glowRenderers = character.Renderers (body + head MeshRenderers), hopTransform =
    /// character.transform. In spawned procedural NPCs that character is a CHILD of the wrapper
    /// root that carries the NavMeshAgent/brain (T-039), so every motion here (Hoppy hop, Wave B
    /// float / scale / burst) moves the visual child and never writes the agent root. Field
    /// values assigned by hand in the Inspector (prefab path) keep working - Bind is only called
    /// by the spawner when it creates a procedural character.
    ///
    /// Every target is optional: missing head / hop transform or renderers simply skips that
    /// channel. Apply() first restores any effect still running, so re-applying never compounds
    /// scales, rotation, colliders or emission. durationSec &lt;= 0 applies and restores in the
    /// same call. OnDisable restores immediately (and destroys a burst sphere) so a pooled
    /// customer never keeps a stuck look. Timing is deterministic: every curve is a pure function
    /// of elapsed seconds and the duration (EffectMotion constants); no dice, no wall clock.
    /// </summary>
    public sealed class CustomerEffects : MonoBehaviour
    {
        private const string EmissionColorProperty = "_EmissionColor";
        private const string EmissionKeyword = "_EMISSION";
        private const string BurstObjectName = "UL_EffectBurst";

        // Starting-effect ids (Core EffectData.id, CoreDataSeeder) and the VFX prefab wiring.
        public const string BigHeadEffectId = "big_head";
        public const string NeonGlowEffectId = "neon_glow";
        public const string HoppyEffectId = "hoppy";
        /// <summary>Local offset (torso) of the attached VFX_Effect_NeonGlow emitter on the customer root.</summary>
        public static readonly Vector3 NeonGlowOffset = new Vector3(0f, 1.1f, 0f);
        /// <summary>Seconds before an attached VFX_Effect_NeonGlow cleans itself up (also stopped in RestoreNow).</summary>
        public const float NeonGlowLifetimeSeconds = 6f;
        /// <summary>Head height above the customer root used when no headTransform is wired (metres).</summary>
        public const float DefaultHeadHeight = 1.6f;

        // URP shaders used to build the cached emissive variant when no template material is assigned.
        private static readonly string[] LitShaderNames = { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit" };

        [Header("Presentation targets (all optional)")]
        [Tooltip("Head bone / mesh transform scaled by EffectData.headScale. Left empty: headScale is skipped.")]
        [SerializeField] private Transform headTransform;
        [Tooltip("Transform moved by every motion channel: hopped by EffectData.hopHeight, or floated / scaled / jittered by the Wave B effects (anti_gravity, shrinking, explosive). Left empty: all motion is skipped (the root/NavMeshAgent transform is never moved).")]
        [SerializeField] private Transform hopTransform;
        [Tooltip("Renderers that glow by EffectData.glowEmission: sharedMaterial is swapped to the cached emissive variant, then restored. Left empty: glowEmission is skipped.")]
        [SerializeField] private Renderer[] glowRenderers = new Renderer[0];
        [Tooltip("Base emission colour multiplied by EffectData.glowEmission (URP Lit _EmissionColor). Also the base colour of the explosive burst sphere (x3).")]
        [SerializeField] private Color glowColor = new Color(1f, 0.55f, 0.17f, 1f);
        [Tooltip("Optional URP Lit material asset the cached emissive variants are copied from. Left empty: Universal Render Pipeline/Lit (then Simple Lit) is looked up by name.")]
        [SerializeField] private Material emissiveMaterialTemplate;

        // Shared cache: emission colour -> one shared emissive material variant (process lifetime,
        // bounded by the number of distinct glowColor * glowEmission combinations; normally 1,
        // plus 1 for the explosive burst colour glowColor * 3).
        private static readonly Dictionary<Color, Material> SharedEmissiveVariants = new Dictionary<Color, Material>();
        private static bool _warnedNoShader;
        private static bool _warnedNoEmissionProperty;

        private struct GlowTarget
        {
            public Renderer renderer;
            public Material originalShared;
            public Material[] originalSharedArray;
        }

        private readonly List<GlowTarget> _glowTargets = new List<GlowTarget>();

        private Coroutine _running;
        private bool _active;
        private bool _appliedHead;
        private Vector3 _headBaseScale = Vector3.one;

        // Legacy hop channel (EffectData.hopHeight on any non-Wave-B id).
        private bool _hasHopBase;
        private float _hopHeight;

        // Motion base for hopTransform: captured once per Apply, restored in RestoreNow.
        private bool _transformBaseCaptured;
        private Vector3 _baseLocalPosition = Vector3.zero;
        private Quaternion _baseLocalRotation = Quaternion.identity;
        private Vector3 _baseLocalScale = Vector3.one;

        // Wave B visual state.
        private EffectVisual _visual = EffectVisual.None;
        private CapsuleCollider _hopCollider;
        private bool _colliderLookupDone;
        private bool _colliderBaseCaptured;
        private float _colliderBaseRadius;
        private float _colliderBaseHeight;
        private GameObject _burst;

        // Starting-effect VFX instance attached on the customer root (Neon Glow); owned here so
        // RestoreNow / OnDisable stop it with the effect.
        private GameObject _glowFx;

        // Reaction beat: the body that plays the "react" flinch (cached from Bind or looked up
        // once via GetComponentInParent) and the once-per-Apply latch reset in RestoreNow.
        private ProceduralCharacter _body;
        private bool _bodyLookedUp;
        private bool _reactedThisApply;

        /// <summary>True while an applied effect is waiting out its duration.</summary>
        public bool IsActive { get { return _active; } }

        /// <summary>The effect currently applied; null when nothing is active.</summary>
        public EffectData CurrentEffect { get; private set; }

        /// <summary>Wave B visual driving hopTransform right now (None for legacy / unknown effects or when no hopTransform is wired).</summary>
        public EffectVisual CurrentVisual { get { return _visual; } }

        /// <summary>True while the explosive burst sphere is alive (between the pop start and its end / restore).</summary>
        public bool BurstActive { get { return _burst != null; } }

        /// <summary>How many shared emissive material variants are cached (telemetry / tests).</summary>
        public static int SharedVariantCount { get { return SharedEmissiveVariants.Count; } }

        /// <summary>
        /// Destroys and clears the cached shared emissive variants (tests / teardown). In normal
        /// play the cache lives for the process and is reused by every customer.
        /// </summary>
        public static void ResetSharedCache()
        {
            foreach (KeyValuePair<Color, Material> pair in SharedEmissiveVariants)
            {
                if (pair.Value != null) Destroy(pair.Value);
            }
            SharedEmissiveVariants.Clear();
            _warnedNoShader = false;
            _warnedNoEmissionProperty = false;
        }

        /// <summary>
        /// Wires the effect targets from a generated character (T-022): head transform, its
        /// MeshRenderers (body + head) and the character root as the hop transform. Null is a
        /// no-op; hand-assigned Inspector targets are left alone unless Bind is called.
        /// </summary>
        public void Bind(ProceduralCharacter character)
        {
            if (character == null) return;
            headTransform = character.HeadTransform;
            hopTransform = character.transform;
            Renderer[] renderers = character.Renderers;
            glowRenderers = renderers ?? new Renderer[0];
            _body = character;
            _bodyLookedUp = true;
        }

        /// <summary>
        /// Applies <paramref name="data"/> and schedules the undo after data.durationSec.
        /// Null data is a no-op. Any effect still running is restored first.
        /// </summary>
        public void Apply(EffectData data)
        {
            if (data == null) return;
            RestoreNow();

            CurrentEffect = data;

            if (headTransform != null && data.headScale > 0f && Mathf.Abs(data.headScale - 1f) > 1e-4f)
            {
                _headBaseScale = headTransform.localScale;
                headTransform.localScale = _headBaseScale * data.headScale;
                _appliedHead = true;
            }

            if (glowRenderers != null && data.glowEmission > 0f)
            {
                Color emission = glowColor * data.glowEmission;
                Material variant = null;
                for (int i = 0; i < glowRenderers.Length; i++)
                {
                    Renderer renderer = glowRenderers[i];
                    if (renderer == null) continue;
                    Material[] originals = renderer.sharedMaterials;
                    Material original = originals != null && originals.Length > 0 ? originals[0] : renderer.sharedMaterial;
                    if (original == null || !original.HasProperty(EmissionColorProperty)) continue;

                    if (variant == null) variant = GetSharedEmissiveVariant(emission, emissiveMaterialTemplate);
                    if (variant == null) break;

                    GlowTarget target = new GlowTarget();
                    target.renderer = renderer;
                    if (originals != null && originals.Length > 1)
                    {
                        // Multi-submesh body (procedural character): swap the whole material array.
                        Material[] swapped = new Material[originals.Length];
                        for (int m = 0; m < swapped.Length; m++) swapped[m] = variant;
                        target.originalSharedArray = originals;
                        _glowTargets.Add(target);
                        renderer.sharedMaterials = swapped;
                    }
                    else
                    {
                        target.originalShared = original;
                        target.originalSharedArray = null;
                        _glowTargets.Add(target);
                        renderer.sharedMaterial = variant;
                    }
                }
            }

            // Motion: a Wave B visual owns hopTransform; the legacy Hop channel runs only for other ids.
            EffectVisual visual = hopTransform != null ? EffectMotion.ClassifyEffect(data.id) : EffectVisual.None;
            _visual = visual;
            bool legacyHop = hopTransform != null && visual == EffectVisual.None && data.hopHeight > 0f;
            if (hopTransform != null && (visual != EffectVisual.None || legacyHop))
            {
                CaptureTransformBase();
            }
            if (legacyHop)
            {
                _hopHeight = data.hopHeight;
                _hasHopBase = true;
            }

            _active = true;
            if (data.durationSec > 0f)
            {
                PlayEffectFx(data);
                PlayReactBeat(data);
                _running = StartCoroutine(RunEffect(data.durationSec));
            }
            else
            {
                RestoreNow();
            }
        }

        /// <summary>
        /// Undoes every channel immediately and stops the running coroutine (safe to call anytime).
        /// Restores the hop transform's position / rotation / scale, the compensated CapsuleCollider
        /// size and destroys a live explosive burst sphere.
        /// </summary>
        public void RestoreNow()
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            if (_appliedHead && headTransform != null)
            {
                headTransform.localScale = _headBaseScale;
            }
            _appliedHead = false;

            for (int i = 0; i < _glowTargets.Count; i++)
            {
                GlowTarget target = _glowTargets[i];
                if (target.renderer == null) continue;
                if (target.originalSharedArray != null) target.renderer.sharedMaterials = target.originalSharedArray;
                else target.renderer.sharedMaterial = target.originalShared;
            }
            _glowTargets.Clear();

            if (_transformBaseCaptured && hopTransform != null)
            {
                hopTransform.localPosition = _baseLocalPosition;
                hopTransform.localRotation = _baseLocalRotation;
                hopTransform.localScale = _baseLocalScale;
            }
            _transformBaseCaptured = false;

            if (_colliderBaseCaptured && _hopCollider != null)
            {
                _hopCollider.radius = _colliderBaseRadius;
                _hopCollider.height = _colliderBaseHeight;
            }
            _colliderBaseCaptured = false;
            _colliderLookupDone = false;
            _hopCollider = null;

            DestroyBurst();
            StopEffectFx();

            _hasHopBase = false;
            _hopHeight = 0f;
            _visual = EffectVisual.None;
            _reactedThisApply = false;

            _active = false;
            CurrentEffect = null;
        }

        private void OnDisable()
        {
            RestoreNow();
        }

        // ------------------------------------------------------------------ starting-effect VFX

        /// <summary>
        /// Starts the VFX prefab matching the three starting EffectData ids, once per activation
        /// (called from Apply, after the visual channels are set up). Unknown / Wave B ids are a
        /// no-op; VfxSpawner returns null silently when its prefab is not in Resources/VFX yet.
        /// </summary>
        private void PlayEffectFx(EffectData data)
        {
            string id = data != null ? (data.id ?? "").Trim() : "";
            if (id.Length == 0) return;
            if (string.Equals(id, BigHeadEffectId, StringComparison.OrdinalIgnoreCase))
            {
                Vector3 headPos = headTransform != null ? headTransform.position : transform.position + Vector3.up * DefaultHeadHeight;
                VfxSpawner.Play("VFX_Effect_BigHead", headPos, transform, 1f);
            }
            else if (string.Equals(id, NeonGlowEffectId, StringComparison.OrdinalIgnoreCase))
            {
                _glowFx = VfxSpawner.Attach("VFX_Effect_NeonGlow", transform, NeonGlowOffset, 1f, NeonGlowLifetimeSeconds);
            }
            else if (string.Equals(id, HoppyEffectId, StringComparison.OrdinalIgnoreCase))
            {
                Vector3 feetPos = hopTransform != null ? hopTransform.position : transform.position;
                VfxSpawner.Play("VFX_Effect_Hoppy", feetPos, transform, 1f);
            }
        }

        private void StopEffectFx()
        {
            if (_glowFx == null)
            {
                _glowFx = null;
                return;
            }
            GameObject fx = _glowFx;
            _glowFx = null;
            VfxSpawner.Stop(fx);
        }

        // ------------------------------------------------------------------ reaction beat

        /// <summary>
        /// One "react" flinch per fresh Apply when a wild effect lands (AmbientTownRules.
        /// ShouldReactOnEffect gate, latched by _reactedThisApply). Called only from Apply's
        /// durationSec &gt; 0 block - never per frame.
        /// </summary>
        private void PlayReactBeat(EffectData data)
        {
            if (!AmbientTownRules.ShouldReactOnEffect(data != null ? data.id : null, _reactedThisApply)) return;
            _reactedThisApply = true;
            ProceduralCharacter body = ResolveBody();
            if (body == null) return;
            body.PlayGesture(AmbientTownRules.ReactGestureKind);
        }

        /// <summary>The body that gestures: the ProceduralCharacter bound in Bind, else the one on this GameObject / a parent (looked up once).</summary>
        private ProceduralCharacter ResolveBody()
        {
            if (_body != null) return _body;
            if (!_bodyLookedUp)
            {
                _bodyLookedUp = true;
                _body = GetComponentInParent<ProceduralCharacter>();
            }
            return _body;
        }

        // ------------------------------------------------------------------ Wave B motion

        private void CaptureTransformBase()
        {
            if (_transformBaseCaptured || hopTransform == null) return;
            _transformBaseCaptured = true;
            _baseLocalPosition = hopTransform.localPosition;
            _baseLocalRotation = hopTransform.localRotation;
            _baseLocalScale = hopTransform.localScale;
        }

        private void ApplyVisual(float elapsed, float duration, float t01)
        {
            if (_visual == EffectVisual.None || hopTransform == null || !_transformBaseCaptured) return;
            switch (_visual)
            {
                case EffectVisual.AntiGravity:
                    hopTransform.localPosition = _baseLocalPosition + Vector3.up * EffectMotion.AntiGravityOffset(elapsed, duration);
                    hopTransform.localRotation = _baseLocalRotation * Quaternion.Euler(0f, EffectMotion.AntiGravityYaw(elapsed, duration), 0f);
                    break;

                case EffectVisual.Shrinking:
                    ApplyScaleAndCollider(EffectMotion.ShrinkScale(t01));
                    break;

                case EffectVisual.Explosive:
                    ApplyScaleAndCollider(EffectMotion.ExplosiveCharacterScale(t01));
                    hopTransform.localPosition = _baseLocalPosition + Vector3.right * EffectMotion.ExplosiveJitter(elapsed, duration);
                    UpdateBurst(t01);
                    break;
            }
        }

        /// <summary>
        /// Scales hopTransform around its base scale and keeps a CapsuleCollider on the same
        /// transform at its original world size (local radius / height divided by the same scale).
        /// </summary>
        private void ApplyScaleAndCollider(float scale)
        {
            if (!_transformBaseCaptured || hopTransform == null) return;
            if (scale <= 0f) scale = 0.0001f;
            hopTransform.localScale = _baseLocalScale * scale;

            if (!_colliderLookupDone)
            {
                _colliderLookupDone = true;
                _hopCollider = hopTransform.GetComponent<CapsuleCollider>();
                if (_hopCollider != null)
                {
                    _colliderBaseCaptured = true;
                    _colliderBaseRadius = _hopCollider.radius;
                    _colliderBaseHeight = _hopCollider.height;
                }
            }
            if (_hopCollider != null)
            {
                float inverse = 1f / scale;
                _hopCollider.radius = _colliderBaseRadius * inverse;
                _hopCollider.height = _colliderBaseHeight * inverse;
            }
        }

        /// <summary>
        /// Drives the explosive burst sphere during the Pop window and destroys it at the end of
        /// the pop (burst scale 0 outside [ExplosivePopAt, ExplosivePopEnd)).
        /// </summary>
        private void UpdateBurst(float t01)
        {
            float burstScale = EffectMotion.ExplosiveBurstScale(t01);
            if (burstScale <= 0f)
            {
                DestroyBurst();
                return;
            }
            if (_burst == null) _burst = CreateBurst();
            if (_burst == null) return;
            if (hopTransform != null)
            {
                _burst.transform.position = hopTransform.position + Vector3.up * EffectMotion.ExplosiveBurstHeight;
            }
            _burst.transform.localScale = new Vector3(burstScale, burstScale, burstScale);
        }

        /// <summary>Creates the non-damaging burst sphere: a primitive with its collider removed and the shared emissive material.</summary>
        private GameObject CreateBurst()
        {
            GameObject go;
            try { go = GameObject.CreatePrimitive(PrimitiveType.Sphere); }
            catch (Exception) { go = null; }
            if (go == null) return null;

            go.name = BurstObjectName;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;   // non-damaging: purely visual, never blocks the player
                Destroy(collider);
            }
            Transform parent = hopTransform != null ? hopTransform.parent : null;
            if (parent != null) go.transform.SetParent(parent, false);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material material = GetSharedEmissiveVariant(glowColor * EffectMotion.ExplosiveBurstEmission, emissiveMaterialTemplate);
                if (material != null) renderer.sharedMaterial = material;
            }
            return go;
        }

        private void DestroyBurst()
        {
            if (_burst == null) return;
            Destroy(_burst);
            _burst = null;
        }

        // ------------------------------------------------------------------ glow cache

        /// <summary>
        /// Returns the one shared emissive material for this emission colour, creating it on
        /// first use from <paramref name="template"/> (or the URP Lit shader). Null when no
        /// material with _EmissionColor can be made (warning logged once).
        /// </summary>
        private static Material GetSharedEmissiveVariant(Color emission, Material template)
        {
            Material cached;
            if (SharedEmissiveVariants.TryGetValue(emission, out cached))
            {
                if (cached != null) return cached;
                SharedEmissiveVariants.Remove(emission);
            }

            Material variant;
            if (template != null)
            {
                variant = new Material(template);
            }
            else
            {
                Shader shader = null;
                for (int i = 0; i < LitShaderNames.Length && shader == null; i++) shader = Shader.Find(LitShaderNames[i]);
                if (shader == null)
                {
                    if (!_warnedNoShader)
                    {
                        _warnedNoShader = true;
                        Debug.LogWarning("Underlord: CustomerEffects found no URP Lit shader and no emissiveMaterialTemplate; glowEmission skipped.");
                    }
                    return null;
                }
                variant = new Material(shader);
            }

            if (!variant.HasProperty(EmissionColorProperty))
            {
                if (!_warnedNoEmissionProperty)
                {
                    _warnedNoEmissionProperty = true;
                    Debug.LogWarning("Underlord: CustomerEffects emissive material has no " + EmissionColorProperty + " property; glowEmission skipped.");
                }
                Destroy(variant);
                return null;
            }

            variant.name = "UL_EffectEmission_" + (SharedEmissiveVariants.Count + 1);
            variant.EnableKeyword(EmissionKeyword);
            variant.SetColor(EmissionColorProperty, emission);
            SharedEmissiveVariants[emission] = variant;
            return variant;
        }

        private IEnumerator RunEffect(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float t01 = EffectMotion.Progress(elapsed, duration);
                if (_hasHopBase && hopTransform != null)
                {
                    hopTransform.localPosition = _baseLocalPosition + Vector3.up * EffectMotion.Hop(t01, _hopHeight);
                }
                ApplyVisual(elapsed, duration, t01);
                yield return null;
                elapsed += Time.deltaTime;
            }
            _running = null;
            RestoreNow();
        }
    }
}
