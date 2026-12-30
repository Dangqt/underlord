using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Underlord.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Live in-world High-Stakes Turf War Combat Director (self-bootstrapping on <c>City_*</c> scenes).
    ///
    /// Watches <see cref="TurfWarRules.ActiveWar"/>:
    ///   - Spawns the rival crew's enforcers (<c>war.totalEnemies</c>, 3..8) in crimson / faction-colored
    ///     jackets around the player (10..18 m away on flat ground) using
    ///     <see cref="StoryCharacterLookFactory.BuildCharacter"/> with overhead red HP bars.
    ///   - Enforcers chase and swing at the player; the player fights back with <c>[LMB]</c> or <c>[F]</c>
    ///     (melee strike with knockback, <see cref="CombatAndActionJuice.TriggerScreenPunch"/>,
    ///     floating damage popups <c>"-35!"</c>, and neon spark bursts).
    ///   - Defeating all enforcers resolves victory via <see cref="TurfWarRules.ResolveVictory"/>,
    ///     awards dirty cash / Respect / XP on <see cref="GameManager"/>, flips the district to player
    ///     ownership, and triggers <c>HighStakesEventBannerUI.Show("DISTRICT CAPTURED!", ...)</c>
    ///     via reflection.
    ///   - Reaching 0 player HP resolves defeat via <see cref="TurfWarRules.ResolveDefeat"/>, deducts
    ///     half the wager, adds Heat, despawns enforcers, restores player HP, and shows
    ///     <c>"TURF LOST — Rival held the block!"</c>.
    /// </summary>
    public sealed class TurfWarLiveDirector : MonoBehaviour
    {
        // ------------------------------------------------------------------ Constants

        public const float MaxPlayerHp = 100f;
        private const float EnforcerMaxHp = 100f;
        private const float PlayerMeleeDamage = 35f;
        private const float PlayerMeleeRange = 3.9f;
        private const float PlayerMeleeCooldown = 0.36f;
        private const float PlayerMeleeArcCos = 0.25f; // ~75 deg half-angle
        private const float PointBlankRange = 2.0f;

        private const float EnforcerSpawnMinDist = 10f;
        private const float EnforcerSpawnMaxDist = 18f;
        private const float EnforcerAttackRange = 2.15f;
        private const float EnforcerBaseMoveSpeed = 3.55f;
        private const float EnforcerSeparationDist = 1.45f;
        private const float EnforcerHpBarHeight = 2.25f;
        private const float EnforcerHpBarWidth = 0.96f;
        private const float EnforcerHpBarThick = 0.11f;

        private static readonly Color DefaultCrimsonPrimary = new Color(0.76f, 0.14f, 0.20f, 1f);
        private static readonly Color DefaultCrimsonAccent = new Color(0.95f, 0.66f, 0.23f, 1f);
        private static readonly Color AccentEmerald = new Color(0.180f, 0.878f, 0.549f, 1f);
        private static readonly Color AccentCrimson = new Color(0.910f, 0.231f, 0.282f, 1f);
        private static readonly Color DamagePopupGold = new Color(1.00f, 0.85f, 0.28f, 1f);
        private static readonly Color SparkNeonAmber = new Color(1.00f, 0.68f, 0.18f, 1f);
        private static readonly Color SparkNeonCrimson = new Color(1.00f, 0.22f, 0.30f, 1f);
        private static readonly Color KoPopupCyan = new Color(0.28f, 0.94f, 1.00f, 1f);

        private static readonly string[] EnforcerArchetypes =
        {
            "Jacket", "Coat", "Hoodie", "Vest", "Jacket"
        };

        // ------------------------------------------------------------------ Nested Types

        private sealed class EnforcerAgent
        {
            public int index;
            public string id;
            public GameObject root;
            public StoryNpcIdleAnimator animator;
            public Transform hpBarRoot;
            public Transform hpFill;
            public float hp;
            public float maxHp;
            public float moveSpeed;
            public float attackCooldown;
            public float attackInterval;
            public float swingTimer;
            public Vector3 knockbackVelocity;
            public float groundY;
        }

        // ------------------------------------------------------------------ Static State

        public static TurfWarLiveDirector Instance { get; private set; }

        private static MethodInfo _cachedBannerShowMethod;
        private static bool _bannerMethodSearched;

        // ------------------------------------------------------------------ Runtime State

        private TurfDistrictStatus _trackedWar;
        private readonly List<EnforcerAgent> _enforcers = new List<EnforcerAgent>(8);
        private readonly List<Material> _ownedMaterials = new List<Material>(64);

        private float _playerHp = MaxPlayerHp;
        private float _playerAttackTimer;
        private float _playerHurtFlashTimer;
        private Transform _cachedPlayer;
        private float _nextPlayerLookupTime;

        // Shared HP bar materials & minimal IMGUI texture (cleaned up in OnDestroy)
        private Material _hpBackMat;
        private Material _hpFillMat;
        private Texture2D _uiWhiteTex;
        private GUIStyle _hpLabelStyle;

        public float PlayerHp => _playerHp;
        public int ActiveEnforcerCount => _enforcers.Count;

        // ------------------------------------------------------------------ Bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _cachedBannerShowMethod = null;
            _bannerMethodSearched = false;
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
        }

        private static void EnsureInActiveScene()
        {
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (!sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("TurfWarLiveDirector");
            go.AddComponent<TurfWarLiveDirector>();
        }

        // ------------------------------------------------------------------ Public Combat Helper

        /// <summary>
        /// Allows allied systems (e.g., wingman followers) to damage the nearest active rival
        /// enforcer within <paramref name="maxRange"/> of <paramref name="origin"/>.
        /// Returns true if an enforcer was hit.
        /// </summary>
        public static bool DamageNearestEnforcer(Vector3 origin, float maxRange, float damage, Color popupColor)
        {
            if (Instance == null || Instance._enforcers.Count == 0 || damage <= 0f) return false;
            return Instance.DamageNearestEnforcerInternal(origin, maxRange, damage, popupColor);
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

        private void Update()
        {
            if (Time.timeScale <= 0.001f) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_playerAttackTimer > 0f) _playerAttackTimer -= dt;
            if (_playerHurtFlashTimer > 0f) _playerHurtFlashTimer -= dt;

            TurfDistrictStatus currentWar = TurfWarRules.ActiveWar;

            // War ended externally (e.g. scene reset / cancel)
            if (currentWar == null || !currentWar.warActive)
            {
                if (_trackedWar != null || _enforcers.Count > 0)
                {
                    DespawnAllEnforcers();
                    _trackedWar = null;
                    _playerHp = MaxPlayerHp;
                }
                return;
            }

            // New war started -> spawn rival crew
            if (_trackedWar != currentWar)
            {
                BeginWarEncounter(currentWar);
            }

            Transform player = ResolvePlayerTransform();
            if (player == null) return;

            // Player melee input ([LMB] or [F])
            HandlePlayerMeleeInput(player);

            // Enforcer AI chase, knockback, and melee swings
            UpdateEnforcers(player, dt);
        }

        private void OnGUI()
        {
            if (_trackedWar == null || !_trackedWar.warActive || _enforcers.Count == 0) return;
            if (Time.timeScale <= 0.001f) return;

            EnsureGuiAssets();

            float barW = 240f;
            float barH = 22f;
            float x = (Screen.width - barW) * 0.5f;
            float y = Screen.height - 96f;
            float hpPct = Mathf.Clamp01(_playerHp / MaxPlayerHp);

            // Dark backing frame
            GUI.color = new Color(0.06f, 0.06f, 0.09f, 0.86f);
            GUI.DrawTexture(new Rect(x - 3f, y - 3f, barW + 6f, barH + 6f), _uiWhiteTex);

            // Subtle crimson/gold border
            Color border = _playerHurtFlashTimer > 0f
                ? AccentCrimson
                : new Color(0.85f, 0.28f, 0.30f, 0.85f);
            GUI.color = border;
            GUI.DrawTexture(new Rect(x - 3f, y - 3f, barW + 6f, 2f), _uiWhiteTex);
            GUI.DrawTexture(new Rect(x - 3f, y + barH + 1f, barW + 6f, 2f), _uiWhiteTex);

            // Fill bar
            Color fillColor = hpPct > 0.35f
                ? Color.Lerp(AccentCrimson, AccentEmerald, (hpPct - 0.35f) / 0.65f)
                : AccentCrimson;
            GUI.color = fillColor;
            GUI.DrawTexture(new Rect(x, y, barW * hpPct, barH), _uiWhiteTex);

            GUI.color = Color.white;
            string label = "PLAYER HP  " + Mathf.CeilToInt(_playerHp).ToString(CultureInfo.InvariantCulture) + " / " + Mathf.RoundToInt(MaxPlayerHp).ToString(CultureInfo.InvariantCulture);
            GUI.Label(new Rect(x, y, barW, barH), label, _hpLabelStyle);
        }

        private void OnDestroy()
        {
            DespawnAllEnforcers();
            DestroyOwnedMaterials();

            if (_hpBackMat != null) { Destroy(_hpBackMat); _hpBackMat = null; }
            if (_hpFillMat != null) { Destroy(_hpFillMat); _hpFillMat = null; }
            if (_uiWhiteTex != null) { Destroy(_uiWhiteTex); _uiWhiteTex = null; }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        // ------------------------------------------------------------------ Encounter Setup

        private void BeginWarEncounter(TurfDistrictStatus war)
        {
            DespawnAllEnforcers();
            DestroyOwnedMaterials();

            _trackedWar = war;
            _playerHp = MaxPlayerHp;
            _playerAttackTimer = 0f;
            _playerHurtFlashTimer = 0f;

            Transform player = ResolvePlayerTransform();
            Vector3 center = player != null ? player.position : Vector3.zero;
            float baseY = ResolveGroundHeight(center, center.y);

            ResolveRivalColors(war, out Color primary, out Color accent);
            TurfWarTier tier = TurfWarRules.TierForTension(war.tension);

            int count = Mathf.Clamp(war.totalEnemies > 0 ? war.totalEnemies : 4, 3, 8);
            war.totalEnemies = count;
            war.enemiesRemaining = count;

            EnsureHpBarMaterials();

            float baseAngleOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                float slice = (Mathf.PI * 2f * i) / count;
                float jitter = UnityEngine.Random.Range(-0.22f, 0.22f);
                float angle = baseAngleOffset + slice + jitter;
                float dist = Mathf.Lerp(EnforcerSpawnMinDist, EnforcerSpawnMaxDist, ((i * 37) % 10) / 9f);
                dist = Mathf.Clamp(dist + UnityEngine.Random.Range(-1.1f, 1.1f), EnforcerSpawnMinDist, EnforcerSpawnMaxDist);

                Vector3 spawnPos = new Vector3(
                    center.x + Mathf.Cos(angle) * dist,
                    baseY,
                    center.z + Mathf.Sin(angle) * dist);
                spawnPos.y = ResolveGroundHeight(spawnPos, baseY);

                SpawnEnforcer(war, i, spawnPos, center, primary, accent, tier);
            }

            if (player != null)
            {
                CombatAndActionJuice.TriggerScreenPunch(0.45f, AccentCrimson);
                CombatAndActionJuice.PopFloatingText(
                    player.position + Vector3.up * 2.1f,
                    "TURF WAR! " + count.ToString(CultureInfo.InvariantCulture) + " ENFORCERS",
                    AccentCrimson);
            }
        }

        private void SpawnEnforcer(
            TurfDistrictStatus war,
            int index,
            Vector3 spawnPos,
            Vector3 lookTarget,
            Color primary,
            Color accent,
            TurfWarTier tier)
        {
            string rivalSlug = !string.IsNullOrEmpty(war.challengerId)
                ? war.challengerId
                : (!string.IsNullOrEmpty(war.ownerId) ? war.ownerId : "rival");
            string enforcerId = rivalSlug + "_enforcer_" + index.ToString(CultureInfo.InvariantCulture);
            string archetype = EnforcerArchetypes[index % EnforcerArchetypes.Length];

            GameObject root = new GameObject("TurfEnforcer_" + index.ToString(CultureInfo.InvariantCulture));
            root.transform.position = spawnPos;

            Vector3 toTarget = lookTarget - spawnPos;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                root.transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }

            // Slight crimson tint variation across crew members so they look cohesive yet distinct
            float shade = 0.88f + (index % 3) * 0.09f;
            Color crewPrimary = new Color(
                Mathf.Clamp01(primary.r * shade),
                Mathf.Clamp01(primary.g * shade),
                Mathf.Clamp01(primary.b * shade),
                1f);

            GameObject rig = StoryCharacterLookFactory.BuildCharacter(
                enforcerId,
                archetype,
                crewPrimary,
                accent,
                root.transform,
                _ownedMaterials);

            StoryNpcIdleAnimator anim = rig != null ? rig.GetComponent<StoryNpcIdleAnimator>() : null;
            if (anim != null)
            {
                anim.SetBeaconColor(AccentCrimson);
            }

            // Lightweight capsule collider for raycast / spatial queries
            CapsuleCollider cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.92f, 0f);
            cap.radius = 0.38f;
            cap.height = 1.84f;
            cap.isTrigger = true;

            // Overhead red HP bar
            CreateOverheadHpBar(root.transform, out Transform hpBarRoot, out Transform hpFill);

            float tierSpeedBonus = (int)tier * 0.18f;
            float tierHpBonus = (int)tier * 10f;
            float maxHp = EnforcerMaxHp + tierHpBonus;

            EnforcerAgent agent = new EnforcerAgent
            {
                index = index,
                id = enforcerId,
                root = root,
                animator = anim,
                hpBarRoot = hpBarRoot,
                hpFill = hpFill,
                hp = maxHp,
                maxHp = maxHp,
                moveSpeed = EnforcerBaseMoveSpeed + tierSpeedBonus + (index % 3) * 0.22f,
                attackCooldown = 0.65f + (index % 4) * 0.25f,
                attackInterval = Mathf.Max(1.05f, 1.48f - (int)tier * 0.1f),
                swingTimer = 0f,
                knockbackVelocity = Vector3.zero,
                groundY = spawnPos.y
            };

            _enforcers.Add(agent);
        }

        private void CreateOverheadHpBar(Transform parent, out Transform barRoot, out Transform fillTransform)
        {
            GameObject holder = new GameObject("OverheadHpBar");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(0f, EnforcerHpBarHeight, 0f);
            barRoot = holder.transform;

            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "HpBack";
            RemoveCollider(back);
            back.transform.SetParent(holder.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            back.transform.localScale = new Vector3(EnforcerHpBarWidth + 0.06f, EnforcerHpBarThick + 0.05f, 1f);
            Renderer backRenderer = back.GetComponent<Renderer>();
            if (backRenderer != null && _hpBackMat != null) backRenderer.sharedMaterial = _hpBackMat;

            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "HpFill";
            RemoveCollider(fill);
            fill.transform.SetParent(holder.transform, false);
            fill.transform.localPosition = Vector3.zero;
            fill.transform.localScale = new Vector3(EnforcerHpBarWidth, EnforcerHpBarThick, 1f);
            Renderer fillRenderer = fill.GetComponent<Renderer>();
            if (fillRenderer != null && _hpFillMat != null) fillRenderer.sharedMaterial = _hpFillMat;

            fillTransform = fill.transform;
        }

        // ------------------------------------------------------------------ Player Melee Combat

        private void HandlePlayerMeleeInput(Transform player)
        {
            if (_playerAttackTimer > 0f) return;

            bool attackPressed = false;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                attackPressed = true;
            }
            Keyboard kb = Keyboard.current;
            if (!attackPressed && kb != null && kb.fKey.wasPressedThisFrame)
            {
                attackPressed = true;
            }

            if (!attackPressed) return;

            _playerAttackTimer = PlayerMeleeCooldown;
            PerformPlayerMeleeStrike(player);
        }

        private void PerformPlayerMeleeStrike(Transform player)
        {
            Camera cam = Camera.main;
            Vector3 origin = player.position;
            Vector3 forward = cam != null ? cam.transform.forward : player.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            EnforcerAgent bestTarget = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _enforcers.Count; i++)
            {
                EnforcerAgent e = _enforcers[i];
                if (e == null || e.root == null || e.hp <= 0f) continue;

                Vector3 delta = e.root.transform.position - origin;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > PlayerMeleeRange) continue;

                Vector3 dir = dist > 0.001f ? delta / dist : forward;
                float dot = Vector3.Dot(forward, dir);

                // Allow generous arc in front, or any angle if point-blank
                if (dot < PlayerMeleeArcCos && dist > PointBlankRange) continue;

                float score = dist - dot * 1.15f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = e;
                }
            }

            if (bestTarget == null)
            {
                // Subtle whiff punch feedback so the swing still feels responsive
                CombatAndActionJuice.TriggerScreenPunch(0.18f, new Color(1f, 0.9f, 0.7f, 0.35f));
                return;
            }

            Vector3 knockDir = bestTarget.root.transform.position - origin;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.001f) knockDir = forward;
            knockDir.Normalize();

            ApplyDamageToEnforcer(bestTarget, PlayerMeleeDamage, knockDir, DamagePopupGold, true);
        }

        private bool DamageNearestEnforcerInternal(Vector3 origin, float maxRange, float damage, Color popupColor)
        {
            EnforcerAgent nearest = null;
            float bestDistSq = maxRange * maxRange;

            for (int i = 0; i < _enforcers.Count; i++)
            {
                EnforcerAgent e = _enforcers[i];
                if (e == null || e.root == null || e.hp <= 0f) continue;

                Vector3 delta = e.root.transform.position - origin;
                delta.y = 0f;
                float distSq = delta.sqrMagnitude;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    nearest = e;
                }
            }

            if (nearest == null) return false;

            Vector3 knockDir = nearest.root.transform.position - origin;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.001f) knockDir = Vector3.forward;
            knockDir.Normalize();

            ApplyDamageToEnforcer(nearest, damage, knockDir, popupColor, false);
            return true;
        }

        private void ApplyDamageToEnforcer(
            EnforcerAgent target,
            float damage,
            Vector3 knockDir,
            Color popupColor,
            bool triggerCameraPunch)
        {
            if (target == null || target.root == null) return;

            target.hp = Mathf.Max(0f, target.hp - damage);
            target.knockbackVelocity = knockDir * 7.8f;

            Vector3 hitPos = target.root.transform.position + Vector3.up * 1.45f;
            string dmgText = "-" + Mathf.RoundToInt(damage).ToString(CultureInfo.InvariantCulture) + "!";
            CombatAndActionJuice.PopFloatingText(hitPos, dmgText, popupColor);
            CombatAndActionJuice.SpawnSparkBurst(hitPos, SparkNeonAmber, 16);

            UpdateEnforcerHpBarVisual(target);

            if (target.hp <= 0f)
            {
                if (triggerCameraPunch)
                {
                    CombatAndActionJuice.TriggerScreenPunch(0.82f, SparkNeonAmber);
                }
                CombatAndActionJuice.PopFloatingText(hitPos + Vector3.up * 0.35f, "KO!", KoPopupCyan);
                CombatAndActionJuice.SpawnSparkBurst(hitPos, AccentEmerald, 22);

                Destroy(target.root);
                target.root = null;
                _enforcers.Remove(target);

                bool allCleared = _trackedWar != null && TurfWarRules.RecordEnemyDefeated(_trackedWar);
                if (allCleared || _enforcers.Count == 0)
                {
                    HandleWarVictory();
                }
            }
            else if (triggerCameraPunch)
            {
                CombatAndActionJuice.TriggerScreenPunch(0.52f, SparkNeonAmber);
            }
        }

        // ------------------------------------------------------------------ Enforcer AI

        private void UpdateEnforcers(Transform player, float dt)
        {
            Vector3 playerPos = player.position;
            Camera cam = Camera.main;
            TurfWarTier tier = _trackedWar != null
                ? TurfWarRules.TierForTension(_trackedWar.tension)
                : TurfWarTier.Skirmish;
            float enforcerDamage = 9f + (int)tier * 2f;

            for (int i = _enforcers.Count - 1; i >= 0; i--)
            {
                EnforcerAgent e = _enforcers[i];
                if (e == null || e.root == null)
                {
                    _enforcers.RemoveAt(i);
                    continue;
                }

                Transform tf = e.root.transform;
                Vector3 pos = tf.position;

                // Apply decaying knockback first
                if (e.knockbackVelocity.sqrMagnitude > 0.04f)
                {
                    pos += e.knockbackVelocity * dt;
                    e.knockbackVelocity = Vector3.Lerp(e.knockbackVelocity, Vector3.zero, Mathf.Clamp01(dt * 9.5f));
                }

                Vector3 toPlayer = playerPos - pos;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                Vector3 dirToPlayer = dist > 0.001f ? toPlayer / dist : tf.forward;

                // Face player
                if (dirToPlayer.sqrMagnitude > 0.001f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(dirToPlayer, Vector3.up);
                    tf.rotation = Quaternion.Slerp(tf.rotation, desiredRot, Mathf.Clamp01(dt * 8.5f));
                }

                // Move toward player when outside melee range
                float walkSpeed = 0f;
                if (dist > EnforcerAttackRange)
                {
                    Vector3 sep = ComputeSeparation(e, pos);
                    Vector3 moveDir = dirToPlayer + sep * 0.75f;
                    moveDir.y = 0f;
                    if (moveDir.sqrMagnitude > 0.001f)
                    {
                        moveDir.Normalize();
                        pos += moveDir * (e.moveSpeed * dt);
                        walkSpeed = e.moveSpeed;
                    }
                }
                else
                {
                    // In melee range: wind up and swing
                    e.attackCooldown -= dt;
                    if (e.attackCooldown <= 0f)
                    {
                        e.attackCooldown = e.attackInterval;
                        e.swingTimer = 0.24f;
                        ApplyDamageToPlayer(playerPos, enforcerDamage);
                        if (_trackedWar == null) return; // Defeat resolved & despawned
                    }
                }

                // Brief visual lunge during swing
                if (e.swingTimer > 0f)
                {
                    e.swingTimer = Mathf.Max(0f, e.swingTimer - dt);
                    float lunge = Mathf.Sin((e.swingTimer / 0.24f) * Mathf.PI) * 1.4f;
                    pos += dirToPlayer * (lunge * dt);
                }

                // Keep grounded cleanly
                pos.y = ResolveGroundHeight(pos, e.groundY);
                e.groundY = pos.y;
                tf.position = pos;

                if (e.animator != null)
                {
                    e.animator.ExternalWalkSpeed = walkSpeed;
                }

                // Billboard overhead HP bar toward camera
                if (e.hpBarRoot != null && cam != null)
                {
                    Vector3 toCam = cam.transform.position - e.hpBarRoot.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                    {
                        e.hpBarRoot.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                    }
                }
            }
        }

        private Vector3 ComputeSeparation(EnforcerAgent self, Vector3 selfPos)
        {
            Vector3 push = Vector3.zero;
            float minDistSq = EnforcerSeparationDist * EnforcerSeparationDist;

            for (int i = 0; i < _enforcers.Count; i++)
            {
                EnforcerAgent other = _enforcers[i];
                if (other == null || other == self || other.root == null) continue;

                Vector3 diff = selfPos - other.root.transform.position;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq > 0.0001f && dSq < minDistSq)
                {
                    float d = Mathf.Sqrt(dSq);
                    push += (diff / d) * ((EnforcerSeparationDist - d) / EnforcerSeparationDist);
                }
            }

            return push;
        }

        private void ApplyDamageToPlayer(Vector3 playerPos, float damage)
        {
            if (_trackedWar == null || !_trackedWar.warActive) return;

            _playerHp = Mathf.Max(0f, _playerHp - damage);
            _playerHurtFlashTimer = 0.28f;

            CombatAndActionJuice.TriggerScreenPunch(0.55f, SparkNeonCrimson);
            CombatAndActionJuice.PopFloatingText(
                playerPos + Vector3.up * 1.75f,
                "-" + Mathf.RoundToInt(damage).ToString(CultureInfo.InvariantCulture) + " HP",
                SparkNeonCrimson);
            CombatAndActionJuice.SpawnSparkBurst(playerPos + Vector3.up * 1.25f, SparkNeonCrimson, 10);

            if (_playerHp <= 0f)
            {
                HandleWarDefeat();
            }
        }

        // ------------------------------------------------------------------ Victory & Defeat

        private void HandleWarVictory()
        {
            TurfDistrictStatus war = _trackedWar;
            if (war == null) return;

            string districtName = string.IsNullOrEmpty(war.districtName) ? "District" : war.districtName;
            GameManager gm = GameManager.Instance;
            int playerRespect = gm != null && gm.State != null && gm.State.player != null
                ? gm.State.player.respect
                : 0;

            var reward = TurfWarRules.ResolveVictory(war, playerRespect);

            if (gm != null)
            {
                if (reward.cashReward > 0) gm.AddDirtyCash(reward.cashReward);
                if (reward.respectReward > 0) gm.AddRespect(reward.respectReward);
                if (reward.xpReward > 0) gm.AddXp(reward.xpReward);
            }

            DespawnAllEnforcers();
            _trackedWar = null;
            _playerHp = MaxPlayerHp;

            string subline = districtName + " is yours!  +$"
                + reward.cashReward.ToString("N0", CultureInfo.InvariantCulture)
                + "  ·  +" + reward.respectReward.ToString(CultureInfo.InvariantCulture) + " Respect"
                + "  ·  +" + reward.xpReward.ToString(CultureInfo.InvariantCulture) + " XP";

            InvokeHighStakesBanner("DISTRICT CAPTURED!", districtName.ToUpperInvariant(), subline, AccentEmerald);

            Transform player = ResolvePlayerTransform();
            if (player != null)
            {
                Vector3 fxPos = player.position + Vector3.up * 1.9f;
                CombatAndActionJuice.PopFloatingText(fxPos, "DISTRICT CAPTURED!", AccentEmerald);
                CombatAndActionJuice.SpawnSparkBurst(fxPos, AccentEmerald, 28);
                CombatAndActionJuice.TriggerScreenPunch(0.65f, AccentEmerald);
            }
        }

        private void HandleWarDefeat()
        {
            TurfDistrictStatus war = _trackedWar;
            if (war == null) return;

            string districtName = string.IsNullOrEmpty(war.districtName) ? "District" : war.districtName;
            string cityId = war.cityId;
            string rivalId = !string.IsNullOrEmpty(war.challengerId) ? war.challengerId : war.ownerId;
            string rivalName = !string.IsNullOrEmpty(war.challengerName) ? war.challengerName : war.ownerName;

            var penalty = TurfWarRules.ResolveDefeat(war, rivalId, rivalName);
            int halfWager = Mathf.Max(1, penalty.cashLost / 2);

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.AddDirtyCash(-halfWager);
                if (penalty.heatAdded > 0)
                {
                    string targetCity = !string.IsNullOrEmpty(cityId)
                        ? cityId
                        : (gm.State != null && gm.State.player != null ? gm.State.player.currentCityId : "ashford");
                    gm.AddHeat(targetCity, penalty.heatAdded);
                }
            }

            DespawnAllEnforcers();
            _trackedWar = null;
            _playerHp = MaxPlayerHp;

            string subline = districtName + "  ·  -$"
                + halfWager.ToString("N0", CultureInfo.InvariantCulture)
                + " wager  ·  +" + penalty.heatAdded.ToString(CultureInfo.InvariantCulture) + " Heat";

            InvokeHighStakesBanner("TURF WAR DEFEAT", "TURF LOST — Rival held the block!", subline, AccentCrimson);

            Transform player = ResolvePlayerTransform();
            if (player != null)
            {
                CombatAndActionJuice.PopFloatingText(
                    player.position + Vector3.up * 2.0f,
                    "TURF LOST — Rival held the block!",
                    AccentCrimson);
                CombatAndActionJuice.TriggerScreenPunch(0.75f, AccentCrimson);
            }
        }

        // ------------------------------------------------------------------ Helpers

        private void UpdateEnforcerHpBarVisual(EnforcerAgent e)
        {
            if (e == null || e.hpFill == null) return;
            float pct = Mathf.Clamp01(e.maxHp > 0f ? e.hp / e.maxHp : 0f);
            float w = Mathf.Max(0.001f, EnforcerHpBarWidth * pct);
            e.hpFill.localScale = new Vector3(w, EnforcerHpBarThick, 1f);
            // Left-align bar as HP drains
            float xOffset = -(EnforcerHpBarWidth - w) * 0.5f;
            e.hpFill.localPosition = new Vector3(xOffset, 0f, 0f);
        }

        private void DespawnAllEnforcers()
        {
            for (int i = 0; i < _enforcers.Count; i++)
            {
                if (_enforcers[i] != null && _enforcers[i].root != null)
                {
                    Destroy(_enforcers[i].root);
                }
            }
            _enforcers.Clear();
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

        private static void ResolveRivalColors(TurfDistrictStatus war, out Color primary, out Color accent)
        {
            primary = DefaultCrimsonPrimary;
            accent = DefaultCrimsonAccent;

            if (war == null) return;

            string lookupId = !string.IsNullOrEmpty(war.challengerId) ? war.challengerId : war.ownerId;
            if (string.IsNullOrEmpty(lookupId)) return;

            StoryNpcProfile profile = StoryCharacterRegistry.Find(lookupId);
            if (profile == null) return;

            if (!string.IsNullOrEmpty(profile.factionColorHex)
                && ColorUtility.TryParseHtmlString(profile.factionColorHex, out Color parsedPrimary))
            {
                // Blend slightly toward crimson so rival enforcers always read as hostile combatants
                primary = Color.Lerp(parsedPrimary, DefaultCrimsonPrimary, 0.35f);
            }
            if (!string.IsNullOrEmpty(profile.accentColorHex)
                && ColorUtility.TryParseHtmlString(profile.accentColorHex, out Color parsedAccent))
            {
                accent = parsedAccent;
            }
        }

        private static float ResolveGroundHeight(Vector3 pos, float fallbackY)
        {
            Vector3 rayOrigin = new Vector3(pos.x, fallbackY + 4.5f, pos.z);
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // Ignore hitting the player or other characters
                if (hit.collider != null && hit.collider.GetComponentInParent<PlayerController>() == null)
                {
                    return hit.point.y;
                }
            }
            return fallbackY;
        }

        private Transform ResolvePlayerTransform()
        {
            if (_cachedPlayer != null && _cachedPlayer.gameObject.activeInHierarchy)
            {
                return _cachedPlayer;
            }

            if (Time.time < _nextPlayerLookupTime) return null;
            _nextPlayerLookupTime = Time.time + 0.75f;

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                _cachedPlayer = pc.transform;
                return _cachedPlayer;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                _cachedPlayer = cam.transform;
                return _cachedPlayer;
            }

            return null;
        }

        private void EnsureHpBarMaterials()
        {
            if (_hpBackMat != null && _hpFillMat != null) return;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Sprites/Default");

            if (unlit == null) return;

            if (_hpBackMat == null)
            {
                _hpBackMat = new Material(unlit);
                SetUnlitColor(_hpBackMat, new Color(0.08f, 0.05f, 0.07f, 0.92f));
            }
            if (_hpFillMat == null)
            {
                _hpFillMat = new Material(unlit);
                SetUnlitColor(_hpFillMat, new Color(0.93f, 0.17f, 0.22f, 1f));
            }
        }

        private static void SetUnlitColor(Material mat, Color col)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        }

        private static void RemoveCollider(GameObject go)
        {
            if (go == null) return;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        private void EnsureGuiAssets()
        {
            if (_uiWhiteTex == null)
            {
                _uiWhiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _uiWhiteTex.SetPixel(0, 0, Color.white);
                _uiWhiteTex.Apply();
            }

            if (_hpLabelStyle == null)
            {
                _hpLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    clipping = TextClipping.Clip
                };
                _hpLabelStyle.normal.textColor = Color.white;
            }
        }

        /// <summary>
        /// Invokes <c>Underlord.UI.HighStakesEventBannerUI.Show(string, string, string, Color)</c>
        /// via reflection so <c>UL.Gameplay</c> stays decoupled from <c>UL.UI</c>.
        /// </summary>
        private static void InvokeHighStakesBanner(string kicker, string headline, string subline, Color accentColor)
        {
            try
            {
                if (!_bannerMethodSearched)
                {
                    _bannerMethodSearched = true;
                    Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < assemblies.Length; i++)
                    {
                        Type bannerType = assemblies[i].GetType("Underlord.UI.HighStakesEventBannerUI", false);
                        if (bannerType == null) continue;

                        _cachedBannerShowMethod = bannerType.GetMethod(
                            "Show",
                            BindingFlags.Public | BindingFlags.Static,
                            null,
                            new[] { typeof(string), typeof(string), typeof(string), typeof(Color) },
                            null);
                        if (_cachedBannerShowMethod != null) break;
                    }
                }

                if (_cachedBannerShowMethod != null)
                {
                    _cachedBannerShowMethod.Invoke(null, new object[] { kicker, headline, subline, accentColor });
                }
            }
            catch
            {
                // Banner UI is optional presentation; never break combat resolution.
            }
        }
    }
}
