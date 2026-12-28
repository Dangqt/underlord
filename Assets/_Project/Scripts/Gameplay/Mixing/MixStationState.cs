namespace Underlord.Gameplay
{
    /// <summary>
    /// MixStation flow (plan.html section 07): Empty -> BaseLoaded -> Adding -> Shaking -> Ready,
    /// then Collect() returns the batch and the station is Empty again.
    /// </summary>
    public enum MixStationState
    {
        Empty = 0,
        BaseLoaded = 1,
        Adding = 2,
        Shaking = 3,
        Ready = 4
    }
}
