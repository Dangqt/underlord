using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave G (schemaVersion stays 11 — no saved-state fields added) — multi-slot saves:
    /// SaveSlotManager over the existing SaveSystem/ISaveStore (slots autosave + slot1..slot5,
    /// legacy "save" read fallback), header metadata without a full load, latest-slot selection,
    /// corrupt slots, delete, and the Sleep autosave.
    /// </summary>
    [TestFixture]
    public class SaveSlotsTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.staffDealerRobbedChancePerMille = 0;
            _cfg.staffDealerArrestedChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private SaveSlotManager NewSlots(MemorySaveStore store, long[] clock, out SaveSystem saves)
        {
            saves = new SaveSystem(new FakeStateSerializer(), store);
            return new SaveSlotManager(saves, _catalog, _cfg, () => clock[0]);
        }

        private GameManager NewGame(MemorySaveStore store, long[] clock, out SaveSystem saves, out SaveSlotManager slots)
        {
            saves = new SaveSystem(new FakeStateSerializer(), store);
            slots = new SaveSlotManager(saves, _catalog, _cfg, () => clock[0]);
            GameManager gm = new GameManager(_cfg, _catalog, saves, () => clock[0]);
            gm.NewGame();
            return gm;
        }

        // ------------------------------------------------------------------ listing

        [Test]
        public void ListSlots_EmptyStore_ReturnsSixMissingSlotsInOrder()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots = NewSlots(store, clock, out saves);

            List<SaveSlotInfo> list = slots.ListSlots();
            Assert.AreEqual(6, list.Count);
            string[] expected = { "autosave", "slot1", "slot2", "slot3", "slot4", "slot5" };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], list[i].slotId);
                Assert.IsFalse(list[i].exists, expected[i] + " should not exist");
                Assert.IsFalse(list[i].corrupt, expected[i] + " empty slot is not corrupt");
                Assert.IsFalse(list[i].legacy);
                Assert.AreEqual("", list[i].error);
            }
            Assert.AreEqual("", slots.LatestSlot());
            Assert.IsFalse(slots.HasAnySave);
        }

        [Test]
        public void SaveSlot1_WritesStateAndMeta_AndListSlotsReportsTheHeaderMetadata()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1700000000L };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            gm.AddCleanCash(700);
            gm.AddDirtyCash(40);
            gm.AddRespect(4);
            gm.AdvanceTicks(3); // tick 10 = Day 1, 10:00

            Assert.IsTrue(slots.Save("slot1", gm.State, gm), slots.LastError);
            Assert.IsTrue(store.Slots.ContainsKey("slot1"));
            Assert.IsTrue(store.Slots.ContainsKey("slot1__meta"));

            List<SaveSlotInfo> list = slots.ListSlots();
            SaveSlotInfo info = list[1];
            Assert.AreEqual("slot1", info.slotId);
            Assert.IsTrue(info.exists);
            Assert.IsFalse(info.corrupt);
            Assert.IsFalse(info.legacy);
            Assert.AreEqual(10L, info.tick);
            Assert.AreEqual(1, info.day);
            Assert.AreEqual(10, info.hour);
            Assert.AreEqual(750, info.cleanCash);
            Assert.AreEqual(40, info.dirtyCash);
            Assert.AreEqual(14, info.respect);
            Assert.AreEqual(1, info.level);
            Assert.AreEqual(0, info.xp);
            Assert.AreEqual(Slice.Ashford, info.cityId);
            Assert.AreEqual("Ashford", info.cityName);
            Assert.AreEqual("", info.characterId);
            Assert.AreEqual("", info.characterName);
            Assert.AreEqual(11, info.schemaVersion, "schemaVersion stays 11 — no saved fields were added");
            Assert.AreEqual(1700000000L, info.savedAtUtcSeconds);
            Assert.AreEqual("2023-11-14 22:13:20 UTC", info.savedAtUtcText);
            Assert.AreEqual("Day 1 \u00b7 10:00", info.timeText);
            Assert.AreEqual(Encoding.UTF8.GetByteCount(store.Slots["slot1"]), info.sizeBytes);
            Assert.IsTrue(info.sizeBytes > 0);

            // other slots stay empty
            Assert.IsFalse(list[0].exists, "autosave not written by a manual slot save");
            Assert.IsFalse(list[2].exists);
        }

        [Test]
        public void Save_CharacterName_ResolvedFromCatalog()
        {
            _catalog.playableCharacters.Add(new PlayableCharacterData { id = "tester", displayName = "Tess Tester", startCityId = Slice.Ashford, mainScheme = Underlord.Core.Minigames.MoneyScheme.Alcohol });
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 500 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            gm.State.player.characterId = "tester";
            Assert.IsTrue(slots.Save("slot2", gm.State, gm), slots.LastError);
            SaveSlotInfo info = slots.InspectSlot("slot2");
            Assert.AreEqual("tester", info.characterId);
            Assert.AreEqual("Tess Tester", info.characterName);

            gm.State.player.characterId = "ghost_id";
            Assert.IsTrue(slots.Save("slot3", gm.State, gm), slots.LastError);
            Assert.AreEqual("ghost_id", slots.InspectSlot("slot3").characterName, "unknown character id falls back to the id");
        }

        [Test]
        public void InspectSlot_UnknownButUnwrittenSlot_IsEmptyAndNotCorrupt()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 0 };
            SaveSystem saves;
            SaveSlotManager slots = NewSlots(store, clock, out saves);
            SaveSlotInfo info = slots.InspectSlot("slot5");
            Assert.IsFalse(info.exists);
            Assert.IsFalse(info.corrupt);
            Assert.AreEqual("", info.error);
            Assert.AreEqual("slot5", info.slotId);

            SaveSlotInfo noId = slots.InspectSlot("");
            Assert.IsFalse(noId.exists);
            Assert.IsTrue(noId.corrupt, "empty slot id is reported as corrupt, without throwing");
        }

        // ------------------------------------------------------------------ load

        [Test]
        public void Load_Slot_RoundTripsTheSavedState()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            gm.AddCleanCash(123);
            gm.AddRespect(7);
            gm.AdvanceTicks(5);

            Assert.IsTrue(slots.Save("slot4", gm.State, gm));
            SaveLoadResult result = slots.Load("slot4");
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(11, result.fromSchemaVersion);
            Assert.AreEqual(11, result.toSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "slot content round-trips deep-equal");
        }

        [Test]
        public void Load_ThroughGameManager_SwitchesTheActiveState()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            gm.AddCleanCash(500);
            gm.AdvanceTicks(2);
            string snapshot = StateSnapshot.Dump(gm.State);
            Assert.IsTrue(slots.Save("slot2", gm.State, gm));

            GameManager gm2 = new GameManager(_cfg, _catalog, saves); // no wall clock: no offline catch-up
            gm2.NewGame();
            Assert.IsTrue(gm2.LoadGame("slot2").success);
            Assert.AreEqual(snapshot, StateSnapshot.Dump(gm2.State));
            Assert.AreEqual("slot2", gm2.Slots.LatestSlot());
        }

        [Test]
        public void OverwriteSlot_ReplacesStateAndTimestamp()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            gm.AddCleanCash(100);
            Assert.IsTrue(slots.Save("slot1", gm.State, gm));
            Assert.AreEqual(150, slots.InspectSlot("slot1").cleanCash);

            clock[0] = 2000;
            gm.AddCleanCash(50);
            gm.AdvanceTicks(2);
            Assert.IsTrue(slots.Save("slot1", gm.State, gm));
            SaveSlotInfo info = slots.InspectSlot("slot1");
            Assert.AreEqual(200, info.cleanCash);
            Assert.AreEqual(2000L, info.savedAtUtcSeconds);
            Assert.AreEqual(9L, info.tick);
            Assert.IsTrue(slots.Load("slot1").state.player.cleanCash == 200);
        }

        [Test]
        public void Save_RefusesUnknownSlotAndMissingState()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 0 };
            SaveSystem saves;
            SaveSlotManager slots = NewSlots(store, clock, out saves);
            Assert.IsFalse(slots.Save("slot9", GameManager.CreateNewState(_cfg, _catalog)));
            Assert.AreEqual("unknown slot: 'slot9'", slots.LastError);
            Assert.IsFalse(slots.Save("slot1", null));
            Assert.AreEqual("state is null", slots.LastError);
            Assert.IsFalse(store.Slots.ContainsKey("slot1"));
        }

        // ------------------------------------------------------------------ latest slot / legacy fallback

        [Test]
        public void LatestSlot_PicksTheNewestClock_WithDeterministicTies()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);

            clock[0] = 1000;
            Assert.IsTrue(slots.Save("slot1", gm.State, gm));
            clock[0] = 2000;
            Assert.IsTrue(slots.Save("slot3", gm.State, gm));
            Assert.AreEqual("slot3", slots.LatestSlot());

            clock[0] = 3000;
            Assert.IsTrue(slots.Save("slot2", gm.State, gm));
            Assert.IsTrue(slots.Save("slot4", gm.State, gm));
            Assert.AreEqual("slot2", slots.LatestSlot(), "equal timestamps keep the SlotIds order (slot2 before slot4)");

            clock[0] = 2500; // older clock, later call: newest is still slot2 by timestamp
            Assert.IsTrue(slots.Save("slot5", gm.State, gm));
            Assert.AreEqual("slot2", slots.LatestSlot());

            clock[0] = 4000;
            Assert.IsTrue(slots.Autosave(gm));
            Assert.AreEqual("autosave", slots.LatestSlot(), "the newest autosave wins Continue");
            SaveLoadResult latest = slots.LoadLatest();
            Assert.IsTrue(latest.success, latest.error);
        }

        [Test]
        public void LegacySaveSlot_IsReadable_AndOnlyBreaksTiesByTick()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            SaveSlotManager slots = new SaveSlotManager(saves, _catalog, _cfg, () => 0L);

            WorldState legacy = GameManager.CreateNewState(_cfg, _catalog);
            legacy.tickIndex = 50;
            legacy.player.cleanCash = 777;
            Assert.IsTrue(saves.Save(legacy, SaveSystem.DefaultSlot), "legacy save written by SaveSystem directly (no meta)");

            SaveSlotInfo info = slots.InspectSlot("save");
            Assert.IsTrue(info.exists);
            Assert.IsTrue(info.legacy);
            Assert.IsFalse(info.corrupt);
            Assert.AreEqual(50L, info.tick);
            Assert.AreEqual(777, info.cleanCash);
            Assert.AreEqual(3, info.day);
            Assert.AreEqual(2, info.hour);
            Assert.AreEqual("Ashford", info.cityName);
            Assert.AreEqual(6, slots.ListSlots().Count, "ListSlots stays the six slots — the legacy slot is a read fallback");
            Assert.AreEqual("save", slots.LatestSlot(), "legacy save is the only save");

            WorldState slotState = GameManager.CreateNewState(_cfg, _catalog);
            slotState.tickIndex = 40;
            Assert.IsTrue(slots.Save("slot1", slotState));
            Assert.AreEqual("save", slots.LatestSlot(), "legacy tick 50 is newer than slot1 tick 40");

            slotState.tickIndex = 60;
            Assert.IsTrue(slots.Save("slot1", slotState));
            Assert.AreEqual("slot1", slots.LatestSlot(), "slot1 tick 60 beats legacy tick 50");
            SaveLoadResult loadedLegacy = slots.Load("save");
            Assert.IsTrue(loadedLegacy.success, loadedLegacy.error);
            Assert.AreEqual(777, loadedLegacy.state.player.cleanCash);
        }

        // ------------------------------------------------------------------ corrupt / throwing store

        [Test]
        public void CorruptSlots_AreReported_AndNeverThrow()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            Assert.IsTrue(slots.Save("slot1", gm.State, gm));
            store.Slots["slot2"] = "not json";
            store.Slots["slot3"] = "{\"schemaVersion\":11,\"tickIndex\":7";
            store.Slots["slot4"] = "";

            List<SaveSlotInfo> list = slots.ListSlots();
            Assert.AreEqual(6, list.Count);
            Assert.IsTrue(list[1].exists, "slot1 still reads");
            for (int i = 2; i <= 4; i++)
            {
                Assert.IsFalse(list[i].exists, list[i].slotId + " must not report exists");
                Assert.IsTrue(list[i].corrupt, list[i].slotId + " must report corrupt");
                Assert.IsTrue(list[i].error.Length > 0, list[i].slotId + " carries an error text");
            }
            Assert.AreEqual("slot1", slots.LatestSlot(), "corrupt slots are skipped by LatestSlot");
            SaveLoadResult bad = slots.Load("slot2");
            Assert.IsFalse(bad.success);
            Assert.IsTrue(bad.error.Length > 0);
        }

        [Test]
        public void InspectSlot_StoreThatThrows_IsReportedAsCorrupt()
        {
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), new ThrowingStore("slot1"));
            SaveSlotManager slots = new SaveSlotManager(saves, _catalog, _cfg, null);
            SaveSlotInfo info = slots.InspectSlot("slot1");
            Assert.IsFalse(info.exists);
            Assert.IsTrue(info.corrupt);
            Assert.IsTrue(info.error.Length > 0);
            Assert.AreEqual("", slots.LatestSlot());
        }

        [Test]
        public void Delete_RemovesSlotAndMeta_AndLatestSlotMovesOn()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 1000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            Assert.IsTrue(slots.Save("slot1", gm.State, gm));
            clock[0] = 2000;
            Assert.IsTrue(slots.Save("slot2", gm.State, gm));
            Assert.AreEqual("slot2", slots.LatestSlot());

            Assert.IsTrue(slots.Delete("slot2"));
            Assert.IsFalse(store.Slots.ContainsKey("slot2"));
            Assert.IsFalse(store.Slots.ContainsKey("slot2__meta"), "metadata sidecar is deleted too");
            Assert.IsFalse(slots.InspectSlot("slot2").exists);
            Assert.AreEqual("slot1", slots.LatestSlot());
            Assert.IsFalse(slots.Delete("slot9"), "unknown slot id is refused");
        }

        // ------------------------------------------------------------------ autosave on Sleep

        [Test]
        public void Sleep_AutosavesToTheAutosaveSlot_AndKeepsTheLegacySave()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 5000 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            gm.AddCleanCash(42);
            clock[0] = 5555;

            int advanced = gm.Sleep();

            Assert.AreEqual(24, advanced);
            Assert.AreEqual(31L, gm.State.tickIndex, "woke at Day 2 07:00");
            Assert.IsTrue(store.Slots.ContainsKey(SaveSlotManager.AutosaveSlot), "autosave slot written");
            Assert.IsTrue(store.Slots.ContainsKey(SaveSlotManager.AutosaveSlot + "__meta"));
            Assert.IsTrue(store.Slots.ContainsKey(SaveSystem.DefaultSlot), "legacy default-slot save still written (unchanged behaviour)");

            SaveSlotInfo info = slots.InspectSlot(SaveSlotManager.AutosaveSlot);
            Assert.IsTrue(info.exists);
            Assert.AreEqual(31L, info.tick);
            Assert.AreEqual(2, info.day);
            Assert.AreEqual(7, info.hour);
            Assert.AreEqual(92, info.cleanCash);
            Assert.AreEqual(5555L, info.savedAtUtcSeconds);
            Assert.AreEqual("Day 2 \u00b7 07:00", info.timeText);
            Assert.AreEqual("autosave", slots.LatestSlot());

            Assert.IsNotNull(gm.LastSleepSummary);
            Assert.IsTrue(gm.LastSleepSummary.autosaved);
            Assert.AreEqual("autosave", gm.LastSleepSummary.autosaveSlot);
            Assert.AreEqual("Day 2 \u00b7 07:00", gm.LastSleepSummary.autosaveAt);
            Assert.AreEqual("", gm.LastSleepSummary.autosaveError);
            Assert.IsTrue(slots.Load(SaveSlotManager.AutosaveSlot).success);
        }

        [Test]
        public void Sleep_WithoutSaveSystem_ReportsNotAutosaved()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            Assert.IsNull(gm.Slots);
            gm.Sleep();
            Assert.IsNotNull(gm.LastSleepSummary);
            Assert.IsFalse(gm.LastSleepSummary.autosaved);
            Assert.AreEqual("", gm.LastSleepSummary.autosaveSlot);
            Assert.AreEqual("Not autosaved", SleepSummaryFormat.AutosaveLine(gm.LastSleepSummary.autosaved, gm.LastSleepSummary.autosaveSlot));
        }

        [Test]
        public void LegacySaveNowAndAutosave_StillWriteTheDefaultSlot()
        {
            MemorySaveStore store = new MemorySaveStore();
            long[] clock = { 0 };
            SaveSystem saves;
            SaveSlotManager slots;
            GameManager gm = NewGame(store, clock, out saves, out slots);
            Assert.IsTrue(gm.SaveNow());
            Assert.IsTrue(store.Slots.ContainsKey(SaveSystem.DefaultSlot));
            Assert.IsFalse(store.Slots.ContainsKey(SaveSlotManager.AutosaveSlot), "SaveNow only writes the legacy slot");
            store.Slots.Clear();
            Assert.IsTrue(gm.Autosave());
            Assert.IsTrue(store.Slots.ContainsKey(SaveSystem.DefaultSlot), "GameManager.Autosave stays the legacy default-slot hook");
        }

        [Test]
        public void FormatUtcSeconds_IsAPureConversion()
        {
            Assert.AreEqual("", SaveSlotManager.FormatUtcSeconds(0));
            Assert.AreEqual("", SaveSlotManager.FormatUtcSeconds(-5));
            Assert.AreEqual("1970-01-01 00:00:01 UTC", SaveSlotManager.FormatUtcSeconds(1));
            Assert.AreEqual("2023-11-14 22:13:20 UTC", SaveSlotManager.FormatUtcSeconds(1700000000L));
            Assert.AreEqual("2024-02-29 00:00:00 UTC", SaveSlotManager.FormatUtcSeconds(1709164800L)); // leap day
        }

        private sealed class ThrowingStore : ISaveStore
        {
            private readonly string _throwSlot;
            public ThrowingStore(string throwSlot) { _throwSlot = throwSlot; }
            public bool Exists(string slot) { if (slot == _throwSlot) throw new System.IO.IOException("disk error"); return false; }
            public string Read(string slot) { throw new System.IO.IOException("disk error"); }
            public void Write(string slot, string content) { throw new System.IO.IOException("disk error"); }
            public void Delete(string slot) { throw new System.IO.IOException("disk error"); }
        }
    }
}
