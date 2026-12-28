using System;

namespace Underlord.Core
{
    /// <summary>
    /// One line in the world feed (plan.html section 03). The "while you were away" digest, the
    /// phone feed and future storylet triggers all read this same stream. type is one of
    /// WorldEventTypes; summary is a short human-readable line.
    /// </summary>
    [Serializable]
    public class WorldEvent
    {
        public long tick;
        public string cityId = "";
        public string type = "";
        public string actorId = "";
        public string targetId = "";
        public string summary = "";

        public WorldEvent()
        {
        }

        public WorldEvent(long tick, string cityId, string type, string actorId, string targetId, string summary)
        {
            this.tick = tick;
            this.cityId = cityId ?? "";
            this.type = type ?? "";
            this.actorId = actorId ?? "";
            this.targetId = targetId ?? "";
            this.summary = summary ?? "";
        }
    }
}
