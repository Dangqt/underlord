using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// Clears the static GameEvents bus on every play session / domain reload so stale
    /// subscribers never leak between Editor play sessions (plan.html section 10 risks).
    /// </summary>
    public static class CoreRuntimeHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            GameEvents.Reset();
        }
    }
}
