using System;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Scene-side marker for one business site (plan.html sections 06/07; ashford-greybox.md
    /// section 7: BusinessSite on `Ashford_Geometry/Zone_RustySpur`). It holds NO authoritative
    /// state: CityRuntimeBinder binds it to the BusinessState that lives in the loaded
    /// WorldState (siteId -> BusinessState.siteId, or via BusinessSiteData.sceneBindingId) and
    /// this component only mirrors the fields read-only for other scene scripts / gizmos.
    ///
    /// Refresh() re-reads the mirror from the bound BusinessState (call it after the state moved,
    /// or subscribe to BoundChanged). It never writes to WorldState / CityState.
    /// </summary>
    public sealed class BusinessSite : MonoBehaviour
    {
        [Tooltip("BusinessState.siteId this scene object represents (e.g. the Rusty Spur's site id).")]
        [SerializeField] private string siteId = "";
        [Tooltip("Optional BusinessSiteData.sceneBindingId; used when siteId is empty or does not match a BusinessState directly.")]
        [SerializeField] private string sceneBindingId = "";

        private BusinessState _boundState;

        public string SiteId { get { return siteId; } }

        public string SceneBindingId { get { return sceneBindingId; } }

        /// <summary>True while bound to a BusinessState in the loaded city.</summary>
        public bool IsBound { get; private set; }

        /// <summary>The bound state object (read-only mirror source; do not mutate).</summary>
        public BusinessState BoundState { get { return _boundState; } }

        /// <summary>cityId of the bound CityState ("" when unbound).</summary>
        public string CityId { get; private set; } = "";

        /// <summary>Mirror of BusinessState.owner.</summary>
        public string Owner { get; private set; } = "";

        /// <summary>Mirror of BusinessState.kind.</summary>
        public string Kind { get; private set; } = "";

        /// <summary>Mirror of BusinessState.stockpile (uncollected dirty dollars).</summary>
        public int Stockpile { get; private set; }

        /// <summary>Mirror of BusinessState.integrity.</summary>
        public int Integrity { get; private set; }

        /// <summary>Raised after Bind / Unbind / Refresh changed the mirror.</summary>
        public event Action<BusinessSite> BoundChanged;

        /// <summary>Programmatic id assignment (tests / runtime-built site objects); Mika's scene uses the Inspector fields.</summary>
        public void Configure(string siteId, string sceneBindingId = "")
        {
            this.siteId = siteId ?? "";
            this.sceneBindingId = sceneBindingId ?? "";
        }

        /// <summary>Binds to a BusinessState (read-only mirror). A null state unbinds.</summary>
        public void Bind(BusinessState state, CityState city)
        {
            if (state == null)
            {
                Unbind();
                return;
            }
            _boundState = state;
            CityId = city != null ? (city.cityId ?? "") : "";
            IsBound = true;
            Refresh();
        }

        /// <summary>Re-reads the mirror from the bound BusinessState. No-op when unbound.</summary>
        public void Refresh()
        {
            if (_boundState == null) return;
            Owner = _boundState.owner ?? "";
            Kind = _boundState.kind ?? "";
            Stockpile = _boundState.stockpile;
            Integrity = _boundState.integrity;
            Action<BusinessSite> handler = BoundChanged;
            if (handler != null) handler(this);
        }

        /// <summary>Drops the binding and clears the mirror.</summary>
        public void Unbind()
        {
            bool wasBound = IsBound || _boundState != null;
            _boundState = null;
            IsBound = false;
            CityId = "";
            Owner = "";
            Kind = "";
            Stockpile = 0;
            Integrity = 0;
            if (!wasBound) return;
            Action<BusinessSite> handler = BoundChanged;
            if (handler != null) handler(this);
        }
    }
}
