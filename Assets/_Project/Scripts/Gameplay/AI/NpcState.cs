namespace Underlord.Gameplay
{
    /// <summary>
    /// The one AI state set shared by every NPC (plan.html section 07): customers, Darlene and
    /// the beat cop are configurations / subclasses of NpcBrain, not separate state machines.
    ///   Idle   - standing / waiting to be given something to do
    ///   Travel - walking to a NavMesh destination
    ///   Buy    - customer at the sale counter (waiting for a turn, then a bottle)
    ///   Work   - worker at a station / cop holding a stop
    ///   Leave  - walking off to despawn and return to the spawner's pool
    /// </summary>
    public enum NpcState
    {
        Idle = 0,
        Travel = 1,
        Buy = 2,
        Work = 3,
        Leave = 4
    }
}
