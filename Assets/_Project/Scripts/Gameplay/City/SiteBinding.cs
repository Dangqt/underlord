using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure siteId resolution shared by CityRuntimeBinder (read-only over WorldState / catalog).
    /// </summary>
    public static class SiteBinding
    {
        /// <summary>
        /// Resolves the BusinessState.siteId for a scene site: direct siteId match, then
        /// BusinessSiteData.sceneBindingId match, then BusinessSiteData.siteId match. "" when none.
        /// </summary>
        public static string ResolveSiteId(string sceneSiteId, string sceneBindingId, WorldCatalog catalog, WorldState state)
        {
            string direct = sceneSiteId ?? "";
            CityState city = null;
            if (!string.IsNullOrEmpty(direct) && state != null && state.FindBusiness(direct, out city) != null)
            {
                return direct;
            }

            string binding = !string.IsNullOrEmpty(sceneBindingId) ? sceneBindingId : direct;
            if (string.IsNullOrEmpty(binding) || catalog == null || catalog.sites == null) return "";

            for (int i = 0; i < catalog.sites.Count; i++)
            {
                BusinessSiteData data = catalog.sites[i];
                if (data == null) continue;
                if (!string.IsNullOrEmpty(data.sceneBindingId) && data.sceneBindingId == binding) return data.siteId ?? "";
                if (!string.IsNullOrEmpty(data.siteId) && data.siteId == binding) return data.siteId;
            }
            return "";
        }
    }
}
