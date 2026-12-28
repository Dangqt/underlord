using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// The one asset holding every tunable number (plan.html section 06). Wraps the engine-free
    /// BalanceConfig; edit defaults on the asset in Assets/_Project/Data/.
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceConfig", menuName = "Underlord/Data/Balance Config", order = 0)]
    public sealed class BalanceConfigAsset : ScriptableObject
    {
        public BalanceConfig config = new BalanceConfig();
    }
}
