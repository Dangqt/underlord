using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// "Loaded vs unloaded" (plan.html section 07): when a city scene is loaded, this component
    /// maps every scene BusinessSite to the BusinessState in WorldState.cities that belongs to
    /// the loaded city. Unloaded cities keep running only the abstract tick in Core, so this is
    /// a read-only binding from scene objects to saved state - it never creates or mutates state.
    ///
    /// Resolution per BusinessSite (SiteBinding.ResolveSiteId):
    ///   1. site.SiteId matches a BusinessState.siteId directly;
    ///   2. else site.SceneBindingId (or SiteId when SceneBindingId is empty) matches a
    ///      BusinessSiteData.sceneBindingId -> that data's siteId;
    ///   3. else site.SceneBindingId / SiteId matches a BusinessSiteData.siteId directly.
    /// No match -> the site is unbound (IsBound false).
    ///
    /// Re-binds on GameEvents.OnStateReplaced (NewGame / LoadGame) and Start (in case the host
    /// booted before OnEnable); refreshes bound mirrors on every WorldEvent.
    ///
    /// Ambient town (AAA Wave 3, presentation only, attached once when the gameplay scene is
    /// active - the run is loaded, InvestigationProbe.GameActive()):
    ///   * street-lamp dust - a looping VFX_StreetDustMotes emitter on every lamp head:
    ///       1. Lamp_Street_1 .. Lamp_Street_4 (the rig's street spot lights; the transform IS
    ///          the lamp head -> zero offset);
    ///       2. StreetLamp_1 .. StreetLamp_4 (the pole/arm/head/lens/light lamp objects; the
    ///          emitter goes on the 'Light' child, else 'Head', else 'Lens', else first child,
    ///          else the root at the +4.2 m head fallback offset);
    ///       3. fallback: any remaining transform whose name contains "Lamp_" and that is, or
    ///          has a direct child "Light", carrying a Light component (skips dressing like
    ///          Motel_Lamp_Shade that has no light head).
    ///     Each lamp head is dressed at most once; a child already named VFX_StreetDustMotes*
    ///     (e.g. authored in the scene or from a previous binder) is left alone. This replaced
    ///     CopBrain's old street-dust retry (a pooled cop no longer owns scene dressing).
    ///   * AmbientTownAtmosphere - one child root ("AmbientTownAtmosphere") holding the parked
    ///     and passing vehicle silhouettes, built once (AmbientTownRules drives dusk, headlight
    ///     fade and traffic timing).
    /// If the run is not loaded yet (title / character select: GameManager.State is null) the
    /// binder retries on Update at the ambientRetrySec cadence and NEVER marks the work done
    /// while inactive (actually-settled only after GameActive() succeeds). After
    /// ambientMaxAttempts timed retries it pauses the timer (AmbientTownPaused, no per-frame
    /// work); OnEnable and every GameEvents.OnStateReplaced restart the bounded retry
    /// (ResetAmbientRetry), so a New Game / Load Game always builds the ambient town however
    /// long the player lingered before it. Once built, later state replaces are no-ops: the
    /// lamp dust is never attached twice and the atmosphere child is never rebuilt.
    ///
    /// Inspector wiring: put it on a scene root (e.g. Ashford_Anchors or a bootstrap) with the
    /// scene's BusinessSite components in `sites`, or leave `sites` empty to use every
    /// BusinessSite in this object's children.
    /// </summary>
    public sealed class CityRuntimeBinder : MonoBehaviour
    {
        /// <summary>Lamp_Street_1 .. Lamp_Street_4 and StreetLamp_1 .. StreetLamp_4 are numbered 1..4.</summary>
        public const int StreetLampCount = 4;
        /// <summary>Lamp head height above a StreetLamp root that has no named head child (m).</summary>
        public const float LampHeadFallbackOffsetY = 4.2f;
        /// <summary>Prefab asset name used for the street lamp dust (VfxSpawner contract).</summary>
        public const string StreetDustPrefab = "VFX_StreetDustMotes";

        [Tooltip("BusinessSite components to bind. Empty: every BusinessSite in children of this object.")]
        [SerializeField] private BusinessSite[] sites = new BusinessSite[0];

        [Header("Ambient town (presentation only, attached once when the run is loaded)")]
        [Tooltip("Attach VFX_StreetDustMotes to the street lamp heads and build the AmbientTownAtmosphere silhouettes.")]
        [SerializeField] private bool ambientTown = true;
        [Tooltip("Seconds between retries while no GameManager run is loaded yet.")]
        [SerializeField] private float ambientRetrySec = 0.5f;
        [Tooltip("Give up waiting for a loaded run after this many retries (0 = retry forever).")]
        [SerializeField] private int ambientMaxAttempts = 40;

        private readonly List<BusinessSite> _resolved = new List<BusinessSite>();
        private readonly List<Transform> _lampAnchors = new List<Transform>();
        private bool _lampDustDone;
        private bool _ambientSettled;
        private bool _ambientIdle;
        private int _ambientAttempts;
        private int _streetLampFxCount;
        private float _nextAmbientAttempt;
        private AmbientTownAtmosphere _atmosphere;

        /// <summary>BusinessSite components this binder manages (after ResolveSites).</summary>
        public int SiteCount { get { return _resolved.Count; } }

        /// <summary>How many sites were bound by the last BindAll().</summary>
        public int BoundCount { get; private set; }

        /// <summary>True: ambient town dressing enabled (Inspector, default true).</summary>
        public bool AmbientTownEnabled { get { return ambientTown; } }

        /// <summary>True once the ambient town work actually ran with a loaded run (or ambientTown is disabled). Never set while waiting for a run.</summary>
        public bool AmbientTownReady { get { return _ambientSettled; } }

        /// <summary>True while the Update retry timer is paused after ambientMaxAttempts inactive tries (idle until a state replace / re-enable restarts it).</summary>
        public bool AmbientTownPaused { get { return _ambientIdle; } }

        /// <summary>Lamp heads that received a VFX_StreetDustMotes attach call (read-out for tests / telemetry).</summary>
        public int StreetLampFxCount { get { return _streetLampFxCount; } }

        /// <summary>The runtime ambient atmosphere child (null before the run is loaded / when disabled).</summary>
        public AmbientTownAtmosphere Atmosphere { get { return _atmosphere; } }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            BindAll();
            ResetAmbientRetry();
            EnsureAmbientTown();
        }

        private void Start()
        {
            BindAll();
            EnsureAmbientTown();
        }

        private void Update()
        {
            if (!ambientTown || _ambientSettled || _ambientIdle) return;
            if (Time.time < _nextAmbientAttempt) return;
            EnsureAmbientTown();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
        }

        private void HandleStateReplaced()
        {
            BindAll();
            ResetAmbientRetry();
            EnsureAmbientTown();
        }

        /// <summary>
        /// Restarts the bounded ambient-town retry budget after it paused (AmbientTownPaused)
        /// while no run was loaded. Called from OnEnable and on every GameEvents.OnStateReplaced
        /// so New Game / Load Game always (re)enters the retry path. Never clears
        /// _ambientSettled: once the lamp dust + atmosphere were built this is a no-op.
        /// </summary>
        public void ResetAmbientRetry()
        {
            _ambientIdle = false;
            _ambientAttempts = 0;
            _nextAmbientAttempt = 0f;
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            for (int i = 0; i < _resolved.Count; i++)
            {
                BusinessSite site = _resolved[i];
                if (site != null && site.IsBound) site.Refresh();
            }
        }

        /// <summary>Programmatic wiring (tests / runtime-built scenes); Mika's scene uses the Inspector list.</summary>
        public void Configure(BusinessSite[] siteList)
        {
            sites = siteList ?? new BusinessSite[0];
            _resolved.Clear();
        }

        /// <summary>
        /// Resolves the managed sites and (re)binds each one to GameManager.Instance.State.
        /// Safe to call anytime; does nothing state-wise when no GameManager/State exists.
        /// </summary>
        public void BindAll()
        {
            ResolveSites();
            GameManager gm = GameManager.Instance;
            WorldState state = gm != null ? gm.State : null;
            WorldCatalog catalog = gm != null ? gm.Catalog : null;

            int bound = 0;
            for (int i = 0; i < _resolved.Count; i++)
            {
                BusinessSite site = _resolved[i];
                if (site == null) continue;

                BusinessState business = null;
                CityState city = null;
                if (state != null)
                {
                    string targetSiteId = SiteBinding.ResolveSiteId(site.SiteId, site.SceneBindingId, catalog, state);
                    if (!string.IsNullOrEmpty(targetSiteId)) business = state.FindBusiness(targetSiteId, out city);
                }

                if (business != null)
                {
                    site.Bind(business, city);
                    bound++;
                }
                else
                {
                    site.Unbind();
                }
            }
            BoundCount = bound;
        }

        /// <summary>Refreshes every bound site's read-only mirror from its BusinessState.</summary>
        public void RefreshBound()
        {
            for (int i = 0; i < _resolved.Count; i++)
            {
                BusinessSite site = _resolved[i];
                if (site != null && site.IsBound) site.Refresh();
            }
        }

        // ------------------------------------------------------------------ ambient town (presentation)

        /// <summary>
        /// One-stop ambient town entry: when a run is loaded, dresses the street lamp heads with
        /// VFX_StreetDustMotes (once) and builds the AmbientTownAtmosphere child (once). Safe to
        /// call at any time. While no run is loaded (title / character select) it counts the
        /// wait and, once ambientMaxAttempts timed retries are spent, pauses the Update timer
        /// (AmbientTownPaused) WITHOUT settling - a later state replace / re-enable restarts
        /// the retry and the ambient town still builds. Edit mode: no-op. ambientTown off:
        /// settled immediately (nothing to do).
        /// </summary>
        public void EnsureAmbientTown()
        {
            if (!ambientTown)
            {
                _ambientSettled = true;
                return;
            }
            if (_ambientSettled) return;
            if (!Application.isPlaying) return;
            if (!InvestigationProbe.GameActive())
            {
                // No run yet (title / character select): never settle here, or a player who
                // lingers longer than ambientMaxAttempts * ambientRetrySec would lose the whole
                // ambient town for the scene. Count the wait, then idle cheaply until a state
                // replace / re-enable calls ResetAmbientRetry().
                _ambientAttempts++;
                _nextAmbientAttempt = Time.time + (ambientRetrySec > 0f ? ambientRetrySec : 0.5f);
                if (ambientMaxAttempts > 0 && _ambientAttempts >= ambientMaxAttempts) _ambientIdle = true;
                return;
            }
            _ambientSettled = true;
            _ambientIdle = false;
            _ambientAttempts = 0;
            if (!_lampDustDone)
            {
                _lampDustDone = true;
                AttachStreetLampDust();
            }
            EnsureAtmosphere();
        }

        /// <summary>
        /// Attaches VFX_StreetDustMotes once per street lamp head (Lamp_Street_1..4, StreetLamp_1..4
        /// and the *Lamp_* light-head fallback). Returns the number of lamp heads targeted; a lamp
        /// that already carries a VFX_StreetDustMotes child is skipped. Never attaches twice.
        /// </summary>
        public int AttachStreetLampDust()
        {
            if (_lampDustDone && _streetLampFxCount > 0) return _streetLampFxCount;
            _lampDustDone = true;
            _lampAnchors.Clear();
            int attached = 0;

            for (int i = 1; i <= StreetLampCount; i++)
            {
                GameObject lamp = GameObject.Find("Lamp_Street_" + i);
                if (lamp == null || lamp.transform == null) continue;
                if (TryAttachLampDust(lamp.transform, Vector3.zero)) attached++;
            }

            for (int i = 1; i <= StreetLampCount; i++)
            {
                GameObject root = GameObject.Find("StreetLamp_" + i);
                if (root == null || root.transform == null) continue;
                Transform anchor;
                Vector3 offset;
                ResolveStreetLampHead(root.transform, out anchor, out offset);
                if (TryAttachLampDust(anchor, offset)) attached++;
            }

            Transform[] all = null;
            try { all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude); }
            catch (Exception) { all = null; }
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null || string.IsNullOrEmpty(t.name)) continue;
                    if (t.name.IndexOf("Lamp_", StringComparison.Ordinal) < 0) continue;
                    Transform head = FindLightHead(t);
                    if (head == null) continue;
                    if (TryAttachLampDust(head, Vector3.zero)) attached++;
                }
            }

            _streetLampFxCount = attached;
            return _streetLampFxCount;
        }

        /// <summary>Child root of the ambient atmosphere (created once, destroyed with this object).</summary>
        public AmbientTownAtmosphere EnsureAtmosphere()
        {
            if (_atmosphere != null) return _atmosphere;
            GameObject go = new GameObject(AmbientTownAtmosphere.RootName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            AmbientTownAtmosphere atmosphere = go.AddComponent<AmbientTownAtmosphere>();
            if (atmosphere == null)
            {
                Destroy(go);
                return null;
            }
            atmosphere.Build();
            _atmosphere = atmosphere;
            return _atmosphere;
        }

        /// <summary>
        /// Lamp head anchor for a StreetLamp_N root: 'Light' child (the emitter), else 'Head',
        /// else 'Lens', else the first child, else the root itself lifted by
        /// LampHeadFallbackOffsetY. Null root -> null anchor.
        /// </summary>
        public static void ResolveStreetLampHead(Transform lampRoot, out Transform anchor, out Vector3 offset)
        {
            anchor = lampRoot;
            offset = new Vector3(0f, LampHeadFallbackOffsetY, 0f);
            if (lampRoot == null) return;
            Transform light = lampRoot.Find("Light");
            if (light != null)
            {
                anchor = light;
                offset = Vector3.zero;
                return;
            }
            Transform head = lampRoot.Find("Head");
            if (head != null)
            {
                anchor = head;
                offset = Vector3.zero;
                return;
            }
            Transform lens = lampRoot.Find("Lens");
            if (lens != null)
            {
                anchor = lens;
                offset = Vector3.zero;
                return;
            }
            if (lampRoot.childCount > 0)
            {
                Transform first = lampRoot.GetChild(0);
                if (first != null)
                {
                    anchor = first;
                    offset = Vector3.zero;
                }
            }
        }

        /// <summary>Transform carrying a Light for a *Lamp_* candidate: itself, or its direct child 'Light'.</summary>
        private static Transform FindLightHead(Transform candidate)
        {
            if (candidate == null) return null;
            if (candidate.GetComponent<Light>() != null) return candidate;
            Transform light = candidate.Find("Light");
            if (light != null && light.GetComponent<Light>() != null) return light;
            return null;
        }

        private bool TryAttachLampDust(Transform anchor, Vector3 offset)
        {
            if (anchor == null) return false;
            if (_lampAnchors.Contains(anchor)) return false;
            _lampAnchors.Add(anchor);
            if (HasStreetDustChild(anchor)) return false;
            VfxSpawner.Attach(StreetDustPrefab, anchor, offset, 1f, 0f);
            return true;
        }

        private static bool HasStreetDustChild(Transform anchor)
        {
            int count = anchor.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform child = anchor.GetChild(i);
                if (child == null || string.IsNullOrEmpty(child.name)) continue;
                if (child.name.StartsWith(StreetDustPrefab, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void ResolveSites()
        {
            _resolved.Clear();
            if (sites != null && sites.Length > 0)
            {
                for (int i = 0; i < sites.Length; i++)
                {
                    if (sites[i] != null && !_resolved.Contains(sites[i])) _resolved.Add(sites[i]);
                }
                return;
            }
            BusinessSite[] found = GetComponentsInChildren<BusinessSite>(true);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null) _resolved.Add(found[i]);
            }
        }
    }

}
