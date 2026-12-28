using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>Engine-free serialisation boundary. Engine adapter: Core/Unity/Save (JSON + file store).</summary>
    public interface ISaveSerializer
    {
        string Serialize(WorldState state);
        WorldState Deserialize(string text);
    }

    /// <summary>Engine-free storage boundary. Unity adapter: FileSaveStore. Tests use an in-memory store.</summary>
    public interface ISaveStore
    {
        bool Exists(string slot);
        string Read(string slot);
        void Write(string slot, string content);
        void Delete(string slot);
    }

    /// <summary>Outcome of SaveSystem.Load / GameManager.LoadGame.</summary>
    public sealed class SaveLoadResult
    {
        public bool success;
        public string error = "";
        public WorldState state;
        public bool migrated;
        public int fromSchemaVersion;
        public int toSchemaVersion;

        // Filled by GameManager.LoadGame after offline catch-up:
        public int catchUpTicks;
        public long catchUpFromTick;
        public long catchUpToTick;
        public List<WorldEvent> catchUpEvents = new List<WorldEvent>();
    }

    /// <summary>
    /// Save pipeline (plan.html section 07): WorldState -> serializer -> store, with schemaVersion
    /// migration on load. The production serializers live in Underlord.Core.Unity
    /// (engine serializer + file store); this class is engine-free and tested with fakes.
    /// Autosave points: day rollover, sleep (bed), travel, application quit.
    /// </summary>
    public sealed class SaveSystem
    {
        public const string DefaultSlot = "save";

        private readonly ISaveSerializer _serializer;
        private readonly ISaveStore _store;

        public string LastError { get; private set; }
        public int SaveCount { get; private set; }
        public int LoadCount { get; private set; }

        public SaveSystem(ISaveSerializer serializer, ISaveStore store)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            LastError = "";
        }

        public ISaveSerializer Serializer { get { return _serializer; } }
        public ISaveStore Store { get { return _store; } }

        public bool HasSave(string slot = DefaultSlot)
        {
            try
            {
                return _store.Exists(NormaliseSlot(slot));
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return false;
            }
        }

        /// <summary>Serialises and writes the state. Returns false and sets LastError on failure.</summary>
        public bool Save(WorldState state, string slot = DefaultSlot)
        {
            LastError = "";
            if (state == null)
            {
                LastError = "state is null";
                return false;
            }
            try
            {
                state.schemaVersion = SaveMigration.CurrentVersion;
                string text = _serializer.Serialize(state);
                if (string.IsNullOrEmpty(text))
                {
                    LastError = "serializer returned empty text";
                    return false;
                }
                _store.Write(NormaliseSlot(slot), text);
                SaveCount++;
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return false;
            }
        }

        /// <summary>Autosave hook (same as Save to the default slot).</summary>
        public bool Autosave(WorldState state)
        {
            return Save(state, DefaultSlot);
        }

        /// <summary>Reads, deserialises, migrates and normalises the state. Never throws.</summary>
        public SaveLoadResult Load(string slot = DefaultSlot)
        {
            LastError = "";
            SaveLoadResult result = new SaveLoadResult();
            try
            {
                string key = NormaliseSlot(slot);
                if (!_store.Exists(key))
                {
                    result.error = "no save in slot '" + key + "'";
                    LastError = result.error;
                    return result;
                }
                string text = _store.Read(key);
                if (string.IsNullOrEmpty(text))
                {
                    result.error = "save in slot '" + key + "' is empty";
                    LastError = result.error;
                    return result;
                }
                WorldState state = _serializer.Deserialize(text);
                if (state == null)
                {
                    result.error = "save in slot '" + key + "' could not be deserialised";
                    LastError = result.error;
                    return result;
                }
                int from = state.schemaVersion;
                SaveMigration.Migrate(state);
                result.success = true;
                result.state = state;
                result.fromSchemaVersion = from;
                result.toSchemaVersion = state.schemaVersion;
                result.migrated = from != state.schemaVersion;
                LoadCount++;
                return result;
            }
            catch (NotSupportedException ex)
            {
                result.error = ex.Message;
                LastError = result.error;
                return result;
            }
            catch (Exception ex)
            {
                result.error = ex.Message;
                LastError = result.error;
                return result;
            }
        }

        public bool DeleteSave(string slot = DefaultSlot)
        {
            try
            {
                _store.Delete(NormaliseSlot(slot));
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return false;
            }
        }

        private static string NormaliseSlot(string slot)
        {
            return string.IsNullOrEmpty(slot) ? DefaultSlot : slot;
        }
    }
}
