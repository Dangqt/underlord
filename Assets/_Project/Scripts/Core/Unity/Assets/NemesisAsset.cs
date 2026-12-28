using UnityEngine;

namespace Underlord.Core
{
    /// <summary>L8 nemesis asset (one of 6 in GameDatabase.nemeses). Wraps the engine-free NemesisData contract.</summary>
    [CreateAssetMenu(fileName = "Nemesis", menuName = "Underlord/Data/Nemesis", order = 25)]
    public sealed class NemesisAsset : ScriptableObject
    {
        public string id;
        public string archetypeId;
        public string displayName;
        public string traitId;
        public string homeCityId;
        public string description;

        public NemesisData ToData()
        {
            NemesisData data = new NemesisData();
            data.id = id ?? "";
            data.archetypeId = archetypeId ?? "";
            data.displayName = displayName ?? "";
            data.traitId = traitId ?? "";
            data.homeCityId = homeCityId ?? "";
            data.description = description ?? "";
            return data;
        }
    }
}
