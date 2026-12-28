using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// Production save serializer (plan.html section 07): WorldState -> JsonUtility -> text.
    /// UNVERIFIED against the Unity Editor on this machine (no Editor installed); the pure data
    /// shape is exercised through a proxy serializer in Tools/CoreVerifier.
    /// WorldState contains only primitives, strings, Lists and [Serializable] classes, never a
    /// Dictionary, so it is JsonUtility-safe.
    /// </summary>
    public sealed class JsonUtilitySerializer : ISaveSerializer
    {
        private readonly bool _prettyPrint;

        public JsonUtilitySerializer(bool prettyPrint = false)
        {
            _prettyPrint = prettyPrint;
        }

        public string Serialize(WorldState state)
        {
            return JsonUtility.ToJson(state, _prettyPrint);
        }

        public WorldState Deserialize(string text)
        {
            return JsonUtility.FromJson<WorldState>(text);
        }
    }
}
