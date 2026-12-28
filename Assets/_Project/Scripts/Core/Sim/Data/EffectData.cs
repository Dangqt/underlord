using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free effect data (plan.html section 06). vfxPrefab lives on EffectAsset.
    /// </summary>
    [Serializable]
    public class EffectData
    {
        public string id = "";
        public string displayName = "";
        public float durationSec = 0f;
        public float headScale = 1f;
        public float glowEmission = 0f;
        public float hopHeight = 0f;
    }
}
