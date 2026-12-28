using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// Optional real-time tick pump: accumulates unscaled time and calls GameManager.AdvanceTick
    /// every GameClock.SecondsPerTickReal(cfg) seconds (BalanceConfig.secondsPerTickReal = 10 s =
    /// 1 in-game hour, clamped to at least 1 s). At most BalanceConfig.maxTicksPerFrameGuard (64)
    /// ticks are simulated per rendered frame so a long hitch cannot spiral. Menus do not pause it
    /// because it uses unscaled time. Assign `host` (CoreHost) in the scene.
    /// No tunable numbers live here: both values come from BalanceConfig / GameClock.
    /// UNVERIFIED against the Unity Editor on this machine.
    /// </summary>
    public sealed class CoreTickDriver : MonoBehaviour
    {
        [SerializeField] private CoreHost host;
        [SerializeField] private bool run = true;

        private float _accumulator;

        public void SetHost(CoreHost coreHost)
        {
            host = coreHost;
        }

        private void Update()
        {
            if (!run || host == null || host.Manager == null || host.Manager.State == null) return;
            BalanceConfig cfg = host.Manager.Config;
            float step = GameClock.SecondsPerTickReal(cfg);
            int maxTicksPerFrame = cfg.maxTicksPerFrameGuard;
            _accumulator += Time.unscaledDeltaTime;
            int ticks = 0;
            while (_accumulator >= step && ticks < maxTicksPerFrame)
            {
                _accumulator -= step;
                host.Manager.AdvanceTick();
                ticks++;
            }
        }
    }
}
