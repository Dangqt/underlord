using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Spawns the corridor's 20 named story characters into their home cities across
    /// City_Ashford, City_B, and ProceduralCityBuilder's procedural cities at (0, 0, 400).
    /// Excludes whichever characterId the player chose for themselves, attaches Layer 8
    /// BoxColliders + StoryNpcInteractable, updates relation beacons live, and renders crisp
    /// world-space hover nameplates with [ALLY] / [RIVAL] / [AT WAR] badges within 10 m.
    /// </summary>
    public sealed class StoryNpcWorldSpawner : MonoBehaviour
    {
        private const int InteractableLayer = 8;
        private const float PollIntervalSeconds = 0.5f;
        private const float HoverVisibleRange = 10f;
        private static readonly Vector3 ProceduralOrigin = new Vector3(0f, 0f, 400f);

        private static readonly Color AllyColor = new Color(0.20f, 0.85f, 0.52f, 1f);
        private static readonly Color RivalColor = new Color(0.95f, 0.62f, 0.14f, 1f);
        private static readonly Color WarColor = new Color(0.94f, 0.24f, 0.24f, 1f);
        private static readonly Color NeutralBadgeBg = new Color(0.14f, 0.15f, 0.18f, 0.90f);

        private struct SpawnSlot
        {
            public Vector3 Position;
            public float Yaw;

            public SpawnSlot(float x, float y, float z, float yaw)
            {
                Position = new Vector3(x, y, z);
                Yaw = yaw;
            }
        }

        private sealed class SpawnedStoryNpc
        {
            public StoryNpcProfile Profile;
            public GameObject Root;
            public StoryNpcIdleAnimator Animator;
            public Color BaseAccent;
            public SocialStance CurrentStance;
        }

        // ASHFORD COMPACT LAYOUT v5 (2026-12-30, docs/team/ashford-compact-v5-lod-nav.md §A): Main St family asphalt is
        // z 26.5..33.5 with 1.5 m sidewalk bands z 25.0..26.5 (south) and z 33.5..35.0 (north); slots sit at the
        // sidewalk mid-lines z = 25.75 (south) / z = 34.25 (north) per spec §A:
        //   row_a   (-25, +3.0): Rusty Spur -19..5 x 5.0..25.0, Hardware 9..33 x 9.0..25.0, fronts z = 25.0 onto the
        //                        Main St south sidewalk (z 25.0..26.5). Slot 1 sits 3.15 m west of the Hardware door
        //                        opening (door x 19.75..22.25, centred 21.0) so the walk-in doorway stays clear; slot 0
        //                        sits at x -12 on the Spur frontage (Spur door centre x 2.2 after the -25/+3.0 delta).
        //   carwash (-7, +3.0):  55..83 x 11.0..25.0, front z = 25.0 onto the Main St south sidewalk.
        //   motel   (-23, -3.0): court -19..21 x 35.0..44.4, rooms -19..21 x 47.0..53.0, front z = 35.0 onto the
        //                        Main St north sidewalk (z 33.5..35.0).
        //   Main St West south sidewalk (z 25.0..26.5) carries the Downtown slot at x = -55.
        private static readonly SpawnSlot[] AshfordSlots =
        {
            new SpawnSlot(-12.0f, 0.10f, 25.75f, 0f),   // Main St south sidewalk outside the Rusty Spur (front z = 25.0, x -19..5)
            new SpawnSlot(16.6f, 0.10f, 25.75f, 0f),    // Main St south sidewalk beside the Hardware Store door (door x 19.75..22.25, front z = 25.0; 3.15 m west of the opening so the walk-in doorway stays clear)
            new SpawnSlot(69.0f, 0.10f, 25.75f, 0f),    // Main St south sidewalk in front of the Car Wash (front z = 25.0, x 55..83)
            new SpawnSlot(0.0f, 0.10f, 34.25f, 180f),   // Main St north sidewalk in front of the Motel court (front z = 35.0, x -19..21)
            new SpawnSlot(-55.0f, 0.10f, 25.75f, 0f)    // Main St West south sidewalk (Downtown, z 25.0..26.5, clear of Founders/Downtown Ave)
        };

        private static readonly SpawnSlot[] CityBSlots =
        {
            new SpawnSlot(76.0f, 0.10f, 22.9f, 0f),     // South sidewalk outside Blue Lantern
            new SpawnSlot(46.0f, 0.10f, 22.9f, 0f),     // South sidewalk outside Hardware
            new SpawnSlot(62.0f, 0.10f, 37.0f, 180f),   // North sidewalk Main Street
            new SpawnSlot(86.0f, 0.10f, 37.0f, 180f),   // North sidewalk near Motel
            new SpawnSlot(24.0f, 0.10f, 22.9f, 0f)      // West south sidewalk
        };

        public static StoryNpcWorldSpawner Instance { get; private set; }

        private readonly List<SpawnedStoryNpc> _spawned = new List<SpawnedStoryNpc>(8);
        private readonly List<Material> _ownedMaterials = new List<Material>(64);

        private string _activeSpawnKey = "";
        private float _nextPollTime;
        private bool _forceRespawn;

        private Texture2D _whiteTex;
        private GUIStyle _nameStyle;
        private GUIStyle _roleStyle;
        private GUIStyle _badgeStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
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
            if (Instance != null)
            {
                Instance.RequestRespawn();
            }
        }

        private static void EnsureInActiveScene()
        {
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (!sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;

            GameObject go = new GameObject("StoryNpcWorldSpawner");
            go.AddComponent<StoryNpcWorldSpawner>();
        }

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
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            _forceRespawn = true;
            _nextPollTime = 0f;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void Start()
        {
            SyncSpawns(true);
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextPollTime && !_forceRespawn) return;
            _nextPollTime = Time.unscaledTime + PollIntervalSeconds;

            SyncSpawns(_forceRespawn);
            _forceRespawn = false;
            RefreshStandings();
        }

        private void OnDestroy()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            ClearSpawnedNpcs();
            if (_whiteTex != null)
            {
                Destroy(_whiteTex);
                _whiteTex = null;
            }
            if (Instance == this) Instance = null;
        }

        public void RequestRespawn()
        {
            _forceRespawn = true;
            _nextPollTime = 0f;
        }

        private void HandleStateReplaced()
        {
            RequestRespawn();
        }

        private void SyncSpawns(bool force)
        {
            ProceduralCityBuilder proc = ProceduralCityBuilder.Instance;
            bool inProcedural = proc != null && proc.IsInProceduralCity && !string.IsNullOrEmpty(proc.ActiveCityId);
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            string rawCityId = inProcedural ? proc.ActiveCityId : ResolveStaticSceneCityId(sceneName);
            string registryCityId = NormalizeRegistryCityId(rawCityId);
            string playerCharId = ResolvePlayerCharacterId();

            string spawnKey = (inProcedural ? "PROC:" : "SCENE:") + registryCityId + "|" + playerCharId;
            if (!force && string.Equals(spawnKey, _activeSpawnKey, StringComparison.Ordinal))
            {
                return;
            }

            _activeSpawnKey = spawnKey;
            ClearSpawnedNpcs();

            if (string.IsNullOrEmpty(registryCityId)) return;

            IReadOnlyList<StoryNpcProfile> cityRoster = StoryCharacterRegistry.ForCity(registryCityId);
            if (cityRoster == null || cityRoster.Count == 0) return;

            GeneratedCityLayout layout = inProcedural ? proc.ActiveLayout : null;
            int slotCounter = 0;

            for (int i = 0; i < cityRoster.Count; i++)
            {
                StoryNpcProfile profile = cityRoster[i];
                if (profile == null || string.IsNullOrEmpty(profile.id)) continue;

                // Never spawn a duplicate of the player's own chosen character.
                if (!string.IsNullOrEmpty(playerCharId) &&
                    string.Equals(profile.id, playerCharId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                SpawnSlot slot = inProcedural
                    ? ResolveProceduralSlot(layout, profile, slotCounter)
                    : ResolveStaticSceneSlot(sceneName, profile, slotCounter);

                SpawnStoryCharacter(profile, slot);
                slotCounter++;
            }
        }

        private void SpawnStoryCharacter(StoryNpcProfile profile, SpawnSlot slot)
        {
            Vector3 groundedPos = GroundPosition(slot.Position);

            GameObject npcRoot = new GameObject("StoryNPC_" + profile.id);
            npcRoot.layer = InteractableLayer;
            npcRoot.transform.SetParent(transform, false);
            npcRoot.transform.position = groundedPos;
            npcRoot.transform.rotation = Quaternion.Euler(0f, slot.Yaw, 0f);

            Color primary = ParseHexColor(profile.factionColorHex, new Color(0.28f, 0.34f, 0.42f, 1f));
            Color accent = ParseHexColor(profile.accentColorHex, new Color(0.92f, 0.74f, 0.24f, 1f));

            GameObject rig = StoryCharacterLookFactory.BuildCharacter(
                profile.id,
                profile.archetype,
                primary,
                accent,
                npcRoot.transform,
                _ownedMaterials);

            BoxCollider col = npcRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.925f, 0f);
            col.size = new Vector3(0.76f, 1.85f, 0.76f);

            StoryNpcInteractable interactable = npcRoot.AddComponent<StoryNpcInteractable>();
            interactable.Configure(profile.id, profile.displayName, profile.roleTitle);

            StoryNpcIdleAnimator anim = rig != null ? rig.GetComponent<StoryNpcIdleAnimator>() : null;
            SocialStance stance = ResolveStanding(profile);
            ApplyStanceBeacon(anim, stance, accent);

            _spawned.Add(new SpawnedStoryNpc
            {
                Profile = profile,
                Root = npcRoot,
                Animator = anim,
                BaseAccent = accent,
                CurrentStance = stance
            });
        }

        private void RefreshStandings()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                SpawnedStoryNpc entry = _spawned[i];
                if (entry == null || entry.Profile == null || entry.Root == null) continue;

                SocialStance next = ResolveStanding(entry.Profile);
                if (next != entry.CurrentStance)
                {
                    entry.CurrentStance = next;
                    ApplyStanceBeacon(entry.Animator, next, entry.BaseAccent);
                }
            }
        }

        private void ClearSpawnedNpcs()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null && _spawned[i].Root != null)
                {
                    Destroy(_spawned[i].Root);
                }
            }
            _spawned.Clear();

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    Destroy(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
        }

        // ------------------------------------------------------------------ Hover Nameplates

        private void OnGUI()
        {
            if (_spawned.Count == 0) return;
            if (MinigameDirector.IsActive) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            EnsureGuiStyles();

            Vector3 viewerPos = cam.transform.position;
            float maxDistSq = HoverVisibleRange * HoverVisibleRange;

            for (int i = 0; i < _spawned.Count; i++)
            {
                SpawnedStoryNpc entry = _spawned[i];
                if (entry == null || entry.Root == null || entry.Profile == null) continue;

                Vector3 npcPos = entry.Root.transform.position;
                Vector3 delta = npcPos - viewerPos;
                float distSq = delta.sqrMagnitude;
                if (distSq > maxDistSq || distSq < 0.25f) continue;

                Vector3 worldLabelPos = npcPos + new Vector3(0f, 2.18f, 0f);
                Vector3 screenPos = cam.WorldToScreenPoint(worldLabelPos);
                if (screenPos.z <= 0.2f) continue;

                float guiX = screenPos.x;
                float guiY = Screen.height - screenPos.y;
                if (guiX < -160f || guiX > Screen.width + 160f || guiY < -80f || guiY > Screen.height + 80f)
                {
                    continue;
                }

                DrawHoverPlate(entry, guiX, guiY, Mathf.Sqrt(distSq));
            }
        }

        private void DrawHoverPlate(SpawnedStoryNpc entry, float cx, float cy, float dist)
        {
            float alpha = Mathf.Clamp01(1.15f - (dist / HoverVisibleRange) * 0.45f);
            string displayName = entry.Profile.displayName ?? entry.Profile.id;
            string roleTitle = entry.Profile.roleTitle ?? "";

            string badgeText = "";
            Color badgeBg = NeutralBadgeBg;
            switch (entry.CurrentStance)
            {
                case SocialStance.Allied:
                    badgeText = "[ALLY]";
                    badgeBg = new Color(0.10f, 0.52f, 0.30f, 0.95f);
                    break;
                case SocialStance.Rival:
                    badgeText = "[RIVAL]";
                    badgeBg = new Color(0.68f, 0.36f, 0.06f, 0.95f);
                    break;
                case SocialStance.AtWar:
                    badgeText = "[AT WAR]";
                    badgeBg = new Color(0.72f, 0.12f, 0.14f, 0.95f);
                    break;
            }

            float plateW = Mathf.Clamp(Mathf.Max(displayName.Length * 8.2f, roleTitle.Length * 6.8f) + 30f, 150f, 270f);
            float plateH = string.IsNullOrEmpty(badgeText) ? 38f : 56f;
            Rect card = new Rect(cx - plateW * 0.5f, cy - plateH, plateW, plateH);

            Color prevColor = GUI.color;

            // Card background + top accent bar
            GUI.color = new Color(0.07f, 0.08f, 0.10f, 0.84f * alpha);
            GUI.DrawTexture(card, _whiteTex);

            Color accentBar = StanceAccentColor(entry.CurrentStance, entry.BaseAccent);
            GUI.color = new Color(accentBar.r, accentBar.g, accentBar.b, 0.95f * alpha);
            GUI.DrawTexture(new Rect(card.x, card.y, card.width, 2.5f), _whiteTex);

            // Name & role
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(card.x + 6f, card.y + 4f, card.width - 12f, 18f), displayName, _nameStyle);

            GUI.color = new Color(0.78f, 0.80f, 0.84f, 0.92f * alpha);
            GUI.Label(new Rect(card.x + 6f, card.y + 20f, card.width - 12f, 15f), roleTitle, _roleStyle);

            // Relation badge pill
            if (!string.IsNullOrEmpty(badgeText))
            {
                float pillW = 78f;
                Rect pillRect = new Rect(cx - pillW * 0.5f, card.y + 36f, pillW, 16f);
                GUI.color = new Color(badgeBg.r, badgeBg.g, badgeBg.b, badgeBg.a * alpha);
                GUI.DrawTexture(pillRect, _whiteTex);

                GUI.color = new Color(1f, 0.98f, 0.92f, alpha);
                GUI.Label(pillRect, badgeText, _badgeStyle);
            }

            GUI.color = prevColor;
        }

        private void EnsureGuiStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_nameStyle == null)
            {
                _nameStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
                _nameStyle.normal.textColor = Color.white;
            }

            if (_roleStyle == null)
            {
                _roleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 10,
                    fontStyle = FontStyle.Normal,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
                _roleStyle.normal.textColor = new Color(0.82f, 0.84f, 0.88f, 1f);
            }

            if (_badgeStyle == null)
            {
                _badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
                _badgeStyle.normal.textColor = Color.white;
            }
        }

        // ------------------------------------------------------------------ Helpers

        private static SpawnSlot ResolveStaticSceneSlot(string sceneName, StoryNpcProfile profile, int slotIndex)
        {
            bool isCityB = string.Equals(sceneName, "City_B", StringComparison.OrdinalIgnoreCase);
            SpawnSlot[] table = isCityB ? CityBSlots : AshfordSlots;
            int idx = slotIndex % table.Length;
            if (idx < 0) idx += table.Length;
            return table[idx];
        }

        private static SpawnSlot ResolveProceduralSlot(GeneratedCityLayout layout, StoryNpcProfile profile, int slotIndex)
        {
            float sx = layout != null ? layout.spawnX : 0f;
            float sz = layout != null ? layout.spawnZ : 0f;
            float halfPlaza = layout != null && layout.plazaHalfSize > 4f ? layout.plazaHalfSize : 14f;
            float ringDist = Mathf.Clamp(halfPlaza * 0.48f, 5.2f, 10.5f);

            // Place the first two characters on opposite sidewalks framing the Town Square Plaza,
            // and additional characters along nearby district sidewalk corners.
            Vector3 localOffset;
            float yaw;
            switch (slotIndex % 5)
            {
                case 0:
                    localOffset = new Vector3(sx + ringDist, 0.08f, sz + 4.8f);
                    yaw = -135f;
                    break;
                case 1:
                    localOffset = new Vector3(sx - ringDist, 0.08f, sz + 4.8f);
                    yaw = 135f;
                    break;
                case 2:
                    localOffset = new Vector3(sx + ringDist, 0.08f, sz - 4.8f);
                    yaw = -45f;
                    break;
                case 3:
                    localOffset = new Vector3(sx - ringDist, 0.08f, sz - 4.8f);
                    yaw = 45f;
                    break;
                default:
                    localOffset = new Vector3(sx, 0.08f, sz + ringDist + 2.5f);
                    yaw = 180f;
                    break;
            }

            Vector3 world = ProceduralOrigin + localOffset;
            return new SpawnSlot(world.x, world.y, world.z, yaw);
        }

        private static Vector3 GroundPosition(Vector3 candidate)
        {
            // Raycast downward onto walkable ground/sidewalks, ignoring Layer 8 interactables.
            int mask = ~(1 << InteractableLayer);
            Vector3 origin = new Vector3(candidate.x, candidate.y + 4.5f, candidate.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 9.0f, mask, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y >= -1.0f && hit.point.y <= 3.0f)
                {
                    return new Vector3(candidate.x, hit.point.y, candidate.z);
                }
            }
            return candidate;
        }

        private static string ResolveStaticSceneCityId(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return "";
            if (string.Equals(sceneName, "City_Ashford", StringComparison.OrdinalIgnoreCase)) return "ashford";
            if (string.Equals(sceneName, "City_B", StringComparison.OrdinalIgnoreCase)) return "city_b";
            if (sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase))
            {
                return sceneName.Substring(5).ToLowerInvariant();
            }
            return "";
        }

        private static string NormalizeRegistryCityId(string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return "";
            string s = cityId.Trim().ToLowerInvariant();
            if (s == "red_mesa" || s == "redmesa" || s == "cityb") return "city_b";
            return s;
        }

        private static string ResolvePlayerCharacterId()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return "";
            return gm.State.player.characterId ?? "";
        }

        private static SocialStance ResolveStanding(StoryNpcProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.id)) return SocialStance.Neutral;
            FriendStanding standing = FriendRivalryRules.RuntimeStandings.Find(profile.id);
            return standing != null ? standing.stance : SocialStance.Neutral;
        }

        private static Color StanceAccentColor(SocialStance stance, Color fallback)
        {
            switch (stance)
            {
                case SocialStance.Allied: return AllyColor;
                case SocialStance.Rival: return RivalColor;
                case SocialStance.AtWar: return WarColor;
                default: return fallback;
            }
        }

        private static void ApplyStanceBeacon(StoryNpcIdleAnimator anim, SocialStance stance, Color baseAccent)
        {
            if (anim == null) return;
            anim.SetBeaconColor(StanceAccentColor(stance, baseAccent));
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

    /// <summary>
    /// Layer 8 interactable attached to every spawned story character.
    /// Opens Underlord.UI.StoryCharacterInteractionUI.OpenForCharacter(string characterId) via reflection.
    /// </summary>
    public sealed class StoryNpcInteractable : MonoBehaviour, IInteractable
    {
        private string _characterId = "";
        private string _displayName = "Story Contact";
        private string _roleTitle = "";

        public string CharacterId => _characterId;

        public void Configure(string characterId, string displayName, string roleTitle)
        {
            _characterId = characterId ?? "";
            _displayName = string.IsNullOrEmpty(displayName) ? _characterId : displayName;
            _roleTitle = roleTitle ?? "";
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            if (string.IsNullOrEmpty(_roleTitle)) return "Talk to " + _displayName;
            return "Talk to " + _displayName + " (" + _roleTitle + ")";
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            if (string.IsNullOrEmpty(_characterId)) return;

            try
            {
                // 1. Try static Underlord.UI.StoryCharacterInteractionUI.OpenForCharacter(string)
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type uiType = assemblies[i].GetType("Underlord.UI.StoryCharacterInteractionUI", false);
                    if (uiType == null) continue;

                    MethodInfo staticOpen = uiType.GetMethod(
                        "OpenForCharacter",
                        BindingFlags.Static | BindingFlags.Public,
                        null,
                        new[] { typeof(string) },
                        null);
                    if (staticOpen != null)
                    {
                        staticOpen.Invoke(null, new object[] { _characterId });
                        return;
                    }
                    break;
                }

                // 2. Fallback: instance method on an active/inactive MonoBehaviour
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.StoryCharacterInteractionUI") continue;

                    MethodInfo instanceOpen = mb.GetType().GetMethod(
                        "OpenForCharacter",
                        BindingFlags.Instance | BindingFlags.Public,
                        null,
                        new[] { typeof(string) },
                        null);
                    if (instanceOpen != null)
                    {
                        instanceOpen.Invoke(mb, new object[] { _characterId });
                        return;
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
