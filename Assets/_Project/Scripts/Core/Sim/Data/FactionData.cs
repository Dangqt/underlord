using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free faction data (plan.html section 06). aggressionBias is added to the resident
    /// underlink's aggression stat (same 0..100 scale) when the faction rolls to expand or raid.
    /// </summary>
    [Serializable]
    public class FactionData
    {
        public string id = "";
        public string displayName = "";
        public ColorRGBA color = new ColorRGBA(1f, 1f, 1f, 1f);
        public string startingCityId = "";
        public string rivalUnderlinkId = "";
        public int aggressionBias = 0;
    }
}
