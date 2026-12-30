using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Live 3D Allied Friend Wingman Follower (self-bootstrapping on City_* scenes):
    ///   - Public static API: <see cref="SummonWingman(string)"/> and <see cref="DismissWingman()"/>.
    ///   - Spawns the chosen allied story character via <see cref="StoryCharacterLookFactory.BuildCharacter"/>
    ///     adorned with a glowing emerald-gold <c>[ALLY]</c> halo ring and subtle ground aura.
    ///   - Smoothly follows behind the player (2.4 m follow distance, teleports cleanly if &gt; 28 m away
    ///     or when travelling to a procedural city), drives articulated walk animation, and faces the
    ///     player's direction when settled.
    ///   - During an active Turf War (<see cref="TurfWarRules.ActiveWar"/> != null), periodically assists
    ///     by damaging nearby rival enforcers and popping floating callout text (<c>"I got your back!"</c>)
    ///     via <see cref="CombatAndActionJuice"/>.
    ///   - Destroys all owned Materials, Textures, and GameObjects cleanly in <see cref="OnDestroy"/>.
    /// </summary>
    public sealed class AllyWingmanFollower : MonoBehaviour
    {
        private const string EmissiveGlowShader = "Underlord/EmissiveGlow";
        private const string UrpLitShader = "Universal Render Pipeline/Lit";
        private const string StandardShader = "Standard";

        private const float FollowDistance = 2.4f;
        private const float FollowBackDistance = 2.31f;   // sqrt(2.31^2 + 0.65^2) == 2.40 m
        private const float FollowSideOffset = 0.65f;
        private const float TeleportDistance = 28.0f;
        private const float StopRadius = 0.45f;
        private const float BaseWalkSpeed = 4.2f;
        private const float MaxCatchupSpeed = 7.8f;
        private const float GroundSampleHeight = 4.5f;
        private const float GroundSampleDistance = 12.0f;

        private const float AssistIntervalSec = 2.35f;
        private const float AssistRange = 22.0f;
        private const float AssistDamage = 30.0f;
        private const float LungeDurationSec = 0.34f;
        private const float TagVisibleRange = 26.0f;

        private static readonly Color AllyEmerald = new Color(0.18f, 0.94f, 0.56f, 1f);
        private static readonly Color AllyGold = new Color(1.00f, 0.84f, 0.34f, 1f);
        private static readonly Color AllyHaloGlow = new Color(0.45f, 0.98f, 0.64f, 1f);
        private static readonly Color DamagePopupColor = new Color(1.00f, 0.44f, 0.28f, 1f);

        private static readonly string[] WarCallouts =
        {
            "I got your back!",
            "Watch your flank — dropping this one!",
            "Stay sharp, I'm right behind you!",
            "This block is ours!"
        };

        public static AllyWingmanFollower Instance { get; private set; }
        public static string ActiveWingmanId => _persistedCharacterId;
        public static bool HasActiveWingman => Instance != null && Instance._wingmanRoot != null;

        private static string _persistedCharacterId = "";

        // Active wingman runtime state
        private StoryNpcProfile _activeProfile;
        private GameObject _wingmanRoot;
        private StoryNpcIdleAnimator _idleAnimator;
        private Transform _haloRingTransform;
        private Transform _groundAuraTransform;
        private Material _haloEmeraldMat;
        private Material _haloGoldMat;
        private Light _haloLight;
        private readonly List<Material> _ownedMaterials = new List<Material>(32);

        // Follow & movement state
        private PlayerController _cachedPlayer;
        private float _nextPlayerLookupTime;
        private Vector3 _planarVelocity;
        private string _lastCityId = "";
        private bool _pendingTeleport;
        private bool _subscribed;

        // Combat assist state
        private float _assistCooldown = 1.2f;
        private int _calloutIndex;
        private int _standaloneAssistTicks;
        private float _lungeTimer;
        private Vector3 _lungeTargetPos;
        private Vector3 _lungeOriginPos;

        // Reflection cache for optional TurfWarLiveDirector integration
        private bool _directorTypeResolved;
        private Type _directorType;
        private PropertyInfo _directorInstanceProp;
        private MethodInfo _directorAssistMethod;
        private FieldInfo _directorEnemiesField;

        // Screen-space [ALLY] badge resources (destroyed in OnDestroy)
        private Texture2D _pillBgTex;
        private GUIStyle _badgeStyle;
        private GUIStyle _badgeShadowStyle;

        // ------------------------------------------------------------------ Bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _persistedCharacterId = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInActiveScene();
            if (Instance != null && !string.IsNullOrEmpty(_persistedCharacterId))
            {
                Instance.RestorePersistedWingmanAfterSceneLoad();
            }
        }

        private static void EnsureInActiveScene()
        {
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (!sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("AllyWingmanFollower");
            go.AddComponent<AllyWingmanFollower>();
        }

        // ------------------------------------------------------------------ Public Static API

        /// <summary>
        /// Summons the specified allied story character as a live 3D wingman follower.
        /// Replaces any previously summoned wingman cleanly.
        /// </summary>
        public static void SummonWingman(string characterId)
        {
            if (!Application.isPlaying) return;
            if (Instance == null) EnsureInActiveScene();
            if (Instance == null) return;

            StoryNpcProfile profile = ResolveProfile(characterId);
            if (profile == null) return;

            _persistedCharacterId = profile.id;
            Instance.SpawnWingmanInternal(profile, true);
        }

        /// <summary>
        /// Dismisses the currently active wingman follower and destroys its rig and materials.
        /// </summary>
        public static void DismissWingman()
        {
            _persistedCharacterId = "";
            if (Instance != null)
            {
                Instance.DespawnWingmanInternal(true);
            }
        }

        // ------------------------------------------------------------------ Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            if (!_subscribed)
            {
                GameEvents.OnWorldEvent += HandleWorldEvent;
                GameEvents.OnStateReplaced += HandleStateReplaced;
                _subscribed = true;
            }
            _lastCityId = GetCurrentCityId();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                GameEvents.OnWorldEvent -= HandleWorldEvent;
                GameEvents.OnStateReplaced -= HandleStateReplaced;
                _subscribed = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DespawnWingmanInternal(false);

            if (_pillBgTex != null)
            {
                Destroy(_pillBgTex);
                _pillBgTex = null;
            }
        }

        // ------------------------------------------------------------------ Events

        private void HandleWorldEvent(WorldEvent evt)
        {
            string cityId = GetCurrentCityId();
            if (!string.IsNullOrEmpty(cityId) && !string.Equals(cityId, _lastCityId, StringComparison.OrdinalIgnoreCase))
            {
                _lastCityId = cityId;
                if (_wingmanRoot != null)
                {
                    _pendingTeleport = true;
                }
            }
        }

        private void HandleStateReplaced()
        {
            _lastCityId = GetCurrentCityId();
            if (_wingmanRoot != null)
            {
                _pendingTeleport = true;
            }
        }

        private void RestorePersistedWingmanAfterSceneLoad()
        {
            _cachedPlayer = null;
            _lastCityId = GetCurrentCityId();
            if (string.IsNullOrEmpty(_persistedCharacterId)) return;

            if (_wingmanRoot == null)
            {
                StoryNpcProfile profile = ResolveProfile(_persistedCharacterId);
                if (profile != null)
                {
                    SpawnWingmanInternal(profile, false);
                }
            }
            else
            {
                _pendingTeleport = true;
            }
        }

        // ------------------------------------------------------------------ Spawn & Despawn

        private void SpawnWingmanInternal(StoryNpcProfile profile, bool announce)
        {
            DespawnWingmanInternal(false);

            _activeProfile = profile;
            _planarVelocity = Vector3.zero;
            _lungeTimer = 0f;
            _assistCooldown = 1.15f;
            _calloutIndex = 0;
            _standaloneAssistTicks = 0;

            Color primary = ParseHexColor(profile.factionColorHex, AllyEmerald);
            Color accent = ParseHexColor(profile.accentColorHex, AllyGold);

            _wingmanRoot = new GameObject("AllyWingman_" + profile.id);
            _wingmanRoot.transform.SetParent(transform, false);

            GameObject rig = StoryCharacterLookFactory.BuildCharacter(
                profile.id,
                profile.archetype,
                primary,
                accent,
                _wingmanRoot.transform,
                _ownedMaterials);

            if (rig != null)
            {
                _idleAnimator = rig.GetComponent<StoryNpcIdleAnimator>();
                if (_idleAnimator != null)
                {
                    _idleAnimator.SetBeaconColor(AllyEmerald);
                }
            }

            BuildAllyHaloRing(_wingmanRoot.transform);
            TeleportBehindPlayer(false);

            if (announce && _wingmanRoot != null)
            {
                Vector3 pos = _wingmanRoot.transform.position;
                string line = !string.IsNullOrEmpty(profile.allyLine)
                    ? profile.allyLine
                    : "I got your back!";
                CombatAndActionJuice.PopFloatingText(pos + Vector3.up * 2.25f, line, AllyGold);
                CombatAndActionJuice.SpawnSparkBurst(pos + Vector3.up * 1.1f, AllyEmerald, 16);
            }
        }

        private void DespawnWingmanInternal(bool announce)
        {
            if (announce && _wingmanRoot != null)
            {
                Vector3 pos = _wingmanRoot.transform.position;
                CombatAndActionJuice.PopFloatingText(pos + Vector3.up * 2.1f, "Catch you later.", AllyGold);
                CombatAndActionJuice.SpawnSparkBurst(pos + Vector3.up * 1.0f, AllyEmerald, 10);
            }

            if (_wingmanRoot != null)
            {
                Destroy(_wingmanRoot);
                _wingmanRoot = null;
            }

            _idleAnimator = null;
            _haloRingTransform = null;
            _groundAuraTransform = null;
            _haloEmeraldMat = null;
            _haloGoldMat = null;
            _haloLight = null;
            _activeProfile = null;
            _planarVelocity = Vector3.zero;
            _lungeTimer = 0f;
            _pendingTeleport = false;

            DestroyOwnedMaterials();
        }

        private void DestroyOwnedMaterials()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    Destroy(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
        }

        // ------------------------------------------------------------------ Emerald-Gold [ALLY] Halo Ring

        private void BuildAllyHaloRing(Transform parent)
        {
            _haloEmeraldMat = CreateGlowMaterial("AllyHaloEmerald", AllyEmerald, AllyEmerald * 2.2f);
            _haloGoldMat = CreateGlowMaterial("AllyHaloGold", AllyGold, AllyGold * 2.35f);

            // 1. Overhead glowing emerald-gold halo ring above head (y = 2.08 m)
            GameObject haloGo = new GameObject("AllyHaloRing");
            haloGo.transform.SetParent(parent, false);
            haloGo.transform.localPosition = new Vector3(0f, 2.08f, 0f);
            _haloRingTransform = haloGo.transform;

            const int outerSegs = 16;
            BuildRingSegments(haloGo.transform, outerSegs, 0.34f, 0.032f, 0.022f, _haloEmeraldMat, _haloGoldMat);

            // Subtle inner gold accent ring
            BuildRingSegments(haloGo.transform, 12, 0.23f, 0.018f, 0.016f, _haloGoldMat, _haloGoldMat);

            // 2. Grounded emerald-gold ally aura ring at feet (y = 0.045 m)
            GameObject auraGo = new GameObject("AllyGroundAura");
            auraGo.transform.SetParent(parent, false);
            auraGo.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            _groundAuraTransform = auraGo.transform;

            BuildRingSegments(auraGo.transform, 18, 0.62f, 0.045f, 0.014f, _haloEmeraldMat, _haloGoldMat);

            // 3. Soft emerald-gold point light so the ally halo illuminates surrounding streets
            GameObject lightGo = new GameObject("AllyHaloLight");
            lightGo.transform.SetParent(haloGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            _haloLight = lightGo.AddComponent<Light>();
            _haloLight.type = LightType.Point;
            _haloLight.color = AllyHaloGlow;
            _haloLight.range = 3.0f;
            _haloLight.intensity = 0.95f;
            _haloLight.shadows = LightShadows.None;
        }

        private static void BuildRingSegments(
            Transform parent,
            int segments,
            float radius,
            float thickness,
            float height,
            Material primaryMat,
            Material alternateMat)
        {
            float segLen = (2f * Mathf.PI * radius / segments) * 0.96f;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = "HaloSeg_" + i;
                Collider col = seg.GetComponent<Collider>();
                if (col != null) Destroy(col);

                seg.transform.SetParent(parent, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(thickness, height, segLen);

                MeshRenderer mr = seg.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = (i % 2 == 0) ? primaryMat : alternateMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }

        private Material CreateGlowMaterial(string matName, Color baseColor, Color emissionColor)
        {
            Shader shader = Shader.Find(EmissiveGlowShader);
            bool isCustomGlow = shader != null;
            if (shader == null) shader = Shader.Find(UrpLitShader);
            if (shader == null) shader = Shader.Find(StandardShader);

            Material mat = new Material(shader);
            mat.name = matName;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            if (!isCustomGlow && mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.65f);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        // ------------------------------------------------------------------ Update Loop

        private void Update()
        {
            if (_wingmanRoot == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0.00001f) return;

            // Detect city change even if no WorldEvent fired
            string cityId = GetCurrentCityId();
            if (!string.IsNullOrEmpty(cityId) && !string.Equals(cityId, _lastCityId, StringComparison.OrdinalIgnoreCase))
            {
                _lastCityId = cityId;
                _pendingTeleport = true;
            }

            Transform player = ResolvePlayerTransform();
            if (player == null) return;

            UpdateHaloVisuals(dt);

            // Clean teleport if > 28 m away or travelling to a procedural city
            Vector3 wingPos = _wingmanRoot.transform.position;
            Vector3 playerPos = player.position;
            Vector3 toPlayer = playerPos - wingPos;
            float flatDist = new Vector2(toPlayer.x, toPlayer.z).magnitude;

            if (_pendingTeleport || flatDist > TeleportDistance || Mathf.Abs(toPlayer.y) > 8.5f)
            {
                _pendingTeleport = false;
                TeleportBehindPlayer(true);
                return;
            }

            // Update combat lunge animation if actively striking a rival enforcer
            if (_lungeTimer > 0f)
            {
                UpdateLunge(dt);
            }
            else
            {
                UpdateSmoothFollow(player, dt);
            }

            // Periodically assist during an active Turf War
            UpdateTurfWarAssist(player, dt);
        }

        private void UpdateHaloVisuals(float dt)
        {
            float t = Time.time;
            float pulse = 0.85f + 0.25f * Mathf.Sin(t * 3.4f);

            if (_haloRingTransform != null)
            {
                float hover = Mathf.Sin(t * 2.5f) * 0.035f;
                _haloRingTransform.localPosition = new Vector3(0f, 2.08f + hover, 0f);
                _haloRingTransform.Rotate(0f, 48f * dt, 0f, Space.Self);
            }

            if (_groundAuraTransform != null)
            {
                _groundAuraTransform.Rotate(0f, -24f * dt, 0f, Space.Self);
            }

            if (_haloEmeraldMat != null && _haloEmeraldMat.HasProperty("_EmissionColor"))
            {
                _haloEmeraldMat.SetColor("_EmissionColor", AllyEmerald * (2.1f * pulse));
            }
            if (_haloGoldMat != null && _haloGoldMat.HasProperty("_EmissionColor"))
            {
                _haloGoldMat.SetColor("_EmissionColor", AllyGold * (2.25f * pulse));
            }
            if (_haloLight != null)
            {
                _haloLight.intensity = 0.85f * pulse;
            }
        }

        private void UpdateSmoothFollow(Transform player, float dt)
        {
            Vector3 desiredPos = ComputeDesiredFollowPosition(player);
            Vector3 currentPos = _wingmanRoot.transform.position;
            Vector3 delta = desiredPos - currentPos;
            delta.y = 0f;
            float dist = delta.magnitude;

            Vector3 targetVelocity = Vector3.zero;
            if (dist > StopRadius)
            {
                float catchupT = Mathf.Clamp01((dist - StopRadius) / 6.5f);
                float desiredSpeed = Mathf.Lerp(BaseWalkSpeed, MaxCatchupSpeed, catchupT);
                // Slow down smoothly as we approach the stop radius
                if (dist < 1.35f)
                {
                    desiredSpeed *= Mathf.Clamp01((dist - StopRadius) / (1.35f - StopRadius));
                }
                targetVelocity = (delta / dist) * desiredSpeed;
            }

            float accelRate = targetVelocity.sqrMagnitude > 0.01f ? 9.5f : 12.0f;
            _planarVelocity = Vector3.Lerp(_planarVelocity, targetVelocity, Mathf.Clamp01(dt * accelRate));

            Vector3 nextPos = currentPos + _planarVelocity * dt;
            float groundY = SampleGroundY(nextPos, player.position.y);
            nextPos.y = Mathf.Lerp(currentPos.y, groundY, Mathf.Clamp01(dt * 12f));
            _wingmanRoot.transform.position = nextPos;

            float planarSpeed = new Vector2(_planarVelocity.x, _planarVelocity.z).magnitude;
            if (_idleAnimator != null)
            {
                _idleAnimator.ExternalWalkSpeed = planarSpeed;
            }

            // Face movement direction while walking; face player's direction when settled
            Vector3 faceDir;
            if (planarSpeed > 0.35f)
            {
                faceDir = new Vector3(_planarVelocity.x, 0f, _planarVelocity.z).normalized;
            }
            else
            {
                faceDir = GetPlayerFlatForward(player);
            }

            if (faceDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(faceDir, Vector3.up);
                _wingmanRoot.transform.rotation = Quaternion.Slerp(
                    _wingmanRoot.transform.rotation,
                    targetRot,
                    Mathf.Clamp01(dt * 8.5f));
            }
        }

        private void UpdateLunge(float dt)
        {
            _lungeTimer -= dt;
            float progress = 1f - Mathf.Clamp01(_lungeTimer / LungeDurationSec);
            // Smooth out-and-back dash curve (0 -> 1 -> 0)
            float arc = Mathf.Sin(progress * Mathf.PI);

            Vector3 pos = Vector3.Lerp(_lungeOriginPos, _lungeTargetPos, arc * 0.48f);
            pos.y = SampleGroundY(pos, _lungeOriginPos.y);
            _wingmanRoot.transform.position = pos;

            Vector3 dir = _lungeTargetPos - _lungeOriginPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                _wingmanRoot.transform.rotation = Quaternion.Slerp(
                    _wingmanRoot.transform.rotation,
                    lookRot,
                    Mathf.Clamp01(dt * 16f));
            }

            if (_idleAnimator != null)
            {
                _idleAnimator.ExternalWalkSpeed = arc * 5.2f;
            }
        }

        private void TeleportBehindPlayer(bool spawnVfx)
        {
            if (_wingmanRoot == null) return;
            Transform player = ResolvePlayerTransform();
            if (player == null) return;

            Vector3 targetPos = ComputeDesiredFollowPosition(player);
            targetPos.y = SampleGroundY(targetPos, player.position.y);
            _wingmanRoot.transform.position = targetPos;

            Vector3 forward = GetPlayerFlatForward(player);
            if (forward.sqrMagnitude > 0.001f)
            {
                _wingmanRoot.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }

            _planarVelocity = Vector3.zero;
            _lungeTimer = 0f;
            if (_idleAnimator != null)
            {
                _idleAnimator.ExternalWalkSpeed = 0f;
            }

            if (spawnVfx)
            {
                CombatAndActionJuice.SpawnSparkBurst(targetPos + Vector3.up * 1.1f, AllyEmerald, 12);
            }
        }

        private static Vector3 ComputeDesiredFollowPosition(Transform player)
        {
            Vector3 flatForward = GetPlayerFlatForward(player);
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;
            Vector3 offset = (-flatForward * FollowBackDistance) + (flatRight * FollowSideOffset);
            if (offset.magnitude > 0.01f)
            {
                offset = offset.normalized * FollowDistance;
            }
            return player.position + offset;
        }

        private static Vector3 GetPlayerFlatForward(Transform player)
        {
            Vector3 fwd = player.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) return Vector3.forward;
            return fwd.normalized;
        }

        private float SampleGroundY(Vector3 position, float fallbackY)
        {
            Vector3 origin = new Vector3(position.x, position.y + GroundSampleHeight, position.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, GroundSampleDistance, ~0, QueryTriggerInteraction.Ignore);
            float bestY = fallbackY;
            float bestDelta = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (_wingmanRoot != null && col.transform.IsChildOf(_wingmanRoot.transform)) continue;
                if (_cachedPlayer != null && col.transform.IsChildOf(_cachedPlayer.transform)) continue;

                float hitY = hits[i].point.y;
                float delta = Mathf.Abs(hitY - fallbackY);
                if (delta <= 4.0f && delta < bestDelta)
                {
                    bestDelta = delta;
                    bestY = hitY;
                }
            }

            return bestY;
        }

        // ------------------------------------------------------------------ Active Turf War Assist

        private void UpdateTurfWarAssist(Transform player, float dt)
        {
            TurfDistrictStatus war = TurfWarRules.ActiveWar;
            if (war == null || !war.warActive || war.enemiesRemaining <= 0)
            {
                _assistCooldown = Mathf.Min(_assistCooldown, 1.0f);
                return;
            }

            _assistCooldown -= dt;
            if (_assistCooldown > 0f) return;
            _assistCooldown = AssistIntervalSec;

            Vector3 wingPos = _wingmanRoot.transform.position;
            Vector3 hitPos;
            bool damagedLiveEnforcer = TryDamageNearbyRivalEnforcer(wingPos, player.position, out hitPos);

            string callout = WarCallouts[_calloutIndex % WarCallouts.Length];
            _calloutIndex++;

            CombatAndActionJuice.PopFloatingText(wingPos + Vector3.up * 2.25f, callout, AllyGold);

            if (damagedLiveEnforcer)
            {
                _lungeOriginPos = wingPos;
                _lungeTargetPos = hitPos;
                _lungeTimer = LungeDurationSec;

                CombatAndActionJuice.SpawnSparkBurst(hitPos + Vector3.up * 1.15f, AllyGold, 14);
                CombatAndActionJuice.PopFloatingText(
                    hitPos + Vector3.up * 1.9f,
                    "-" + Mathf.RoundToInt(AssistDamage) + "!",
                    DamagePopupColor);
            }
            else
            {
                // Standalone fallback when no live TurfWarLiveDirector enforcer object is present
                CombatAndActionJuice.SpawnSparkBurst(wingPos + Vector3.up * 1.2f, AllyEmerald, 12);
                if (!HasActiveTurfWarDirector())
                {
                    _standaloneAssistTicks++;
                    if (_standaloneAssistTicks % 2 == 0)
                    {
                        TurfWarRules.RecordEnemyDefeated(war);
                    }
                }
            }
        }

        private bool TryDamageNearbyRivalEnforcer(Vector3 wingPos, Vector3 playerPos, out Vector3 hitPos)
        {
            hitPos = wingPos + _wingmanRoot.transform.forward * 2.0f;

            // 1. Try TurfWarLiveDirector via cached reflection (works with any public assist method or enforcer list)
            object director = ResolveTurfWarDirector();
            if (director != null)
            {
                if (_directorAssistMethod != null)
                {
                    try
                    {
                        ParameterInfo[] ps = _directorAssistMethod.GetParameters();
                        object result = null;
                        if (ps.Length == 3 && ps[0].ParameterType == typeof(Vector3) && ps[1].ParameterType == typeof(float) && ps[2].ParameterType == typeof(float))
                        {
                            result = _directorAssistMethod.Invoke(director, new object[] { wingPos, AssistRange, AssistDamage });
                        }
                        else if (ps.Length == 2 && ps[0].ParameterType == typeof(Vector3) && ps[1].ParameterType == typeof(float))
                        {
                            result = _directorAssistMethod.Invoke(director, new object[] { wingPos, AssistDamage });
                        }
                        else if (ps.Length == 1 && ps[0].ParameterType == typeof(float))
                        {
                            result = _directorAssistMethod.Invoke(director, new object[] { AssistDamage });
                        }

                        if (result is Vector3 vec && vec.sqrMagnitude > 0.001f)
                        {
                            hitPos = vec;
                            return true;
                        }
                        if (result is bool ok && ok)
                        {
                            hitPos = playerPos + _wingmanRoot.transform.forward * 3.0f;
                            return true;
                        }
                    }
                    catch
                    {
                        // Fall through cleanly to enforcer list / scene search.
                    }
                }

                if (_directorEnemiesField != null)
                {
                    try
                    {
                        IList list = _directorEnemiesField.GetValue(director) as IList;
                        if (list != null && list.Count > 0)
                        {
                            object closestEntry = null;
                            Transform closestTf = null;
                            float bestDistSq = AssistRange * AssistRange;

                            for (int i = 0; i < list.Count; i++)
                            {
                                object entry = list[i];
                                if (entry == null) continue;
                                if (!TryReadEnforcerEntry(entry, out Transform tf, out float hp, out bool alive)) continue;
                                if (!alive || hp <= 0f || tf == null) continue;

                                float dSq = (tf.position - wingPos).sqrMagnitude;
                                if (dSq < bestDistSq)
                                {
                                    bestDistSq = dSq;
                                    closestEntry = entry;
                                    closestTf = tf;
                                }
                            }

                            if (closestEntry != null && closestTf != null)
                            {
                                hitPos = closestTf.position;
                                if (TryApplyDamageToEntry(director, closestEntry, closestTf, AssistDamage))
                                {
                                    return true;
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Fall through cleanly.
                    }
                }
            }

            // 2. Fallback: find nearest rival enforcer rig in the scene by name/component and SendMessage
            StoryNpcIdleAnimator[] rigs = FindObjectsByType<StoryNpcIdleAnimator>();
            Transform bestTarget = null;
            float bestSq = AssistRange * AssistRange;

            for (int i = 0; i < rigs.Length; i++)
            {
                StoryNpcIdleAnimator anim = rigs[i];
                if (anim == null) continue;
                if (_wingmanRoot != null && anim.transform.IsChildOf(_wingmanRoot.transform)) continue;

                string objName = anim.gameObject.name ?? "";
                string parentName = anim.transform.parent != null ? (anim.transform.parent.name ?? "") : "";
                bool looksLikeEnforcer =
                    objName.IndexOf("Enforcer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    parentName.IndexOf("Enforcer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    parentName.IndexOf("TurfWar", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!looksLikeEnforcer) continue;

                float dSq = (anim.transform.position - wingPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestTarget = anim.transform.parent != null ? anim.transform.parent : anim.transform;
                }
            }

            if (bestTarget != null)
            {
                hitPos = bestTarget.position;
                bestTarget.gameObject.SendMessage("TakeDamage", AssistDamage, SendMessageOptions.DontRequireReceiver);
                return true;
            }

            return false;
        }

        private bool HasActiveTurfWarDirector()
        {
            return ResolveTurfWarDirector() != null;
        }

        private object ResolveTurfWarDirector()
        {
            if (!_directorTypeResolved)
            {
                _directorTypeResolved = true;
                _directorType = Type.GetType("Underlord.Gameplay.TurfWarLiveDirector, UL.Gameplay");
                if (_directorType == null)
                {
                    Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < assemblies.Length; i++)
                    {
                        _directorType = assemblies[i].GetType("Underlord.Gameplay.TurfWarLiveDirector");
                        if (_directorType != null) break;
                    }
                }

                if (_directorType != null)
                {
                    _directorInstanceProp = _directorType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);

                    string[] candidateMethods =
                    {
                        "DamageNearestEnforcer",
                        "ApplyAllyAssistDamage",
                        "DealAllyDamage",
                        "DamageEnforcerNear"
                    };
                    for (int i = 0; i < candidateMethods.Length; i++)
                    {
                        MethodInfo mi = _directorType.GetMethod(candidateMethods[i], BindingFlags.Public | BindingFlags.Instance);
                        if (mi != null)
                        {
                            _directorAssistMethod = mi;
                            break;
                        }
                    }

                    FieldInfo[] fields = _directorType.GetFields(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                    for (int i = 0; i < fields.Length; i++)
                    {
                        if (typeof(IList).IsAssignableFrom(fields[i].FieldType) &&
                            (fields[i].Name.IndexOf("enforcer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             fields[i].Name.IndexOf("enem", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            _directorEnemiesField = fields[i];
                            break;
                        }
                    }
                }
            }

            if (_directorType == null) return null;

            if (_directorInstanceProp != null)
            {
                object inst = _directorInstanceProp.GetValue(null);
                if (inst is UnityEngine.Object uo && uo != null) return inst;
            }

            UnityEngine.Object found = FindAnyObjectByType(_directorType);
            return found;
        }

        private static bool TryReadEnforcerEntry(object entry, out Transform tf, out float hp, out bool alive)
        {
            tf = null;
            hp = 0f;
            alive = true;

            Type t = entry.GetType();
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            FieldInfo[] fields = t.GetFields(flags);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (tf == null && f.FieldType == typeof(GameObject))
                {
                    GameObject go = f.GetValue(entry) as GameObject;
                    if (go != null) tf = go.transform;
                }
                else if (tf == null && f.FieldType == typeof(Transform))
                {
                    tf = f.GetValue(entry) as Transform;
                }
                else if (f.FieldType == typeof(float) && f.Name.IndexOf("hp", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         f.Name.IndexOf("max", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    hp = (float)f.GetValue(entry);
                }
                else if (f.FieldType == typeof(bool) &&
                         (f.Name.IndexOf("dead", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          f.Name.IndexOf("defeated", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    if ((bool)f.GetValue(entry)) alive = false;
                }
            }

            return tf != null;
        }

        private static bool TryApplyDamageToEntry(object director, object entry, Transform tf, float damage)
        {
            // First try calling a director method that takes (entry, float)
            if (director != null)
            {
                MethodInfo[] methods = director.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name.IndexOf("Damage", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType.IsInstanceOfType(entry) && ps[1].ParameterType == typeof(float))
                    {
                        m.Invoke(director, new object[] { entry, damage });
                        return true;
                    }
                }
            }

            // Otherwise try SendMessage on the enforcer GameObject
            if (tf != null)
            {
                tf.gameObject.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
            }

            // Directly reduce hp field if present so the director's defeat loop sees the damage
            FieldInfo[] fields = entry.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (f.FieldType == typeof(float) && f.Name.IndexOf("hp", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    f.Name.IndexOf("max", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    float cur = (float)f.GetValue(entry);
                    f.SetValue(entry, Mathf.Max(0f, cur - damage));
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ Screen-Space [ALLY] Tag

        private void OnGUI()
        {
            if (_wingmanRoot == null || _activeProfile == null) return;
            if (UIScreenRules.FrontMenuActive) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 worldPos = _wingmanRoot.transform.position + Vector3.up * 2.38f;
            float dist = Vector3.Distance(cam.transform.position, worldPos);
            if (dist > TagVisibleRange || dist < 0.8f) return;

            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            if (screenPos.z <= 0.1f) return;

            EnsureGuiStyles();

            float scale = AccessibilityState.HasPublished ? Mathf.Clamp(AccessibilityState.HudScale, 0.8f, 1.5f) : 1f;
            int fontSize = Mathf.Clamp(Mathf.RoundToInt(13f * scale), 11, 20);
            _badgeStyle.fontSize = fontSize;
            _badgeShadowStyle.fontSize = fontSize;

            string label = "[ALLY] " + (_activeProfile.displayName ?? "Wingman");
            GUIContent content = new GUIContent(label);
            Vector2 size = _badgeStyle.CalcSize(content);
            float padX = 10f * scale;
            float padY = 4f * scale;
            float w = size.x + padX * 2f;
            float h = size.y + padY * 2f;

            float sx = screenPos.x - w * 0.5f;
            float sy = (Screen.height - screenPos.y) - h * 0.5f;

            if (sx + w < 0f || sx > Screen.width || sy + h < 0f || sy > Screen.height) return;

            float alpha = Mathf.Clamp01(1f - Mathf.InverseLerp(18f, TagVisibleRange, dist));
            Rect bgRect = new Rect(sx, sy, w, h);

            Color prevColor = GUI.color;
            GUI.color = new Color(0.05f, 0.12f, 0.09f, 0.78f * alpha);
            GUI.DrawTexture(bgRect, _pillBgTex);

            // Subtle emerald top accent bar
            GUI.color = new Color(AllyEmerald.r, AllyEmerald.g, AllyEmerald.b, 0.92f * alpha);
            GUI.DrawTexture(new Rect(bgRect.x, bgRect.y, bgRect.width, 2f), _pillBgTex);

            GUI.color = new Color(0f, 0f, 0f, 0.85f * alpha);
            GUI.Label(new Rect(bgRect.x + 1f, bgRect.y + 1f, bgRect.width, bgRect.height), content, _badgeShadowStyle);

            GUI.color = new Color(AllyGold.r, AllyGold.g, AllyGold.b, alpha);
            GUI.Label(bgRect, content, _badgeStyle);
            GUI.color = prevColor;
        }

        private void EnsureGuiStyles()
        {
            if (_pillBgTex == null)
            {
                _pillBgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _pillBgTex.name = "AllyWingmanPillBg";
                _pillBgTex.SetPixel(0, 0, Color.white);
                _pillBgTex.Apply(false, true);
            }

            if (_badgeStyle == null)
            {
                _badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
                _badgeStyle.normal.textColor = AllyGold;
            }

            if (_badgeShadowStyle == null)
            {
                _badgeShadowStyle = new GUIStyle(_badgeStyle);
                _badgeShadowStyle.normal.textColor = Color.black;
            }
        }

        // ------------------------------------------------------------------ Helpers

        private Transform ResolvePlayerTransform()
        {
            if (_cachedPlayer != null && _cachedPlayer.gameObject.activeInHierarchy)
            {
                return _cachedPlayer.transform;
            }

            if (Time.time < _nextPlayerLookupTime) return null;
            _nextPlayerLookupTime = Time.time + 0.5f;

            _cachedPlayer = FindAnyObjectByType<PlayerController>();
            return _cachedPlayer != null ? _cachedPlayer.transform : null;
        }

        private static string GetCurrentCityId()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return "";
            return gm.State.player.currentCityId ?? "";
        }

        private static StoryNpcProfile ResolveProfile(string characterId)
        {
            StoryNpcProfile profile = StoryCharacterRegistry.Find(characterId);
            if (profile != null) return profile;

            IReadOnlyList<StoryNpcProfile> all = StoryCharacterRegistry.All;
            if (all != null && all.Count > 0) return all[0];

            return new StoryNpcProfile
            {
                id = string.IsNullOrEmpty(characterId) ? "ally_wingman" : characterId,
                displayName = "Allied Wingman",
                archetype = "Jacket",
                factionColorHex = "#2EF08F",
                accentColorHex = "#FFD657",
                allyLine = "I got your back!"
            };
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                parsed.a = 1f;
                return parsed;
            }
            return fallback;
        }
    }
}
