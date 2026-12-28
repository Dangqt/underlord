using System;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>Travel state of a city node on the map (docs/narrative/hud-spec.md § 12).</summary>
    public enum MapNodeStatus
    {
        Current = 0,
        Available = 1,
        Locked = 2
    }

    /// <summary>Centre-origin position of a node inside the map area (pixels).</summary>
    public struct MapPoint
    {
        public float x;
        public float y;
    }

    /// <summary>
    /// Pure, engine-free text and layout helpers for the world map (no UnityEngine types, no
    /// Core types): node status text, lock line, travel button label, name/detail lines, hint and
    /// map-position mapping. The controller supplies current/unlocked flags from
    /// ProgressionSystem/CityData; this class holds no balance numbers and no city names.
    /// </summary>
    public static class MapFormat
    {
        public const string Title = "Map";
        public const string CurrentText = "You are here";
        public const string TravelText = "Travel";
        public const string ControlsHint = "[Arrows] move \u00B7 [Enter] travel \u00B7 [Esc] close";
        public const string NoTravelHint = " \u00B7 no city available to travel to";
        public const string Separator = " \u00B7 ";

        /// <summary>Current city wins over locked/unlocked; otherwise unlocked -> Available, else Locked.</summary>
        public static MapNodeStatus StatusOf(bool isCurrent, bool unlocked)
        {
            if (isCurrent) return MapNodeStatus.Current;
            return unlocked ? MapNodeStatus.Available : MapNodeStatus.Locked;
        }

        /// <summary>"Requires Level N" (N clamped to at least 1).</summary>
        public static string LockLine(int unlockLevel)
        {
            if (unlockLevel < 1) unlockLevel = 1;
            return "Requires Level " + unlockLevel.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Text carried by the node: "You are here" | "Travel" | "Requires Level N".</summary>
        public static string NodeStateText(MapNodeStatus status, int unlockLevel)
        {
            switch (status)
            {
                case MapNodeStatus.Current: return CurrentText;
                case MapNodeStatus.Available: return TravelText;
                default: return LockLine(unlockLevel);
            }
        }

        /// <summary>
        /// Label shown on the travel button for the node. Same words as NodeStateText, so one Text
        /// per node carries both the button label and the state (never colour-only).
        /// </summary>
        public static string TravelButtonLabel(MapNodeStatus status, int unlockLevel)
        {
            return NodeStateText(status, unlockLevel);
        }

        /// <summary>Node name; the highlighted node gets a leading "&gt; " marker so focus is not colour-only.</summary>
        public static string NodeName(string displayName, string cityId, bool highlighted)
        {
            string name = displayName == null ? "" : displayName.Trim();
            if (name.Length == 0) name = cityId == null ? "" : cityId.Trim();
            if (name.Length == 0) name = "(unnamed city)";
            return highlighted ? "> " + name : name;
        }

        /// <summary>"Reds · Threat 2"; omits the threat part when threat &lt;= 0, "" when both are empty.</summary>
        public static string NodeDetailText(string factionName, int threat)
        {
            string faction = factionName == null ? "" : factionName.Trim();
            if (threat <= 0) return faction;
            string threatText = "Threat " + threat.ToString(CultureInfo.InvariantCulture);
            return faction.Length == 0 ? threatText : faction + Separator + threatText;
        }

        /// <summary>Trims a Core travel error; "" hides the error line.</summary>
        public static string ErrorLine(string error)
        {
            return error == null ? "" : error.Trim();
        }

        /// <summary>Control hint; adds a note when no city can be travelled to right now.</summary>
        public static string HintLine(bool anyTravelable)
        {
            return anyTravelable ? ControlsHint : ControlsHint + NoTravelHint;
        }

        /// <summary>
        /// Maps a normalised CityData.mapPosition (0..1, origin bottom-left) to a centre-origin
        /// anchoredPosition inside a map area of the given pixel size: 0.5, 0.5 -> (0, 0).
        /// Values clamp to 0..1; NaN counts as 0.5 (centre); a negative / non-finite area gives 0.
        /// </summary>
        public static MapPoint NodePoint(float mapX, float mapY, float areaWidth, float areaHeight)
        {
            float w = SanitizeSize(areaWidth);
            float h = SanitizeSize(areaHeight);
            MapPoint p;
            p.x = (Normalize01(mapX) - 0.5f) * w;
            p.y = (Normalize01(mapY) - 0.5f) * h;
            return p;
        }

        private static float Normalize01(float value)
        {
            if (float.IsNaN(value)) return 0.5f;
            if (value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }

        private static float SanitizeSize(float size)
        {
            if (float.IsNaN(size) || float.IsInfinity(size) || size < 0f) return 0f;
            return size;
        }
    }
}
