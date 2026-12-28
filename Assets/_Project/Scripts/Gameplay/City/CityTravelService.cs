using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>One optional cityId -> scene-name override for CityTravelService.</summary>
    [Serializable]
    public sealed class CitySceneEntry
    {
        public string cityId = "";
        public string sceneName = "";
    }

    /// <summary>
    /// Travel between playable city scenes (plan.html sections 03/07; T-017 remainder, T-039).
    /// Pairs with GameManager.Travel(toCityId), which is the single authority for travel state:
    /// it validates the city (exists, unlockLevel &lt;= player level, not already there), advances
    /// world ticks (RouteData.travelTicks or BalanceConfig.travelTicks = 2), sets
    /// player.currentCityId and autosaves. This service adds the scene load on top and never
    /// touches WorldState itself (it only calls gm.Travel and reads Catalog.CityData.sceneName).
    ///
    /// Scene map: cityId -> scene name comes from the catalog (CityData.sceneName; "City_Ashford"
    /// is normalised to "City_Ashford.unity", "City_B" to "City_B.unity"; a simulated-only city
    /// with an empty sceneName has no scene and travels simulated-only — Core state/ticks/events,
    /// no scene load). Optional serialized `sceneOverrides` win over the catalog (an explicit
    /// empty override marks a city as having no scene).
    ///
    /// TryTravel(toCityId, out error):
    ///   1. a travel already in flight (IsTravelling) -> false, "travel already in progress";
    ///   2. no GameManager / State -> false, "no GameManager";
    ///   3. resolve the scene name BEFORE touching state: unknown city -> "unknown city: '...'",
    ///      nothing is mutated or loaded. A known city without a scene (CityData.sceneName empty
    ///      / blank, or an explicit empty sceneOverrides entry) is a SIMULATED-ONLY city: there
    ///      is nothing to load;
    ///   4. GameManager.Travel(toCityId) -> on failure false + Core's error, nothing loaded;
    ///   5. on success:
    ///      - simulated-only city: no scene load. TravelStarted(cityId, ""),
    ///        TravelCompleted(cityId, "") and TravelledCount++ run synchronously (IsTravelling
    ///        never becomes true, IsTravelling is false on return, the call returns true,
    ///        LastTravelSimulated = true, LastTravelSceneMissing = false). The state/city is
    ///        already updated by Core, so WorldMapController keeps working;
    ///      - named scene the default loader cannot load (not in Build Settings:
    ///        Application.CanStreamedLevelBeLoaded(SceneKey(sceneName)) is false): the same
    ///        simulated-only completion, with ONE info log (Debug.Log) and
    ///        LastTravelSceneMissing = true, so a City_Millport / City_B without a build scene
    ///        never hard-fails. A custom SceneLoader override skips this check (it decides);
    ///      - loadable scene: IsTravelling = true, TravelStarted(cityId, sceneName), load the
    ///        scene, and when the load completes TravelCompleted(cityId, sceneName) +
    ///        IsTravelling = false (unchanged).
    ///   LastTravelSimulated / LastTravelSceneMissing describe the last completed travel and are
    ///   reset at the start of every TryTravel. Simulated travels count in TravelledCount.
    ///
    /// Scene loading:
    ///   * default: LoadSceneAsync(sceneName) -> SceneManager.LoadSceneAsync(SceneKey(sceneName))
    ///     (Unity build settings index scenes by name WITHOUT the ".unity" suffix, or by full
    ///     path, so the default loader strips the suffix/directory for the SceneManager call;
    ///     TravelStarted/TravelCompleted and the loader override still see "City_Ashford.unity").
    ///     Completion is polled in Update()/Tick() through AsyncOperation.isDone.
    ///     The default loader wraps SceneManager.LoadSceneAsync in try/catch (Exception): Unity
    ///     throws ArgumentException when the scene is not in Build Settings - that is treated
    ///     like a null operation (no completion, error "could not load scene '&lt;name&gt;': &lt;message&gt;",
    ///     travelling/pending state cleared, nothing raised).
    ///   * override: SceneLoader = Func&lt;string, bool&gt; (tests / custom loaders): receives the
    ///     resolved scene name and returns true when the load was performed or accepted - the
    ///     service then finishes synchronously (TravelCompleted inside TryTravel) - or false to
    ///     fail the travel (error "scene loader refused '...'", no TravelCompleted). An exception
    ///     thrown by the override is caught and reported as "scene loader refused '...': &lt;message&gt;".
    ///
    /// Note (non-atomicity, by design): steps 4-5 mutate travel state through Core before the
    /// loader runs; a loader that refuses, throws or returns null after GameManager.Travel
    /// succeeded leaves the world already at the destination (Core autosaved it) - the service
    /// reports the error, raises no TravelCompleted and stays idle for a retry.
    ///
    /// Inspector wiring (Mika): put this on the CoreHost/bootstrap root in every playable city
    /// scene (it needs no scene references; optional sceneOverrides).
    /// </summary>
    public class CityTravelService : MonoBehaviour
    {
        [Header("Scene map (optional overrides; the catalog CityData.sceneName is the default)")]
        [Tooltip("Optional cityId -> scene name overrides. Cities not listed use CityData.sceneName from the catalog. An entry with an empty sceneName marks that city as having no scene.")]
        [SerializeField] private CitySceneEntry[] sceneOverrides = new CitySceneEntry[0];

        private bool _travelling;
        private AsyncOperation _pendingLoad;
        private string _pendingCityId = "";
        private string _pendingSceneName = "";
        private string _loadExceptionMessage;

        /// <summary>Raised after GameManager.Travel succeeded, just before the scene load starts. Arguments: (cityId, sceneName).</summary>
        public event Action<string, string> TravelStarted;

        /// <summary>Raised when the scene load completed (or the SceneLoader override returned true). Arguments: (cityId, sceneName).</summary>
        public event Action<string, string> TravelCompleted;

        /// <summary>
        /// Optional synchronous loader override (tests / custom loaders): receives the resolved
        /// scene name ("City_Ashford.unity"); return true when the load was performed or accepted
        /// (TravelCompleted is raised immediately) or false to fail the travel. Null = default
        /// Unity path (SceneManager.LoadSceneAsync + Update/Tick polling).
        /// </summary>
        public Func<string, bool> SceneLoader { get; set; }

        /// <summary>True from a successful TryTravel until the scene load completes (re-entrant calls are refused).</summary>
        public bool IsTravelling { get { return _travelling; } }

        /// <summary>Last error reported by TryTravel ("" when a travel starts, when it completes and after a successful call).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Destination city of the travel in flight ("" when idle).</summary>
        public string PendingCityId { get { return _pendingCityId; } }

        /// <summary>Resolved scene name of the travel in flight ("" when idle).</summary>
        public string PendingSceneName { get { return _pendingSceneName; } }

        /// <summary>Number of travels that completed (telemetry / tests).</summary>
        public int TravelledCount { get; private set; }

        /// <summary>
        /// True when the last completed travel was simulated-only (no scene was loaded): a city
        /// with no sceneName, or a named scene that is not in Build Settings (see
        /// <see cref="LastTravelSceneMissing"/>). Reset at the start of every TryTravel.
        /// </summary>
        public bool LastTravelSimulated { get; private set; }

        /// <summary>
        /// True when the last completed simulated travel fell back to simulated-only because the
        /// city's named scene is not loadable (not in Build Settings, or the default loader is
        /// unavailable). False for a plain simulated-only city (empty sceneName).
        /// </summary>
        public bool LastTravelSceneMissing { get; private set; }

        /// <summary>
        /// "City_Ashford" -> "City_Ashford.unity"; a name already ending in .unity is kept; blank -> "".
        /// </summary>
        public static string NormaliseSceneName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return "";
            string trimmed = sceneName.Trim();
            if (trimmed.Length == 0) return "";
            if (trimmed.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return trimmed;
            return trimmed + ".unity";
        }

        /// <summary>
        /// Build-settings scene key for SceneManager.LoadSceneAsync: directory and ".unity" suffix removed
        /// ("Assets/_Project/Scenes/City_B.unity" -> "City_B", "City_Ashford.unity" -> "City_Ashford").
        /// </summary>
        public static string SceneKey(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return "";
            string trimmed = sceneName.Trim();
            int slash = trimmed.LastIndexOf('/');
            if (slash >= 0) trimmed = trimmed.Substring(slash + 1);
            if (trimmed.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed.Substring(0, trimmed.Length - 6);
            return trimmed.Trim();
        }

        /// <summary>
        /// Resolves the scene file name for a city: serialized override first, then the catalog's
        /// CityData.sceneName. Returns false with an error for an unknown city, a simulated-only
        /// city (no sceneName) or an explicit empty override.
        /// </summary>
        public bool TryResolveSceneName(WorldCatalog catalog, string cityId, out string sceneName, out string error)
        {
            bool unknownCity;
            return ResolveSceneName(catalog, cityId, out sceneName, out unknownCity, out error);
        }

        /// <summary>
        /// True when the default loader can load this resolved scene name (it is in Build
        /// Settings). Tries cities with a scene name that resolves to false travel simulated-only
        /// (one info log). Override to accept scenes that are loaded some other way.
        /// </summary>
        protected virtual bool IsSceneLoadable(string sceneName)
        {
            return Application.CanStreamedLevelBeLoaded(SceneKey(sceneName));
        }

        private bool ResolveSceneName(WorldCatalog catalog, string cityId, out string sceneName, out bool unknownCity, out string error)
        {
            sceneName = "";
            unknownCity = false;
            error = "";
            string id = cityId ?? "";
            if (id.Length == 0)
            {
                error = "unknown city: ''";
                unknownCity = true;
                return false;
            }

            if (sceneOverrides != null)
            {
                for (int i = 0; i < sceneOverrides.Length; i++)
                {
                    CitySceneEntry entry = sceneOverrides[i];
                    if (entry == null || entry.cityId != id) continue;
                    string overridden = NormaliseSceneName(entry.sceneName);
                    if (overridden.Length == 0)
                    {
                        error = "city '" + id + "' has no scene to load";
                        return false;
                    }
                    sceneName = overridden;
                    return true;
                }
            }

            CityData city = catalog != null ? catalog.FindCity(id) : null;
            if (city == null)
            {
                error = "unknown city: '" + id + "'";
                unknownCity = true;
                return false;
            }
            string resolved = NormaliseSceneName(city.sceneName);
            if (resolved.Length == 0)
            {
                error = "city '" + id + "' has no scene to load";
                return false;
            }
            sceneName = resolved;
            return true;
        }

        /// <summary>Programmatic wiring (tests / runtime setup); the Inspector fields are what Mika assigns.</summary>
        public void Configure(CitySceneEntry[] overrides)
        {
            sceneOverrides = overrides ?? new CitySceneEntry[0];
        }

        /// <summary>
        /// Travels to <paramref name="toCityId"/>: GameManager.Travel (state, ticks, autosave) then
        /// loads that city's scene. Returns true when the travel started (and completed, for a
        /// synchronous loader); false with <paramref name="error"/> otherwise (nothing loaded).
        /// </summary>
        public bool TryTravel(string toCityId, out string error)
        {
            error = "";
            LastTravelSimulated = false;
            LastTravelSceneMissing = false;
            if (_travelling)
            {
                error = "travel already in progress";
                LastError = error;
                return false;
            }

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null)
            {
                error = "no GameManager";
                LastError = error;
                return false;
            }

            string cityId = toCityId ?? "";
            string sceneName;
            bool unknownCity;
            // Resolve the scene BEFORE touching state: an unknown city fails atomically without
            // advancing ticks, moving the player or saving. A known city with no scene (empty
            // sceneName or an explicit empty override) is simulated-only: no load, just Core travel.
            bool hasScene = ResolveSceneName(gm.Catalog, cityId, out sceneName, out unknownCity, out error);
            if (!hasScene && unknownCity)
            {
                if (string.IsNullOrEmpty(error)) error = "unknown city: '" + cityId + "'";
                LastError = error;
                return false;
            }
            // A known city without a scene is simulated-only (not an error): drop the resolver's
            // "has no scene to load" note so a successful simulated travel reports no error.
            if (!hasScene) error = "";

            // Core owns travel state: unlock check, +travelTicks, currentCityId, autosave.
            CoreResult travel = gm.Travel(cityId);
            if (!travel.success)
            {
                error = string.IsNullOrEmpty(travel.error) ? "travel failed" : travel.error;
                LastError = error;
                return false;
            }

            if (!hasScene)
            {
                // Simulated-only city: the world state already moved; there is no scene to load.
                CompleteSimulatedTravel(cityId, false);
                return true;
            }

            return BeginSceneLoad(cityId, sceneName, out error);
        }

        /// <summary>
        /// Scene-load follow-up for a move Core already applied — the vehicle drive path
        /// (GameManager.TryDrive moved the player + car, advanced the auto-drive ticks, burned fuel,
        /// logged vehicle_driven and saved). Unlike TryTravel this does NOT call GameManager.Travel
        /// (no second tick advance, no travel-state re-validation); it only resolves + loads the
        /// destination scene like TryTravel's scene step:
        ///   - a travel already in flight -> false, "travel already in progress";
        ///   - no GameManager / State / Catalog -> false, "no GameManager";
        ///   - unknown city -> false, "unknown city: '...'";
        ///   - city without a scene (CityData.sceneName empty / blank override) or a scene not in
        ///     Build Settings (default loader) -> simulated-only completion: TravelStarted /
        ///     TravelCompleted (city, ""), TravelledCount++, LastTravelSimulated (and
        ///     LastTravelSceneMissing for a missing build scene); returns true, IsTravelling stays false;
        ///   - loadable scene -> the same async load as TryTravel (IsTravelling true until Update /
        ///     Tick completes it; SceneLoader override completes synchronously); returns true.
        /// Core state is already at the destination when this is called: a refusal here leaves the
        /// world state moved and the current scene still showing the old city.
        /// </summary>
        public bool FollowDrive(string cityId, out string error)
        {
            error = "";
            LastTravelSimulated = false;
            LastTravelSceneMissing = false;
            if (_travelling)
            {
                error = "travel already in progress";
                LastError = error;
                return false;
            }

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null)
            {
                error = "no GameManager";
                LastError = error;
                return false;
            }

            string id = cityId ?? "";
            string sceneName;
            bool unknownCity;
            bool hasScene = ResolveSceneName(gm.Catalog, id, out sceneName, out unknownCity, out error);
            if (!hasScene && unknownCity)
            {
                if (string.IsNullOrEmpty(error)) error = "unknown city: '" + id + "'";
                LastError = error;
                return false;
            }
            if (!hasScene)
            {
                // Simulated-only city: no scene to load (the world state already moved in Core).
                error = "";
                CompleteSimulatedTravel(id, false);
                return true;
            }
            return BeginSceneLoad(id, sceneName, out error);
        }

        /// <summary>
        /// Starts the scene load (or simulated-only completion) for a resolved city/scene pair:
        /// shared by TryTravel (after GameManager.Travel) and FollowDrive (after GameManager.TryDrive).
        /// </summary>
        private bool BeginSceneLoad(string cityId, string sceneName, out string error)
        {
            error = "";
            Func<string, bool> loader = SceneLoader;
            if (loader == null && !IsSceneLoadable(sceneName))
            {
                // Named scene that is not in Build Settings (City_Millport, City_B without a build
                // scene, ...): fall back to simulated-only travel with one info log instead of a
                // hard failure.
                Debug.Log("CityTravelService: scene '" + sceneName + "' is not in Build Settings; travelling to '" + cityId + "' simulated-only (no scene load).");
                CompleteSimulatedTravel(cityId, true);
                return true;
            }

            _travelling = true;
            _pendingCityId = cityId;
            _pendingSceneName = sceneName;
            LastError = "";
            Action<string, string> started = TravelStarted;
            if (started != null) started(cityId, sceneName);

            if (loader != null)
            {
                bool accepted;
                try
                {
                    accepted = loader(sceneName);
                }
                catch (Exception ex)
                {
                    ClearPending();
                    error = "scene loader refused '" + sceneName + "': " + Describe(ex);
                    LastError = error;
                    return false;
                }
                if (!accepted)
                {
                    ClearPending();
                    error = "scene loader refused '" + sceneName + "'";
                    LastError = error;
                    return false;
                }
                CompleteTravel();
                return true;
            }

            _loadExceptionMessage = null;
            AsyncOperation operation = LoadSceneAsync(sceneName);
            if (operation == null)
            {
                // Null operation, or the loader threw (e.g. SceneManager.LoadSceneAsync throws
                // ArgumentException when the scene is not in Build Settings): refused, nothing raised.
                ClearPending();
                string detail = _loadExceptionMessage;
                _loadExceptionMessage = null;
                error = "could not load scene '" + sceneName + "'" + (string.IsNullOrEmpty(detail) ? "" : ": " + detail);
                LastError = error;
                return false;
            }
            _loadExceptionMessage = null;

            _pendingLoad = operation;
            if (operation.isDone) CompleteTravel();
            return true;
        }

        /// <summary>
        /// Starts the Unity scene load for the resolved scene file name. The default passes the
        /// build-settings scene key (extension-less, e.g. "City_Ashford") to
        /// SceneManager.LoadSceneAsync. Unity throws ArgumentException when the scene is not in
        /// Build Settings; that exception is caught here (returned as a null operation so
        /// TryTravel reports "could not load scene '&lt;name&gt;': &lt;message&gt;"). Override for custom
        /// loading; the base call handles the exception bookkeeping.
        /// </summary>
        protected virtual AsyncOperation LoadSceneAsync(string sceneName)
        {
            try
            {
                return SceneManager.LoadSceneAsync(SceneKey(sceneName));
            }
            catch (Exception ex)
            {
                _loadExceptionMessage = Describe(ex);
                return null;
            }
        }

        private static string Describe(Exception ex)
        {
            if (ex == null) return "unknown error";
            return string.IsNullOrEmpty(ex.Message) ? ex.GetType().Name : ex.Message;
        }

        private void Update()
        {
            Tick();
        }

        /// <summary>Completes an asynchronous scene load once it is done (Update forwards here; tests call it directly).</summary>
        public void Tick()
        {
            if (_pendingLoad == null || !_pendingLoad.isDone) return;
            CompleteTravel();
        }

        private void ClearPending()
        {
            _pendingLoad = null;
            _travelling = false;
            _pendingCityId = "";
            _pendingSceneName = "";
        }

        private void CompleteTravel()
        {
            string cityId = _pendingCityId;
            string sceneName = _pendingSceneName;
            ClearPending();
            LastError = "";
            TravelledCount++;
            Action<string, string> completed = TravelCompleted;
            if (completed != null) completed(cityId, sceneName);
        }

        /// <summary>
        /// Finishes a simulated-only travel (no scene load): TravelStarted(cityId, ""),
        /// TravelCompleted(cityId, ""), TravelledCount++, LastTravelSimulated = true. IsTravelling
        /// stays false; the world state was already moved by GameManager.Travel.
        /// </summary>
        private void CompleteSimulatedTravel(string cityId, bool sceneMissing)
        {
            LastError = "";
            LastTravelSimulated = true;
            LastTravelSceneMissing = sceneMissing;
            TravelledCount++;
            Action<string, string> started = TravelStarted;
            if (started != null) started(cityId, "");
            Action<string, string> completed = TravelCompleted;
            if (completed != null) completed(cityId, "");
        }
    }
}
