using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Elevates the 8-city Heartland Corridor progression (Levels 1..8):
    ///   1. On Level-Up (GameEvents.OnLevelUp): detects any newly unlocked city in WorldCatalog
    ///      (unlockLevel == newLevel) and shows a golden celebration banner ("LEVEL N · NEW CITY
    ///      UNLOCKED: <CityName> — Press [M] to travel!").
    ///   2. On Travel to any unlocked city (Levels 2..8): gives all 8 map cities (Ashford, Red Mesa,
    ///      Millport, St. Jude Parish, Timberline, Cedar Crest, Caldera City, New York) their own
    ///      distinct biome sky/ambient tint, arrival banner, and (for cities 3..8 without dedicated
    ///      scene files) seamlessly loads the alternate playable city scene so every map jump feels
    ///      like a genuine new city arrival.
    /// </summary>
    public sealed class CityIdentityAtmosphere : MonoBehaviour
    {
        private sealed class CityTheme
        {
            public string subtitle;
            public Color sunTint;
            public Color ambientTint;
            public Color bannerAccent;
        }

        public static CityIdentityAtmosphere Instance { get; private set; }

        private string _lastAppliedCityId = "";
        private string _observedCityId = "";
        private CityTravelService _hookedTravelService;
        private string _bannerTitle = "";
        private string _bannerSubtitle = "";
        private Color _bannerColor = new Color(1f, 0.84f, 0.42f, 1f);
        private float _bannerTimer;
        private bool _subscribed;
        private readonly List<GameObject> _suppressedAshfordNpcs = new List<GameObject>();

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;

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
                Instance._suppressedAshfordNpcs.Clear();
                Instance._observedCityId = "";
                Instance.UnhookTravelService();
                Instance.EnsureTravelServiceHooked();
                Instance.ApplyCurrentCityIdentity(true);
            }
        }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (!name.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("CityIdentityAtmosphere");
            go.AddComponent<CityIdentityAtmosphere>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnEnable()
        {
            if (!_subscribed)
            {
                GameEvents.OnLevelUp += HandleLevelUp;
                GameEvents.OnWorldEvent += HandleWorldEvent;
                GameEvents.OnStateReplaced += HandleStateReplaced;
                _subscribed = true;
            }
            EnsureTravelServiceHooked();
            ApplyCurrentCityIdentity(false);
        }

        private void Start()
        {
            EnsureTravelServiceHooked();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                GameEvents.OnLevelUp -= HandleLevelUp;
                GameEvents.OnWorldEvent -= HandleWorldEvent;
                GameEvents.OnStateReplaced -= HandleStateReplaced;
                _subscribed = false;
            }
            UnhookTravelService();
        }

        private void OnDestroy()
        {
            UnhookTravelService();
            if (Instance == this) Instance = null;
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void Update()
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f)
                {
                    _bannerTitle = "";
                    _bannerSubtitle = "";
                }
            }
            PollCityChange();
        }

        private void HandleStateReplaced()
        {
            _lastAppliedCityId = "";
            _observedCityId = "";
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null)
            {
                string cityId = gm.State.player.currentCityId ?? "";
                CityData city = string.IsNullOrEmpty(cityId) ? null : gm.Catalog.FindCity(cityId);
                if (city != null)
                {
                    _observedCityId = cityId;
                    ReconcileProceduralCity(cityId, city);
                }
            }
            ApplyCurrentCityIdentity(false);
        }

        private void PollCityChange()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return;
            string cityId = gm.State.player.currentCityId ?? "";
            if (string.IsNullOrEmpty(cityId)) return;
            if (string.Equals(cityId, _observedCityId, StringComparison.Ordinal)) return;
            _observedCityId = cityId;
            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null) return;
            ReconcileProceduralCity(cityId, city);
            ApplyCurrentCityIdentity(true);
        }

        private void EnsureTravelServiceHooked()
        {
            if (_hookedTravelService != null) return;
            CityTravelService[] services = FindObjectsByType<CityTravelService>(FindObjectsInactive.Include);
            for (int i = 0; i < services.Length; i++)
            {
                CityTravelService svc = services[i];
                if (svc == null) continue;
                svc.TravelCompleted -= HandleTravelCompleted;
                svc.TravelCompleted += HandleTravelCompleted;
                _hookedTravelService = svc;
                break;
            }
        }

        private void UnhookTravelService()
        {
            if (_hookedTravelService == null) return;
            _hookedTravelService.TravelCompleted -= HandleTravelCompleted;
            _hookedTravelService = null;
        }

        private void HandleTravelCompleted(string cityId, string sceneName)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return;
            string current = gm.State.player.currentCityId ?? "";
            if (string.IsNullOrEmpty(current) || !string.Equals(current, cityId ?? "", StringComparison.Ordinal)) return;
            CityData city = gm.Catalog.FindCity(current);
            if (city == null) return;
            _observedCityId = current;
            ReconcileProceduralCity(current, city);
            ApplyCurrentCityIdentity(true);
        }

        /// <summary>
        /// Aligns the runtime procedural city with the current city: cities without their own
        /// loadable scene get a built F1 town (BuildAndTeleport), cities with their own scene
        /// drop any procedural city (ClearProceduralCity). Idempotent for an already matching city.
        /// </summary>
        private void ReconcileProceduralCity(string cityId, CityData city)
        {
            if (city == null || string.IsNullOrEmpty(cityId) || !Application.isPlaying) return;
            ProceduralCityBuilder builder = ProceduralCityBuilder.Instance;
            bool hasOwnLoadableScene = !string.IsNullOrEmpty(city.sceneName)
                && Application.CanStreamedLevelBeLoaded(CityTravelService.SceneKey(city.sceneName));
            if (!hasOwnLoadableScene)
            {
                if (builder == null)
                {
                    GameObject go = new GameObject("ProceduralCityBuilder");
                    builder = go.AddComponent<ProceduralCityBuilder>();
                }
                if (builder != null && !(builder.IsInProceduralCity
                    && string.Equals(builder.ActiveCityId, cityId, StringComparison.Ordinal)))
                {
                    builder.BuildAndTeleport(cityId, city.unlockLevel);
                }
            }
            else if (builder != null && builder.IsInProceduralCity)
            {
                builder.ClearProceduralCity(true);
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Catalog == null || gm.Catalog.cities == null) return;

            string unlockedName = "";
            List<CityData> cities = gm.Catalog.cities;
            for (int i = 0; i < cities.Count; i++)
            {
                CityData c = cities[i];
                if (c != null && c.unlockLevel == newLevel)
                {
                    unlockedName = string.IsNullOrEmpty(c.displayName) ? c.id : c.displayName;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(unlockedName))
            {
                ShowBanner(
                    "LEVEL " + newLevel.ToString(CultureInfo.InvariantCulture) + " REACHED · NEW CITY UNLOCKED: " + unlockedName.ToUpperInvariant(),
                    "Press [M] to open the Heartland Corridor Map and travel to " + unlockedName + "!",
                    new Color(1f, 0.84f, 0.36f, 1f),
                    6.5f);
            }
            else
            {
                ShowBanner(
                    "LEVEL " + newLevel.ToString(CultureInfo.InvariantCulture) + " REACHED!",
                    "Your empire influence grows — check [M] Map and [Tab] Phone for new territory.",
                    new Color(0.55f, 0.96f, 0.62f, 1f),
                    4.5f);
            }
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (evt == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return;
            string cityId = gm.State.player.currentCityId ?? "";
            if (string.IsNullOrEmpty(cityId) || string.Equals(cityId, _lastAppliedCityId, StringComparison.Ordinal)) return;
            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null) return;

            EnsureTravelServiceHooked();
            _observedCityId = cityId;
            ReconcileProceduralCity(cityId, city);
            ApplyCurrentCityIdentity(true);
        }

        private void ApplyCurrentCityIdentity(bool showArrivalBanner)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null)
            {
                string activeScene = SceneManager.GetActiveScene().name ?? "";
                if (activeScene.StartsWith("City_", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(activeScene, "City_Ashford", StringComparison.OrdinalIgnoreCase))
                {
                    SyncAshfordOnlyNpcs(activeScene);
                }
                return;
            }

            string cityId = gm.State.player.currentCityId ?? "";
            if (string.IsNullOrEmpty(cityId)) return;

            SyncAshfordOnlyNpcs(cityId);

            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null) return;
            CityTheme theme = ThemeFor(cityId);

            // Subtle biome tint on directional sun & ambient sky so every unlocked city has its own look
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    lights[i].color = Color.Lerp(lights[i].color, theme.sunTint, 0.42f);
                    break;
                }
            }
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, theme.ambientTint, 0.35f);

            if (showArrivalBanner && !string.Equals(_lastAppliedCityId, cityId, StringComparison.Ordinal))
            {
                int quota = TributeRules.Quota(gm.State, gm.Config, gm.Catalog);
                int weekNum = gm.State.player.tributesPaid + 1;
                int targetWeeks = gm.Config != null && gm.Config.tributesToWin > 0 ? gm.Config.tributesToWin : 8;
                string cityName = string.IsNullOrEmpty(city.displayName) ? cityId : city.displayName;
                ShowBanner(
                    "WELCOME TO " + cityName.ToUpperInvariant() + " · TIER " + city.unlockLevel.ToString(CultureInfo.InvariantCulture),
                    theme.subtitle + "   |   Week " + weekNum + "/" + targetWeeks + " Tribute: $" + quota.ToString("N0", CultureInfo.InvariantCulture),
                    theme.bannerAccent,
                    5.5f);
            }
            _lastAppliedCityId = cityId;
        }

        private void SyncAshfordOnlyNpcs(string currentCityId)
        {
            if (string.Equals(currentCityId, "ashford", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < _suppressedAshfordNpcs.Count; i++)
                {
                    GameObject go = _suppressedAshfordNpcs[i];
                    if (go != null && !go.activeSelf) go.SetActive(true);
                }
                _suppressedAshfordNpcs.Clear();
                return;
            }

            // Deactivate any Ashford-only NPCs (Randy, Darlene) in non-Ashford cities
            NpcBrain[] brains = FindObjectsByType<NpcBrain>(FindObjectsInactive.Exclude);
            for (int i = 0; i < brains.Length; i++)
            {
                if (brains[i] != null && ContainsAshfordNpcToken(brains[i].gameObject.name))
                {
                    SuppressAshfordNpc(brains[i].gameObject);
                }
            }

            DialogueRunner[] runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Exclude);
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] != null && ContainsAshfordNpcToken(runners[i].gameObject.name))
                {
                    SuppressAshfordNpc(runners[i].gameObject);
                }
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (roots[r] == null) continue;
                    Transform[] transforms = roots[r].GetComponentsInChildren<Transform>(false);
                    for (int t = 0; t < transforms.Length; t++)
                    {
                        Transform tr = transforms[t];
                        if (tr != null && IsExplicitAshfordNpcName(tr.gameObject.name))
                        {
                            SuppressAshfordNpc(tr.gameObject);
                        }
                    }
                }
            }
        }

        private void SuppressAshfordNpc(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            if (!_suppressedAshfordNpcs.Contains(go))
            {
                _suppressedAshfordNpcs.Add(go);
            }
        }

        private static bool ContainsAshfordNpcToken(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            return objectName.IndexOf("Randy", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("Darlene", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsExplicitAshfordNpcName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            return string.Equals(objectName, "NPC_Randy", StringComparison.OrdinalIgnoreCase)
                || string.Equals(objectName, "NPC_Darlene", StringComparison.OrdinalIgnoreCase)
                || string.Equals(objectName, "Randy", StringComparison.OrdinalIgnoreCase)
                || string.Equals(objectName, "Darlene", StringComparison.OrdinalIgnoreCase)
                || objectName.StartsWith("NPC_Randy", StringComparison.OrdinalIgnoreCase)
                || objectName.StartsWith("NPC_Darlene", StringComparison.OrdinalIgnoreCase);
        }

        private void ShowBanner(string title, string subtitle, Color accent, float seconds)
        {
            _bannerTitle = title ?? "";
            _bannerSubtitle = subtitle ?? "";
            _bannerColor = accent;
            _bannerTimer = seconds;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_bannerTitle)) return;

            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            if (_subStyle == null)
            {
                _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
                _subStyle.normal.textColor = new Color(0.92f, 0.90f, 0.85f, 1f);
            }

            float w = Mathf.Min(760f, Screen.width - 40f);
            float x = (Screen.width - w) * 0.5f;
            float y = 78f;

            GUI.color = new Color(_bannerColor.r, _bannerColor.g, _bannerColor.b, 0.90f);
            GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, 66f), _whiteTex);
            GUI.color = new Color(0.06f, 0.05f, 0.05f, 0.94f);
            GUI.DrawTexture(new Rect(x, y, w, 62f), _whiteTex);
            GUI.color = Color.white;

            _titleStyle.normal.textColor = _bannerColor;
            GUI.Label(new Rect(x + 12f, y + 6f, w - 24f, 26f), _bannerTitle, _titleStyle);
            GUI.Label(new Rect(x + 12f, y + 34f, w - 24f, 22f), _bannerSubtitle, _subStyle);
        }

        private static CityTheme ThemeFor(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            if (id.Contains("mesa") || id == "city_b")
                return new CityTheme { subtitle = "Desert Outpost · High-Margin Street Demand", sunTint = new Color(1f, 0.72f, 0.44f), ambientTint = new Color(0.62f, 0.36f, 0.24f), bannerAccent = new Color(1f, 0.64f, 0.32f) };
            if (id.Contains("millport"))
                return new CityTheme { subtitle = "Coastal Smuggling Port · Harbor Mist", sunTint = new Color(0.76f, 0.90f, 1f), ambientTint = new Color(0.24f, 0.46f, 0.56f), bannerAccent = new Color(0.36f, 0.88f, 0.96f) };
            if (id.Contains("jude"))
                return new CityTheme { subtitle = "Bayou Parish · Neon Nights & Velvet Deals", sunTint = new Color(0.84f, 0.74f, 1f), ambientTint = new Color(0.32f, 0.26f, 0.48f), bannerAccent = new Color(0.82f, 0.48f, 1f) };
            if (id.Contains("timber"))
                return new CityTheme { subtitle = "Alpine Logging Town · Cold Mountain Air", sunTint = new Color(0.82f, 0.92f, 1f), ambientTint = new Color(0.28f, 0.38f, 0.44f), bannerAccent = new Color(0.56f, 0.92f, 0.72f) };
            if (id.Contains("cedar"))
                return new CityTheme { subtitle = "Highland Ridge · Golden Twilight Territory", sunTint = new Color(1f, 0.84f, 0.54f), ambientTint = new Color(0.52f, 0.40f, 0.26f), bannerAccent = new Color(1f, 0.82f, 0.38f) };
            if (id.Contains("caldera"))
                return new CityTheme { subtitle = "Industrial Basin · Crimson Forge Haze", sunTint = new Color(1f, 0.58f, 0.42f), ambientTint = new Color(0.54f, 0.24f, 0.22f), bannerAccent = new Color(1f, 0.46f, 0.34f) };
            if (id.Contains("york"))
                return new CityTheme { subtitle = "The Metropolis · Kingpin Finale Territory", sunTint = new Color(0.88f, 0.94f, 1f), ambientTint = new Color(0.22f, 0.30f, 0.44f), bannerAccent = new Color(1f, 0.88f, 0.34f) };
            return new CityTheme { subtitle = "Heartland Home Turf · Heat -10% · XP +10%", sunTint = new Color(1f, 0.86f, 0.64f), ambientTint = new Color(0.46f, 0.40f, 0.52f), bannerAccent = new Color(1f, 0.84f, 0.42f) };
        }
    }
}
