using UnityEngine;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for EffectData.</summary>
    [CreateAssetMenu(fileName = "Effect", menuName = "Underlord/Data/Effect", order = 2)]
    public sealed class EffectAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public float durationSec;
        public float headScale = 1f;
        public float glowEmission;
        public float hopHeight;
        public GameObject vfxPrefab;

        public EffectData ToData()
        {
            EffectData data = new EffectData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.durationSec = durationSec;
            data.headScale = headScale;
            data.glowEmission = glowEmission;
            data.hopHeight = hopHeight;
            return data;
        }
    }
}
