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
    /// Inspector wiring: put it on a scene root (e.g. Ashford_Anchors or a bootstrap) with the
    /// scene's BusinessSite components in `sites`, or leave `sites` empty to use every
    /// BusinessSite in this object's children.
    /// </summary>
    public sealed class CityRuntimeBinder : MonoBehaviour
    {
        [Tooltip("BusinessSite components to bind. Empty: every BusinessSite in children of this object.")]
        [SerializeField] private BusinessSite[] sites = new BusinessSite[0];

        private readonly List<BusinessSite> _resolved = new List<BusinessSite>();

        /// <summary>BusinessSite components this binder manages (after ResolveSites).</summary>
        public int SiteCount { get { return _resolved.Count; } }

        /// <summary>How many sites were bound by the last BindAll().</summary>
        public int BoundCount { get; private set; }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            BindAll();
        }

        private void Start()
        {
            BindAll();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
        }

        private void HandleStateReplaced()
        {
            BindAll();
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
