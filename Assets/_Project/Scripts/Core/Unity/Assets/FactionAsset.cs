using UnityEngine;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for FactionData.</summary>
    [CreateAssetMenu(fileName = "Faction", menuName = "Underlord/Data/Faction", order = 6)]
    public sealed class FactionAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public Color color = Color.white;
        public string startingCityId;
        public string rivalUnderlinkId;
        public int aggressionBias;

        public FactionData ToData()
        {
            FactionData data = new FactionData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.color = new ColorRGBA(color.r, color.g, color.b, color.a);
            data.startingCityId = startingCityId ?? "";
            data.rivalUnderlinkId = rivalUnderlinkId ?? "";
            data.aggressionBias = aggressionBias;
            return data;
        }
    }
}
