using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.Core
{
    /// <summary>
    /// Wave G — metadata of one save slot as shown in the Main Menu / Pause slot list.
    /// exists is true only for a readable save (header parsed, or a legacy save that loads);
    /// a slot with content that cannot be read reports exists=false, corrupt=true, error="...".
    /// </summary>
    public sealed class SaveSlotInfo
    {
        public string slotId = "";
        public bool exists = false;
        public bool corrupt = false;
        public bool legacy = false;       // the legacy "save" slot (read fallback for Continue)
        public string error = "";
        public long savedAtUtcSeconds = 0; // injected wall clock at save time (0 when no clock was supplied)
        public string savedAtUtcText = ""; // ISO-ish UTC text of savedAtUtcSeconds ("" when 0)
        public long tick = 0;
        public int day = 0;
        public int hour = 0;
        public int schemaVersion = 0;
        public int cleanCash = 0;
        public int dirtyCash = 0;
        public int respect = 0;
        public int level = 0;
        public int xp = 0;
        public string cityId = "";
        public string cityName = "";
        public string characterId = "";
        public string characterName = "";
        public int sizeBytes = 0;
        /// <summary>In-game timestamp text: "Day 3 · 07:00" ("" when empty).</summary>
        public string timeText = "";
    }

    /// <summary>
    /// Wave G — multi-slot saves over the existing SaveSystem/ISaveStore. Engine-free; works with
    /// the same store as SaveSystem (Unity: FileSaveStore writes one JSON file per slot key under
    /// Application.persistentDataPath: autosave.json, slot1.json .. slot5.json, save.json).
    ///
    /// Slot ids: "autosave" + "slot1".."slot5" (ListSlots returns those six in that order). The
    /// legacy "save" slot (SaveSystem.DefaultSlot) is kept as a READ fallback for Continue:
    /// LatestSlot() considers it together with the six slots, InspectSlot("save") / Load("save")
    /// work, and the legacy file format is untouched (a plain WorldState JSON, still loadable by
    /// SaveSystem.Load()).
    ///
    /// Metadata: Save() writes the state through SaveSystem (no schema / state change) and a tiny
    /// sidecar per slot in the same store (key = slotId + "__meta") holding the wall-clock
    /// timestamp and tick. InspectSlot reads the sidecar when present and otherwise summarises
    /// the slot's JSON header fields directly (schemaVersion / tickIndex / lastSimUtc and the
    /// player's level, xp, respect, cleanCash, dirtyCash, currentCityId, characterId) WITHOUT
    /// building or migrating a WorldState; only if the header cannot be read does it fall back to
    /// a full SaveSystem.Load() (missing sidecar timestamps then fall back to lastSimUtc).
    /// ListSlots / InspectSlot never throw: unreadable content is reported as corrupt.
    /// </summary>
    public sealed class SaveSlotManager
    {
        public const string AutosaveSlot = "autosave";
        public const string LegacySlot = "save";
        public const string MetaSuffix = "__meta";

        /// <summary>The six listed slots in display order.</summary>
        public static readonly string[] SlotIds = { "autosave", "slot1", "slot2", "slot3", "slot4", "slot5" };
        /// <summary>The five manual save slots.</summary>
        public static readonly string[] ManualSlotIds = { "slot1", "slot2", "slot3", "slot4", "slot5" };

        private readonly SaveSystem _saves;
        private readonly WorldCatalog _catalog;
        private readonly BalanceConfig _config;
        private readonly Func<long> _utcNow;

        public string LastError { get; private set; }

        public SaveSlotManager(SaveSystem saves, WorldCatalog catalog = null, BalanceConfig config = null, Func<long> utcNowSeconds = null)
        {
            _saves = saves ?? throw new ArgumentNullException(nameof(saves));
            _catalog = catalog;
            _config = config ?? new BalanceConfig();
            _utcNow = utcNowSeconds;
            LastError = "";
        }

        public SaveSystem Saves { get { return _saves; } }

        /// <summary>True when slotId is one of the six slot ids or the legacy "save" slot.</summary>
        public static bool IsKnownSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return false;
            if (slotId == LegacySlot) return true;
            for (int i = 0; i < SlotIds.Length; i++) if (SlotIds[i] == slotId) return true;
            return false;
        }

        /// <summary>All six slots in display order (existing or not). Never throws.</summary>
        public List<SaveSlotInfo> ListSlots()
        {
            List<SaveSlotInfo> list = new List<SaveSlotInfo>();
            for (int i = 0; i < SlotIds.Length; i++) list.Add(InspectSlot(SlotIds[i]));
            return list;
        }

        /// <summary>Reads one slot's metadata. Never throws; missing slot -> exists=false; unreadable -> corrupt=true.</summary>
        public SaveSlotInfo InspectSlot(string slotId)
        {
            SaveSlotInfo info = new SaveSlotInfo();
            info.slotId = slotId ?? "";
            info.legacy = info.slotId == LegacySlot;
            if (string.IsNullOrEmpty(info.slotId))
            {
                info.corrupt = true;
                info.error = "no slot id";
                return info;
            }
            ISaveStore store = _saves.Store;
            string text;
            try
            {
                if (!store.Exists(info.slotId)) return info;
                text = store.Read(info.slotId);
            }
            catch (Exception ex)
            {
                info.corrupt = true;
                info.error = ex.Message ?? "read failed";
                return info;
            }
            if (string.IsNullOrEmpty(text))
            {
                info.corrupt = true;
                info.error = "save in slot '" + info.slotId + "' is empty";
                return info;
            }

            long metaSavedAt = 0;
            long metaTick = -1;
            bool hasMeta = false;
            try
            {
                string metaKey = info.slotId + MetaSuffix;
                if (store.Exists(metaKey))
                {
                    string meta = store.Read(metaKey);
                    hasMeta = ParseMeta(meta, out metaSavedAt, out metaTick);
                }
            }
            catch (Exception)
            {
                hasMeta = false;
            }

            SaveHeader header;
            bool headerOk = TryReadHeader(text, out header);
            if (headerOk)
            {
                info.exists = true;
                info.schemaVersion = header.schemaVersion;
                info.tick = header.tickIndex;
                info.day = GameClock.DayOf(header.tickIndex, _config);
                info.hour = GameClock.HourOf(header.tickIndex, _config);
                info.cleanCash = header.cleanCash;
                info.dirtyCash = header.dirtyCash;
                info.respect = header.respect;
                info.level = header.level;
                info.xp = header.xp;
                info.cityId = header.currentCityId ?? "";
                info.characterId = header.characterId ?? "";
                info.savedAtUtcSeconds = hasMeta ? metaSavedAt : header.lastSimUtc;
                if (hasMeta && metaTick >= 0) info.tick = metaTick;
            }
            else
            {
                // Unusual serializer output: fall back to a real load (in memory only; never writes).
                SaveLoadResult load = _saves.Load(info.slotId);
                if (!load.success || load.state == null || load.state.player == null)
                {
                    info.corrupt = true;
                    info.error = string.IsNullOrEmpty(load.error) ? "unreadable save" : load.error;
                    return info;
                }
                WorldState st = load.state;
                info.exists = true;
                info.schemaVersion = st.schemaVersion;
                info.tick = st.tickIndex;
                info.day = GameClock.DayOf(st.tickIndex, _config);
                info.hour = GameClock.HourOf(st.tickIndex, _config);
                info.cleanCash = st.player.cleanCash;
                info.dirtyCash = st.player.dirtyCash;
                info.respect = st.player.respect;
                info.level = st.player.level;
                info.xp = st.player.xp;
                info.cityId = st.player.currentCityId ?? "";
                info.characterId = st.player.characterId ?? "";
                info.savedAtUtcSeconds = hasMeta ? metaSavedAt : st.lastSimUtc;
            }

            info.cityName = CityNameOf(info.cityId);
            info.characterName = CharacterNameOf(info.characterId);
            info.sizeBytes = Encoding.UTF8.GetByteCount(text);
            info.timeText = "Day " + info.day.ToString(CultureInfo.InvariantCulture) + " \u00b7 " + SleepSummaryFormat.HourText(info.hour);
            if (info.savedAtUtcSeconds > 0) info.savedAtUtcText = FormatUtcSeconds(info.savedAtUtcSeconds);
            return info;
        }

        /// <summary>
        /// Pure Unix-seconds -> "yyyy-MM-dd HH:mm:ss UTC" conversion (civil-from-days; no BCL
        /// clock / DateTime calls in Core/Sim). "" for non-positive input.
        /// </summary>
        public static string FormatUtcSeconds(long unixSeconds)
        {
            if (unixSeconds <= 0) return "";
            long days = unixSeconds / 86400;
            long rem = unixSeconds % 86400;
            int hour = (int)(rem / 3600);
            int minute = (int)((rem % 3600) / 60);
            int second = (int)(rem % 60);
            long z = days + 719468;
            long era = (z >= 0 ? z : z - 146096) / 146097;
            long doe = z - era * 146097;
            long yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
            long y = yoe + era * 400;
            long doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
            long mp = (5 * doy + 2) / 153;
            int d = (int)(doy - (153 * mp + 2) / 5 + 1);
            int m = (int)(mp < 10 ? mp + 3 : mp - 9);
            if (m <= 2) y++;
            return y.ToString("0000", CultureInfo.InvariantCulture) + "-"
                + m.ToString("00", CultureInfo.InvariantCulture) + "-"
                + d.ToString("00", CultureInfo.InvariantCulture) + " "
                + hour.ToString("00", CultureInfo.InvariantCulture) + ":"
                + minute.ToString("00", CultureInfo.InvariantCulture) + ":"
                + second.ToString("00", CultureInfo.InvariantCulture) + " UTC";
        }

        private string CityNameOf(string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return "";
            CityData c = _catalog != null ? _catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : cityId;
        }

        private string CharacterNameOf(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return "";
            if (_catalog != null)
            {
                PlayableCharacterData ch = _catalog.FindPlayableCharacter(characterId);
                if (ch != null && !string.IsNullOrEmpty(ch.displayName)) return ch.displayName;
            }
            return characterId;
        }

        /// <summary>
        /// Writes the state to a slot (one of the six ids, or the legacy "save") through
        /// SaveSystem, then stamps the slot's metadata sidecar (wall clock + tick). Returns false
        /// with LastError when the slot is unknown or the write fails.
        /// </summary>
        public bool Save(string slotId, WorldState state, GameManager gm = null)
        {
            LastError = "";
            if (!IsKnownSlot(slotId))
            {
                LastError = "unknown slot: '" + (slotId ?? "") + "'";
                return false;
            }
            WorldState target = state ?? (gm != null ? gm.State : null);
            if (target == null)
            {
                LastError = "state is null";
                return false;
            }
            if (!_saves.Save(target, slotId))
            {
                LastError = _saves.LastError;
                return false;
            }
            try
            {
                long now = _utcNow != null ? _utcNow() : 0L;
                string meta = "v1;savedAt=" + now.ToString(CultureInfo.InvariantCulture)
                    + ";tick=" + target.tickIndex.ToString(CultureInfo.InvariantCulture)
                    + ";schema=" + target.schemaVersion.ToString(CultureInfo.InvariantCulture) + ";";
                _saves.Store.Write(slotId + MetaSuffix, meta);
            }
            catch (Exception)
            {
                // Metadata is advisory; the save itself succeeded.
            }
            return true;
        }

        /// <summary>Low-level load of a slot through SaveSystem (no GameManager state swap / catch-up — use GameManager.LoadGame(slotId) for that).</summary>
        public SaveLoadResult Load(string slotId)
        {
            if (!IsKnownSlot(slotId))
            {
                SaveLoadResult bad = new SaveLoadResult();
                bad.error = "unknown slot: '" + (slotId ?? "") + "'";
                return bad;
            }
            return _saves.Load(slotId);
        }

        /// <summary>Deletes a slot and its metadata sidecar. Returns false only when the delete throws.</summary>
        public bool Delete(string slotId)
        {
            LastError = "";
            if (!IsKnownSlot(slotId))
            {
                LastError = "unknown slot: '" + (slotId ?? "") + "'";
                return false;
            }
            bool ok = _saves.DeleteSave(slotId);
            if (!ok) LastError = _saves.LastError;
            try
            {
                _saves.Store.Delete(slotId + MetaSuffix);
            }
            catch (Exception)
            {
                // Sidecar already gone / unreadable: the save slot itself is deleted.
            }
            return ok;
        }

        /// <summary>
        /// The newest existing save among autosave, slot1..slot5 and the legacy "save" slot
        /// (highest savedAtUtcSeconds, then highest tick; ties keep the SlotIds order, legacy
        /// last). Returns "" when there is no readable save anywhere.
        /// </summary>
        public string LatestSlot()
        {
            string bestSlot = "";
            SaveSlotInfo best = null;
            for (int i = 0; i < SlotIds.Length; i++)
            {
                SaveSlotInfo info = InspectSlot(SlotIds[i]);
                if (!info.exists) continue;
                if (best == null || IsNewer(info, best))
                {
                    best = info;
                    bestSlot = info.slotId;
                }
            }
            SaveSlotInfo legacy = InspectSlot(LegacySlot);
            if (legacy.exists && (best == null || IsNewer(legacy, best)))
            {
                best = legacy;
                bestSlot = legacy.slotId;
            }
            return bestSlot;
        }

        /// <summary>True when there is any readable save (LatestSlot() != "").</summary>
        public bool HasAnySave
        {
            get { return LatestSlot().Length > 0; }
        }

        /// <summary>Loads the newest save through SaveSystem (low-level; see Load). Empty SaveLoadResult + error when none exists.</summary>
        public SaveLoadResult LoadLatest()
        {
            string slot = LatestSlot();
            if (slot.Length == 0)
            {
                SaveLoadResult none = new SaveLoadResult();
                none.error = "no saves";
                return none;
            }
            return Load(slot);
        }

        /// <summary>
        /// Autosave (slot "autosave"): GameManager.Sleep() calls this once it has woken to 07:00.
        /// Returns false with LastError when the save fails.
        /// </summary>
        public bool Autosave(GameManager gm)
        {
            if (gm == null || gm.State == null)
            {
                LastError = "state is null";
                return false;
            }
            return Save(AutosaveSlot, gm.State, gm);
        }

        /// <summary>Autosave a bare WorldState to slot "autosave".</summary>
        public bool Autosave(WorldState state)
        {
            return Save(AutosaveSlot, state, null);
        }

        private static bool IsNewer(SaveSlotInfo candidate, SaveSlotInfo current)
        {
            if (candidate.savedAtUtcSeconds != current.savedAtUtcSeconds) return candidate.savedAtUtcSeconds > current.savedAtUtcSeconds;
            return candidate.tick > current.tick;
        }

        // ------------------------------------------------------------------ sidecar metadata

        private static bool ParseMeta(string meta, out long savedAt, out long tick)
        {
            savedAt = 0;
            tick = -1;
            if (string.IsNullOrEmpty(meta)) return false;
            bool any = false;
            string[] parts = meta.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = part.Substring(0, eq).Trim();
                string value = part.Substring(eq + 1).Trim();
                if (key == "savedAt")
                {
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out savedAt)) any = true;
                }
                else if (key == "tick")
                {
                    long t;
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out t)) tick = t;
                }
                else if (key == "v")
                {
                    any = true;
                }
            }
            return any;
        }

        // ------------------------------------------------------------------ JSON header reader

        private struct SaveHeader
        {
            public int schemaVersion;
            public long tickIndex;
            public long lastSimUtc;
            public int level;
            public int xp;
            public int respect;
            public int cleanCash;
            public int dirtyCash;
            public string currentCityId;
            public string characterId;
        }

        /// <summary>
        /// Reads the handful of header fields from a WorldState JSON text without building the
        /// state: top-level schemaVersion / tickIndex / lastSimUtc and the player object's level,
        /// xp, respect, cleanCash, dirtyCash, currentCityId, characterId.
        /// </summary>
        private static bool TryReadHeader(string text, out SaveHeader header)
        {
            header = new SaveHeader();
            if (string.IsNullOrEmpty(text)) return false;
            string trimmed = text.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '{') return false;
            int p = 0;
            int schema;
            if (!TryReadInt(text, ref p, "\"schemaVersion\"", out schema)) return false;
            long tick;
            p = 0;
            if (!TryReadLong(text, ref p, "\"tickIndex\"", out tick)) return false;
            long lastSim;
            p = 0;
            if (!TryReadLong(text, ref p, "\"lastSimUtc\"", out lastSim)) return false;
            int playerStart = text.IndexOf("\"player\"", StringComparison.Ordinal);
            if (playerStart < 0) return false;
            int brace = text.IndexOf('{', playerStart);
            if (brace < 0) return false;
            int playerEnd = FindObjectEnd(text, brace);
            if (playerEnd < 0) return false;
            int q = brace;
            int level, xp, respect, clean, dirty;
            if (!TryReadInt(text, ref q, "\"level\"", out level, playerEnd)) return false;
            q = brace;
            if (!TryReadInt(text, ref q, "\"xp\"", out xp, playerEnd)) return false;
            q = brace;
            if (!TryReadInt(text, ref q, "\"respect\"", out respect, playerEnd)) return false;
            q = brace;
            if (!TryReadInt(text, ref q, "\"cleanCash\"", out clean, playerEnd)) return false;
            q = brace;
            if (!TryReadInt(text, ref q, "\"dirtyCash\"", out dirty, playerEnd)) return false;
            string cityId, characterId;
            q = brace;
            if (!TryReadString(text, ref q, "\"currentCityId\"", out cityId, playerEnd)) return false;
            q = brace;
            if (!TryReadString(text, ref q, "\"characterId\"", out characterId, playerEnd)) return false;

            header.schemaVersion = schema;
            header.tickIndex = tick;
            header.lastSimUtc = lastSim;
            header.level = level;
            header.xp = xp;
            header.respect = respect;
            header.cleanCash = clean;
            header.dirtyCash = dirty;
            header.currentCityId = cityId;
            header.characterId = characterId;
            return true;
        }

        private static int FindObjectEnd(string text, int openBrace)
        {
            int depth = 0;
            bool inString = false;
            for (int i = openBrace; i < text.Length; i++)
            {
                char c = text[i];
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') { inString = true; continue; }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        private static int FindKey(string text, string quotedKey, int from, int limit)
        {
            int end = limit < 0 || limit > text.Length ? text.Length : limit;
            int idx = text.IndexOf(quotedKey, Math.Min(from, end), StringComparison.Ordinal);
            if (idx < 0 || idx >= end) return -1;
            return idx;
        }

        private static bool TryReadInt(string text, ref int from, string quotedKey, out int value, int limit = -1)
        {
            value = 0;
            int idx = FindKey(text, quotedKey, from, limit);
            if (idx < 0) return false;
            int i = idx + quotedKey.Length;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\n' || text[i] == '\r')) i++;
            if (i >= text.Length || text[i] != ':') return false;
            i++;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\n' || text[i] == '\r')) i++;
            int start = i;
            if (i < text.Length && (text[i] == '-' || text[i] == '+')) i++;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
            if (i == start) return false;
            if (!int.TryParse(text.Substring(start, i - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return false;
            from = i;
            return true;
        }

        private static bool TryReadLong(string text, ref int from, string quotedKey, out long value, int limit = -1)
        {
            value = 0;
            int idx = FindKey(text, quotedKey, from, limit);
            if (idx < 0) return false;
            int i = idx + quotedKey.Length;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\n' || text[i] == '\r')) i++;
            if (i >= text.Length || text[i] != ':') return false;
            i++;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\n' || text[i] == '\r')) i++;
            int start = i;
            if (i < text.Length && (text[i] == '-' || text[i] == '+')) i++;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
            if (i == start) return false;
            if (!long.TryParse(text.Substring(start, i - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return false;
            from = i;
            return true;
        }

        private static bool TryReadString(string text, ref int from, string quotedKey, out string value, int limit = -1)
        {
            value = "";
            int idx = FindKey(text, quotedKey, from, limit);
            if (idx < 0) return false;
            int i = idx + quotedKey.Length;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\n' || text[i] == '\r')) i++;
            if (i >= text.Length || text[i] != ':') return false;
            i++;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\n' || text[i] == '\r')) i++;
            if (i >= text.Length || text[i] != '"') return false;
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length)
                {
                    char n = text[i + 1];
                    if (n == '"' || n == '\\' || n == '/') { sb.Append(n); i += 2; continue; }
                    if (n == 'n') { sb.Append('\n'); i += 2; continue; }
                    if (n == 't') { sb.Append('\t'); i += 2; continue; }
                    i += 2;
                    continue;
                }
                if (c == '"')
                {
                    value = sb.ToString();
                    from = i + 1;
                    return true;
                }
                sb.Append(c);
                i++;
            }
            return false;
        }
    }
}
