using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Read-only probes for presentation code that needs the active GameManager without living
    /// inside a pure brain (CopBrain's source guard: "CopBrain never touches GameManager").
    /// Both are plain reads - no verbs, no writes, null-safe, never throwing:
    ///   IsWanted()   - Core's investigationState normalised through CheckpointFlow.IsWantedState
    ///                  (true only for wanted / wanted_dead_or_alive; clear, investigating,
    ///                  under_arrest and "no active game" are false).
    ///   GameActive() - a run is loaded (GameManager.Instance with State + player): the ambient
    ///                  town dressing (CityRuntimeBinder: lamp dust + atmosphere) waits for this.
    /// </summary>
    public static class InvestigationProbe
    {
        /// <summary>True when GameManager.Instance has a State and a player (a run is loaded).</summary>
        public static bool GameActive()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                return gm != null && gm.State != null && gm.State.player != null;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>True while Core's investigation state is wanted or wanted_dead_or_alive.</summary>
        public static bool IsWanted()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null || gm.State.player == null) return false;
                return CheckpointFlow.IsWantedState(gm.State.player.investigationState);
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
