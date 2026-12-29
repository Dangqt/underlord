using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Interactive NPC Pickpocket, Mugging/Robbery &amp; Street Brawl system (self-bootstrapped on City_* scenes):
    ///   1. Approach any nearby NPC (NpcBrain within 2.5 m):
    ///      - [P] Pickpocket: 3-stage timing-bar minigame (3/3 = clean $18..$55 steal; miss = brawl).
    ///      - [G] Rob / Mug: stick them up! Based on Respect, they either cave in and hand over
    ///        $35..$90 dirty cash (fleeing, +Heat/suspicion) or refuse and fight you in a brawl.
    ///   2. Street Brawl: fight back with [Left Click] or [F] (melee punch + knockback).
    ///   3. Knock-Out: dropping the NPC to 0 HP knocks them flat for 25 s -> press [E] to loot $30..$75.
    /// </summary>
    public sealed class NpcPickpocketAndBrawl : MonoBehaviour
    {
        private sealed class NpcCombatState
        {
            public NpcBrain brain;
            public string displayName;
            public float hp = 100f;
            public bool hostile;
            public bool knockedOut;
            public bool looted;
            public float knockoutTimer;
            public float pickpocketCooldown;
            public float attackCooldown;
            public float hitFlashTimer;
            public Quaternion savedLocalRot;
            public bool hasSavedRot;
            public Transform visualChild;
            public int cashCarry;
        }

        private const float InteractRange = 2.5f;
        private const float PunchRange = 2.5f;
        private const float PunchDamage = 35f;
        private const float PunchCooldownSec = 0.45f;
        private const float NpcAttackRange = 1.85f;
        private const float NpcAttackDamage = 18f;
        private const float NpcAttackCooldownSec = 1.15f;
        private const float KnockoutDurationSec = 25f;
        private const int PickpocketRounds = 3;

        public static NpcPickpocketAndBrawl Instance { get; private set; }

        private readonly Dictionary<NpcBrain, NpcCombatState> _states = new Dictionary<NpcBrain, NpcCombatState>();
        private readonly List<NpcBrain> _cleanupList = new List<NpcBrain>();
        private NpcBrain[] _cachedBrains = new NpcBrain[0];
        private float _nextBrainScanTime;

        // Player brawl state
        private float _playerHp = 100f;
        private float _playerPunchCooldown;
        private float _playerHitFlash;
        private float _playerPunchFlash;

        // Pickpocket minigame state
        private bool _minigameActive;
        private NpcCombatState _targetState;
        private int _roundIndex;
        private float _cursor01;
        private float _cursorDir = 1f;
        private float _zoneCenter01 = 0.5f;
        private float _zoneHalfWidth = 0.14f;
        private float _cursorSpeed = 1.15f;

        // Hover & toast
        private NpcCombatState _nearbyNpc;
        private string _toast = "";
        private float _toastTimer;
        private Color _toastColor = new Color(1f, 0.85f, 0.45f, 1f);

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
            string name = SceneManager.GetActiveScene().name ?? "";
            if (!name.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("NpcPickpocketAndBrawl");
            go.AddComponent<NpcPickpocketAndBrawl>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;

            if (_toastTimer > 0f)
            {
                _toastTimer -= udt;
                if (_toastTimer <= 0f) _toast = "";
            }
            if (_playerPunchCooldown > 0f) _playerPunchCooldown -= dt;
            if (_playerHitFlash > 0f) _playerHitFlash -= udt;
            if (_playerPunchFlash > 0f) _playerPunchFlash -= udt;

            // Passive player HP regen out of combat.
            if (!AnyHostileActive() && _playerHp < 100f)
                _playerHp = Mathf.Min(100f, _playerHp + 8f * dt);

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                _minigameActive = false;
                _nearbyNpc = null;
                return;
            }

            if (Time.time >= _nextBrainScanTime)
            {
                _nextBrainScanTime = Time.time + 0.75f;
                _cachedBrains = FindObjectsByType<NpcBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }

            Transform player = NpcPlayerProbe.Player;
            UpdateAllNpcStates(dt, player, gm);

#if ENABLE_LEGACY_INPUT_MANAGER
            if (_minigameActive)
            {
                UpdatePickpocketMinigame(udt, gm);
                return;
            }

            bool uiBlocked = MinigameDirector.IsActive
                || (Underlord.UI.UIScreenStackCore.Shared != null && Underlord.UI.UIScreenStackCore.Shared.CurrentLayer >= Underlord.UI.UILayer.LiveOverlay)
                || (PropertyGridController.Instance != null && PropertyGridController.Instance.IsBuildMode);
            if (uiBlocked)
            {
                _nearbyNpc = null;
                return;
            }

            _nearbyNpc = FindBestNearbyNpc(player);

            // Loot a knocked-out NPC with [E] or [P].
            if (_nearbyNpc != null && _nearbyNpc.knockedOut && !_nearbyNpc.looted)
            {
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.P))
                {
                    LootKnockedOut(_nearbyNpc, gm);
                    return;
                }
            }
            // [P] Rob / Mug, [G] Stealth Pickpocket minigame on any standing, non-hostile NPC.
            else if (_nearbyNpc != null && !_nearbyNpc.knockedOut && !_nearbyNpc.hostile)
            {
                if (Input.GetKeyDown(KeyCode.P))
                {
                    if (_nearbyNpc.pickpocketCooldown > 0f)
                    {
                        ShowToast(_nearbyNpc.displayName + " has nothing left to rob (" + Mathf.CeilToInt(_nearbyNpc.pickpocketCooldown) + "s)", 2f, new Color(1f, 0.78f, 0.42f, 1f));
                    }
                    else
                    {
                        AttemptRobbery(_nearbyNpc, player, gm);
                    }
                    return;
                }
                if (Input.GetKeyDown(KeyCode.G))
                {
                    if (_nearbyNpc.pickpocketCooldown > 0f)
                    {
                        ShowToast(_nearbyNpc.displayName + " is watching their pockets (" + Mathf.CeilToInt(_nearbyNpc.pickpocketCooldown) + "s)", 2f, new Color(1f, 0.78f, 0.42f, 1f));
                    }
                    else
                    {
                        StartPickpocket(_nearbyNpc);
                    }
                    return;
                }
            }

            // Fight back with [Left Click] or [F] when any NPC is hostile (or shove-punch a nearby hostile NPC).
            if (AnyHostileActive() && _playerPunchCooldown <= 0f)
            {
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.F))
                {
                    PerformPlayerPunch(player);
                }
            }
#endif
        }

        // ------------------------------------------------------------------ Pickpocket Minigame

        private void StartPickpocket(NpcCombatState st)
        {
            _minigameActive = true;
            _targetState = st;
            _roundIndex = 0;
            SetupRound(0);
        }

        private void SetupRound(int round)
        {
            _cursor01 = 0.05f;
            _cursorDir = 1f;
            _zoneCenter01 = UnityEngine.Random.Range(0.28f, 0.72f);
            _zoneHalfWidth = Mathf.Max(0.085f, 0.145f - round * 0.022f);
            _cursorSpeed = 1.05f + round * 0.35f;
        }

        private void UpdatePickpocketMinigame(float udt, GameManager gm)
        {
            if (_targetState == null || _targetState.brain == null || !_targetState.brain.isActiveAndEnabled)
            {
                _minigameActive = false;
                return;
            }

            _cursor01 += _cursorDir * _cursorSpeed * udt;
            if (_cursor01 >= 1f) { _cursor01 = 1f; _cursorDir = -1f; }
            else if (_cursor01 <= 0f) { _cursor01 = 0f; _cursorDir = 1f; }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _minigameActive = false;
                ShowToast("Backed off from pickpocketing.", 1.5f, new Color(0.85f, 0.82f, 0.76f, 1f));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E))
            {
                bool hit = Mathf.Abs(_cursor01 - _zoneCenter01) <= _zoneHalfWidth;
                if (hit)
                {
                    _roundIndex++;
                    if (_roundIndex >= PickpocketRounds)
                    {
                        _minigameActive = false;
                        int loot = Mathf.Clamp(_targetState.cashCarry, 18, 55);
                        gm.AddDirtyCash(loot);
                        gm.AddXp(2);
                        gm.ReportSuspicion(2);
                        _targetState.pickpocketCooldown = 45f;
                        _targetState.cashCarry = UnityEngine.Random.Range(22, 58);
                        ShowToast("Clean pickpocket! Stole $" + loot + " dirty cash from " + _targetState.displayName + "!", 3.2f, new Color(0.45f, 0.96f, 0.58f, 1f));
                    }
                    else
                    {
                        SetupRound(_roundIndex);
                    }
                }
                else
                {
                    // Caught! Start brawl!
                    _minigameActive = false;
                    MakeHostile(_targetState, gm);
                }
            }
#endif
        }

        // ------------------------------------------------------------------ Robbery / Mugging

        private void AttemptRobbery(NpcCombatState st, Transform player, GameManager gm)
        {
            if (st == null || st.brain == null || gm == null || gm.State == null || gm.State.player == null) return;

            int respect = gm.State.player.respect;
            float caveChance = Mathf.Clamp(0.55f + respect * 0.005f, 0.55f, 0.82f);
            bool caved = UnityEngine.Random.value <= caveChance;

            gm.ReportSuspicion(5);
            string cityId = gm.State.player.currentCityId ?? "";
            if (!string.IsNullOrEmpty(cityId)) gm.AddHeat(cityId, 5);

            if (caved)
            {
                int loot = Mathf.Clamp(st.cashCarry + UnityEngine.Random.Range(15, 38), 35, 90);
                gm.AddDirtyCash(loot);
                gm.AddXp(3);
                st.pickpocketCooldown = 60f;
                st.cashCarry = UnityEngine.Random.Range(24, 56);

                // Make the mugged NPC flee away from the player on the NavMesh.
                NavMeshAgent a = st.brain.Agent;
                if (a != null && a.enabled && a.isOnNavMesh && player != null)
                {
                    Vector3 away = st.brain.transform.position - player.position;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                    Vector3 fleeTarget = st.brain.transform.position + away.normalized * 16f;
                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(fleeTarget, out hit, 6f, NavMesh.AllAreas))
                    {
                        a.speed = 3.8f;
                        a.isStopped = false;
                        a.SetDestination(hit.position);
                    }
                }
                ShowToast("Robbed " + st.displayName + "! \"Take it, don't hurt me!\" (+$" + loot + " dirty cash)", 3.5f, new Color(0.45f, 0.96f, 0.58f, 1f));
            }
            else
            {
                ShowToast(st.displayName + " refused to hand it over! \"Try it, pal!\" — Fight with [LMB / F]!", 3.2f, new Color(1f, 0.42f, 0.36f, 1f));
                MakeHostile(st, gm);
            }
        }

        // ------------------------------------------------------------------ Street Brawl & Knock-Out

        private void MakeHostile(NpcCombatState st, GameManager gm)
        {
            if (st == null || st.brain == null) return;
            st.hostile = true;
            st.knockedOut = false;
            st.looted = false;
            st.hp = 100f;
            st.attackCooldown = 0.6f;
            if (gm != null)
            {
                gm.ReportSuspicion(4);
                string cityId = gm.State != null && gm.State.player != null ? gm.State.player.currentCityId : "";
                if (!string.IsNullOrEmpty(cityId)) gm.AddHeat(cityId, 3);
            }
            ShowToast(st.displayName + " caught you! \"HEY! HANDS OFF!\" — Fight back with [LMB] or [F]!", 3.5f, new Color(1f, 0.42f, 0.36f, 1f));
        }

        private void PerformPlayerPunch(Transform player)
        {
            _playerPunchCooldown = PunchCooldownSec;
            _playerPunchFlash = 0.16f;
            if (player == null) return;

            NpcCombatState best = null;
            float bestDist = PunchRange;
            foreach (KeyValuePair<NpcBrain, NpcCombatState> kv in _states)
            {
                NpcCombatState st = kv.Value;
                if (st == null || st.brain == null || !st.hostile || st.knockedOut) continue;
                Vector3 to = st.brain.transform.position - player.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = st;
                }
            }

            if (best == null) return;

            best.hp -= PunchDamage;
            best.hitFlashTimer = 0.2f;

            // Knockback shove on NavMesh
            NavMeshAgent agent = best.brain.Agent;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                Vector3 away = best.brain.transform.position - player.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f) agent.Move(away.normalized * 0.65f);
            }

            if (best.hp <= 0f)
            {
                KnockOutNpc(best);
            }
            else
            {
                ShowToast("Hit " + best.displayName + "! (" + Mathf.CeilToInt(best.hp) + " HP left)", 1.2f, new Color(1f, 0.86f, 0.45f, 1f));
            }
        }

        private void KnockOutNpc(NpcCombatState st)
        {
            st.hp = 0f;
            st.hostile = false;
            st.knockedOut = true;
            st.looted = false;
            st.knockoutTimer = KnockoutDurationSec;

            NavMeshAgent agent = st.brain.Agent;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            // Tip visual child flat onto the ground so the knock-out reads immediately.
            Transform vis = ResolveVisualChild(st);
            if (vis != null)
            {
                if (!st.hasSavedRot) { st.savedLocalRot = vis.localRotation; st.hasSavedRot = true; }
                vis.localRotation = st.savedLocalRot * Quaternion.Euler(85f, 0f, 0f);
            }

            ShowToast("KNOCKED OUT " + st.displayName + "! Press [E] to loot their pockets!", 3.5f, new Color(0.45f, 0.96f, 0.58f, 1f));
        }

        private void WakeUpNpc(NpcCombatState st)
        {
            st.knockedOut = false;
            st.hostile = false;
            st.hp = 100f;
            st.pickpocketCooldown = 30f;

            Transform vis = ResolveVisualChild(st);
            if (vis != null && st.hasSavedRot)
                vis.localRotation = st.savedLocalRot;

            NavMeshAgent agent = st.brain != null ? st.brain.Agent : null;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.isStopped = false;
        }

        private void LootKnockedOut(NpcCombatState st, GameManager gm)
        {
            st.looted = true;
            int loot = Mathf.Clamp(st.cashCarry + 18, 30, 75);
            gm.AddDirtyCash(loot);
            gm.AddXp(3);
            st.cashCarry = UnityEngine.Random.Range(24, 58);
            ShowToast("Looted $" + loot + " dirty cash from knocked-out " + st.displayName + "!", 3.2f, new Color(0.45f, 0.96f, 0.58f, 1f));
        }

        private void UpdateAllNpcStates(float dt, Transform player, GameManager gm)
        {
            _cleanupList.Clear();
            foreach (KeyValuePair<NpcBrain, NpcCombatState> kv in _states)
            {
                if (kv.Key == null || !kv.Key.isActiveAndEnabled)
                {
                    _cleanupList.Add(kv.Key);
                    continue;
                }
                NpcCombatState st = kv.Value;
                if (st.pickpocketCooldown > 0f) st.pickpocketCooldown -= dt;
                if (st.hitFlashTimer > 0f) st.hitFlashTimer -= dt;

                if (st.knockedOut)
                {
                    NavMeshAgent a = st.brain.Agent;
                    if (a != null && a.enabled && a.isOnNavMesh) a.isStopped = true;
                    st.knockoutTimer -= dt;
                    if (st.knockoutTimer <= 0f) WakeUpNpc(st);
                    continue;
                }

                if (st.hostile && player != null)
                {
                    Vector3 diff = player.position - st.brain.transform.position;
                    diff.y = 0f;
                    float dist = diff.magnitude;

                    // Player outran the angry NPC (> 22 m) -> they give up chase.
                    if (dist > 22f)
                    {
                        st.hostile = false;
                        st.pickpocketCooldown = 20f;
                        ShowToast("Escaped " + st.displayName + "!", 2f, new Color(0.85f, 0.88f, 0.95f, 1f));
                        continue;
                    }

                    NavMeshAgent a = st.brain.Agent;
                    if (a != null && a.enabled && a.isOnNavMesh)
                    {
                        a.speed = 3.5f;
                        a.isStopped = dist <= 1.35f;
                        if (dist > 1.35f) a.SetDestination(player.position);
                    }

                    if (st.attackCooldown > 0f) st.attackCooldown -= dt;
                    if (dist <= NpcAttackRange && st.attackCooldown <= 0f)
                    {
                        st.attackCooldown = NpcAttackCooldownSec;
                        _playerHp -= NpcAttackDamage;
                        _playerHitFlash = 0.25f;
                        if (_playerHp <= 0f)
                        {
                            _playerHp = 100f;
                            st.hostile = false;
                            st.pickpocketCooldown = 25f;
                            int lost = Mathf.Min(20, gm.State.player.dirtyCash);
                            if (lost > 0) gm.TrySpend(lost);
                            ShowToast(st.displayName + " knocked you back! Lost $" + lost + ".", 3.2f, new Color(1f, 0.35f, 0.32f, 1f));
                        }
                    }
                }
            }
            for (int i = 0; i < _cleanupList.Count; i++) _states.Remove(_cleanupList[i]);
        }

        private NpcCombatState FindBestNearbyNpc(Transform player)
        {
            if (player == null || _cachedBrains == null) return null;
            NpcBrain best = null;
            float bestDist = InteractRange;
            for (int i = 0; i < _cachedBrains.Length; i++)
            {
                NpcBrain b = _cachedBrains[i];
                if (b == null || !b.isActiveAndEnabled) continue;
                Vector3 diff = b.transform.position - player.position;
                diff.y = 0f;
                float d = diff.magnitude;
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = b;
                }
            }
            return best != null ? GetOrCreateState(best) : null;
        }

        private NpcCombatState GetOrCreateState(NpcBrain brain)
        {
            NpcCombatState st;
            if (_states.TryGetValue(brain, out st)) return st;
            string cleanName = brain.gameObject.name ?? "Local";
            cleanName = cleanName.Replace("Customer_", "").Replace("Cop_", "Officer ").Replace("_", " ");
            if (cleanName.Length > 22) cleanName = cleanName.Substring(0, 22);
            st = new NpcCombatState
            {
                brain = brain,
                displayName = cleanName,
                cashCarry = UnityEngine.Random.Range(22, 56)
            };
            _states[brain] = st;
            return st;
        }

        private static Transform ResolveVisualChild(NpcCombatState st)
        {
            if (st.visualChild != null) return st.visualChild;
            if (st.brain != null && st.brain.transform.childCount > 0)
                st.visualChild = st.brain.transform.GetChild(0);
            return st.visualChild;
        }

        private bool AnyHostileActive()
        {
            foreach (KeyValuePair<NpcBrain, NpcCombatState> kv in _states)
            {
                if (kv.Value != null && kv.Value.hostile && !kv.Value.knockedOut) return true;
            }
            return false;
        }

        private NpcCombatState FirstHostile()
        {
            foreach (KeyValuePair<NpcBrain, NpcCombatState> kv in _states)
            {
                if (kv.Value != null && kv.Value.hostile && !kv.Value.knockedOut) return kv.Value;
            }
            return null;
        }

        private void ShowToast(string msg, float seconds, Color color)
        {
            _toast = msg ?? "";
            _toastTimer = seconds;
            _toastColor = color;
        }

        // ------------------------------------------------------------------ HUD / Minigame UI

        private void OnGUI()
        {
            // Red hit flash on player taking a punch
            if (_playerHitFlash > 0f)
            {
                GUI.color = new Color(0.85f, 0.12f, 0.10f, Mathf.Clamp01(_playerHitFlash * 1.6f));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // Pickpocket Timing Minigame overlay
            if (_minigameActive && _targetState != null)
            {
                float boxW = 480f;
                float boxH = 136f;
                float bx = (Screen.width - boxW) * 0.5f;
                float by = (Screen.height - boxH) * 0.5f;

                GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.94f);
                GUI.Box(new Rect(bx, by, boxW, boxH), "");

                GUI.color = new Color(1f, 0.84f, 0.45f, 1f);
                GUI.Label(new Rect(bx + 18f, by + 12f, boxW - 36f, 24f),
                    "PICKPOCKET · " + _targetState.displayName + "   (Dip " + (_roundIndex + 1) + " / " + PickpocketRounds + ")");

                // Bar track
                float barX = bx + 24f;
                float barY = by + 50f;
                float barW = boxW - 48f;
                float barH = 30f;

                GUI.color = new Color(0.18f, 0.15f, 0.13f, 1f);
                GUI.DrawTexture(new Rect(barX, barY, barW, barH), Texture2D.whiteTexture);

                // Green sweet spot
                float zStart = Mathf.Clamp01(_zoneCenter01 - _zoneHalfWidth);
                float zEnd = Mathf.Clamp01(_zoneCenter01 + _zoneHalfWidth);
                GUI.color = new Color(0.22f, 0.82f, 0.42f, 0.92f);
                GUI.DrawTexture(new Rect(barX + zStart * barW, barY + 2f, (zEnd - zStart) * barW, barH - 4f), Texture2D.whiteTexture);

                // Moving cursor
                float cx = barX + _cursor01 * barW - 4f;
                GUI.color = new Color(1f, 0.92f, 0.55f, 1f);
                GUI.DrawTexture(new Rect(cx, barY - 4f, 8f, barH + 8f), Texture2D.whiteTexture);

                GUI.color = new Color(0.88f, 0.84f, 0.78f, 1f);
                GUI.Label(new Rect(bx + 18f, by + 94f, boxW - 36f, 24f),
                    "Press [Space] / [Left Click] inside the GREEN zone!   ·   [Esc] Cancel");
                GUI.color = Color.white;
                return;
            }

            // Active Street Brawl HUD (Player HP + Hostile NPC HP)
            NpcCombatState hostile = FirstHostile();
            if (hostile != null)
            {
                float w = 440f;
                float x = (Screen.width - w) * 0.5f;
                float y = 26f;
                GUI.color = new Color(0.10f, 0.06f, 0.06f, 0.92f);
                GUI.Box(new Rect(x, y, w, 74f), "");
                GUI.color = new Color(1f, 0.42f, 0.36f, 1f);
                GUI.Label(new Rect(x + 14f, y + 8f, w - 28f, 22f),
                    "STREET BRAWL · " + hostile.displayName + " HP: " + Mathf.CeilToInt(hostile.hp) + " / 100");
                GUI.color = new Color(0.55f, 0.92f, 0.62f, 1f);
                GUI.Label(new Rect(x + 14f, y + 30f, w - 28f, 22f),
                    "Your HP: " + Mathf.CeilToInt(_playerHp) + " / 100   ·   [LMB / F] Punch   ·   Run 22m to escape");
                GUI.color = Color.white;
            }
            // Nearby Pickpocket / Loot prompt
            else if (_nearbyNpc != null)
            {
                string prompt = "";
                if (_nearbyNpc.knockedOut && !_nearbyNpc.looted)
                    prompt = "[E] Loot Knocked-Out " + _nearbyNpc.displayName;
                else if (!_nearbyNpc.knockedOut && !_nearbyNpc.hostile)
                    prompt = _nearbyNpc.pickpocketCooldown > 0f
                        ? _nearbyNpc.displayName + " is alert (" + Mathf.CeilToInt(_nearbyNpc.pickpocketCooldown) + "s)"
                        : "[E] Talk   ·   [P] Rob " + _nearbyNpc.displayName + "   ·   [G] Pickpocket";

                if (prompt.Length > 0)
                {
                    float w = 510f;
                    float x = (Screen.width - w) * 0.5f;
                    float y = Screen.height - 178f;
                    GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.88f);
                    GUI.Box(new Rect(x, y, w, 34f), "");
                    GUI.color = new Color(1f, 0.86f, 0.48f, 1f);
                    GUI.Label(new Rect(x + 14f, y + 6f, w - 28f, 22f), prompt);
                    GUI.color = Color.white;
                }
            }

            // Status toast
            if (!string.IsNullOrEmpty(_toast))
            {
                float w = Mathf.Min(640f, Screen.width - 40f);
                float x = (Screen.width - w) * 0.5f;
                float y = Screen.height - 222f;
                GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.90f);
                GUI.Box(new Rect(x, y, w, 34f), "");
                GUI.color = _toastColor;
                GUI.Label(new Rect(x + 14f, y + 6f, w - 28f, 22f), _toast);
                GUI.color = Color.white;
            }
        }
    }
}
