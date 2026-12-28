namespace Underlord.Gameplay
{
    /// <summary>
    /// Result stamp of the SWEET SPOT shake lock (docs/art/minigames.md section 5):
    /// Perfect = shakeQuality 1.2, Good = 1.0, Miss = 0.8. None = no lock yet / reset.
    /// </summary>
    public enum ShakeStamp
    {
        None = 0,
        Perfect = 1,
        Good = 2,
        Miss = 3
    }
}
