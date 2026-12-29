using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Single owner of the one WorldState and the ONLY mutation entry point for Gameplay and UI
    /// (plan.html section 07). Engine-free and deterministic: no wall clock (the optional
    /// utcNow provider is injected by the Unity host). The only static field is Instance, a
    /// convenience reference to the manager the host constructed; all game state lives in the
    /// instance's State and in SaveSystem, never in statics.
    ///
    /// Typical flow:
    ///   var gm = new GameManager(config, catalog, saveSystem, hostUnixSecondsProvider);
    ///   gm.NewGame();            // or gm.LoadGame()  -> offline catch-up happens inside
    ///   gm.AdvanceTick();        // once per real-time tick (10 s), driven by CoreTickDriver
    ///   gm.Sell(batch);          // sale counter
    ///   gm.ApplyDialogueOption(option, targetId);
    ///
    /// Read state through gm.State (WorldState) and subscribe to GameEvents for change
    /// notifications. Every method below raises the matching GameEvents.
    /// </summary>
    public sealed class GameManager
    {
        /// <summary>Most recently constructed manager (convenience for scene scripts).</summary>
        public static GameManager Instance { get; private set; }

        private readonly Func<long> _utcNow;
        private string _newGameSignature;
        private bool _refreshingStory;
        private DailyLedger _ledger;
        private DailyLedger _closedLedger;

        public BalanceConfig Config { get; private set; }
        public WorldCatalog Catalog { get; private set; }
        public SaveSystem SaveSystem { get; private set; }
        public WorldState State { get; private set; }

        /// <summary>
        /// Wave G — multi-slot save helper over SaveSystem (slots autosave + slot1..slot5; the
        /// legacy "save" slot read as fallback). Null when no SaveSystem was attached.
        /// </summary>
        public SaveSlotManager Slots { get; private set; }

        /// <summary>
        /// Phase 3 Reading — the epilogue line recorded by the most recent TryChooseEnding (the
        /// chosen ending's per-character epilogue, EndingRules.Epilogue(endingId, characterId,
        /// state); generic line for a legacy run). "" before any Reading; cleared by NewGame /
        /// LoadGame (use GameManager.EndingEpilogue for the computed current-ending line).
        /// </summary>
        public string LastEpilogue { get; private set; } = "";


        /// <summary>
        /// Wave G — the Sleep / End-of-Day Summary produced by the most recent Sleep() (null
        /// before the first sleep, cleared by NewGame() / LoadGame()). autosaved == true with
        /// autosaveSlot "autosave" when the wake autosave succeeded.
        /// </summary>
        public SleepSummary LastSleepSummary { get; private set; }

        /// <summary>
        /// Wave G — the in-memory ledger of the current GameClock day (never saved; resets at the
        /// day rollover, after Sleep() and on NewGame / LoadGame).
        /// </summary>
        public DailyLedger Ledger
        {
            get { EnsureState(); EnsureLedgers(); return _ledger; }
        }

        /// <summary>
        /// Result of the most recent LoadGame() call (null before any load, cleared by NewGame()).
        /// On success it carries the offline catch-up report: catchUpTicks, catchUpFromTick,
        /// catchUpToTick and catchUpEvents ("While you were away…" digest for the AwayDigestUI).
        /// A failed load still records its graceful-failure result here (success == false + error).
        /// </summary>
        public SaveLoadResult LastLoad { get; private set; }

        public GameManager(BalanceConfig config, WorldCatalog catalog, SaveSystem saveSystem = null, Func<long> utcNowSeconds = null)
        {
            Config = config ?? new BalanceConfig();
            Catalog = catalog ?? new WorldCatalog();
            SaveSystem = saveSystem;
            _utcNow = utcNowSeconds;
            Slots = saveSystem != null ? new SaveSlotManager(saveSystem, Catalog, Config, utcNowSeconds) : null;
            Instance = this;
        }

        // ===================================================================== lifecycle

        /// <summary>Throws when no game is active. Call NewGame() or LoadGame() first.</summary>
        public void EnsureState()
        {
            if (State == null) throw new InvalidOperationException("No active WorldState. Call NewGame() or LoadGame() first.");
        }

        /// <summary>
        /// Starts a fresh legacy game from Config + Catalog (no playable character: characterId
        /// stays "", start city from Config/Catalog, no start boon) and raises OnStateReplaced +
        /// refresh events. Clears LastLoad. Equivalent to NewGame("").
        /// </summary>
        public void NewGame()
        {
            NewGame("");
        }

        /// <summary>
        /// Starts a fresh game for a playable character (CharacterSelectRules.Apply: characterId,
        /// home/current city = start city, start city pre-unlocked regardless of unlockLevel, the
        /// other 19 characters as rival claimants, start boons). An empty characterId is the
        /// legacy NewGame(). An unknown character id throws ArgumentException.
        /// </summary>
        public void NewGame(string characterId)
        {
            WorldState previous = State;
            LastLoad = null;
            State = CreateNewState(Config, Catalog);
            if (!string.IsNullOrEmpty(characterId) && !CharacterSelectRules.Apply(State, Config, Catalog, characterId))
            {
                State = previous;
                throw new ArgumentException("unknown playable character: '" + characterId + "'", "characterId");
            }
            if (!string.IsNullOrEmpty(characterId)) VehicleRules.EnsureStartingVehicle(State, Config, Catalog);
            ReturnTrackRules.Ensure(State, Catalog); // syncs returnTrack.characterId / familyId (character select)
            if (_utcNow != null) State.lastSimUtc = _utcNow();
            _newGameSignature = ProgressSignature(State);
            StartFreshLedger();
            LastSleepSummary = null;
            LastEpilogue = "";
            RaiseStateReplaced();
        }

        /// <summary>Builds the initial WorldState (pure; used by NewGame and tests).</summary>
        public static WorldState CreateNewState(BalanceConfig cfg, WorldCatalog catalog)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (catalog == null) catalog = new WorldCatalog();

            WorldState state = new WorldState();
            state.schemaVersion = SaveMigration.CurrentVersion;
            state.tickIndex = GameClock.StartTick(cfg);
            state.lastSimUtc = 0;

            string home = cfg.startingCityId ?? "";
            if (catalog.FindCity(home) == null && catalog.cities != null && catalog.cities.Count > 0 && catalog.cities[0] != null)
            {
                home = catalog.cities[0].id ?? "";
            }

            PlayerProgress p = new PlayerProgress();
            p.level = 1;
            p.xp = 0;
            p.respect = Clamp(cfg.startRespect, cfg.respectMin, cfg.respectMax);
            p.cleanCash = cfg.startingCleanCash < 0 ? 0 : cfg.startingCleanCash;
            p.dirtyCash = cfg.startingDirtyCash < 0 ? 0 : cfg.startingDirtyCash;
            p.homeCityId = home;
            p.currentCityId = home;
            // L6: the 26-strong procedural lieutenant roster is generated once at NewGame (unassigned).
            p.lieutenants = LieutenantRules.GenerateRoster(cfg);
            // L8: the 6 nemeses come from the catalog's NemesisData (empty for a catalog without nemeses).
            p.nemeses = NemesisRules.GenerateRoster(cfg, catalog);
            state.player = p;

            if (catalog.cities != null)
            {
                for (int i = 0; i < catalog.cities.Count; i++)
                {
                    CityData c = catalog.cities[i];
                    if (c == null) continue;
                    CityState cs = new CityState();
                    cs.cityId = c.id ?? "";
                    cs.ownerFactionId = c.startingFactionId ?? "";
                    cs.heat = Clamp(cfg.startHeat, cfg.heatMin, cfg.heatMax);
                    cs.unrest = Clamp(cfg.startUnrest, cfg.unrestMin, cfg.unrestMax);
                    cs.rivalAggressionBonus = 0;
                    cs.underlinkId = ResolveResidentUnderlink(c, catalog);

                    if (c.businessSites != null)
                    {
                        for (int j = 0; j < c.businessSites.Count; j++)
                        {
                            BusinessSiteData site = catalog.FindSite(c.businessSites[j]);
                            if (site == null) continue;
                            BusinessState bs = new BusinessState();
                            bs.siteId = site.siteId ?? "";
                            bs.kind = site.kind ?? "";
                            bs.owner = site.isHQ ? (string.IsNullOrEmpty(c.startingFactionId) ? OwnerIds.Neutral : c.startingFactionId) : OwnerIds.Neutral;
                            bs.integrity = site.integrityMax > 0 ? site.integrityMax : 0;
                            bs.stockpile = 0;
                            cs.businesses.Add(bs);
                        }
                    }
                    // L5/L6 city state: civic pillars, district turf (L7), market demand seeded 1.0.
                    CivicRules.EnsurePillars(cs, cfg);
                    DistrictRules.EnsureDistricts(cs, c, cs.ownerFactionId);
                    MarketRules.EnsureDefaults(cs, catalog);
                    RegularRules.EnsurePreferences(cs, c, catalog, cfg);
                    state.cities.Add(cs);
                }
            }
            // L7: faction questlines (first step active, the rest locked).
            QuestRules.EnsureQuests(state, catalog);
            // System 9 (T-01): the starting car from the catalog's first VehicleData (with its trunk stash).
            VehicleRules.EnsureStartingVehicle(state, cfg, catalog);
            // Phase 3 (v13): the contacts web dossier roster + the Return track, refreshed once so
            // the fresh state already carries the opening values (pure ticks and GameManager agree).
            ContactRules.EnsureContacts(state, catalog);
            ReturnTrackRules.Ensure(state, catalog);
            ContactRules.Refresh(state, cfg, catalog, state.tickIndex, null);
            ReturnTrackRules.Refresh(state, cfg, catalog, state.tickIndex, null);
            return state;
        }

        private static string ResolveResidentUnderlink(CityData city, WorldCatalog catalog)
        {
            FactionData faction = catalog.FindFaction(city.startingFactionId);
            if (faction != null && !string.IsNullOrEmpty(faction.rivalUnderlinkId)) return faction.rivalUnderlinkId;
            if (!string.IsNullOrEmpty(city.startingFactionId) && catalog.underlinks != null)
            {
                for (int i = 0; i < catalog.underlinks.Count; i++)
                {
                    UnderlinkData u = catalog.underlinks[i];
                    if (u != null && u.factionId == city.startingFactionId) return u.id ?? "";
                }
            }
            return "";
        }

        /// <summary>
        /// Loads a save through SaveSystem, then fast-forwards offline ticks (capped) silently.
        /// Raises OnStateReplaced + refresh events once. Never throws; failures leave State untouched.
        /// The returned result is also stored in LastLoad (success or graceful failure).
        /// </summary>
        public SaveLoadResult LoadGame(string slot = Underlord.Core.SaveSystem.DefaultSlot)
        {
            SaveLoadResult result = new SaveLoadResult();
            if (SaveSystem == null)
            {
                result.error = "No SaveSystem attached to GameManager.";
                LastLoad = result;
                return result;
            }
            result = SaveSystem.Load(slot);
            if (!result.success || result.state == null)
            {
                LastLoad = result; // graceful failure is still the last load result
                return result;
            }

            State = result.state;
            _newGameSignature = null; // loaded state: never treated as a pristine NewGame
            // L2 crew defaults for saves written before the crew fields existed (wage from the
            // UnderlinkData, loyalty to the start value when the whole record was missing).
            CrewRules.EnsureDefaults(State, Config, Catalog);
            // L5-L7 defaults for older saves: lieutenant roster, questlines, civic pillars, market
            // demand (1.0 per product), district turf.
            LieutenantRules.EnsureRoster(State, Config);
            NemesisRules.EnsureRoster(State, Config, Catalog);
            QuestRules.EnsureQuests(State, Catalog);
            // System 9 (T-01): v11 saves load with an empty vehicle list — hand out the starting car.
            VehicleRules.EnsureStartingVehicle(State, Config, Catalog);
            // Phase 3 (v13): the contacts roster + Return track for older saves.
            ContactRules.EnsureContacts(State, Catalog);
            ReturnTrackRules.Ensure(State, Catalog);
            if (State.cities != null)
            {
                for (int i = 0; i < State.cities.Count; i++)
                {
                    CityState c = State.cities[i];
                    if (c == null) continue;
                    CivicRules.EnsurePillars(c, Config);
                    MarketRules.EnsureDefaults(c, Catalog);
                    DistrictRules.EnsureDistricts(c, Catalog.FindCity(c.cityId), c.ownerFactionId);
                    RegularRules.EnsurePreferences(c, Catalog.FindCity(c.cityId), Catalog, Config);
                }
            }
            result.catchUpFromTick = State.tickIndex;
            if (_utcNow != null)
            {
                int ticks = ApplyOfflineCatchUp(_utcNow(), false);
                result.catchUpTicks = ticks;
                result.catchUpToTick = State.tickIndex;
                if (ticks > 0 && State.log != null)
                {
                    for (int i = 0; i < State.log.Count; i++)
                    {
                        WorldEvent e = State.log[i];
                        if (e != null && e.tick > result.catchUpFromTick && e.tick <= result.catchUpToTick) result.catchUpEvents.Add(e);
                    }
                }
                SaveNow();
            }
            else
            {
                result.catchUpToTick = State.tickIndex;
            }
            StartFreshLedger();
            LastSleepSummary = null;
            LastEpilogue = "";
            LastLoad = result;
            RaiseStateReplaced();
            return result;
        }

        /// <summary>
        /// True while State is the untouched run created by the most recent NewGame() (no tick,
        /// purchase, sale, travel or other progress since). SaveNow() uses this so a transient
        /// pristine NewGame state never overwrites an existing save: PauseMenuUI.QuitToTitle()
        /// saves the played run and then calls NewGame(), and CoreHost.OnApplicationQuit() calls
        /// SaveNow() on whatever State is current — without the guard the fresh new game (empty
        /// inventory, starting cash) overwrote the just-saved run, so every bottle/ingredient
        /// bought and the whole run were lost on the next launch.
        /// </summary>
        public bool IsFreshNewGame
        {
            get
            {
                if (_newGameSignature == null || State == null || State.player == null) return false;
                return ProgressSignature(State) == _newGameSignature;
            }
        }

        /// <summary>Writes the current state to the default slot. Returns false with SaveSystem.LastError on failure.</summary>
        public bool SaveNow()
        {
            if (SaveSystem == null || State == null) return false;
            // A pristine new run has no progress to save and must never clobber an existing save
            // (nothing is lost: the existing save is kept and the call still reports success).
            if (IsFreshNewGame && SaveSystem.HasSave(Underlord.Core.SaveSystem.DefaultSlot)) return true;
            return SaveSystem.Save(State, Underlord.Core.SaveSystem.DefaultSlot);
        }

        /// <summary>Autosave hook (same as SaveNow; called on day rollover, sleep, travel, quit).</summary>
        public bool Autosave()
        {
            return SaveNow();
        }

        // ===================================================================== time

        /// <summary>Advances exactly one tick (1 in-game hour) and raises the matching events.</summary>
        public bool AdvanceTick()
        {
            EnsureState();
            // Wave A schedule spine: the live clock is locked 04:00-06:59 (clockLockHour..wakeHour-1).
            // AdvanceTick refuses while locked (returns false, state unchanged) until Sleep() jumps
            // to wakeHour. AdvanceTicks(count) stays the bulk advance (Sleep / Travel / offline
            // catch-up / tests) and crosses locked hours.
            if (ScheduleRules.IsLocked(State.tickIndex, Config)) return false;
            return AdvanceTickInternal(true, true);
        }

        // ===================================================================== schedule spine (Wave A)

        /// <summary>Current schedule phase at State.tickIndex (ScheduleRules.PhaseOf): Locked 04-07, Morning 07-08, Day 08-18, Dusk 18-21, Curfew 21-04.</summary>
        public SchedulePhase CurrentPhase
        {
            get { EnsureState(); return ScheduleRules.PhaseOf(State.tickIndex, Config); }
        }

        /// <summary>True while the clock is locked (04:00-06:59 default): AdvanceTick() refuses until Sleep().</summary>
        public bool IsClockLocked
        {
            get { EnsureState(); return ScheduleRules.IsLocked(State.tickIndex, Config); }
        }

        /// <summary>True during curfew (21:00-03:59 default).</summary>
        public bool IsCurfewNow
        {
            get { EnsureState(); return ScheduleRules.IsCurfew(State.tickIndex, Config); }
        }

        /// <summary>True while shops are open (Day phase, 08:00-17:59 default).</summary>
        public bool IsShopOpenNow
        {
            get { EnsureState(); return ScheduleRules.IsShopOpen(State.tickIndex, Config); }
        }

        /// <summary>True while the warehouse is open (Dusk phase, 18:00-20:59 default).</summary>
        public bool IsWarehouseOpenNow
        {
            get { EnsureState(); return ScheduleRules.IsWarehouseOpen(State.tickIndex, Config); }
        }

        /// <summary>Advances count ticks (each simulated in order). Returns the number simulated.</summary>
        public int AdvanceTicks(int count)
        {
            EnsureState();
            if (count <= 0) return 0;
            for (int i = 0; i < count; i++) AdvanceTickInternal(true, true);
            return count;
        }

        private bool AdvanceTickInternal(bool raiseEvents, bool allowAutosave)
        {
            long tick = State.tickIndex + 1;

            // Wave G: at a day rollover close the day's ledger (kept for the Sleep Summary) and
            // open the new day's ledger BEFORE the tick runs, so the rollover flows land in the
            // new ledger and the previous window stays intact.
            EnsureLedgers();
            int tickDay = GameClock.DayOf(tick, Config);
            if (tickDay != _ledger.dayIndex)
            {
                _closedLedger = _ledger;
                PlayerProgress ledgerPlayer = State.player;
                string ledgerCityId = ledgerPlayer != null ? (ledgerPlayer.currentCityId ?? "") : "";
                int preHeat = -1;
                CityState ledgerCity = ledgerCityId.Length > 0 ? State.FindCity(ledgerCityId) : null;
                if (ledgerCity != null) preHeat = ledgerCity.heat;
                DailyLedger nextLedger = new DailyLedger();
                nextLedger.Begin(State, tick, tickDay);
                nextLedger.heatBeforeRollover = preHeat;
                nextLedger.heatBeforeRolloverCityId = ledgerCityId;
                _ledger = nextLedger;
            }

            // Snapshot for change detection (state is mutated by the pure simulator, then diffed).
            int beforeClean = State.player.cleanCash;
            int beforeDirty = State.player.dirtyCash;
            int beforeBank = State.player.bankBalance;
            long beforeLaundered = State.player.totalLaundered;
            int beforeBankInterestPaid = State.player.bankInterestPaid;
            int beforeRespect = State.player.respect;
            int beforeXp = State.player.xp;
            int beforeLevel = State.player.level;
            int beforeCarriedBottles = TotalCarriedBottles();
            int beforeCrateBottles = TotalCrateBottles();
            string beforeOutcome = State.player.runOutcome;
            List<CityState> cities = State.cities ?? new List<CityState>();
            int[] beforeHeat = new int[cities.Count];
            for (int i = 0; i < cities.Count; i++) beforeHeat[i] = cities[i] != null ? cities[i].heat : 0;
            int beforeCrewCount = State.player.underlings != null ? State.player.underlings.Count : 0;
            string[] beforeCrewIds = new string[beforeCrewCount];
            int[] beforeCrewLoyalty = new int[beforeCrewCount];
            int[] beforeCrewUnpaid = new int[beforeCrewCount];
            for (int i = 0; i < beforeCrewCount; i++)
            {
                UnderlingAssignment u = State.player.underlings[i];
                beforeCrewIds[i] = u != null ? (u.underlingId ?? "") : "";
                beforeCrewLoyalty[i] = u != null ? u.loyalty : 0;
                beforeCrewUnpaid[i] = u != null ? u.daysUnpaid : 0;
            }

            State.tickIndex = tick;
            WorldSimulator.Tick(State, Config, tick, Catalog);
            if (_utcNow != null) State.lastSimUtc = _utcNow();

            bool dayRollover = GameClock.IsDayRolloverTick(tick, Config);
            bool tributeDue = GameClock.IsTributeDueTick(tick, Config);

            // Wave C: staff automation — botanist / handler tick actions (skipped while the clock
            // is locked) and the day-rollover payroll + dealer sales / robbery / arrest pass.
            StaffRules.ProcessTick(this, tick);
            if (dayRollover) StaffRules.ProcessDailyRollover(this, tick);

            // Wave G daily ledger: rollover flows (laundering transfer, payroll, bank interest).
            if (dayRollover)
            {
                int launderedThisTick = (int)(State.player.totalLaundered - beforeLaundered);
                if (launderedThisTick > 0) _ledger.RecordLaunder(launderedThisTick);
                // On a rollover tick the only clean-cash flows are laundering (+), payroll (-) and
                // bank interest (bank only), so wages paid = clean before + laundered - clean after.
                int wagesPaid = beforeClean + launderedThisTick - State.player.cleanCash;
                if (wagesPaid > 0) _ledger.RecordWages(wagesPaid);
            }
            int interestPaidThisTick = State.player.bankInterestPaid - beforeBankInterestPaid;
            if (interestPaidThisTick > 0) _ledger.RecordInterest(interestPaidThisTick);

            if (raiseEvents)
            {
                // 1. world events logged during this tick, in log order
                if (State.log != null)
                {
                    for (int i = 0; i < State.log.Count; i++)
                    {
                        WorldEvent e = State.log[i];
                        if (e != null && e.tick == tick) GameEvents.RaiseWorldEvent(e);
                    }
                }
                // 2. cash / respect / xp / level diffs
                if (State.player.cleanCash != beforeClean || State.player.dirtyCash != beforeDirty)
                {
                    GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
                }
                if (State.player.respect != beforeRespect) GameEvents.RaiseRespectChanged(State.player.respect);
                if (State.player.xp != beforeXp || State.player.level != beforeLevel)
                {
                    GameEvents.RaiseXpChanged(State.player.xp, State.player.level);
                    if (State.player.level > beforeLevel) GameEvents.RaiseLevelUp(State.player.level);
                }
                // 2b. bottle inventory / crate diffs (underling production lands in a city crate at rollover)
                int carriedBottles = TotalCarriedBottles();
                int crateBottles = TotalCrateBottles();
                if (carriedBottles != beforeCarriedBottles || crateBottles != beforeCrateBottles)
                {
                    GameEvents.RaiseBottlesChanged(carriedBottles, crateBottles);
                }
                // 3. per-city heat diffs (city order)
                for (int i = 0; i < cities.Count; i++)
                {
                    CityState c = cities[i];
                    if (c != null && c.heat != beforeHeat[i]) GameEvents.RaiseHeatChanged(c.cityId, c.heat);
                }
                // 4. clock + calendar + tribute
                GameEvents.RaiseTimeChanged(tick);
                if (dayRollover) GameEvents.RaiseDayRolled(GameClock.DayOf(tick, Config));
                if (tributeDue) GameEvents.RaiseTributeDue(TributeRules.Quota(State, Config, Catalog));
                // 5. run outcome (Won on the first paid tribute / Lost on strikes or losing the last city)
                string afterOutcome = RunOutcomes.Normalise(State.player.runOutcome);
                if (afterOutcome != RunOutcomes.Normalise(beforeOutcome))
                {
                    GameEvents.RaiseRunEnded(afterOutcome, State.player.runOutcomeReason);
                }
                // 6. crew changes (L2): loyalty / unpaid days moved, or the roster changed (a quit)
                int afterCrewCount = State.player.underlings != null ? State.player.underlings.Count : 0;
                bool rosterChanged = afterCrewCount != beforeCrewCount;
                if (!rosterChanged)
                {
                    for (int i = 0; i < afterCrewCount; i++)
                    {
                        UnderlingAssignment u = State.player.underlings[i];
                        string id = u != null ? (u.underlingId ?? "") : "";
                        if (id != beforeCrewIds[i]) { rosterChanged = true; break; }
                    }
                }
                if (rosterChanged)
                {
                    GameEvents.RaiseCrewChanged("", 0, 0);
                }
                else
                {
                    for (int i = 0; i < afterCrewCount; i++)
                    {
                        UnderlingAssignment u = State.player.underlings[i];
                        if (u == null) continue;
                        if (u.loyalty != beforeCrewLoyalty[i] || u.daysUnpaid != beforeCrewUnpaid[i])
                        {
                            GameEvents.RaiseCrewChanged(u.underlingId ?? "", u.loyalty, u.daysUnpaid);
                        }
                    }
                }
            }

            // Autonomy Arc: a tick can pay a tribute, launder cash, flip a city, recruit nothing —
            // re-evaluate the current story step (cheap; raises OnStoryStepChanged only on advance).
            RefreshStory();

            if (allowAutosave && dayRollover) SaveNow();
            return true;
        }

        /// <summary>
        /// Bed: advances to the next 07:00 (simulating every tick), saves (legacy default slot via
        /// SaveNow + Wave G autosave to the "autosave" slot through Slots), then stores the Sleep /
        /// End-of-Day Summary in LastSleepSummary. Returns ticks advanced.
        /// </summary>
        public int Sleep()
        {
            EnsureState();
            long target = GameClock.SleepTargetTick(State.tickIndex, Config);
            long delta = target - State.tickIndex;
            if (delta <= 0) return 0;
            if (delta > int.MaxValue) delta = int.MaxValue;
            int advanced = AdvanceTicks((int)delta);
            SaveNow();
            bool autoSaved = false;
            string autoError = "";
            if (Slots != null)
            {
                autoSaved = Slots.Autosave(this);
                if (!autoSaved) autoError = Slots.LastError ?? "";
            }
            // Summary for the day that just ended (built before the ledgers are reset for the waking day).
            SleepSummary summary = BuildSleepSummary(true, autoSaved, autoSaved ? SaveSlotManager.AutosaveSlot : "", autoError);
            LastSleepSummary = summary;
            StartFreshLedger();
            return advanced;
        }

        /// <summary>
        /// Wave G — preview of the Sleep / End-of-Day Summary for the day played so far, produced
        /// BEFORE Sleep() jumps the clock: sales / income / expenses come from the in-memory
        /// ledger (closed day + current day), heatAfter is the projected post-rollover Heat via
        /// LawSim.HeatDecayFor when the sleep will cross the 00:00 rollover, and autosaved is
        /// false (Sleep() stores the final summary with the autosave result in LastSleepSummary).
        /// </summary>
        public SleepSummary PrepareSleepSummary()
        {
            EnsureState();
            return BuildSleepSummary(false, false, "", "");
        }

        private void EnsureLedgers()
        {
            if (State == null || State.player == null) return;
            if (_ledger == null)
            {
                _ledger = new DailyLedger();
                _ledger.Begin(State, State.tickIndex, GameClock.DayOf(State.tickIndex, Config));
                _closedLedger = null;
            }
        }

        private void StartFreshLedger()
        {
            _closedLedger = null;
            _ledger = new DailyLedger();
            if (State != null && State.player != null)
            {
                _ledger.Begin(State, State.tickIndex, GameClock.DayOf(State.tickIndex, Config));
            }
        }

        private DailyLedger CoveredLedger()
        {
            EnsureLedgers();
            if (_ledger == null) return new DailyLedger();
            if (_closedLedger != null && _closedLedger.dayIndex == _ledger.dayIndex - 1)
            {
                return DailyLedger.Merge(_closedLedger, _ledger);
            }
            return _ledger.Copy();
        }

        private static List<SleepExpenseLine> BuildExpenseLines(DailyLedger view)
        {
            List<SleepExpenseLine> lines = new List<SleepExpenseLine>();
            if (view.spendWages > 0) lines.Add(new SleepExpenseLine { kind = "wages", label = "Wages", amount = view.spendWages });
            if (view.spendSupplies > 0) lines.Add(new SleepExpenseLine { kind = "supplies", label = "Supplies", amount = view.spendSupplies });
            if (view.spendFines > 0) lines.Add(new SleepExpenseLine { kind = "fines", label = "Fines", amount = view.spendFines });
            if (view.spendLaunderFee > 0) lines.Add(new SleepExpenseLine { kind = "launder", label = "Launder fee", amount = view.spendLaunderFee });
            if (view.spendOther > 0) lines.Add(new SleepExpenseLine { kind = "other", label = "Other", amount = view.spendOther });
            return lines;
        }

        private SleepSummary BuildSleepSummary(bool final, bool autosaved, string autosaveSlot, string autosaveError)
        {
            EnsureLedgers();
            PlayerProgress p = State.player;
            DailyLedger view = CoveredLedger();
            view.Reconcile(p.cleanCash + p.dirtyCash + p.bankBalance);

            SleepSummary s = new SleepSummary();
            s.day = view.dayIndex;
            long wakeTarget = GameClock.SleepTargetTick(State.tickIndex, Config);
            s.hour = GameClock.HourOf(wakeTarget, Config);
            s.wakeDay = final ? GameClock.DayOf(State.tickIndex, Config) : GameClock.DayOf(wakeTarget, Config);

            string cityId = p.currentCityId ?? "";
            CityData cityData = Catalog != null ? Catalog.FindCity(cityId) : null;
            s.cityId = cityId;
            s.cityName = cityData != null && !string.IsNullOrEmpty(cityData.displayName) ? cityData.displayName : cityId;
            s.characterId = p.characterId ?? "";
            PlayableCharacterData character = Catalog != null && s.characterId.Length > 0 ? Catalog.FindPlayableCharacter(s.characterId) : null;
            s.characterName = character != null && !string.IsNullOrEmpty(character.displayName) ? character.displayName : s.characterId;

            // sales table + scheme breakdown
            List<SleepSaleLine> sales = new List<SleepSaleLine>();
            for (int i = 0; i < view.sales.Count; i++)
            {
                LedgerSaleLine line = view.sales[i];
                if (line == null || (line.units <= 0 && line.revenue <= 0)) continue;
                SleepSaleLine row = new SleepSaleLine();
                row.productId = line.productId;
                row.productName = line.productName;
                row.scheme = line.scheme;
                row.schemeName = SleepSummaryFormat.SchemeLabel(line.scheme);
                row.units = line.units;
                row.revenue = line.revenue;
                sales.Add(row);
            }
            sales.Sort(delegate (SleepSaleLine a, SleepSaleLine b)
            {
                if (a.revenue != b.revenue) return b.revenue.CompareTo(a.revenue);
                int byName = string.CompareOrdinal(a.productName ?? "", b.productName ?? "");
                if (byName != 0) return byName;
                return string.CompareOrdinal(a.productId ?? "", b.productId ?? "");
            });
            s.salesLines = sales;
            List<SleepSchemeLine> schemes = new List<SleepSchemeLine>();
            for (int i = 0; i < sales.Count; i++)
            {
                SleepSaleLine row = sales[i];
                SleepSchemeLine schemeLine = null;
                for (int k = 0; k < schemes.Count; k++)
                {
                    if (schemes[k].scheme == row.scheme) { schemeLine = schemes[k]; break; }
                }
                if (schemeLine == null)
                {
                    schemeLine = new SleepSchemeLine();
                    schemeLine.scheme = row.scheme;
                    schemeLine.schemeName = row.schemeName;
                    schemes.Add(schemeLine);
                }
                schemeLine.revenue += row.revenue;
            }
            schemes.Sort(delegate (SleepSchemeLine a, SleepSchemeLine b)
            {
                if (a.revenue != b.revenue) return b.revenue.CompareTo(a.revenue);
                return string.CompareOrdinal(a.schemeName ?? "", b.schemeName ?? "");
            });
            s.schemeLines = schemes;
            s.salesTotal = view.SalesTotal;
            s.salesClean = view.salesClean;
            s.salesDirty = view.salesDirty;
            s.salesUnits = view.salesUnits;

            s.incomeInterest = view.incomeInterest;
            s.incomeQuests = view.incomeQuests;
            s.incomeStorylets = view.incomeStorylets;
            s.incomeSitDowns = view.incomeSitDowns;
            s.incomeCollected = view.incomeCollected;
            s.incomeUnlabelled = view.incomeOther;
            s.incomeOther = view.IncomeOther;
            s.incomeTotal = view.IncomeTotal;

            s.spendWages = view.spendWages;
            s.spendSupplies = view.spendSupplies;
            s.spendFines = view.spendFines;
            s.spendLaunderFee = view.spendLaunderFee;
            s.spendOther = view.spendOther;
            s.expenseTotal = view.ExpenseTotal;
            s.expenseLines = BuildExpenseLines(view);
            s.laundered = view.dirtyToClean;

            s.netChange = view.NetChange;
            s.cleanBefore = view.cleanStart;
            s.cleanAfter = p.cleanCash;
            s.cleanChange = p.cleanCash - view.cleanStart;
            s.dirtyBefore = view.dirtyStart;
            s.dirty = p.dirtyCash;
            s.dirtyChange = p.dirtyCash - view.dirtyStart;
            s.bankAfter = p.bankBalance;
            s.bankChange = p.bankBalance - view.bankStart;

            s.respect = p.respect;
            s.respectChange = p.respect - view.respectStart;
            s.level = p.level;
            s.xp = p.xp;
            int maxLevel = ProgressionSystem.MaxLevel(Config);
            s.xpForNextLevel = p.level < maxLevel ? ProgressionSystem.XpThresholdForLevel(p.level + 1, Config) : 0;

            // Heat of the player's current city: pre-rollover -> now when the covered window
            // includes a rollover for this city, otherwise projected (preview) or unchanged (final).
            CityState city = State.FindCity(cityId);
            int heatNow = city != null ? city.heat : 0;
            int heatBefore = heatNow;
            int heatAfter = heatNow;
            if (view.heatBeforeRollover >= 0 && view.heatBeforeRolloverCityId == cityId)
            {
                heatBefore = view.heatBeforeRollover;
                heatAfter = heatNow;
            }
            else if (!final && city != null)
            {
                long tpd = GameClock.TicksPerDay(Config);
                long nextRollover = (State.tickIndex / tpd + 1) * tpd;
                if (nextRollover <= wakeTarget)
                {
                    int decay = LawSim.HeatDecayFor(State, city, Config, Catalog);
                    heatAfter = Clamp(heatNow - decay, Config.heatMin, Config.heatMax);
                }
            }
            s.heatBefore = heatBefore;
            s.heatAfter = heatAfter;
            s.heatDecay = heatBefore - heatAfter;

            SleepTributeInfo tribute = SleepSummaryRules.Tribute(State, Config, State.tickIndex, Catalog);
            s.tributeDue = tribute.due;
            s.tributePaidThisWeek = tribute.paidThisWeek;
            s.tributeQuota = tribute.quota;
            s.tributeDueDay = tribute.dueDay;
            s.tributeDaysLeft = tribute.daysLeft;
            s.tributeLine = SleepSummaryFormat.TributeLine(tribute.due, tribute.paidThisWeek, tribute.dueDay, tribute.quota, tribute.daysLeft);

            s.autosaved = autosaved;
            s.autosaveSlot = autosaved ? (autosaveSlot ?? "") : "";
            s.autosaveError = autosaveError ?? "";
            s.autosaveAt = autosaved
                ? "Day " + s.wakeDay.ToString(CultureInfo.InvariantCulture) + " \u00b7 " + SleepSummaryFormat.HourText(s.hour)
                : "";
            return s;
        }

        /// <summary>
        /// Travel to another unlocked city: advances travel ticks (RouteData.travelTicks when
        /// authored, else Config.travelTicks = 2), updates player.currentCityId, saves.
        /// </summary>
        public CoreResult Travel(string toCityId)
        {
            EnsureState();
            if (IsJailed) return CoreResult.Fail("jailed until tick " + State.player.jailUntilTick.ToString(CultureInfo.InvariantCulture));
            CityData city = Catalog.FindCity(toCityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (toCityId ?? "") + "'");
            if (!CharacterSelectRules.IsCityUnlocked(State.player, city))
            {
                return CoreResult.Fail("city '" + city.id + "' is locked until level " + city.unlockLevel.ToString(CultureInfo.InvariantCulture));
            }
            if (State.player.currentCityId == toCityId) return CoreResult.Fail("already in '" + toCityId + "'");

            int ticks = TravelTicksFor(State.player.currentCityId, toCityId);
            AdvanceTicks(ticks);
            State.player.currentCityId = toCityId;
            RefreshStory();
            SaveNow();
            return CoreResult.Ok();
        }

        /// <summary>Travel ticks for a hop: matching RouteData.travelTicks if &gt; 0, else Config.travelTicks, then the Pass Runner boon (-1 tick, min 1).</summary>
        public int TravelTicksFor(string fromCityId, string toCityId)
        {
            int ticks = Config.travelTicks;
            if (Catalog.routes != null)
            {
                for (int i = 0; i < Catalog.routes.Count; i++)
                {
                    RouteData r = Catalog.routes[i];
                    if (r != null && r.fromCityId == fromCityId && r.toCityId == toCityId && r.travelTicks > 0)
                    {
                        ticks = r.travelTicks;
                        break;
                    }
                }
            }
            return BoonRules.AdjustTravelTicks(ticks, State != null ? State.player : null, Config, Catalog);
        }

        /// <summary>
        /// Offline catch-up: lastSimUtc -> nowUnixSeconds converted to ticks (floor, capped at
        /// offlineCatchUpCapTicks = 72; future lastSimUtc or unset baseline -> 0). Advances that
        /// many ticks with events, resyncs lastSimUtc = now, returns ticks simulated.
        /// </summary>
        public int ApplyOfflineCatchUp(long nowUnixSeconds)
        {
            return ApplyOfflineCatchUp(nowUnixSeconds, true);
        }

        private int ApplyOfflineCatchUp(long nowUnixSeconds, bool raiseEvents)
        {
            EnsureState();
            int ticks = GameClock.OfflineElapsedTicks(State.lastSimUtc, nowUnixSeconds, Config);
            if (ticks > 0)
            {
                for (int i = 0; i < ticks; i++) AdvanceTickInternal(raiseEvents, false);
            }
            State.lastSimUtc = nowUnixSeconds;
            return ticks;
        }

        // ===================================================================== clamped state setters

        /// <summary>Adds to Respect, clamped to [respectMin, respectMax]. Returns the new value.</summary>
        public int AddRespect(int delta)
        {
            EnsureState();
            int adjusted = delta > 0 ? BoonRules.RespectGain(delta, State.player, Config, Catalog) : delta;
            int next = Clamp(State.player.respect + adjusted, Config.respectMin, Config.respectMax);
            if (next != State.player.respect)
            {
                State.player.respect = next;
                GameEvents.RaiseRespectChanged(next);
            }
            return next;
        }

        /// <summary>Adds to a city's Heat, clamped to [heatMin, heatMax]. Returns the new heat, or -1 if the city is unknown.</summary>
        public int AddHeat(string cityId, int delta)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return -1;
            // City trait (CityTraitRules.ApplyHeatDelta, heatGainPct): Heat GAINS only; decay / relief
            // and negative deltas are never scaled.
            if (delta > 0) delta = CityTraitRules.ApplyHeatDelta(delta, Catalog.FindCity(city.cityId));
            int next = Clamp(city.heat + delta, Config.heatMin, Config.heatMax);
            if (next != city.heat)
            {
                city.heat = next;
                GameEvents.RaiseHeatChanged(city.cityId, next);
            }
            return next;
        }

        /// <summary>Adds to clean cash (never below 0). Returns the new value.</summary>
        public int AddCleanCash(int delta)
        {
            EnsureState();
            long next = (long)State.player.cleanCash + delta;
            if (next < 0) next = 0;
            if (next > int.MaxValue) next = int.MaxValue;
            if (next != State.player.cleanCash)
            {
                State.player.cleanCash = (int)next;
                GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            }
            RefreshStory();
            return State.player.cleanCash;
        }

        /// <summary>
        /// Adds to dirty cash, clamped to [0, dirtyCap] (no upper cap once a laundering front is
        /// owned). Returns the new value.
        /// </summary>
        public int AddDirtyCash(int delta)
        {
            EnsureState();
            long next = (long)State.player.dirtyCash + delta;
            if (next < 0) next = 0;
            if (!LaunderRules.HasLaunderingFront(State, Catalog))
            {
                int cap = Config.dirtyCap + FrontPerkRules.DirtyCapBonus(State, Catalog);
                if (next > cap) next = cap;
            }
            if (next > int.MaxValue) next = int.MaxValue;
            if (next != State.player.dirtyCash)
            {
                State.player.dirtyCash = (int)next;
                GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            }
            RefreshStory();
            return State.player.dirtyCash;
        }

        /// <summary>Dirty cash cap currently in force: Config.dirtyCap, or -1 when unlimited (laundering front owned).</summary>
        public int DirtyCashCap()
        {
            EnsureState();
            return LaunderRules.HasLaunderingFront(State, Catalog) ? -1 : Config.dirtyCap + FrontPerkRules.DirtyCapBonus(State, Catalog);
        }

        /// <summary>Adds XP, recomputes level, raises OnXpChanged / OnLevelUp. Returns the new level.</summary>
        public int AddXp(int amount)
        {
            EnsureState();
            if (amount <= 0) return State.player.level;
            int beforeXp = State.player.xp;
            int beforeLevel = State.player.level;
            bool leveledUp;
            int newLevel = ProgressionSystem.AwardXp(State.player, amount, Config, out leveledUp);
            if (State.player.xp != beforeXp || newLevel != beforeLevel) GameEvents.RaiseXpChanged(State.player.xp, newLevel);
            if (leveledUp && newLevel > beforeLevel) GameEvents.RaiseLevelUp(newLevel);
            RefreshStory();
            return newLevel;
        }

        /// <summary>
        /// Intimidate (plan: Heat +15, tunable 15-20): adds the intimidate Heat to the given city
        /// (default: the player's current city). Returns the Heat actually added (0 if unknown city).
        /// </summary>
        public int Intimidate(string cityId = null)
        {
            EnsureState();
            string target = string.IsNullOrEmpty(cityId) ? State.player.currentCityId : cityId;
            CityState city = State.FindCity(target);
            if (city == null) return 0;
            int gain = Config.heatOnIntimidate;
            if (Config.randomizeIntimidateHeat)
            {
                DeterministicRng rng = DeterministicRng.Create(target ?? "", State.tickIndex, RngSalts.IntimidateHeat);
                gain = rng.NextRange(Config.heatOnIntimidateMin, Config.heatOnIntimidateMax);
            }
            int before = city.heat;
            AddHeat(target, gain);
            return city.heat - before;
        }

        /// <summary>
        /// Generic purchase helper (e.g. the Hardware Store): dirty cash first, then clean cash.
        /// Returns false (no change) when the player cannot afford it. NOT used for business
        /// purchases or dialogue cash costs: those require dirty cash only (plan section 05).
        /// </summary>
        public bool TrySpend(int amount)
        {
            EnsureState();
            if (amount <= 0) return true;
            long total = (long)State.player.dirtyCash + State.player.cleanCash;
            if (total < amount) return false;
            int fromDirty = Math.Min(State.player.dirtyCash, amount);
            int fromClean = amount - fromDirty;
            State.player.dirtyCash -= fromDirty;
            State.player.cleanCash -= fromClean;
            GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            RefreshStory();
            return true;
        }

        // ===================================================================== economy actions

        /// <summary>
        /// Sale counter: validates and prices the batch with MixCalculator at the current tick's
        /// phase (day 1.0 / night 1.5), pays dirty cash (capped), awards XP (+1 any sale, +5 first
        /// sale of a new recipe). Price above the customer's budget is the caller's check: compare
        /// result.price with the rolled budget and do not call Sell when it is above.
        /// </summary>
        public SaleResult Sell(MixedBatch batch)
        {
            EnsureState();
            SaleResult result = new SaleResult();
            string recipeKey = MixCalculator.RecipeKey(batch);
            bool isNew = State.player.discoveredRecipeIds == null || !State.player.discoveredRecipeIds.Contains(recipeKey);
            MixResult mix = MixCalculator.EvaluateAtTick(batch, Config, Catalog, State.tickIndex);
            if (!mix.valid)
            {
                result.success = false;
                result.error = mix.error;
                result.dirtyCash = State.player.dirtyCash;
                result.cleanCash = State.player.cleanCash;
                result.level = State.player.level;
                return result;
            }

            // L6 regional market: the MixCalculator price x the product's demand modifier in the
            // player's current city (1.0 = neutral, so the plain formula is unchanged).
            float market = MarketRules.ModifierFor(State, State.player.currentCityId, batch.productId);
            int price = MarketRules.AdjustedPrice(mix.price, market);
            // Narrative update: the playable character's start boon (sales / quality / first-batch
            // / new-recipe factors) scales the sale price before the connector bonus.
            float boonMult = BoonRules.SalePriceMultiplier(State.player, Config, Catalog, batch.productId, isNew, mix, GameClock.IsNight(State.tickIndex, Config));
            if (boonMult != 1f)
            {
                price = (int)Math.Round(price * (double)boonMult, MidpointRounding.AwayFromZero);
                if (price < 0) price = 0;
            }
            // L5 connector lieutenant in the current city: +percent on the sale price.
            int connectorPercent = LieutenantRules.ConnectorSaleBonusPercent(State, State.player.currentCityId, Config);
            if (connectorPercent > 0) price = price + (int)((long)price * connectorPercent / 100);
            // Wave B: preferred-product tip (+preferenceSaleBonusPercent when the city's weight for
            // the product is > 1) and a demanding regular's tip (+regularDemandingTipPercent).
            string resolvedEffectForTips = string.IsNullOrEmpty(mix.resolvedEffectId) ? mix.dominantEffectId : mix.resolvedEffectId;
            CityState saleCityForTips = State.FindCity(State.player.currentCityId);
            if (saleCityForTips != null)
            {
                int prefPct = RegularRules.SalePreferenceBonusPercent(saleCityForTips, Config, batch.productId);
                if (prefPct > 0) price += (int)((long)price * prefPct / 100);
            }
            int demandPct = RegularRules.DemandingTipPercent(State, Config, State.player.currentCityId, batch.productId, resolvedEffectForTips);
            if (demandPct > 0) price += (int)((long)price * demandPct / 100);
            // City trait (CityTraitRules.ApplySalePrice, salePricePct): applied ONCE on the final
            // payout of the sale city (after market / boon / connector / tips) — not inside MixCalculator.
            CityData saleCityData = Catalog.FindCity(State.player.currentCityId);
            if (saleCityData != null && saleCityData.salePricePct != 0) price = CityTraitRules.ApplySalePrice(price, saleCityData);
            result.basePrice = mix.price;
            result.marketModifier = market;
            result.price = price;
            result.quality = mix.quality;
            result.dominantIngredientId = mix.dominantIngredientId;
            result.dominantEffectId = mix.dominantEffectId;
            result.isLegend = mix.isLegend;
            result.crazeWeight = mix.crazeWeight;
            result.resolvedEffectId = string.IsNullOrEmpty(mix.resolvedEffectId) ? mix.dominantEffectId : mix.resolvedEffectId;

            if (isNew)
            {
                if (State.player.discoveredRecipeIds == null) State.player.discoveredRecipeIds = new List<string>();
                State.player.discoveredRecipeIds.Add(recipeKey);
            }
            result.firstSaleOfRecipe = isNew;

            int before = State.player.dirtyCash;
            AddDirtyCash(price);
            result.paid = State.player.dirtyCash - before;
            result.dirtyCash = State.player.dirtyCash;
            result.cleanCash = State.player.cleanCash;
            ProductData soldProduct = Catalog.FindProduct(batch.productId);
            EnsureLedgers();
            _ledger.RecordSale(batch.productId, soldProduct != null ? soldProduct.displayName : batch.productId,
                soldProduct != null ? soldProduct.scheme : Underlord.Core.Minigames.MoneyScheme.None, 1, result.paid, 0);

            // L7 quest counters: units sold + lifetime dirty dollars earned from sales.
            if (State.player.unitsSold < long.MaxValue) State.player.unitsSold += 1;
            if (result.paid > 0) State.player.totalDirtyEarned += result.paid;

            // Wave B: the sale feeds the current city's regulars (create / raise dependence /
            // become demanding / clear a demanding regular that was served).
            RegularSaleOutcome regularOutcome = RegularRules.RecordSale(State, Config, Catalog, State.player.currentCityId, batch.productId, resolvedEffectForTips, State.tickIndex);
            RaiseRegularEvents(State.player.currentCityId, regularOutcome);

            // L5 undercover buyer in the sale city: the next sale flips and adds audit heat.
            CityState saleCity = State.FindCity(State.player.currentCityId);
            if (saleCity != null)
            {
                int auditAdded = UndercoverRules.ApplySalePenalty(State, saleCity, Config, State.tickIndex);
                if (auditAdded > 0)
                {
                    LogAndRaise(saleCity.cityId, WorldEventTypes.UndercoverBuyer, "undercover", OwnerIds.Player,
                        "Undercover buyer in " + CityName(saleCity.cityId) + ": sale flipped, audit heat +" + auditAdded.ToString(CultureInfo.InvariantCulture) + ".");
                }
            }

            QuestRules.Evaluate(State, Config, Catalog);

            int xp = Config.xpPerSale + (isNew ? Config.xpFirstSaleNewRecipe : 0);
            if (saleCityData != null && saleCityData.xpPct != 0) xp = CityTraitRules.ApplyXp(xp, saleCityData);
            result.xpAwarded = xp;
            result.level = AddXp(xp);
            result.success = true;
            RefreshStory();
            return result;
        }

        /// <summary>
        /// Manual laundering: converts up to maxDirtyToLaunder dirty -> clean, limited by the
        /// daily capacity of owned laundering fronts ($250/day for the Spur) and available dirty
        /// cash. Returns clean dollars produced. (The simulator also runs this automatically up to
        /// full daily capacity at every day rollover.)
        /// </summary>
        public int Launder(int maxDirtyToLaunder)
        {
            EnsureState();
            int converted = LaunderRules.Apply(State, Catalog, maxDirtyToLaunder, Config);
            if (converted > 0)
            {
                EnsureLedgers();
                _ledger.RecordLaunder(converted);
                GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
                RefreshStory();
            }
            return converted;
        }

        /// <summary>Collects uncollected stockpile from one player-owned site into dirty cash. Returns dollars collected.</summary>
        public int CollectSite(string siteId)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null || b.owner != OwnerIds.Player || b.stockpile <= 0) return 0;
            int room = DirtyRoom();
            int paid = Math.Min(b.stockpile, room);
            if (paid <= 0) return 0;
            b.stockpile -= paid;
            AddDirtyCash(paid);
            EnsureLedgers();
            _ledger.RecordCollected(paid);
            RefreshStory();
            return paid;
        }

        /// <summary>Collects every player-owned site's stockpile in one city. Returns dollars collected.</summary>
        public int CollectCity(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null || city.businesses == null) return 0;
            int total = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player || b.stockpile <= 0) continue;
                int room = DirtyRoom();
                int paid = Math.Min(b.stockpile, room);
                if (paid <= 0) break;
                b.stockpile -= paid;
                total += paid;
            }
            if (total > 0)
            {
                AddDirtyCash(total);
                EnsureLedgers();
                _ledger.RecordCollected(total);
                RefreshStory();
            }
            return total;
        }

        private int DirtyRoom()
        {
            if (LaunderRules.HasLaunderingFront(State, Catalog)) return int.MaxValue;
            int cap = Config.dirtyCap + FrontPerkRules.DirtyCapBonus(State, Catalog);
            int room = cap - State.player.dirtyCash;
            return room > 0 ? room : 0;
        }

        // ===================================================================== bottle inventory & back-room crates

        /// <summary>
        /// Bottles the player is carrying: read-only view of State.player.bottles (flat BottleStock
        /// stacks with counts, merged per productId + qualityPercent + ingredient set).
        /// </summary>
        public IReadOnlyList<BottleStock> Bottles
        {
            get
            {
                EnsureState();
                EnsureBottleLists();
                return State.player.bottles;
            }
        }

        /// <summary>Total bottles the player is carrying.</summary>
        public int BottleCount
        {
            get
            {
                EnsureState();
                return TotalCarriedBottles();
            }
        }

        /// <summary>
        /// Hotbar pack capacity. Slot mode (Config.hotbarSlots &gt; 0, default): hotbarSlots x
        /// itemStackLimit pack units (8 x 20 = 160). Legacy slot-less mode (hotbarSlots &lt;= 0):
        /// Config.playerBottleCap (or unlimited when that is non-positive too).
        /// </summary>
        public int BottleCapacity
        {
            get
            {
                if (Config.hotbarSlots > 0)
                {
                    int perSlot = Config.itemStackLimit > 0 ? Config.itemStackLimit : 1;
                    long cap = (long)Config.hotbarSlots * perSlot;
                    return cap > int.MaxValue ? int.MaxValue : (int)cap;
                }
                return Config.playerBottleCap > 0 ? Config.playerBottleCap : int.MaxValue;
            }
        }

        /// <summary>
        /// Units the player carries of one product at one quality, across all recipes. Quality is
        /// product-aware: shake products snap to the allowed set (invalid -> 0); harvest products
        /// match the rounded percent (e.g. 1.10 -> 110). Unknown product -> 0.
        /// </summary>
        public int BottleCountOf(string productId, float quality)
        {
            EnsureState();
            ProductData product = Catalog.FindProduct(productId);
            if (product == null) return 0;
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(quality, product, Config, out qualityPercent)) return 0;
            return BottleStocks.CountOf(State.player.bottles, productId ?? "", qualityPercent);
        }

        /// <summary>Units the player carries of one exact recipe in ADDITION order: product, quality (product-aware) and ingredient list (order-sensitive: [a, b] != [b, a]).</summary>
        public int BottleCountOf(string productId, float quality, IList<string> ingredientIds)
        {
            EnsureState();
            ProductData product = Catalog.FindProduct(productId);
            if (product == null) return 0;
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(quality, product, Config, out qualityPercent)) return 0;
            return BottleStocks.CountOf(State.player.bottles, productId ?? "", qualityPercent, ingredientIds);
        }

        /// <summary>
        /// Adds one plain bottle (no ingredients: base bottle / Darlene's production) under the
        /// default cap (BottleCapacity). Validates the product exists in the catalog and the shake
        /// quality snaps to the allowed set (0.8 / 1.0 / 1.2). Fails "bottle capacity reached (N)"
        /// when full. Raises OnBottlesChanged on success.
        /// </summary>
        public CoreResult AddBottle(string productId, float quality)
        {
            return TryAddBottle(productId, quality, BottleCapacity);
        }

        /// <summary>
        /// Adds one plain bottle (no ingredients) if the carried total after adding would not
        /// exceed maxCount (maxCount &lt; 0 uses BottleCapacity). Fails atomically:
        ///   "unknown product: '...'", "shake quality X is not one of the allowed values",
        ///   "bottle capacity reached (N)".
        /// </summary>
        public CoreResult TryAddBottle(string productId, float quality, int maxCount)
        {
            EnsureState();
            ProductData product = Catalog.FindProduct(productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(quality, product, Config, out qualityPercent))
            {
                return CoreResult.Fail(QualityError(product, quality));
            }
            BottleStock stock = new BottleStock(product.id, null, qualityPercent, 1);
            return TryAddBottle(stock, maxCount);
        }

        /// <summary>
        /// Adds a validated MixedBatch (the bottle just collected at the MixStation) to the carried
        /// inventory under the default cap: validates/price-checks nothing about price, validates
        /// product, ingredient ids (0..max), max ingredients and quality through MixCalculator,
        /// then stores productId + ingredientIds in addition order (pour order) + qualityPercent.
        /// The stored bottle keeps its recipe and pour order, so TryTakeBottle(...).ToMixedBatch()
        /// reproduces the same batch (same reaction/effect/price) for Sell.
        /// </summary>
        public CoreResult AddBottle(MixedBatch batch)
        {
            return TryAddBottle(batch, BottleCapacity);
        }

        /// <summary>Adds one MixedBatch bottle if the carried total would not exceed maxCount (maxCount &lt; 0 = BottleCapacity).</summary>
        public CoreResult TryAddBottle(MixedBatch batch, int maxCount)
        {
            EnsureState();
            if (batch == null) return CoreResult.Fail("batch is null");
            ProductData product = Catalog.FindProduct(batch.productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (batch.productId ?? "") + "'");
            MixResult mix = MixCalculator.EvaluateAtTick(batch, Config, Catalog, State.tickIndex);
            if (!mix.valid) return CoreResult.Fail(mix.error);
            // Product-aware stored quality: shake products keep the snapped value; harvest products
            // keep the produced quality rounded to an integer percent.
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(mix.quality, product, Config, out qualityPercent))
            {
                return CoreResult.Fail("batch cannot be stored as a bottle");
            }
            BottleStock stock = new BottleStock(product.id, batch.ingredientIds, qualityPercent, 1);
            return TryAddBottle(stock, maxCount);
        }

        /// <summary>Adds a BottleStock (1..N bottles of one recipe) under the default cap.</summary>
        public CoreResult AddBottle(BottleStock stock)
        {
            return TryAddBottle(stock, BottleCapacity);
        }

        /// <summary>
        /// Adds stock.count bottles of one recipe to the carried inventory and merges them into a
        /// matching stack (same product, quality and ingredient set). Atomic and validated:
        ///   "bottle is null", "bottle count must be >= 1", "unknown product: '...'",
        ///   "bottle quality X% is not one of the allowed values", "unknown ingredient: '...'",
        ///   "too many ingredients: N > M", "bottle capacity reached (K)" (nothing is added on failure).
        /// maxCount &lt; 0 uses BottleCapacity. Raises OnBottlesChanged on success.
        /// </summary>
        public CoreResult TryAddBottle(BottleStock stock, int maxCount)
        {
            EnsureState();
            if (stock == null) return CoreResult.Fail("bottle is null");
            if (stock.count <= 0) return CoreResult.Fail("bottle count must be >= 1");
            ProductData product = Catalog.FindProduct(stock.productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (stock.productId ?? "") + "'");
            if (!MixCalculator.IsQualityPercent(stock.qualityPercent, product, Config))
            {
                if (MixCalculator.UsesShakeQuality(product))
                {
                    return CoreResult.Fail("bottle quality " + stock.qualityPercent.ToString(CultureInfo.InvariantCulture) + "% is not one of the allowed values");
                }
                return CoreResult.Fail("bottle quality " + stock.qualityPercent.ToString(CultureInfo.InvariantCulture) + "% is outside the allowed range (1.." + ((int)Math.Round(Config.shakeQualityHigh * 100.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + ")");
            }
            List<string> ingredients = BottleStocks.CanonicalIngredients(stock.ingredientIds);
            int maxFromConfig = Config.maxIngredientsPerBottle < 0 ? 0 : Config.maxIngredientsPerBottle;
            int maxFromProduct = product.maxIngredients > 0 ? product.maxIngredients : maxFromConfig;
            int maxIngredients = Math.Min(maxFromConfig, maxFromProduct);
            if (ingredients.Count > maxIngredients)
            {
                return CoreResult.Fail("too many ingredients: " + ingredients.Count.ToString(CultureInfo.InvariantCulture) + " > " + maxIngredients.ToString(CultureInfo.InvariantCulture));
            }
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (Catalog.FindIngredient(ingredients[i]) == null)
                {
                    return CoreResult.Fail("unknown ingredient: '" + ingredients[i] + "'");
                }
            }
            EnsureBottleLists();
            string tier = string.IsNullOrEmpty(stock.packageTier) ? PackageTiers.Loose : stock.packageTier;
            if (!PackageTiers.IsKnown(tier)) return CoreResult.Fail("unknown package tier: '" + tier + "'");
            return TryAddToHotbar(product.id, ingredients, stock.qualityPercent, tier, stock.count, maxCount);
        }

        /// <summary>
        /// Shared hotbar insert (Wave D): enforces the pack-count cap (maxCount, negative =
        /// BottleCapacity), then the slot model when Config.hotbarSlots &gt; 0 — same-key stacks
        /// merge up to Config.itemStackLimit pack units, a different key opens a new slot, and a
        /// full hotbar fails atomically with "hotbar slots full (N)". With hotbarSlots &lt;= 0 the
        /// legacy unbounded merge applies.
        /// </summary>
        private CoreResult TryAddToHotbar(string productId, List<string> ingredients, int qualityPercent, string packageTier, int count, int maxCount)
        {
            EnsureBottleLists();
            int cap = maxCount < 0 ? BottleCapacity : maxCount;
            if ((long)TotalCarriedBottles() + count > cap)
            {
                return CoreResult.Fail("bottle capacity reached (" + cap.ToString(CultureInfo.InvariantCulture) + ")");
            }
            int slots = Config.hotbarSlots;
            if (slots > 0)
            {
                int perSlot = Config.itemStackLimit > 0 ? Config.itemStackLimit : ItemStacks.DefaultStackLimit;
                int need = BottleStocks.AdditionalSlotsNeeded(State.player.bottles, productId, ingredients, qualityPercent, packageTier, count, perSlot);
                if (State.player.bottles.Count + need > slots)
                {
                    return CoreResult.Fail("hotbar slots full (" + slots.ToString(CultureInfo.InvariantCulture) + ")");
                }
                BottleStocks.AddPackUnits(State.player.bottles, productId, ingredients, qualityPercent, packageTier, count, perSlot);
            }
            else
            {
                BottleStocks.AddTiered(State.player.bottles, productId, ingredients, qualityPercent, packageTier, count);
            }
            RaiseBottlesChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Adds `count` units of a product at a quality and optional ingredient set to the carried
        /// inventory under the default cap (BottleCapacity) — the grow / harvest entry point (L2).
        /// Product-generic: works for any catalog product. Free of charge and without a MixStation
        /// (the caller has already produced the units). Validates atomically: count &gt;= 1,
        /// product exists, quality allowed for the product (shake products: snaps within tolerance
        /// of the allowed set; harvest products: any quality in (0, shakeQualityHigh]), ingredient
        /// ids exist and fit the product's max, capacity. Merges into a matching stack and raises
        /// OnBottlesChanged on success.
        /// </summary>
        public CoreResult AddProductUnits(string productId, float quality, IReadOnlyList<string> ingredientIds, int count)
        {
            return TryAddProductUnits(productId, quality, ingredientIds, count, BottleCapacity);
        }

        /// <summary>AddProductUnits under an explicit carried cap (maxCount &lt; 0 = BottleCapacity). Same validation and messages as TryAddBottle.</summary>
        public CoreResult TryAddProductUnits(string productId, float quality, IReadOnlyList<string> ingredientIds, int count, int maxCount)
        {
            EnsureState();
            if (count <= 0) return CoreResult.Fail("bottle count must be >= 1");
            ProductData product = Catalog.FindProduct(productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(quality, product, Config, out qualityPercent))
            {
                return CoreResult.Fail(QualityError(product, quality));
            }
            List<string> raw = new List<string>();
            if (ingredientIds != null)
            {
                for (int i = 0; i < ingredientIds.Count; i++) raw.Add(ingredientIds[i]);
            }
            List<string> ingredients = BottleStocks.CanonicalIngredients(raw);
            int maxFromConfig = Config.maxIngredientsPerBottle < 0 ? 0 : Config.maxIngredientsPerBottle;
            int maxFromProduct = product.maxIngredients > 0 ? product.maxIngredients : maxFromConfig;
            int maxIngredients = Math.Min(maxFromConfig, maxFromProduct);
            if (ingredients.Count > maxIngredients)
            {
                return CoreResult.Fail("too many ingredients: " + ingredients.Count.ToString(CultureInfo.InvariantCulture) + " > " + maxIngredients.ToString(CultureInfo.InvariantCulture));
            }
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (Catalog.FindIngredient(ingredients[i]) == null)
                {
                    return CoreResult.Fail("unknown ingredient: '" + ingredients[i] + "'");
                }
            }
            EnsureBottleLists();
            return TryAddToHotbar(product.id, ingredients, qualityPercent, PackageTiers.Loose, count, maxCount);
        }

        private string QualityError(ProductData product, float quality)
        {
            if (MixCalculator.UsesShakeQuality(product))
            {
                return "shake quality " + quality.ToString("0.###", CultureInfo.InvariantCulture) + " is not one of the allowed values";
            }
            return "quality " + quality.ToString("0.###", CultureInfo.InvariantCulture) + " is outside the allowed range (0, " + MixCalculator.MaxQuality(product, Config).ToString("0.###", CultureInfo.InvariantCulture) + "]";
        }

        /// <summary>
        /// Takes one bottle from the front of the carried inventory (first stack, acquisition order)
        /// for selling. `taken` is a single-bottle BottleStock (count 1) carrying the recipe
        /// (productId, ingredientIds, qualityPercent); use taken.ToMixedBatch() for Sell /
        /// MixCalculator. Fails "no bottles" when empty. Raises OnBottlesChanged on success.
        /// </summary>
        public CoreResult TryTakeBottle(out BottleStock taken)
        {
            EnsureState();
            EnsureBottleLists();
            if (!BottleStocks.TryTakeOne(State.player.bottles, out taken))
            {
                taken = null;
                return CoreResult.Fail("no bottles");
            }
            RaiseBottlesChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Discards every carried bottle. Raises OnBottlesChanged when anything was removed.</summary>
        public void ClearBottles()
        {
            EnsureState();
            EnsureBottleLists();
            if (State.player.bottles.Count == 0) return;
            State.player.bottles.Clear();
            RaiseBottlesChanged();
        }

        /// <summary>Bottles in a city's back-room crate (read-only view; null for an unknown city). Darlene's bottles have no ingredients.</summary>
        public IReadOnlyList<BottleStock> GetCrate(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return null;
            EnsureCrate(city);
            return city.crate;
        }

        /// <summary>Total bottles in a city's back-room crate (0 for an unknown city).</summary>
        public int CrateBottleCount(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return 0;
            return BottleStocks.Total(city.crate);
        }

        /// <summary>
        /// Moves up to (BottleCapacity - BottleCount) bottles from a city's back-room crate into the
        /// player's carried inventory, front of the crate list first, keeping each recipe.
        /// Returns the number of bottles moved (0 when the crate is empty, the city is unknown, or
        /// the player is at capacity). Raises OnBottlesChanged when anything moved.
        /// </summary>
        public int CollectCrate(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return 0;
            EnsureBottleLists();
            if (city.crate == null || city.crate.Count == 0) return 0;
            // Wave D: move one bottle at a time through the hotbar rules (pack-count cap and, in
            // slot mode, the hotbarSlots x itemStackLimit stacks), raising OnBottlesChanged once.
            int moved = 0;
            int guard = 0;
            while (guard++ < 1000000)
            {
                BottleStock front = null;
                for (int i = 0; i < city.crate.Count; i++)
                {
                    if (city.crate[i] != null && city.crate[i].count > 0) { front = city.crate[i]; break; }
                }
                if (front == null) break;
                if ((long)TotalCarriedBottles() + 1 > BottleCapacity) break;
                string tier = PackageRules.BottleTier(front);
                int slots = Config.hotbarSlots;
                if (slots > 0)
                {
                    int perSlot = Config.itemStackLimit > 0 ? Config.itemStackLimit : ItemStacks.DefaultStackLimit;
                    int need = BottleStocks.AdditionalSlotsNeeded(State.player.bottles, front.productId, front.ingredientIds, front.qualityPercent, tier, 1, perSlot);
                    if (State.player.bottles.Count + need > slots) break;
                    BottleStocks.AddPackUnits(State.player.bottles, front.productId, front.ingredientIds, front.qualityPercent, tier, 1, perSlot);
                }
                else
                {
                    BottleStocks.AddTiered(State.player.bottles, front.productId, front.ingredientIds, front.qualityPercent, tier, 1);
                }
                front.count -= 1;
                if (front.count <= 0) city.crate.Remove(front);
                moved++;
            }
            if (moved > 0)
            {
                RaiseBottlesChanged();
                RefreshStory();
            }
            return moved;
        }

        // ===================================================================== ingredient inventory

        /// <summary>
        /// Ingredients the player is carrying: read-only view of State.player.ingredients (flat
        /// IngredientStock stacks, one entry per ingredientId with a count; acquisition order).
        /// </summary>
        public IReadOnlyList<IngredientStock> Ingredients
        {
            get
            {
                EnsureState();
                EnsureIngredientLists();
                return State.player.ingredients;
            }
        }

        /// <summary>Total ingredient items across every kind.</summary>
        public int IngredientTotal
        {
            get
            {
                EnsureState();
                return TotalIngredients();
            }
        }

        /// <summary>Per-kind ingredient cap in force (BalanceConfig.ingredientCapPerKind = 20; &lt;= 0 = unlimited).</summary>
        public int IngredientCapacityPerKind
        {
            get { return Config.ingredientCapPerKind; }
        }

        /// <summary>How many of one ingredient the player is carrying (0 for unknown/empty ids).</summary>
        public int GetIngredientCount(string ingredientId)
        {
            EnsureState();
            return IngredientStocks.CountOf(State.player.ingredients, ingredientId);
        }

        /// <summary>
        /// Adds count items of one ingredient (default 1) to the player's ingredient inventory.
        /// Validates the id against the catalog (IngredientData.id) and the per-kind cap
        /// (BalanceConfig.ingredientCapPerKind; &lt;= 0 = unlimited). Raises
        /// OnIngredientsChanged(ingredientId, newCount) on success.
        /// Fails atomically: "unknown ingredient: '...'", "count must be >= 1",
        /// "ingredient cap reached (N) for '...'".
        /// </summary>
        public CoreResult AddIngredient(string ingredientId, int count = 1)
        {
            return TryAddIngredient(ingredientId, count);
        }

        /// <summary>Same as AddIngredient: adds count items of one ingredient if known and under the cap. Fails atomically with a CoreResult.</summary>
        public CoreResult TryAddIngredient(string ingredientId, int count = 1)
        {
            EnsureState();
            if (count <= 0) return CoreResult.Fail("count must be >= 1");
            IngredientData def = Catalog.FindIngredient(ingredientId);
            if (def == null) return CoreResult.Fail("unknown ingredient: '" + (ingredientId ?? "") + "'");
            EnsureIngredientLists();
            int current = IngredientStocks.CountOf(State.player.ingredients, def.id);
            int cap = Config.ingredientCapPerKind;
            if (cap > 0 && current + count > cap)
            {
                return CoreResult.Fail("ingredient cap reached (" + cap.ToString(CultureInfo.InvariantCulture) + ") for '" + def.id + "'");
            }
            IngredientStocks.Add(State.player.ingredients, def.id, count);
            GameEvents.RaiseIngredientsChanged(def.id, current + count);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Removes count items of one ingredient (default 1) — the MixStation calls this when it
        /// adds an ingredient to a bottle. Atomic: returns false and changes nothing (no event)
        /// when the player has fewer than count (or count &lt;= 0 / unknown id). On success raises
        /// OnIngredientsChanged(ingredientId, newCount); an emptied stack is removed from the list.
        /// </summary>
        public bool TryConsumeIngredient(string ingredientId, int count = 1)
        {
            EnsureState();
            EnsureIngredientLists();
            if (!IngredientStocks.TryConsume(State.player.ingredients, ingredientId, count)) return false;
            GameEvents.RaiseIngredientsChanged(ingredientId, IngredientStocks.CountOf(State.player.ingredients, ingredientId));
            return true;
        }

        /// <summary>Discards every ingredient. Raises OnIngredientsChanged("", 0) when anything was removed.</summary>
        public void ClearIngredients()
        {
            EnsureState();
            EnsureIngredientLists();
            if (State.player.ingredients.Count == 0) return;
            State.player.ingredients.Clear();
            GameEvents.RaiseIngredientsChanged("", 0);
        }

        // ===================================================================== stashes & trash (Wave A)

        /// <summary>Every stash container in the state (PlayerProgress.stashes, read-only view).</summary>
        public IReadOnlyList<StashState> Stashes
        {
            get
            {
                EnsureState();
                if (State.player.stashes == null) State.player.stashes = new List<StashState>();
                return State.player.stashes;
            }
        }

        /// <summary>Stash by id ("stash_&lt;n&gt;"), or null.</summary>
        public StashState FindStash(string stashId)
        {
            EnsureState();
            if (State.player == null || State.player.stashes == null || string.IsNullOrEmpty(stashId)) return null;
            for (int i = 0; i < State.player.stashes.Count; i++)
            {
                StashState stash = State.player.stashes[i];
                if (stash != null && stash.id == stashId) return stash;
            }
            return null;
        }

        /// <summary>
        /// Creates a stash container in a city of the given kind (StashKinds.Room / Locker / Trunk /
        /// Warehouse — generic words). Capacity comes from Config.stashCapacity* (12 / 24 / 40 / 200).
        /// No ownership or schedule gate in Wave A (scene interactables create them later). The id
        /// is the next free "stash_&lt;n&gt;"; read it with the out overload.
        /// </summary>
        public CoreResult TryCreateStash(string cityId, string kind)
        {
            string stashId;
            return TryCreateStash(cityId, kind, out stashId);
        }

        /// <summary>TryCreateStash overload returning the new stash id.</summary>
        public CoreResult TryCreateStash(string cityId, string kind, out string stashId)
        {
            stashId = "";
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            if (!StashKinds.IsKnown(kind)) return CoreResult.Fail("unknown stash kind: '" + (kind ?? "") + "'");
            int capacity = StashKinds.CapacityFor(kind, Config);
            if (capacity <= 0) return CoreResult.Fail("stash capacity for kind '" + kind + "' is not configured");
            if (State.player.stashes == null) State.player.stashes = new List<StashState>();
            int n = State.player.stashes.Count + 1;
            string id = "stash_" + n.ToString(CultureInfo.InvariantCulture);
            while (FindStash(id) != null)
            {
                n++;
                id = "stash_" + n.ToString(CultureInfo.InvariantCulture);
            }
            StashState stash = new StashState();
            stash.id = id;
            stash.kind = kind;
            stash.cityId = cityId;
            stash.productId = "";
            stash.count = 0;
            stash.capacity = capacity;
            // Wave D bridge: every stash also gets a mirrored ContainerState (room / locker / warehouse
            // -> kind "rack", trunk -> kind "trunk"; maxSlots = ceil(capacity / itemStackLimit)) so the
            // container system can see the same stock. The stash stays the source of truth for the
            // legacy verbs; the mirror tracks standard-quality loose pack units.
            string mirrorKind = kind == StashKinds.Trunk ? ContainerKinds.Trunk : ContainerKinds.Rack;
            int perSlot = PackPerSlotLimit;
            int mirrorSlots = (capacity + perSlot - 1) / perSlot;
            if (mirrorSlots < 1) mirrorSlots = 1;
            ContainerState mirror = new ContainerState();
            mirror.id = NextContainerId();
            mirror.kind = mirrorKind;
            mirror.cityId = cityId;
            mirror.siteId = "";
            mirror.ownerId = OwnerIds.Player;
            mirror.maxSlots = mirrorSlots;
            if (State.player.containers == null) State.player.containers = new List<ContainerState>();
            State.player.containers.Add(mirror);
            stash.containerId = mirror.id;
            State.player.stashes.Add(stash);
            stashId = id;
            return CoreResult.Ok();
        }

        /// <summary>
        /// Deposits product units into a stash from the stash city's crate: validates the stash,
        /// the product (catalog), the stash's single product type, capacity and crate availability;
        /// atomic on failure ("unknown stash", "unknown product", "stash '...' holds '...'",
        /// "stash capacity reached (N)", "not enough '&lt;product&gt;' in '&lt;city&gt;' crate: need N, have M").
        /// </summary>
        public CoreResult TryDepositStash(string stashId, string productId, int count)
        {
            EnsureState();
            StashState stash = FindStash(stashId);
            if (stash == null) return CoreResult.Fail("unknown stash: '" + (stashId ?? "") + "'");
            if (count <= 0) return CoreResult.Fail("count must be >= 1");
            ProductData product = Catalog.FindProduct(productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            if (!string.IsNullOrEmpty(stash.productId) && stash.productId != productId)
            {
                return CoreResult.Fail("stash '" + stashId + "' holds '" + stash.productId + "'");
            }
            if ((long)stash.count + count > stash.capacity)
            {
                return CoreResult.Fail("stash capacity reached (" + stash.capacity.ToString(CultureInfo.InvariantCulture) + ")");
            }
            CityState city = State.FindCity(stash.cityId);
            if (city == null) return CoreResult.Fail("stash city not found: '" + (stash.cityId ?? "") + "'");
            if (city.crate == null) city.crate = new List<BottleStock>();
            int available = StashRules.UnitsOf(city.crate, productId);
            if (available < count)
            {
                return CoreResult.Fail("not enough '" + productId + "' in '" + (stash.cityId ?? "") + "' crate: need " + count.ToString(CultureInfo.InvariantCulture) + ", have " + available.ToString(CultureInfo.InvariantCulture));
            }
            StashRules.RemoveUnits(city.crate, productId, count);
            stash.productId = productId;
            stash.count += count;
            // Wave D bridge: mirror the deposited loose units into the stash's ContainerState.
            ContainerState mirror = FindContainer(stash.containerId);
            if (mirror != null)
            {
                ItemStack moved = ItemStacks.Product(productId, null, "", 1f, PackageTiers.Loose, count);
                ContainerRules.Add(mirror, moved, PackPerSlotLimit);
            }
            RaiseBottlesChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Withdraws product units from a stash back into the stash city's crate as plain bottles at
        /// the standard shake quality. Atomic on failure ("unknown stash", "unknown product",
        /// "stash '...' holds '...'", "not enough '&lt;product&gt;' in stash '...': need N, have M").
        /// </summary>
        public CoreResult TryWithdrawStash(string stashId, string productId, int count)
        {
            EnsureState();
            StashState stash = FindStash(stashId);
            if (stash == null) return CoreResult.Fail("unknown stash: '" + (stashId ?? "") + "'");
            if (count <= 0) return CoreResult.Fail("count must be >= 1");
            ProductData product = Catalog.FindProduct(productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            if (stash.productId != productId)
            {
                return CoreResult.Fail("stash '" + stashId + "' holds '" + (stash.productId ?? "") + "'");
            }
            if (stash.count < count)
            {
                return CoreResult.Fail("not enough '" + productId + "' in stash '" + stashId + "': need " + count.ToString(CultureInfo.InvariantCulture) + ", have " + stash.count.ToString(CultureInfo.InvariantCulture));
            }
            CityState city = State.FindCity(stash.cityId);
            if (city == null) return CoreResult.Fail("stash city not found: '" + (stash.cityId ?? "") + "'");
            if (city.crate == null) city.crate = new List<BottleStock>();
            int percent = MixCalculator.StandardQualityPercent(Config);
            BottleStocks.Add(city.crate, productId, percent, count);
            stash.count -= count;
            // Wave D bridge: take the mirrored loose units back out of the stash's ContainerState.
            ContainerState mirror = FindContainer(stash.containerId);
            if (mirror != null)
            {
                int takenUnits;
                ContainerRules.ConsumeUnits(mirror, productId, count, PackPerSlotLimit, out takenUnits);
            }
            RaiseBottlesChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Collects the trash of every player-owned site in a city: each site with waste &gt; 0 pays
        /// waste * trashCashPerBag dirty cash (default $4 a bag), waste resets to 0 and care to
        /// careMax (100), and one trash_collected event is logged per site. Returns the dirty cash
        /// actually added (0 when unknown city / nothing to collect).
        /// </summary>
        public int TryCollectTrash(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null || city.businesses == null) return 0;
            int totalPaid = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player || b.waste <= 0) continue;
                totalPaid += CollectSiteTrash(city, b);
            }
            if (totalPaid > 0) RefreshStory();
            return totalPaid;
        }

        /// <summary>Collects one site's trash (see TryCollectTrash(cityId)). Returns the dirty cash actually added.</summary>
        public int TryCollectTrashSite(string siteId)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null || city == null || b.owner != OwnerIds.Player || b.waste <= 0) return 0;
            int paid = CollectSiteTrash(city, b);
            if (paid > 0) RefreshStory();
            return paid;
        }

        private int CollectSiteTrash(CityState city, BusinessState business)
        {
            int bags = business.waste;
            if (bags <= 0) return 0;
            int before = State.player.dirtyCash;
            int cash = bags * Math.Max(0, Config.trashCashPerBag);
            WasteRules.ClearWaste(business, Config);
            if (cash > 0) AddDirtyCash(cash);
            int paid = State.player.dirtyCash - before;
            if (paid < 0) paid = 0;
            if (paid > 0)
            {
                EnsureLedgers();
                _ledger.RecordCollected(paid);
            }
            LogAndRaise(city.cityId, WorldEventTypes.TrashCollected, OwnerIds.Player, business.siteId,
                "Collected " + bags.ToString(CultureInfo.InvariantCulture) + " bags of trash in " + CityName(city.cityId) + " ($" + paid.ToString(CultureInfo.InvariantCulture) + " dirty).");
            return paid;
        }

        // ===================================================================== production slots (Wave A2)

        /// <summary>The production slots of a site (BusinessState.productionSlots; empty list for an unknown site).</summary>
        public IReadOnlyList<ProductionSlot> ProductionSlots(string siteId)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null) return new List<ProductionSlot>();
            if (b.productionSlots == null) b.productionSlots = new List<ProductionSlot>();
            return b.productionSlots;
        }

        /// <summary>
        /// Starts a production slot on an owned production site. The site's BusinessData.lineId must
        /// equal lineId; the product defaults to the first catalog product whose ProductData.lineId
        /// is this line. No seed/ingredient cost. Fails on unknown site / not owned / unknown line
        /// / site not on that line / product not on that line / slot limit
        /// (Config.productionMaxSlotsPerSite, default 3). autoStages is set from the site's
        /// labLevel (labLevel >= 1). Initial moisture/temperature/purity come from BalanceConfig.
        /// </summary>
        public CoreResult TryStartSlot(string siteId, string lineId)
        {
            return TryStartSlot(siteId, lineId, "");
        }

        /// <summary>TryStartSlot with an explicit product id (must be a catalog product whose ProductData.lineId == lineId).</summary>
        public CoreResult TryStartSlot(string siteId, string lineId, string productId)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null) return CoreResult.Fail("unknown site: '" + (siteId ?? "") + "'");
            if (b.owner != OwnerIds.Player) return CoreResult.Fail("not owned: '" + siteId + "'");
            if (!ProductionLines.IsKnown(lineId)) return CoreResult.Fail("unknown production line: '" + (lineId ?? "") + "'");
            BusinessData def = Catalog.FindBusinessByKind(b.kind);
            if (def == null || def.lineId != lineId)
            {
                return CoreResult.Fail("site '" + siteId + "' does not run the '" + (lineId ?? "") + "' line");
            }
            ProductData product;
            if (string.IsNullOrEmpty(productId))
            {
                product = null;
                for (int i = 0; i < Catalog.products.Count; i++)
                {
                    ProductData cand = Catalog.products[i];
                    if (cand != null && cand.lineId == lineId) { product = cand; break; }
                }
                if (product == null) return CoreResult.Fail("no product is configured for line '" + lineId + "'");
            }
            else
            {
                product = Catalog.FindProduct(productId);
                if (product == null) return CoreResult.Fail("unknown product: '" + productId + "'");
                if (product.lineId != lineId) return CoreResult.Fail("product '" + productId + "' is not on line '" + lineId + "'");
            }
            if (b.productionSlots == null) b.productionSlots = new List<ProductionSlot>();
            int cap = Config.productionMaxSlotsPerSite < 0 ? 0 : Config.productionMaxSlotsPerSite;
            if (b.productionSlots.Count >= cap)
            {
                return CoreResult.Fail("production slot limit reached (" + cap.ToString(CultureInfo.InvariantCulture) + ")");
            }
            ProductionSlot slot = new ProductionSlot();
            int labLevel = b.labLevel < 0 ? 0 : b.labLevel;
            bool autoStages = labLevel >= 1;
            if (ProductionLines.IsCultivation(lineId)) CultivationRules.Initialise(slot, lineId, product.id, autoStages, Config);
            else CookRules.Initialise(slot, lineId, product.id, autoStages, Config);
            b.productionSlots.Add(slot);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Manual station step on a slot: the stage must have grown productionStageTicks; the
        /// quality (0..1, clamped to [productionSlotQualityMin, productionSlotQualityMax]) multiplies
        /// slot.purity and completes the stage (stage 3 -> ready). Logs slot_stage. Elixir shatter /
        /// pack stages need labLevel >= 1 on the site. Fails atomically with the rule error.
        /// </summary>
        public CoreResult TryManualStage(string siteId, int slotIndex, float quality01)
        {
            EnsureState();
            BusinessState business; CityState city; ProductionSlot slot;
            CoreResult found = ResolveSlot(siteId, slotIndex, out business, out city, out slot);
            if (!found.success) return found;
            int labLevel = business.labLevel < 0 ? 0 : business.labLevel;
            int stageBefore = slot.stage;
            string lineId = slot.lineId;
            bool wasReady = slot.ready;
            CoreResult result;
            if (ProductionLines.IsCultivation(lineId)) result = CultivationRules.ApplyManualStage(slot, Config, labLevel, quality01);
            else if (ProductionLines.IsCook(lineId)) result = CookRules.ApplyManualStage(slot, Config, labLevel, quality01);
            else return CoreResult.Fail("unknown production line: '" + (lineId ?? "") + "'");
            if (!result.success) return result;
            string copy = ProductionLines.StationName(lineId) + ": " + ProductionLines.StageName(lineId, stageBefore) + (slot.ready ? " finished — ready to harvest" : " done, next " + ProductionLines.StageName(lineId, slot.stage))
                + " (purity " + ((int)Math.Round(slot.purity * 100.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + "%).";
            if (wasReady) copy = ProductionLines.StationName(lineId) + ": station step applied.";
            LogAndRaise(city.cityId, WorldEventTypes.SlotStage, OwnerIds.Player, business.siteId, copy);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Care action on a slot: kind = water / mist (+moisture), heat (+temperature), cool / vent (-temperature); by productionTendStep.</summary>
        public CoreResult TryTendSlot(string siteId, int slotIndex, string kind)
        {
            EnsureState();
            BusinessState business; CityState city; ProductionSlot slot;
            CoreResult found = ResolveSlot(siteId, slotIndex, out business, out city, out slot);
            if (!found.success) return found;
            if (ProductionLines.IsCultivation(slot.lineId)) return CultivationRules.Tend(slot, Config, kind);
            if (ProductionLines.IsCook(slot.lineId)) return CookRules.Tend(slot, Config, kind);
            return CoreResult.Fail("unknown production line: '" + (slot.lineId ?? "") + "'");
        }

        /// <summary>
        /// Turns on/off automatic stage completion for a slot. Turning it on needs the site's
        /// labLevel >= 1 ("auto stages need a lab (labLevel 1+)").
        /// </summary>
        public CoreResult TrySetSlotAuto(string siteId, int slotIndex, bool enabled)
        {
            EnsureState();
            BusinessState business; CityState city; ProductionSlot slot;
            CoreResult found = ResolveSlot(siteId, slotIndex, out business, out city, out slot);
            if (!found.success) return found;
            if (enabled && business.labLevel < 1) return CoreResult.Fail("auto stages need a lab (labLevel 1+)");
            slot.autoStages = enabled;
            return CoreResult.Ok();
        }

        /// <summary>
        /// Harvests a ready slot: adds productionHarvestUnits units of the slot's product to the
        /// carried inventory at quality = min(clamp(purity, productionPurityMin, productionPurityMax),
        /// product MaxQuality); adds 1 bag of waste to the site (WasteRules) and slot.waste;
        /// restarts the slot's cycle; logs slot_done. Atomic: a full bottle inventory leaves the
        /// slot ready and unchanged.
        /// </summary>
        public CoreResult TryHarvestSlot(string siteId, int slotIndex)
        {
            EnsureState();
            BusinessState business; CityState city; ProductionSlot slot;
            CoreResult found = ResolveSlot(siteId, slotIndex, out business, out city, out slot);
            if (!found.success) return found;
            float quality; int units;
            CoreResult preview;
            if (ProductionLines.IsCultivation(slot.lineId)) preview = CultivationRules.HarvestPreview(slot, Config, out quality, out units);
            else if (ProductionLines.IsCook(slot.lineId)) preview = CookRules.HarvestPreview(slot, Config, out quality, out units);
            else return CoreResult.Fail("unknown production line: '" + (slot.lineId ?? "") + "'");
            if (!preview.success) return preview;
            ProductData product = Catalog.FindProduct(slot.productId);
            if (product == null) return CoreResult.Fail("unknown product: '" + (slot.productId ?? "") + "'");
            float maxQuality = MixCalculator.MaxQuality(product, Config);
            float harvestQuality = quality > maxQuality ? maxQuality : quality;
            CoreResult add = AddProductUnits(product.id, harvestQuality, null, units);
            if (!add.success) return add;
            WasteRules.AddWaste(business, 1, Config);
            if (ProductionLines.IsCultivation(slot.lineId)) CultivationRules.ResetAfterHarvest(slot, Config);
            else CookRules.ResetAfterHarvest(slot, Config);
            LogAndRaise(city.cityId, WorldEventTypes.SlotDone, OwnerIds.Player, business.siteId,
                "Harvested " + DisplayNameOr(product.displayName, product.id) + " in " + CityName(city.cityId) + ": "
                + units.ToString(CultureInfo.InvariantCulture) + " units at " + ((int)Math.Round(harvestQuality * 100.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + "%.");
            RefreshStory();
            return CoreResult.Ok();
        }

        private CoreResult ResolveSlot(string siteId, int slotIndex, out BusinessState business, out CityState city, out ProductionSlot slot)
        {
            business = null;
            city = null;
            slot = null;
            BusinessState b = State.FindBusiness(siteId, out CityState c);
            if (b == null) return CoreResult.Fail("unknown site: '" + (siteId ?? "") + "'");
            if (b.productionSlots == null || slotIndex < 0 || slotIndex >= b.productionSlots.Count)
            {
                return CoreResult.Fail("unknown production slot " + slotIndex.ToString(CultureInfo.InvariantCulture) + " on site '" + siteId + "'");
            }
            ProductionSlot s = b.productionSlots[slotIndex];
            if (s == null) return CoreResult.Fail("unknown production slot " + slotIndex.ToString(CultureInfo.InvariantCulture) + " on site '" + siteId + "'");
            business = b;
            city = c;
            slot = s;
            return CoreResult.Ok();
        }

        // ===================================================================== phone deals & regulars (Wave B)

        /// <summary>Open phone deal offers (PlayerProgress.dealOffers, read-only view).</summary>
        public IReadOnlyList<DealOffer> DealOffers
        {
            get
            {
                EnsureState();
                if (State.player.dealOffers == null) State.player.dealOffers = new List<DealOffer>();
                return State.player.dealOffers;
            }
        }

        /// <summary>Accepted / done / expired deals (PlayerProgress.pendingDeals, read-only view).</summary>
        public IReadOnlyList<PendingDeal> PendingDeals
        {
            get
            {
                EnsureState();
                if (State.player.pendingDeals == null) State.player.pendingDeals = new List<PendingDeal>();
                return State.player.pendingDeals;
            }
        }

        /// <summary>Known repeat customers (PlayerProgress.regulars, read-only view).</summary>
        public IReadOnlyList<RegularState> Regulars
        {
            get
            {
                EnsureState();
                if (State.player.regulars == null) State.player.regulars = new List<RegularState>();
                return State.player.regulars;
            }
        }

        public DealOffer FindDealOffer(string offerId)
        {
            EnsureState();
            if (State.player.dealOffers == null || string.IsNullOrEmpty(offerId)) return null;
            for (int i = 0; i < State.player.dealOffers.Count; i++)
            {
                DealOffer o = State.player.dealOffers[i];
                if (o != null && o.id == offerId) return o;
            }
            return null;
        }

        public PendingDeal FindPendingDeal(string dealId)
        {
            EnsureState();
            if (State.player.pendingDeals == null || string.IsNullOrEmpty(dealId)) return null;
            for (int i = 0; i < State.player.pendingDeals.Count; i++)
            {
                PendingDeal d = State.player.pendingDeals[i];
                if (d != null && d.id == dealId) return d;
            }
            return null;
        }

        /// <summary>The first demanding regular in a city (null when none); empty cityId = the player's current city.</summary>
        public RegularState DemandingRegular(string cityId)
        {
            EnsureState();
            string target = string.IsNullOrEmpty(cityId) ? State.player.currentCityId : cityId;
            return RegularRules.FirstDemanding(State, target);
        }

        /// <summary>
        /// Accepts an open deal offer: removes it from dealOffers and creates a PendingDeal with
        /// deadlineTick = tick + dealDeadlineTicks, status open; logs deal_accepted. Fails on an
        /// unknown or already-expired offer (an expired offer is removed + logged as deal_expired).
        /// </summary>
        public CoreResult TryAcceptDeal(string offerId)
        {
            EnsureState();
            DealOffer offer = FindDealOffer(offerId);
            if (offer == null) return CoreResult.Fail("unknown deal offer: '" + (offerId ?? "") + "'");
            if (offer.expiresTick <= State.tickIndex)
            {
                State.player.dealOffers.Remove(offer);
                LogAndRaise(offer.cityId, WorldEventTypes.DealExpired, "buyer", offer.id, "Offer expired: " + offer.id + ".");
                return CoreResult.Fail("deal offer expired: '" + offerId + "'");
            }
            State.player.dealOffers.Remove(offer);
            if (State.player.pendingDeals == null) State.player.pendingDeals = new List<PendingDeal>();
            PendingDeal deal = new PendingDeal();
            deal.id = DealRules.NextDealId(State.player.pendingDeals);
            deal.offerId = offer.id;
            deal.cityId = offer.cityId;
            deal.productId = offer.productId;
            deal.qty = offer.qty;
            deal.unitPrice = offer.unitPrice;
            deal.acceptedTick = State.tickIndex;
            int deadline = Config.dealDeadlineTicks < 0 ? 0 : Config.dealDeadlineTicks;
            deal.deadlineTick = State.tickIndex + deadline;
            deal.status = DealStatuses.Open;
            State.player.pendingDeals.Add(deal);
            LogAndRaise(deal.cityId, WorldEventTypes.DealAccepted, OwnerIds.Player, deal.id,
                "Deal accepted: " + deal.productId + " x" + deal.qty.ToString(CultureInfo.InvariantCulture) + " · $" + deal.unitPrice.ToString(CultureInfo.InvariantCulture) + "/unit · due in " + deadline.ToString(CultureInfo.InvariantCulture) + "h.");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Declines an open offer: removes it from dealOffers without a pending deal.</summary>
        public CoreResult TryDeclineDeal(string offerId)
        {
            EnsureState();
            DealOffer offer = FindDealOffer(offerId);
            if (offer == null) return CoreResult.Fail("unknown deal offer: '" + (offerId ?? "") + "'");
            State.player.dealOffers.Remove(offer);
            return CoreResult.Ok();
        }

        /// <summary>
        /// Completes an open pending deal: the deadline (deadlineTick) must not have passed; the
        /// player must carry qty units of the product (consumed from PlayerProgress.bottles);
        /// pays (qty + dealCourtesyBonusUnits) x unitPrice dirty cash, +dealCurfewBonusPercent
        /// when the current tick is in Curfew; marks the deal done; logs deal_completed and feeds
        /// the city's regulars (product match). Atomic on failure (late deals become expired and
        /// log deal_expired).
        /// </summary>
        public DealCompleteResult TryCompleteDeal(string dealId)
        {
            DealCompleteResult result = new DealCompleteResult();
            EnsureState();
            PendingDeal deal = FindPendingDeal(dealId);
            if (deal == null) { result.error = "unknown deal: '" + (dealId ?? "") + "'"; return result; }
            if (deal.status != DealStatuses.Open) { result.error = "deal is not open: '" + dealId + "'"; return result; }
            if (State.tickIndex > deal.deadlineTick)
            {
                deal.status = DealStatuses.Expired;
                LogAndRaise(deal.cityId, WorldEventTypes.DealExpired, "buyer", deal.id, "Deal expired: " + deal.id + ".");
                result.error = "deal deadline passed: '" + dealId + "'";
                return result;
            }
            ProductData product = Catalog.FindProduct(deal.productId);
            if (product == null) { result.error = "unknown product: '" + (deal.productId ?? "") + "'"; return result; }
            int have = StashRules.UnitsOf(State.player.bottles, deal.productId);
            if (have < deal.qty)
            {
                result.error = "not enough '" + deal.productId + "' carried: need " + deal.qty.ToString(CultureInfo.InvariantCulture) + ", have " + have.ToString(CultureInfo.InvariantCulture);
                return result;
            }
            int removed = StashRules.RemoveUnits(State.player.bottles, deal.productId, deal.qty);
            if (removed > 0) RaiseBottlesChanged();
            int courtesy = Config.dealCourtesyBonusUnits < 0 ? 0 : Config.dealCourtesyBonusUnits;
            int paidUnits = deal.qty + courtesy;
            long basePay = (long)paidUnits * deal.unitPrice;
            int curfewBonus = 0;
            if (Config.dealCurfewBonusPercent != 0 && ScheduleRules.IsCurfew(State.tickIndex, Config))
            {
                long cb = (long)Math.Round(basePay * (double)Config.dealCurfewBonusPercent / 100.0, MidpointRounding.AwayFromZero);
                curfewBonus = cb > int.MaxValue ? int.MaxValue : (int)cb;
            }
            long total = basePay + curfewBonus;
            if (total > int.MaxValue) total = int.MaxValue;
            int beforeDirty = State.player.dirtyCash;
            AddDirtyCash((int)total);
            int paid = State.player.dirtyCash - beforeDirty;
            if (paid < 0) paid = 0;
            deal.status = DealStatuses.Done;
            EnsureLedgers();
            _ledger.RecordSale(deal.productId, product.displayName, product.scheme, deal.qty, paid, 0);
            result.success = true;
            result.paid = paid;
            result.paidUnits = paidUnits;
            result.courtesyUnits = courtesy;
            result.curfewBonus = curfewBonus;
            result.onTime = true;
            LogAndRaise(deal.cityId, WorldEventTypes.DealCompleted, OwnerIds.Player, deal.id,
                "Deal done: " + paidUnits.ToString(CultureInfo.InvariantCulture) + " x " + DisplayNameOr(product.displayName, product.id) + " = $" + paid.ToString(CultureInfo.InvariantCulture) + " dirty"
                + (curfewBonus > 0 ? " (curfew +$" + curfewBonus.ToString(CultureInfo.InvariantCulture) + ")" : "") + ".");
            RegularSaleOutcome regularOutcome = RegularRules.RecordSale(State, Config, Catalog, deal.cityId, deal.productId, "", State.tickIndex);
            RaiseRegularEvents(deal.cityId, regularOutcome);
            RefreshStory();
            return result;
        }

        private void RaiseRegularEvents(string cityId, RegularSaleOutcome outcome)
        {
            if (outcome == null || outcome.regular == null) return;
            RegularState regular = outcome.regular;
            if (outcome.hooked)
            {
                LogAndRaise(cityId, WorldEventTypes.RegularHooked, "regular", regular.id,
                    DisplayNameOr(regular.displayName, regular.id) + " is hooked (dependence " + regular.dependence.ToString(CultureInfo.InvariantCulture) + "%).");
            }
            if (outcome.becameDemanding)
            {
                LogAndRaise(cityId, WorldEventTypes.RegularDemanding, "regular", regular.id,
                    DisplayNameOr(regular.displayName, regular.id) + " is demanding — serve them or they walk.");
            }
        }

        // ===================================================================== staff (Wave C)

        /// <summary>Every staff member ever hired (PlayerProgress.staff, read-only view; active flag distinguishes quitters).</summary>
        public IReadOnlyList<StaffMember> Staff
        {
            get
            {
                EnsureState();
                if (State.player.staff == null) State.player.staff = new List<StaffMember>();
                return State.player.staff;
            }
        }

        public StaffMember FindStaff(string staffId)
        {
            EnsureState();
            if (State.player.staff == null || string.IsNullOrEmpty(staffId)) return null;
            for (int i = 0; i < State.player.staff.Count; i++)
            {
                StaffMember m = State.player.staff[i];
                if (m != null && m.id == staffId) return m;
            }
            return null;
        }

        /// <summary>
        /// Hires a staff member (StaffRoles.Botanist / Handler / Dealer). Hiring fees are CLEAN
        /// cash (staffHiringFeeBotanist 150 / staffHiringFeeHandler 120 / staffHiringFeeDealer 100).
        /// Botanist: siteId must be a player-owned production site (BusinessData.lineId set).
        /// Handler: siteId must be a player-owned site. Dealer: cityId only (siteId forced "").
        /// Cap: staffCap (8) active members ("staff cap reached (N)"). Skill is rolled
        /// deterministically in staffSkillMin..staffSkillMax (StaffRules.RollSkill); id is the next
        /// "staff_NN"; logs staff_hired. Fails atomically (no cash moved on failure).
        /// </summary>
        public CoreResult TryHireStaff(string role, string cityId, string siteId)
        {
            EnsureState();
            if (!StaffRoles.IsKnown(role)) return CoreResult.Fail("unknown staff role: '" + (role ?? "") + "'");
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            string site = role == StaffRoles.Dealer ? "" : (siteId ?? "");
            if (role != StaffRoles.Dealer)
            {
                if (string.IsNullOrEmpty(site)) return CoreResult.Fail("role '" + role + "' needs a siteId");
                BusinessState business = State.FindBusiness(site, out CityState siteCity);
                if (business == null) return CoreResult.Fail("unknown site: '" + site + "'");
                if (siteCity == null || siteCity.cityId != cityId) return CoreResult.Fail("site '" + site + "' is not in city '" + cityId + "'");
                if (business.owner != OwnerIds.Player) return CoreResult.Fail("not owned: '" + site + "'");
                BusinessData def = Catalog.FindBusinessByKind(business.kind);
                if (role == StaffRoles.Botanist && (def == null || string.IsNullOrEmpty(def.lineId)))
                {
                    return CoreResult.Fail("site '" + site + "' is not a production site");
                }
            }
            if (State.player.staff == null) State.player.staff = new List<StaffMember>();
            int cap = Config.staffCap < 0 ? 0 : Config.staffCap;
            int activeCount = 0;
            for (int i = 0; i < State.player.staff.Count; i++) if (State.player.staff[i] != null && State.player.staff[i].active) activeCount++;
            if (activeCount >= cap) return CoreResult.Fail("staff cap reached (" + cap.ToString(CultureInfo.InvariantCulture) + ")");
            int fee = StaffRules.HiringFee(role, Config);
            if (State.player.cleanCash < fee)
            {
                return CoreResult.Fail("insufficient clean cash: need $" + fee.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
            }
            if (fee > 0) AddCleanCash(-fee);
            int n = State.player.staff.Count + 1;
            string id = "staff_" + n.ToString("00", CultureInfo.InvariantCulture);
            while (FindStaff(id) != null)
            {
                n++;
                id = "staff_" + n.ToString("00", CultureInfo.InvariantCulture);
            }
            StaffMember member = new StaffMember();
            member.id = id;
            member.role = role;
            int sameRole = 0;
            for (int i = 0; i < State.player.staff.Count; i++)
            {
                StaffMember other = State.player.staff[i];
                if (other != null && other.role == role) sameRole++;
            }
            member.displayName = char.ToUpperInvariant(role[0]) + role.Substring(1) + " " + (sameRole + 1).ToString(CultureInfo.InvariantCulture);
            member.cityId = cityId;
            member.siteId = site;
            member.wagePerDay = StaffRules.WageFor(role, Config);
            member.skill = StaffRules.RollSkill(role, cityId, State.tickIndex, Config);
            member.hiredTick = State.tickIndex;
            member.unpaidDays = 0;
            member.active = true;
            member.lastActionTick = 0;
            member.inactiveUntilTick = 0;
            State.player.staff.Add(member);
            LogAndRaise(cityId, WorldEventTypes.StaffHired, OwnerIds.Player, member.id,
                "Hired " + member.displayName + " (" + role + ") in " + CityName(cityId) + " for $" + fee.ToString(CultureInfo.InvariantCulture) + ".");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Dismisses a staff member: removes them from the roster (frees a cap slot). Fails on an unknown id.</summary>
        public CoreResult TryDismissStaff(string staffId)
        {
            EnsureState();
            StaffMember member = FindStaff(staffId);
            if (member == null) return CoreResult.Fail("unknown staff: '" + (staffId ?? "") + "'");
            State.player.staff.Remove(member);
            return CoreResult.Ok();
        }

        /// <summary>
        /// Reassigns a staff member: new cityId and (botanist / handler) siteId must be valid like
        /// at hire (dealer ignores siteId). Pay, skill and id stay the same.
        /// </summary>
        public CoreResult TryAssignStaff(string staffId, string cityId, string siteId)
        {
            EnsureState();
            StaffMember member = FindStaff(staffId);
            if (member == null) return CoreResult.Fail("unknown staff: '" + (staffId ?? "") + "'");
            if (!member.active) return CoreResult.Fail("staff has quit: '" + staffId + "'");
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            string site = member.role == StaffRoles.Dealer ? "" : (siteId ?? "");
            if (member.role != StaffRoles.Dealer)
            {
                if (string.IsNullOrEmpty(site)) return CoreResult.Fail("role '" + member.role + "' needs a siteId");
                BusinessState business = State.FindBusiness(site, out CityState siteCity);
                if (business == null) return CoreResult.Fail("unknown site: '" + site + "'");
                if (siteCity == null || siteCity.cityId != cityId) return CoreResult.Fail("site '" + site + "' is not in city '" + cityId + "'");
                if (business.owner != OwnerIds.Player) return CoreResult.Fail("not owned: '" + site + "'");
                BusinessData def = Catalog.FindBusinessByKind(business.kind);
                if (member.role == StaffRoles.Botanist && (def == null || string.IsNullOrEmpty(def.lineId)))
                {
                    return CoreResult.Fail("site '" + site + "' is not a production site");
                }
            }
            member.cityId = cityId;
            member.siteId = site;
            return CoreResult.Ok();
        }

        // ===================================================================== containers & packaging (Wave D)

        /// <summary>Every world-bound container (PlayerProgress.containers, read-only view).</summary>
        public IReadOnlyList<ContainerState> Containers
        {
            get
            {
                EnsureState();
                if (State.player.containers == null) State.player.containers = new List<ContainerState>();
                return State.player.containers;
            }
        }

        /// <summary>Container by id ("container_01", ...), or null.</summary>
        public ContainerState FindContainer(string containerId)
        {
            EnsureState();
            if (State.player.containers == null || string.IsNullOrEmpty(containerId)) return null;
            for (int i = 0; i < State.player.containers.Count; i++)
            {
                ContainerState c = State.player.containers[i];
                if (c != null && c.id == containerId) return c;
            }
            return null;
        }

        private int PackPerSlotLimit
        {
            get { return Config.itemStackLimit > 0 ? Config.itemStackLimit : ItemStacks.DefaultStackLimit; }
        }

        private string NextContainerId()
        {
            if (State.player.containers == null) State.player.containers = new List<ContainerState>();
            int n = State.player.containers.Count + 1;
            string id = "container_" + n.ToString("00", CultureInfo.InvariantCulture);
            while (FindContainer(id) != null)
            {
                n++;
                id = "container_" + n.ToString("00", CultureInfo.InvariantCulture);
            }
            return id;
        }

        /// <summary>
        /// Creates a world-bound container (kind rack / safe / trunk / dealer / pallet; "hotbar"
        /// and "crate" are virtual legacy views and are refused). maxSlots &lt;= 0 uses the kind's
        /// default from BalanceConfig (rack medium 12, safe 8, trunk 16, dealer 5, pallet 20;
        /// pass ContainerRules.RackSlots(tier, Config) for a small / large rack). Logs
        /// container_created.
        /// </summary>
        public CoreResult TryCreateContainer(string kind, string cityId, string siteId, out string containerId, int maxSlots = 0)
        {
            containerId = "";
            EnsureState();
            if (!ContainerKinds.IsKnown(kind)) return CoreResult.Fail("unknown container kind: '" + (kind ?? "") + "'");
            if (!ContainerKinds.IsStored(kind)) return CoreResult.Fail("kind '" + kind + "' is a legacy view, not a stored container");
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            if (!string.IsNullOrEmpty(siteId) && State.FindBusiness(siteId, out CityState siteCity) == null)
            {
                return CoreResult.Fail("unknown site: '" + siteId + "'");
            }
            int slots = maxSlots > 0 ? maxSlots : ContainerRules.SlotsFor(kind, Config);
            if (slots <= 0) return CoreResult.Fail("container kind '" + kind + "' has no slots configured");
            if (State.player.containers == null) State.player.containers = new List<ContainerState>();
            ContainerState created = new ContainerState();
            created.id = NextContainerId();
            created.kind = kind;
            created.cityId = cityId;
            created.siteId = siteId ?? "";
            created.ownerId = OwnerIds.Player;
            created.maxSlots = slots;
            State.player.containers.Add(created);
            containerId = created.id;
            LogAndRaise(cityId, WorldEventTypes.ContainerCreated, OwnerIds.Player, created.id,
                "Placed a " + kind + " container in " + CityName(cityId) + " (" + slots.ToString(CultureInfo.InvariantCulture) + " slots).");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Moves up to count pack units from one container slot to another container (same-key
        /// merge up to itemStackLimit, overflow opens free slots). Atomic: fails "unknown
        /// container", "unknown container slot N", "count must be >= 1", "target container full".
        /// Logs item_moved.
        /// </summary>
        public CoreResult TryMoveItem(string containerId, int containerSlot, string targetContainerId, int count)
        {
            EnsureState();
            ContainerState source = FindContainer(containerId);
            if (source == null) return CoreResult.Fail("unknown container: '" + (containerId ?? "") + "'");
            ContainerState target = FindContainer(targetContainerId);
            if (target == null) return CoreResult.Fail("unknown container: '" + (targetContainerId ?? "") + "'");
            if (count <= 0) return CoreResult.Fail("count must be >= 1");
            if (source.stacks == null || containerSlot < 0 || containerSlot >= source.stacks.Count || source.stacks[containerSlot] == null)
            {
                return CoreResult.Fail("unknown container slot " + containerSlot.ToString(CultureInfo.InvariantCulture));
            }
            ItemStack stack = source.stacks[containerSlot];
            int take = Math.Min(count, stack.count);
            ItemStack probe = ItemStacks.Clone(stack);
            probe.count = take;
            if (!ContainerRules.CanAdd(target, probe, PackPerSlotLimit)) return CoreResult.Fail("target container full");
            if (!ContainerRules.Move(source, target, containerSlot, take)) return CoreResult.Fail("target container full");
            LogAndRaise(target.cityId, WorldEventTypes.ItemMoved, OwnerIds.Player, target.id,
                "Moved " + take.ToString(CultureInfo.InvariantCulture) + " pack(s) from " + source.id + " to " + target.id + ".");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Converts loose carried product into a higher tier in the hotbar: baggie 1:1 (free), jar
        /// 5 loose -> 1 jar, brick 20 loose -> 1 brick. City gates apply in the player's current
        /// city: jar needs an owned lab site with labLevel &gt;= packJarMinLabLevel; brick needs an
        /// owned site on the block line (ProductionLines.Block). Logs packed.
        /// </summary>
        public CoreResult TryPack(string productId, string targetTier)
        {
            EnsureState();
            string cityId = State.player.currentCityId;
            CoreResult gate = CheckPackGate(cityId, targetTier);
            if (!gate.success) return gate;
            if (Catalog.FindProduct(productId) == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            EnsureBottleLists();
            int maxSlots = Config.hotbarSlots > 0 ? Config.hotbarSlots : 0;
            CoreResult result = PackageRules.PackInBottles(State.player.bottles, productId, targetTier, maxSlots, PackPerSlotLimit);
            if (!result.success) return result;
            LogAndRaise(cityId, WorldEventTypes.Packed, OwnerIds.Player, productId,
                "Packed " + (targetTier == PackageTiers.Baggie ? "baggies" : "a " + targetTier) + " of " + DisplayNameOr(Catalog.FindProduct(productId).displayName, productId) + ".");
            RaiseBottlesChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Converts loose units in a city crate (no hotbar slot limit); same city gates as TryPack. Logs packed.</summary>
        public CoreResult TryPackCrate(string cityId, string productId, string targetTier)
        {
            EnsureState();
            CoreResult gate = CheckPackGate(cityId, targetTier);
            if (!gate.success) return gate;
            CityState city = State.FindCity(cityId);
            if (Catalog.FindProduct(productId) == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            if (city.crate == null) city.crate = new List<BottleStock>();
            CoreResult result = PackageRules.PackInBottles(city.crate, productId, targetTier, 0, PackPerSlotLimit);
            if (!result.success) return result;
            LogAndRaise(cityId, WorldEventTypes.Packed, OwnerIds.Player, productId,
                "Packed " + (targetTier == PackageTiers.Baggie ? "baggies" : "a " + targetTier) + " of " + DisplayNameOr(Catalog.FindProduct(productId).displayName, productId) + ".");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Opens one pack in a container slot into the next smaller tier (brick -> jar x4 / baggie / loose; jar -> baggie / loose; baggie -> loose). Logs unpacked.</summary>
        public CoreResult TryUnpack(string containerId, int slotIndex, string toTier)
        {
            EnsureState();
            ContainerState container = FindContainer(containerId);
            if (container == null) return CoreResult.Fail("unknown container: '" + (containerId ?? "") + "'");
            CoreResult result = PackageRules.UnpackInContainer(container, slotIndex, toTier, PackPerSlotLimit);
            if (!result.success) return result;
            LogAndRaise(container.cityId, WorldEventTypes.Unpacked, OwnerIds.Player, container.id,
                "Unpacked a pack into " + toTier + " in " + container.id + ".");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Assigns (or clears with "") the dealer pouch container (kind "dealer") a staff member sells from.</summary>
        public CoreResult TryAssignStaffContainer(string staffId, string containerId)
        {
            EnsureState();
            StaffMember member = FindStaff(staffId);
            if (member == null) return CoreResult.Fail("unknown staff: '" + (staffId ?? "") + "'");
            if (string.IsNullOrEmpty(containerId))
            {
                member.containerId = "";
                return CoreResult.Ok();
            }
            ContainerState container = FindContainer(containerId);
            if (container == null) return CoreResult.Fail("unknown container: '" + containerId + "'");
            if (container.kind != ContainerKinds.Dealer) return CoreResult.Fail("container '" + containerId + "' is not a dealer pouch");
            member.containerId = containerId;
            return CoreResult.Ok();
        }

        private CoreResult CheckPackGate(string cityId, string targetTier)
        {
            if (!PackageTiers.IsKnown(targetTier)) return CoreResult.Fail("unknown package tier: '" + (targetTier ?? "") + "'");
            if (targetTier == PackageTiers.Loose) return CoreResult.Fail("cannot pack to loose");
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            if (targetTier == PackageTiers.Jar)
            {
                int need = Config.packJarMinLabLevel < 0 ? 0 : Config.packJarMinLabLevel;
                for (int i = 0; i < city.businesses.Count; i++)
                {
                    BusinessState b = city.businesses[i];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessData def = Catalog.FindBusinessByKind(b.kind);
                    if (def != null && def.hasLab && b.labLevel >= need) return CoreResult.Ok();
                }
                return CoreResult.Fail("packing a jar needs a lab (labLevel " + need.ToString(CultureInfo.InvariantCulture) + "+) in " + CityName(cityId));
            }
            if (targetTier == PackageTiers.Brick)
            {
                for (int i = 0; i < city.businesses.Count; i++)
                {
                    BusinessState b = city.businesses[i];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessData def = Catalog.FindBusinessByKind(b.kind);
                    if (def != null && def.lineId == ProductionLines.Block) return CoreResult.Ok();
                }
                return CoreResult.Fail("packing a brick needs a block press in " + CityName(cityId));
            }
            return CoreResult.Ok();
        }

        // ===================================================================== Phase 3: The Reading (council verbs)

        /// <summary>
        /// Phase 3 Reading — true when the council can be held: the Return track is ready
        /// (8/8 strips and every head standing or forced — ReturnTrack.readyForReading) and the
        /// run is not closed (RunOutcomes.IsLadderClosed: false for InProgress and for the
        /// slice's Won, true for Lost or an ending that already stuck).
        /// </summary>
        public bool CanHoldReading
        {
            get
            {
                EnsureState();
                if (RunOutcomes.IsLadderClosed(State.player.runOutcome)) return false;
                return ReturnTrackRules.BuildView(State, Config, Catalog).readyForReading;
            }
        }

        /// <summary>
        /// Phase 3 Reading — chooses the ending at the council table (ReadingUI). endingId must
        /// be one of the four ending ids (Endings.All): ending_untouchable (Iron Don),
        /// ending_kingpin (Legitimate Tycoon), ending_fall (King of Ashes), ending_ghost (The
        /// Ghost). Refusals:
        ///   "the run is already over"                       run closed (Lost or an ending already stuck)
        ///   "unknown ending: '&lt;id&gt;'"                       not one of the four ids
        ///   "the Reading is not ready (x/8 strips, y/3 heads)"  ReturnTrack.readyForReading is false
        ///   "the &lt;House&gt; head holds out — that ending is locked"   Iron Don / Legitimate Tycoon with a
        ///                                                   forced head (the O'Kane / Beaumont / Halloran
        ///                                                   head(s) in forcedHeads; King of Ashes and The
        ///                                                   Ghost stay open)
        /// On success: the ending is applied through EndingRules.ApplyChosen (runOutcome /
        /// runOutcomeReason + ending_reached world event), LastEpilogue is recorded from
        /// EndingRules.Epilogue(endingId, characterId, state), OnWorldEvent (the ending_reached
        /// event), OnRunEnded(outcome, reason) and OnReturnTrackChanged are raised.
        /// The legacy automatic ending/win evaluation (EndingRules.Evaluate, TributeRules) is
        /// untouched.
        /// </summary>
        public CoreResult TryChooseEnding(string endingId)
        {
            EnsureState();
            if (RunOutcomes.IsLadderClosed(State.player.runOutcome)) return CoreResult.Fail("the run is already over");
            if (!RunOutcomes.IsEnding(endingId)) return CoreResult.Fail("unknown ending: '" + (endingId ?? "") + "'");
            ReturnTrackView view = ReturnTrackRules.BuildView(State, Config, Catalog);
            if (!view.readyForReading)
            {
                int settled = 0;
                for (int i = 0; i < view.heads.Count; i++)
                {
                    if (view.heads[i].witnessed || view.heads[i].forced) settled++;
                }
                return CoreResult.Fail("the Reading is not ready (" + view.fragmentsOwned.ToString(CultureInfo.InvariantCulture) + "/"
                    + view.fragmentsTotal.ToString(CultureInfo.InvariantCulture) + " strips, "
                    + settled.ToString(CultureInfo.InvariantCulture) + "/" + view.headsTotal.ToString(CultureInfo.InvariantCulture) + " heads)");
            }
            if (ReturnTrackRules.IsEndingLockedByReading(State, endingId))
            {
                return CoreResult.Fail(LockedByReadingError(view));
            }
            if (!EndingRules.ApplyChosen(State, Config, endingId, State.tickIndex)) return CoreResult.Fail("unknown ending: '" + (endingId ?? "") + "'");
            for (int i = State.log.Count - 1; i >= 0; i--)
            {
                WorldEvent e = State.log[i];
                if (e != null && e.type == WorldEventTypes.EndingReached && e.tick == State.tickIndex && e.targetId == endingId)
                {
                    GameEvents.RaiseWorldEvent(e);
                    break;
                }
            }
            LastEpilogue = EndingRules.Epilogue(endingId, State.player.characterId, State);
            GameEvents.RaiseRunEnded(State.player.runOutcome, State.player.runOutcomeReason ?? "");
            GameEvents.RaiseReturnTrackChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        private static string LockedByReadingError(ReturnTrackView view)
        {
            List<string> forcedHouses = new List<string>();
            for (int i = 0; i < view.heads.Count; i++)
            {
                if (view.heads[i].forced) forcedHouses.Add(ReturnTrackRules.HouseLabel(view.heads[i].houseId));
            }
            if (forcedHouses.Count == 0) return "that ending is locked";
            if (forcedHouses.Count == 1)
            {
                return "the " + forcedHouses[0] + " head holds out \u2014 that ending is locked";
            }
            string joined = "";
            for (int i = 0; i < forcedHouses.Count; i++)
            {
                if (i > 0) joined += i == forcedHouses.Count - 1 ? " and " : ", ";
                joined += forcedHouses[i];
            }
            return "the " + joined + " heads hold out \u2014 that ending is locked";
        }

        // ===================================================================== Phase 3: Return track & contacts (v13)

        /// <summary>
        /// Read-only snapshot of the Charter &amp; Evidence Board / The Reading (ReturnTrackView):
        /// 8 Charter strips (owned / total), 3 counter-con proofs, 3 Heads (state seated /
        /// hostile / standing / leverage), leverage tokens, ruthless flag, readyForReading.
        /// Never read State.player internals from UI — this view is the contract.
        /// </summary>
        public ReturnTrackView ReturnTrack
        {
            get
            {
                EnsureState();
                return ReturnTrackRules.BuildView(State, Config, Catalog);
            }
        }

        /// <summary>
        /// Spends a leverage token for the head's house to force that head past the witness
        /// condition (state "leverage" — a ruthless reading: Iron Don &amp; Legitimate Tycoon
        /// locked). Refusals: "unknown head: '…'", "head already stands", "head already forced",
        /// "no leverage token for the &lt;house&gt; house". Raises OnReturnTrackChanged.
        /// </summary>
        public CoreResult TryForceHead(string headId)
        {
            EnsureState();
            CoreResult r = ReturnTrackRules.TryForceHead(State, Config, headId, null);
            if (!r.success) return r;
            GameEvents.RaiseReturnTrackChanged();
            RefreshStory();
            return r;
        }

        /// <summary>The contacts web dossier (WorldState.contacts, read-only view): mains, bonds, lieutenants, nemeses.</summary>
        public IReadOnlyList<ContactState> Contacts
        {
            get { EnsureState(); return State.contacts ?? new List<ContactState>(); }
        }

        /// <summary>The contact for an npc / character / bond / lieutenant / nemesis id, or null.</summary>
        public ContactState FindContact(string npcId)
        {
            EnsureState();
            return ContactRules.Find(State, npcId);
        }

        /// <summary>Phase 3: the run character's epilogue line for the current ending (generic line for a legacy run; "" while the run is not an ending).</summary>
        public string EndingEpilogue
        {
            get
            {
                EnsureState();
                return CharacterEpilogues.Epilogue(State.player.runOutcome, State.player.characterId);
            }
        }

        /// <summary>Phase 3: the fixed generic epilogue for an ending id ("" for an unknown id).</summary>
        public string EndingEpilogueGeneric(string endingId)
        {
            return CharacterEpilogues.Generic(endingId);
        }

        private void RefreshPhase3()
        {
            if (State == null || State.player == null) return;
            List<WorldEvent> events = new List<WorldEvent>();
            bool trackChanged = ReturnTrackRules.Refresh(State, Config, Catalog, State.tickIndex, events);
            bool contactsChanged = ContactRules.Refresh(State, Config, Catalog, State.tickIndex, events);
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] != null) GameEvents.RaiseWorldEvent(events[i]);
            }
            if (trackChanged) GameEvents.RaiseReturnTrackChanged();
            if (contactsChanged) GameEvents.RaiseContactsChanged();
        }

        // ===================================================================== vehicles (System 9, T-01)

        /// <summary>The player's vehicles (WorldState.vehicles; read-only view).</summary>
        public IReadOnlyList<VehicleState> Vehicles
        {
            get { EnsureState(); return State.vehicles ?? new List<VehicleState>(); }
        }

        /// <summary>The player's car (the first vehicle; null when none).</summary>
        public VehicleState CurrentVehicle
        {
            get { EnsureState(); return VehicleRules.OwnedVehicle(State); }
        }

        /// <summary>The player's vehicle by id (null when unknown).</summary>
        public VehicleState FindVehicle(string vehicleId)
        {
            EnsureState();
            return VehicleRules.Find(State, vehicleId);
        }

        /// <summary>The trunk stash of a vehicle (default: the current car) — a StashKinds.Trunk stash; deposit/withdraw through TryDepositStash / TryWithdrawStash.</summary>
        public StashState VehicleTrunkStash(string vehicleId = null)
        {
            EnsureState();
            VehicleState vehicle = string.IsNullOrEmpty(vehicleId) ? VehicleRules.OwnedVehicle(State) : VehicleRules.Find(State, vehicleId);
            if (vehicle == null) return null;
            return FindStash(vehicle.trunkStashId);
        }

        /// <summary>Fuel cost in clean dollars to add `amount` fuel units to the current car (preview; VehicleRules.RefuelCost).</summary>
        public int RefuelCostFor(int amount)
        {
            EnsureState();
            return VehicleRules.RefuelCost(amount, Config);
        }

        /// <summary>
        /// Refuels a vehicle: adds `amount` fuel (clamped to the tank room) and charges the clean
        /// cash price (VehicleRules.RefuelCost: ceil(units x vehicleRefuelCost / vehicleRefuelUnits)
        /// — $40 for 50 units). Refusals: "unknown vehicle: '...'", "amount must be >= 1",
        /// "tank is already full", "insufficient clean cash: need $N, have $M". Logs vehicle_refueled.
        /// </summary>
        public CoreResult TryRefuel(string vehicleId, int amount)
        {
            EnsureState();
            VehicleState vehicle = VehicleRules.Find(State, vehicleId);
            if (vehicle == null) return CoreResult.Fail("unknown vehicle: '" + (vehicleId ?? "") + "'");
            if (amount <= 0) return CoreResult.Fail("amount must be >= 1");
            int cap = VehicleRules.TankCapacity(Config);
            int room = cap - vehicle.fuel;
            if (room <= 0) return CoreResult.Fail("tank is already full");
            int add = amount < room ? amount : room;
            int cost = VehicleRules.RefuelCost(add, Config);
            if (State.player.cleanCash < cost)
            {
                return CoreResult.Fail("insufficient clean cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
            }
            if (cost > 0) AddCleanCash(-cost);
            vehicle.fuel = VehicleRules.ClampFuel(vehicle.fuel + add, Config);
            LogAndRaise(vehicle.cityId, WorldEventTypes.VehicleRefueled, OwnerIds.Player, vehicle.id,
                "Refuelled " + DisplayNameOr(vehicle.displayName, vehicle.id) + ": +" + add.ToString(CultureInfo.InvariantCulture)
                + " fuel ($" + cost.ToString(CultureInfo.InvariantCulture) + " clean; tank " + vehicle.fuel.ToString(CultureInfo.InvariantCulture) + "/" + cap.ToString(CultureInfo.InvariantCulture) + ").");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Fill up (the "Fill up — $40" action): adds up to vehicleRefuelUnits (50) fuel to a
        /// vehicle (default: the current car) for the pro-rated clean price. Returns the
        /// TryRefuel result; "no vehicle" when none is given/found.
        /// </summary>
        public CoreResult TryFillUp(string vehicleId = null)
        {
            EnsureState();
            VehicleState vehicle = string.IsNullOrEmpty(vehicleId) ? VehicleRules.OwnedVehicle(State) : VehicleRules.Find(State, vehicleId);
            if (vehicle == null) return CoreResult.Fail(string.IsNullOrEmpty(vehicleId) ? "no vehicle" : "unknown vehicle: '" + vehicleId + "'");
            return TryRefuel(vehicle.id, VehicleRules.RefuelFillAmount(Config));
        }

        /// <summary>
        /// Auto-drive fast travel in the current car (vehicle required; plain Travel() stays the
        /// no-car path). Checks: vehicle present and parked in the player's current city, jail,
        /// unknown city, unlock level, already there, fuel >= VehicleRules.FuelForDrive(DriveTicks).
        /// A dry tank refuses with "Out of fuel — the tank is dry." and logs vehicle_out_of_fuel.
        /// On success: burns the fuel, advances DriveTicks = max(1, travelTicks / divisor) ticks,
        /// moves player + vehicle, trips++, logs vehicle_driven, saves (SaveNow) and reports
        /// checkpointInterrupt (VehicleRules.CheckpointInterrupt hook).
        /// </summary>
        public DriveResult TryDrive(string toCityId)
        {
            EnsureState();
            DriveResult result = new DriveResult();
            result.toCityId = toCityId ?? "";
            result.fromCityId = State.player.currentCityId ?? "";
            VehicleState vehicle = VehicleRules.OwnedVehicle(State);
            if (vehicle == null)
            {
                result.error = "no vehicle";
                return result;
            }
            result.vehicleId = vehicle.id ?? "";
            result.fuelLeft = vehicle.fuel;
            if (vehicle.cityId != State.player.currentCityId)
            {
                result.error = "your vehicle is not in this city";
                return result;
            }
            if (IsJailed)
            {
                result.error = "jailed until tick " + State.player.jailUntilTick.ToString(CultureInfo.InvariantCulture);
                return result;
            }
            CityData city = Catalog.FindCity(toCityId);
            if (city == null)
            {
                result.error = "unknown city: '" + (toCityId ?? "") + "'";
                return result;
            }
            if (!CharacterSelectRules.IsCityUnlocked(State.player, city))
            {
                result.error = "city '" + city.id + "' is locked until level " + city.unlockLevel.ToString(CultureInfo.InvariantCulture);
                return result;
            }
            if (State.player.currentCityId == toCityId)
            {
                result.error = "already in '" + toCityId + "'";
                return result;
            }
            int travelTicks = TravelTicksFor(State.player.currentCityId, toCityId);
            int driveTicks = VehicleRules.DriveTicks(travelTicks, Config);
            int fuelNeeded = VehicleRules.FuelForDrive(driveTicks, Config);
            result.travelTicks = travelTicks;
            result.ticksAdvanced = driveTicks;
            result.fuelUsed = fuelNeeded;
            if (vehicle.fuel < fuelNeeded)
            {
                LogAndRaise(vehicle.cityId, WorldEventTypes.VehicleOutOfFuel, OwnerIds.Player, vehicle.id,
                    DisplayNameOr(vehicle.displayName, vehicle.id) + " is out of fuel — needs " + fuelNeeded.ToString(CultureInfo.InvariantCulture)
                    + " fuel for the drive to " + CityName(toCityId) + " (tank " + vehicle.fuel.ToString(CultureInfo.InvariantCulture) + ").");
                result.error = "Out of fuel \u2014 the tank is dry.";
                result.fuelLeft = vehicle.fuel;
                return result;
            }
            result.checkpointInterrupt = VehicleRules.CheckpointInterrupt(vehicle.id, toCityId, State.tickIndex, Config);
            vehicle.fuel = VehicleRules.ClampFuel(vehicle.fuel - fuelNeeded, Config);
            AdvanceTicks(driveTicks);
            State.player.currentCityId = toCityId;
            vehicle.cityId = toCityId;
            vehicle.parkedSpotId = "";
            vehicle.trips++;
            result.fuelLeft = vehicle.fuel;
            result.success = true;
            LogAndRaise(toCityId, WorldEventTypes.VehicleDriven, OwnerIds.Player, vehicle.id,
                "Drove " + DisplayNameOr(vehicle.displayName, vehicle.id) + " to " + CityName(toCityId) + " in " + driveTicks.ToString(CultureInfo.InvariantCulture)
                + " ticks (" + fuelNeeded.ToString(CultureInfo.InvariantCulture) + " fuel; " + vehicle.fuel.ToString(CultureInfo.InvariantCulture) + " left).");
            RefreshStory();
            SaveNow();
            return result;
        }

        private void EnsureVehicles()
        {
            if (State == null) return;
            if (State.vehicles == null) State.vehicles = new List<VehicleState>();
        }

        // ===================================================================== bank (Wave F)

        /// <summary>Clean money held at the bank (PlayerProgress.bankBalance; BankRules).</summary>
        public int BankBalance
        {
            get { EnsureState(); return State.player.bankBalance; }
        }

        /// <summary>Lifetime clean interest the bank has paid (PlayerProgress.bankInterestPaid).</summary>
        public int BankInterestPaid
        {
            get { EnsureState(); return State.player.bankInterestPaid; }
        }

        /// <summary>Preview of the interest the bank will pay at the next day rollover (BankRules.InterestPerDay).</summary>
        public int BankInterestPerDay
        {
            get { EnsureState(); return BankRules.InterestPerDay(State.player.bankBalance, Config); }
        }

        /// <summary>
        /// Deposits clean cash into the bank: amount &gt; 0 and cleanCash &gt;= amount (clean only —
        /// dirty cash never enters the bank). Logs bank_deposit ("Banked $N clean.").
        /// </summary>
        public CoreResult TryBankDeposit(int amount)
        {
            EnsureState();
            CoreResult r = BankRules.Deposit(State, Config, amount);
            if (!r.success) return r;
            LogAndRaise(State.player.currentCityId, WorldEventTypes.BankDeposit, "bank", OwnerIds.Player,
                "Banked $" + amount.ToString(CultureInfo.InvariantCulture) + " clean.");
            GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            RefreshStory();
            return r;
        }

        /// <summary>
        /// Withdraws clean cash from the bank: amount &gt; 0 and bankBalance &gt;= amount. Logs
        /// bank_withdraw ("Withdrew $N clean from the bank.").
        /// </summary>
        public CoreResult TryBankWithdraw(int amount)
        {
            EnsureState();
            CoreResult r = BankRules.Withdraw(State, Config, amount);
            if (!r.success) return r;
            LogAndRaise(State.player.currentCityId, WorldEventTypes.BankWithdraw, "bank", OwnerIds.Player,
                "Withdrew $" + amount.ToString(CultureInfo.InvariantCulture) + " clean from the bank.");
            GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            RefreshStory();
            return r;
        }

        // ===================================================================== investigation / wanted (Wave E)

        /// <summary>Current law-enforcement state (InvestigationStates.Clear / Investigating / UnderArrest / Wanted / WantedDeadOrAlive).</summary>
        public string InvestigationState
        {
            get { EnsureState(); return InvestigationStates.Normalise(State.player.investigationState); }
        }

        /// <summary>Suspicion 0..100 (separate from city Heat; InvestigationRules).</summary>
        public int InvestigationHeat
        {
            get { EnsureState(); return State.player.investigationHeat; }
        }

        /// <summary>True while a warrant is out (state wanted or wanted_dead_or_alive).</summary>
        public bool IsWanted
        {
            get
            {
                EnsureState();
                string st = InvestigationStates.Normalise(State.player.investigationState);
                return st == InvestigationStates.Wanted || st == InvestigationStates.WantedDeadOrAlive;
            }
        }

        /// <summary>True while the lethal state is active (wanted_dead_or_alive).</summary>
        public bool IsWantedDeadOrAlive
        {
            get { EnsureState(); return InvestigationStates.Normalise(State.player.investigationState) == InvestigationStates.WantedDeadOrAlive; }
        }

        public long WantedUntilTick
        {
            get { EnsureState(); return State.player.wantedUntilTick; }
        }

        /// <summary>Adds suspicion (clamped 0..100) — for runtime sightings (curfew, loitering near cops). Returns the new suspicion.</summary>
        public int ReportSuspicion(int amount)
        {
            EnsureState();
            return InvestigationRules.ReportSuspicion(State, Config, amount);
        }

        /// <summary>
        /// Resolves a frisk / search in the player's current city (InvestigationRules.ResolveFrisk):
        /// contraband found (hotbar + trunks &gt;= friskContrabandUnitsThreshold) -&gt; confiscation,
        /// fine (friskFinePercent of dirty cash capped at friskFineCap), jail (friskJailTicks) and
        /// state under_arrest ("caught"); resisted (and friskResistEscalates) -&gt; nothing confiscated,
        /// Heat + assaultShoveHeat, state wanted / wanted_dead_or_alive ("resisted_wanted"); clean
        /// -&gt; "passed" (a standing warrant stays, otherwise clear / investigating by Heat &amp; suspicion).
        /// Logs frisk_caught / resisted_arrest (+ wanted_escalated | wanted_dead_or_alive) / frisk_passed.
        /// </summary>
        public FriskResult ResolveFrisk(bool resisted = false)
        {
            EnsureState();
            string cityId = State.player.currentCityId;
            FriskResult result = InvestigationRules.ResolveFrisk(State, Config, Catalog, State.tickIndex, cityId, resisted);
            if (!result.success) return result;
            if (result.fine > 0)
            {
                EnsureLedgers();
                _ledger.RecordFine(result.fine);
            }
            if (result.outcome == "resisted_wanted")
            {
                LogAndRaise(cityId, WorldEventTypes.ResistedArrest, OwnerIds.Player, cityId,
                    "Resisted arrest in " + CityName(cityId) + " (Heat +" + result.heatAdded.ToString(CultureInfo.InvariantCulture) + ").");
                if (result.newState == InvestigationStates.WantedDeadOrAlive)
                {
                    LogAndRaise(cityId, WorldEventTypes.WantedDeadOrAlive, "cop", OwnerIds.Player, "Wanted Dead or Alive: every cop in the corridor has your photo.");
                }
                else
                {
                    LogAndRaise(cityId, WorldEventTypes.WantedEscalated, "cop", OwnerIds.Player, "Wanted: an arrest warrant is out in " + CityName(cityId) + ".");
                }
                CityState c = State.FindCity(cityId);
                if (c != null) GameEvents.RaiseHeatChanged(c.cityId, c.heat);
            }
            else if (result.outcome == "caught")
            {
                LogAndRaise(cityId, WorldEventTypes.FriskCaught, "cop", OwnerIds.Player,
                    "Caught in " + CityName(cityId) + ": confiscated " + (result.confiscatedHotbarUnits + result.confiscatedTrunkUnits).ToString(CultureInfo.InvariantCulture)
                    + " units, fined $" + result.fine.ToString(CultureInfo.InvariantCulture) + ", jailed " + result.jailTicks.ToString(CultureInfo.InvariantCulture) + " ticks.");
                if (result.fine > 0) GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
                if (result.confiscatedHotbarPackUnits > 0 || result.confiscatedTrunkPackUnits > 0) RaiseBottlesChanged();
            }
            else
            {
                LogAndRaise(cityId, WorldEventTypes.FriskPassed, "cop", OwnerIds.Player, "Frisk passed in " + CityName(cityId) + " — clean.");
            }
            RefreshStory();
            return result;
        }

        /// <summary>Capture alias for ResolveFrisk(false) — a wanted_dead_or_alive player caught with contraband is arrested + fined + jailed.</summary>
        public FriskResult ResolveCapture()
        {
            return ResolveFrisk(false);
        }

        /// <summary>
        /// Assaults an officer in the player's current city: non-lethal -&gt; Heat + assaultShoveHeat and
        /// state wanted; lethal -&gt; Heat + assaultLethalHeatGain and state wanted_dead_or_alive. No
        /// immediate jail. Logs assault_officer (+ wanted_escalated / wanted_dead_or_alive).
        /// </summary>
        public bool TryAssaultOfficer(bool lethal)
        {
            EnsureState();
            string cityId = State.player.currentCityId;
            int heatAdded;
            string newState;
            if (!InvestigationRules.TryAssaultOfficer(State, Config, State.tickIndex, cityId, lethal, out heatAdded, out newState, Catalog)) return false;
            LogAndRaise(cityId, WorldEventTypes.AssaultOfficer, OwnerIds.Player, "",
                (lethal ? "Assaulted an officer (lethal)" : "Shoved an officer") + " in " + CityName(cityId) + " — Heat +" + heatAdded.ToString(CultureInfo.InvariantCulture) + ".");
            if (newState == InvestigationStates.WantedDeadOrAlive)
            {
                LogAndRaise(cityId, WorldEventTypes.WantedDeadOrAlive, "cop", OwnerIds.Player, "Wanted Dead or Alive: every cop in the corridor has your photo.");
            }
            else
            {
                LogAndRaise(cityId, WorldEventTypes.WantedEscalated, "cop", OwnerIds.Player, "Wanted: an arrest warrant is out in " + CityName(cityId) + ".");
            }
            CityState city = State.FindCity(cityId);
            if (city != null) GameEvents.RaiseHeatChanged(city.cityId, city.heat);
            RefreshStory();
            return true;
        }

        // ===================================================================== businesses, crew, dialogue

        /// <summary>
        /// Buys a site at its BusinessData.askPrice, paid from dirty cash only ("Randy takes cash,
        /// no questions"). Fails atomically when the catalog has no BusinessData for the site's
        /// kind ("unknown business kind '...'") — a misconfigured site is never free.
        /// </summary>
        public CoreResult TryBuyBusiness(string siteId)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null) return CoreResult.Fail("unknown site: '" + (siteId ?? "") + "'");
            BusinessData def = Catalog.FindBusinessByKind(b.kind);
            if (def == null) return CoreResult.Fail("unknown business kind '" + (b.kind ?? "") + "' for site '" + (siteId ?? "") + "'");
            int price = def.askPrice > 0 ? def.askPrice : 0;
            price = BoonRules.SiteBuyPrice(price, b.kind, State.player, Config, Catalog);
            return TryBuyBusiness(siteId, price);
        }

        /// <summary>
        /// Buys a site at an explicit price. Business purchases are dirty-cash-only (plan section 05:
        /// The Rusty Spur "costs $300 dirty"): when dirtyCash &lt; price the purchase fails atomically
        /// with "insufficient dirty cash: ..." and clean cash is never touched. A price of 0 (e.g. the
        /// HQ in tests, or a charm outcome driven through ApplyDialogueOption) succeeds without payment.
        /// Awards takeover XP and re-evaluates city control.
        /// </summary>
        public CoreResult TryBuyBusiness(string siteId, int price)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null) return CoreResult.Fail("unknown site: '" + (siteId ?? "") + "'");
            if (b.owner == OwnerIds.Player) return CoreResult.Fail("already owned: '" + siteId + "'");
            if (price < 0) return CoreResult.Fail("price must be >= 0");
            if (price > 0)
            {
                if (State.player.dirtyCash < price)
                {
                    return CoreResult.Fail("insufficient dirty cash: need $" + price.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.dirtyCash.ToString(CultureInfo.InvariantCulture));
                }
                AddDirtyCash(-price);
            }
            TransferSiteToPlayer(city, b);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Ownership transfer without payment (dialogue BuyBusiness options carry the agreed price
        /// in cashDelta; see ApplyDialogueOption). Awards takeover XP and re-evaluates city control.
        /// </summary>
        private void TransferSiteToPlayer(CityState city, BusinessState business)
        {
            business.owner = OwnerIds.Player;
            BusinessSiteData site = Catalog.FindSite(business.siteId);
            if (site != null && site.integrityMax > 0) business.integrity = site.integrityMax;
            LogAndRaise(city.cityId, WorldEventTypes.BusinessBought, OwnerIds.Player, business.siteId,
                "Bought " + SiteName(business) + " in " + CityName(city.cityId) + ".");
            AddXp(Config.xpBusinessTakeover);
            RefreshCityControl(city.cityId);
            RefreshStory();
        }

        /// <summary>Recruits an underling (UnderlinkData id) into player.underlings, unassigned.</summary>
        public CoreResult TryRecruitWorker(string underlingId)
        {
            EnsureState();
            UnderlinkData def = Catalog.FindUnderlink(underlingId);
            if (def == null) return CoreResult.Fail("unknown underling: '" + (underlingId ?? "") + "'");
            if (FindAssignment(underlingId) != null) return CoreResult.Fail("already recruited: '" + underlingId + "'");
            UnderlingAssignment hired = new UnderlingAssignment(underlingId, "");
            hired.loyalty = Clamp(Config.crewStartLoyalty, Config.crewLoyaltyMin, Config.crewLoyaltyMax);
            hired.wagePerDay = CrewRules.ResolveStartingWage(def, Config);
            hired.daysUnpaid = 0;
            State.player.underlings.Add(hired);
            LogAndRaise(State.player.currentCityId, WorldEventTypes.WorkerRecruited, underlingId, underlingId,
                "Recruited " + DisplayNameOr(def.displayName, underlingId) + ".");
            GameEvents.RaiseCrewChanged(hired.underlingId, hired.loyalty, hired.daysUnpaid);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Assigns a recruited underling to a city where the player owns at least one business site
        /// (one underling per city; the city itself need not be player-owned — Darlene can be
        /// assigned to the city as soon as the player owns the Spur there). Passing an empty cityId
        /// unassigns. Fails with "not recruited", "unknown city" or "no business owned in city".
        /// </summary>
        public CoreResult TryAssignUnderling(string underlingId, string cityId)
        {
            EnsureState();
            UnderlingAssignment assignment = FindAssignment(underlingId);
            if (assignment == null) return CoreResult.Fail("not recruited: '" + (underlingId ?? "") + "'");
            if (string.IsNullOrEmpty(cityId))
            {
                assignment.cityId = "";
                GameEvents.RaiseCrewChanged(assignment.underlingId, assignment.loyalty, assignment.daysUnpaid);
                RefreshStory();
                return CoreResult.Ok();
            }
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + cityId + "'");
            if (!OwnsAnyBusinessInCity(city)) return CoreResult.Fail("no business owned in city '" + cityId + "'");
            for (int i = 0; i < State.player.underlings.Count; i++)
            {
                UnderlingAssignment u = State.player.underlings[i];
                if (u != null && u != assignment && u.cityId == cityId)
                {
                    return CoreResult.Fail("city '" + cityId + "' already has underling '" + u.underlingId + "'");
                }
            }
            assignment.cityId = cityId;
            GameEvents.RaiseCrewChanged(assignment.underlingId, assignment.loyalty, assignment.daysUnpaid);
            RefreshStory();
            return CoreResult.Ok();
        }

        private static bool OwnsAnyBusinessInCity(CityState city)
        {
            if (city == null || city.businesses == null) return false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.owner == OwnerIds.Player) return true;
            }
            return false;
        }

        public UnderlingAssignment FindAssignment(string underlingId)
        {
            if (State == null || State.player == null || State.player.underlings == null || string.IsNullOrEmpty(underlingId)) return null;
            for (int i = 0; i < State.player.underlings.Count; i++)
            {
                UnderlingAssignment u = State.player.underlings[i];
                if (u != null && u.underlingId == underlingId) return u;
            }
            return null;
        }

        /// <summary>
        /// Applies one authored DialogueOption atomically:
        ///   1. parses option.action; 2. checks requiresRespect (0 = no gate);
        ///   3. pre-validates the action target (targetId = underling id for RecruitWorker,
        ///      site id for BuyBusiness, ignored for None/End);
        ///   4. if heatDelta != 0, pre-validates the heat city (contextCityId or the current city)
        ///      exists in WorldState — an unknown city fails with "unknown city: ...";
        ///   5. checks affordability of a negative cashDelta from DIRTY cash only (plan section 05:
        ///      Randy takes cash, $300 dirty): dirtyCash &lt; cost -> "insufficient dirty cash: ...";
        ///   6. applies cashDelta (positive -> dirty cash, negative -> dirty cash only), respectDelta
        ///      (clamped), heatDelta (clamped, to the validated heat city);
        ///   7. executes the action: RecruitWorker recruits targetId; BuyBusiness transfers
        ///      targetId to the player with NO further charge (cashDelta is the agreed price:
        ///      0 for Charm, -300 Cut-In, -200 Intimidated); End just signals the runner to close.
        /// Returns DialogueResult (success=false + error leaves the state untouched).
        /// </summary>
        public DialogueResult ApplyDialogueOption(DialogueOption option, string targetId = null, string contextCityId = null)
        {
            EnsureState();
            DialogueResult result = new DialogueResult();
            if (option == null)
            {
                result.error = "option is null";
                return result;
            }

            DialogueAction action;
            if (!DialogueActions.TryParse(option.action, out action))
            {
                result.error = "unknown dialogue action: '" + (option.action ?? "") + "'";
                return result;
            }
            result.action = action;
            result.nextId = option.nextId ?? "";

            int respectGate = option.requiresRespect > 0
                ? BoonRules.CharmGateRespect(option.requiresRespect, State.player, Config, Catalog)
                : 0;
            if (option.requiresRespect > 0 && State.player.respect < respectGate)
            {
                result.error = "requires Respect " + respectGate.ToString(CultureInfo.InvariantCulture);
                return result;
            }

            CityState targetCity = null;
            BusinessState targetBusiness = null;
            if (action == DialogueAction.RecruitWorker)
            {
                if (string.IsNullOrEmpty(targetId))
                {
                    result.error = "RecruitWorker requires targetId = underling id";
                    return result;
                }
                if (Catalog.FindUnderlink(targetId) == null)
                {
                    result.error = "unknown underling: '" + targetId + "'";
                    return result;
                }
                if (FindAssignment(targetId) != null)
                {
                    result.error = "already recruited: '" + targetId + "'";
                    return result;
                }
            }
            else if (action == DialogueAction.BuyBusiness)
            {
                if (string.IsNullOrEmpty(targetId))
                {
                    result.error = "BuyBusiness requires targetId = site id";
                    return result;
                }
                targetBusiness = State.FindBusiness(targetId, out targetCity);
                if (targetBusiness == null)
                {
                    result.error = "unknown site: '" + targetId + "'";
                    return result;
                }
                if (targetBusiness.owner == OwnerIds.Player)
                {
                    result.error = "already owned: '" + targetId + "'";
                    return result;
                }
            }

            string heatCity = string.IsNullOrEmpty(contextCityId) ? State.player.currentCityId : contextCityId;
            if (option.heatDelta != 0 && State.FindCity(heatCity) == null)
            {
                result.error = "unknown city: '" + (heatCity ?? "") + "'";
                return result;
            }

            long cost = option.cashDelta < 0 ? -(long)option.cashDelta : 0L;
            if (cost > State.player.dirtyCash)
            {
                result.error = "insufficient dirty cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.dirtyCash.ToString(CultureInfo.InvariantCulture);
                return result;
            }

            // Apply deltas.
            if (option.cashDelta > 0) AddDirtyCash(option.cashDelta);
            else if (option.cashDelta < 0) AddDirtyCash(-(int)cost);
            if (option.respectDelta != 0) AddRespect(option.respectDelta);
            if (option.heatDelta != 0) AddHeat(heatCity, option.heatDelta);
            result.cashDelta = option.cashDelta;
            result.respectDelta = option.respectDelta;
            result.heatDelta = option.heatDelta;

            switch (action)
            {
                case DialogueAction.RecruitWorker:
                    TryRecruitWorker(targetId);
                    result.actionExecuted = true;
                    break;
                case DialogueAction.BuyBusiness:
                    TransferSiteToPlayer(targetCity, targetBusiness);
                    result.actionExecuted = true;
                    break;
                case DialogueAction.End:
                    result.actionExecuted = true;
                    break;
                default:
                    result.actionExecuted = false;
                    break;
            }

            result.success = true;
            RefreshStory();
            return result;
        }

        /// <summary>
        /// Re-evaluates city control (HQ + 60% of businesses). First time a city flips to the
        /// player: +100 XP (xpFirstCityCapture) and a city_captured event; losing control logs
        /// city_lost. Idempotent when nothing changes.
        /// </summary>
        public CoreResult RefreshCityControl(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            string beforeOutcome = RunOutcomes.Normalise(State.player.runOutcome);
            int beforeXp = State.player.xp;
            int beforeLevel = State.player.level;

            CityControlOutcome outcome = CityControlRules.ProcessCity(State, city, Catalog, Config, State.tickIndex);
            if (outcome.worldEvent != null) GameEvents.RaiseWorldEvent(outcome.worldEvent);
            if (State.player.xp != beforeXp || State.player.level != beforeLevel)
            {
                GameEvents.RaiseXpChanged(State.player.xp, State.player.level);
                if (State.player.level > beforeLevel) GameEvents.RaiseLevelUp(State.player.level);
            }
            RunStateRules.EvaluateLoss(State, Config);
            string afterOutcome = RunOutcomes.Normalise(State.player.runOutcome);
            if (afterOutcome != beforeOutcome && RunOutcomes.IsOver(afterOutcome))
            {
                GameEvents.RaiseRunEnded(afterOutcome, State.player.runOutcomeReason);
            }
            RefreshStory();
            return CoreResult.Ok();
        }

        // ===================================================================== read helpers

        public CityState GetCity(string cityId)
        {
            EnsureState();
            return State.FindCity(cityId);
        }

        public int OwnedCityCount()
        {
            EnsureState();
            return TributeRules.OwnedCityCount(State);
        }

        /// <summary>Current tribute quota in clean dollars: baseTribute * (1 + 0.5 * ownedCities).</summary>
        public int TributeQuota()
        {
            EnsureState();
            return TributeRules.Quota(State, Config, Catalog);
        }

        /// <summary>
        /// Wave G2 (T-33) — read-only weekly tribute snapshot for the Tribute Prompt: dueNow
        /// (the bill is open awaiting Pay Clean / Stall / Default), quota, clean cash /
        /// canAffordClean, dueTick, deadlineTick (dueTick, or dueTick + stall grace after a
        /// stall), ticksLeft, daysLeft, stalled / canStall, paidThisWeek, phase.
        /// </summary>
        public TributeStatus TributeStatus
        {
            get
            {
                EnsureState();
                return TributeRules.Status(State, Config, State.tickIndex, Catalog);
            }
        }

        /// <summary>True while the weekly tribute bill is open awaiting the player's decision (TributeStatus.dueNow).</summary>
        public bool TributeDueNow
        {
            get { EnsureState(); return TributeRules.Status(State, Config, State.tickIndex, Catalog).dueNow; }
        }

        /// <summary>
        /// Tribute Prompt — Pay Clean: pays the weekly quota from clean cash only while the bill
        /// is open. Refusals: "no tribute due", "not enough clean cash (need $N)" (dirty and bank
        /// never pay). On success: cleanCash -= quota, tributesPaid++, +xpTributeHit XP, event
        /// tribute_paid; the first paid tribute marks the run Won (raises OnRunEnded).
        /// </summary>
        public CoreResult TryPayTributeClean()
        {
            EnsureState();
            int xpBefore = State.player.xp;
            int levelBefore = State.player.level;
            string outcomeBefore = RunOutcomes.Normalise(State.player.runOutcome);
            List<WorldEvent> events = new List<WorldEvent>();
            CoreResult r = TributeRules.PayClean(State, Config, State.tickIndex, events, Catalog);
            if (!r.success) return r;
            RaiseLedgerEvents(events);
            GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            if (State.player.xp != xpBefore || State.player.level != levelBefore)
            {
                GameEvents.RaiseXpChanged(State.player.xp, State.player.level);
                if (State.player.level > levelBefore) GameEvents.RaiseLevelUp(State.player.level);
            }
            RaiseRunEndedIfChanged(outcomeBefore);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Tribute Prompt — Stall: once per week while the bill is open. Pays nothing now;
        /// Respect -tributeStallRespectPenalty, home-city Heat +tributeStallHeatPenalty and the
        /// default deadline moves to dueTick + tributeStallGraceTicks (event tribute_stalled).
        /// Refusals: "no tribute due", "already stalled this week".
        /// </summary>
        public CoreResult TryStallTribute()
        {
            EnsureState();
            string homeId = State.player.homeCityId;
            int heatBefore = -1;
            CityState home = FindHomeCity();
            if (home != null) heatBefore = home.heat;
            int respectBefore = State.player.respect;
            List<WorldEvent> events = new List<WorldEvent>();
            CoreResult r = TributeRules.Stall(State, Config, State.tickIndex, events, Catalog);
            if (!r.success) return r;
            RaiseLedgerEvents(events);
            if (State.player.respect != respectBefore) GameEvents.RaiseRespectChanged(State.player.respect);
            home = FindHomeCity();
            if (home != null && home.heat != heatBefore) GameEvents.RaiseHeatChanged(home.cityId, home.heat);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Tribute Prompt — Default: declines the open weekly bill now; the enforcement path
        /// (strike, home Heat +strikeHeat, rival aggression bump, tribute_missed +
        /// tribute_defaulted; run Lost at strikesBeforeLoss). Refusal: "no tribute due".
        /// </summary>
        public CoreResult TryDefaultTribute()
        {
            EnsureState();
            string outcomeBefore = RunOutcomes.Normalise(State.player.runOutcome);
            int heatBefore = -1;
            CityState home = FindHomeCity();
            if (home != null) heatBefore = home.heat;
            List<WorldEvent> events = new List<WorldEvent>();
            CoreResult r = TributeRules.Default(State, Config, State.tickIndex, events, Catalog);
            if (!r.success) return r;
            RaiseLedgerEvents(events);
            home = FindHomeCity();
            if (home != null && home.heat != heatBefore) GameEvents.RaiseHeatChanged(home.cityId, home.heat);
            RaiseRunEndedIfChanged(outcomeBefore);
            RefreshStory();
            return CoreResult.Ok();
        }

        private CityState FindHomeCity()
        {
            CityState home = State.FindCity(State.player.homeCityId);
            if (home == null && State.cities != null && State.cities.Count > 0) home = State.cities[0];
            return home;
        }

        private void RaiseLedgerEvents(List<WorldEvent> events)
        {
            if (events == null) return;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] != null) GameEvents.RaiseWorldEvent(events[i]);
            }
        }

        private void RaiseRunEndedIfChanged(string outcomeBefore)
        {
            string after = RunOutcomes.Normalise(State.player.runOutcome);
            if (after != (outcomeBefore ?? RunOutcomes.InProgress))
            {
                GameEvents.RaiseRunEnded(after, State.player.runOutcomeReason ?? "");
            }
        }

        /// <summary>Run outcome: RunOutcomes.InProgress, Won or Lost (terminal for the slice).</summary>
        public string RunOutcome
        {
            get
            {
                EnsureState();
                return RunOutcomes.Normalise(State.player.runOutcome);
            }
        }

        /// <summary>Display reason for the outcome (WinReasonTribute / LossReasonStrikes / LossReasonLastCity); "" while InProgress.</summary>
        public string RunOutcomeReason
        {
            get
            {
                EnsureState();
                return State.player.runOutcomeReason ?? "";
            }
        }

        /// <summary>True once the run is Won, Lost or one of the L9 endings (RunOutcomes.IsOver). A Won run can still resolve into an ending; Lost and endings are final.</summary>
        public bool IsRunOver
        {
            get { return RunOutcomes.IsOver(RunOutcome); }
        }

        /// <summary>
        /// L4 law v1: true while the player is jailed (State.tickIndex &lt; PlayerProgress.jailUntilTick;
        /// LawRules books the sentence at a day rollover when a city's Heat was at the top of the
        /// scale and the player owns a site there). Travelling is blocked while jailed; Sell is not.
        /// </summary>
        public bool IsJailed
        {
            get { return LawRules.IsJailed(State); }
        }

        /// <summary>Tick the current jail sentence ends (0 = never jailed; compare with State.tickIndex).</summary>
        public long JailUntilTick
        {
            get
            {
                EnsureState();
                return State.player.jailUntilTick;
            }
        }

        // ===================================================================== Autonomy Arc story (T-050)

        /// <summary>Number of story steps in the Autonomy Arc (StoryRules.StepCount = 13, including the CH 7 teaser).</summary>
        public int StoryStepCount
        {
            get { return StoryRules.StepCount; }
        }

        /// <summary>
        /// The story step the player has reached: 0-based index into StoryRules.Steps
        /// (0 = "setup", 12 = the CH 7 "heartland" teaser). Sticky/monotonic — it only ever
        /// advances, and never past 12 (StoryRules.MaxStepIndex).
        /// </summary>
        public int StoryStepIndex
        {
            get
            {
                EnsureState();
                return ClampStoryIndex(State.player.storyStepIndex);
            }
        }

        /// <summary>The current step definition (copy: Id, Chapter, ChapterTitle, Title, Detail, AutonomyLabel). Never null.</summary>
        public StoryStepDef StoryStep
        {
            get { return StoryRules.Steps[StoryStepIndex]; }
        }

        /// <summary>
        /// True when the 12 live steps are done and the final Heartland teaser step is showing:
        /// StoryStepIndex &gt;= StoryRules.MaxStepIndex (12). The teaser itself never "completes" —
        /// the index never advances past 12 and stays there — so once true it stays true for the
        /// rest of the run (the tracker can show "Step 13 of 13 · complete" / "ARC COMPLETE").
        /// False for every earlier step (index 0..11) and after NewGame() (index 0).
        /// </summary>
        public bool IsStoryComplete
        {
            get
            {
                EnsureState();
                return StoryStepIndex >= StoryRules.MaxStepIndex;
            }
        }

        /// <summary>
        /// Re-evaluates the Autonomy Arc step against real state. Monotonic and cheap: while the
        /// current step's predicate holds (and the index is below the final teaser) the index
        /// advances to the first unmet step — StoryRules.FirstUnmetIndex from the saved index.
        /// Raises GameEvents.OnStoryStepChanged(newIndex, StoryRules.Steps[newIndex].Id) once when
        /// the index moves. Called at the end of every state-changing path that can affect a
        /// predicate (tick, Sell, laundering, purchases, crew, dialogue, cash/XP/bottles/
        /// ingredients, travel, NewGame/LoadGame via RaiseStateReplaced). Re-entrancy safe: a
        /// subscriber calling back into GameManager during the event cannot re-enter the refresh.
        /// Returns true when the index advanced (and the event was raised).
        /// </summary>
        private bool RefreshStory()
        {
            if (_refreshingStory || State == null || State.player == null) return false;
            _refreshingStory = true;
            try
            {
                RefreshPhase3();
                int current = ClampStoryIndex(State.player.storyStepIndex);
                if (State.player.storyStepIndex != current) State.player.storyStepIndex = current;
                int next = StoryRules.FirstUnmetIndex(State, Config, Catalog, current);
                if (next > StoryRules.MaxStepIndex) next = StoryRules.MaxStepIndex;
                if (next <= current) return false;
                State.player.storyStepIndex = next;
                GameEvents.RaiseStoryStepChanged(next, StoryRules.Steps[next].Id);
                return true;
            }
            finally
            {
                _refreshingStory = false;
            }
        }

        private static int ClampStoryIndex(int index)
        {
            if (index < 0) return 0;
            if (index > StoryRules.MaxStepIndex) return StoryRules.MaxStepIndex;
            return index;
        }

        public string CityName(string cityId)
        {
            CityData c = Catalog.FindCity(cityId);
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        public string FactionName(string factionId)
        {
            FactionData f = Catalog.FindFaction(factionId);
            return f != null && !string.IsNullOrEmpty(f.displayName) ? f.displayName : (factionId ?? "");
        }

        private string SiteName(BusinessState business)
        {
            if (business == null) return "";
            BusinessSiteData site = Catalog.FindSite(business.siteId);
            BusinessData def = Catalog.FindBusinessByKind(business.kind);
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            if (site != null && !string.IsNullOrEmpty(site.sceneBindingId)) return site.sceneBindingId;
            return business.siteId ?? "";
        }

        // ===================================================================== crew (L2: loyalty & wages v1)

        /// <summary>
        /// Every hired crew member (recruited underlings, assigned or idle): read-only view of
        /// State.player.underlings. Each entry carries underlingId, cityId, loyalty (0..100),
        /// wagePerDay and daysUnpaid (see UnderlingAssignment).
        /// </summary>
        public IReadOnlyList<UnderlingAssignment> Crew
        {
            get
            {
                EnsureState();
                if (State.player.underlings == null) State.player.underlings = new List<UnderlingAssignment>();
                return State.player.underlings;
            }
        }

        /// <summary>Loyalty (0..100) of a hired crew member, or -1 when that underling is not hired.</summary>
        public int GetLoyalty(string underlingId)
        {
            EnsureState();
            UnderlingAssignment assignment = FindAssignment(underlingId);
            return assignment != null ? assignment.loyalty : -1;
        }

        /// <summary>Daily wage of a hired crew member in clean dollars (0 when not hired, or a wage-free helper).</summary>
        public int GetWagePerDay(string underlingId)
        {
            EnsureState();
            UnderlingAssignment assignment = FindAssignment(underlingId);
            if (assignment == null) return 0;
            return CrewRules.WageOf(assignment, Catalog.FindUnderlink(underlingId), Config);
        }

        /// <summary>Consecutive unpaid days of a hired crew member (0 when not hired).</summary>
        public int GetDaysUnpaid(string underlingId)
        {
            EnsureState();
            UnderlingAssignment assignment = FindAssignment(underlingId);
            return assignment != null ? assignment.daysUnpaid : 0;
        }

        /// <summary>Total clean dollars the whole hired crew is owed at the next day rollover.</summary>
        public int CrewWagesDue()
        {
            EnsureState();
            return CrewRules.TotalWagesDue(State.player, Catalog, Config);
        }

        // ===================================================================== L5-L7 actions (labs, wiretaps, lieutenants, convoys, pillars, quests, crises)

        /// <summary>
        /// Upgrades a lab-capable site the player owns (BusinessData.hasLab)
        /// by one level: costs LabRules.UpgradeCost(level, Config) dirty cash (150 / 350 / 700),
        /// level must be &lt; labMaxLevel (3). Logs a lab_upgraded event. Fails atomically.
        /// </summary>
        public CoreResult TryUpgradeLab(string siteId)
        {
            EnsureState();
            BusinessState b = State.FindBusiness(siteId, out CityState city);
            if (b == null) return CoreResult.Fail("unknown site: '" + (siteId ?? "") + "'");
            if (b.owner != OwnerIds.Player) return CoreResult.Fail("not owned: '" + siteId + "'");
            BusinessData def = Catalog.FindBusinessByKind(b.kind);
            if (def == null || !LabRules.IsLabCapable(def)) return CoreResult.Fail("site has no lab: '" + siteId + "'");
            int maxLevel = LabRules.MaxLevel(Config);
            if (b.labLevel >= maxLevel) return CoreResult.Fail("lab already at max level (" + maxLevel.ToString(CultureInfo.InvariantCulture) + ")");
            int cost = LabRules.UpgradeCost(b.labLevel, Config);
            if (cost < 0) return CoreResult.Fail("lab upgrade unavailable at level " + b.labLevel.ToString(CultureInfo.InvariantCulture));
            cost = BoonRules.LabUpgradeCost(cost, b, State, Config, Catalog);
            if (State.player.dirtyCash < cost)
            {
                return CoreResult.Fail("insufficient dirty cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.dirtyCash.ToString(CultureInfo.InvariantCulture));
            }
            AddDirtyCash(-cost);
            b.labLevel++;
            LogAndRaise(city.cityId, WorldEventTypes.LabUpgraded, OwnerIds.Player, b.siteId,
                SiteName(b) + " lab upgraded to level " + b.labLevel.ToString(CultureInfo.InvariantCulture) + " ($" + cost.ToString(CultureInfo.InvariantCulture) + ").");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Places a wiretap on a city: costs wiretapCost (150) clean cash for wiretapDurationTicks (72). Logs wiretap_placed.</summary>
        public CoreResult TryPlaceWiretap(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            int cost = Config.wiretapCost;
            if (State.player.cleanCash < cost)
            {
                return CoreResult.Fail("insufficient clean cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
            }
            AddCleanCash(-cost);
            long end = WiretapRules.Place(city, Config, State.tickIndex);
            LogAndRaise(city.cityId, WorldEventTypes.WiretapPlaced, OwnerIds.Player, city.cityId,
                "Wiretap placed in " + CityName(city.cityId) + " until tick " + end.ToString(CultureInfo.InvariantCulture) + " ($" + cost.ToString(CultureInfo.InvariantCulture) + ").");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Hires a lieutenant from the roster (unassigned or quit) into a city: status active, cityId set.</summary>
        public CoreResult TryHireLieutenant(string id, string cityId)
        {
            EnsureState();
            LieutenantRules.EnsureRoster(State, Config);
            LieutenantState lt = LieutenantRules.Find(State.player, id);
            if (lt == null) return CoreResult.Fail("unknown lieutenant: '" + (id ?? "") + "'");
            if (lt.status == LieutenantStatuses.Active) return CoreResult.Fail("already active: '" + id + "'");
            if (lt.status == LieutenantStatuses.Betrayed) return CoreResult.Fail("betrayed lieutenants cannot be rehired: '" + id + "'");
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            if (LieutenantRules.ActiveCount(State.player) >= Config.lieutenantMaxActive)
            {
                return CoreResult.Fail("lieutenant roster full (" + Config.lieutenantMaxActive.ToString(CultureInfo.InvariantCulture) + ")");
            }
            lt.cityId = cityId;
            lt.status = LieutenantStatuses.Active;
            if (lt.morale < Config.lieutenantStartMorale) lt.morale = Config.lieutenantStartMorale;
            lt.grudge = 0;
            LogAndRaise(cityId, WorldEventTypes.LieutenantHired, id, id,
                "Hired " + LieutenantRules.DisplayName(lt) + " in " + CityName(cityId) + " ($" + lt.wagePerDay.ToString(CultureInfo.InvariantCulture) + "/day).");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Dismisses an active lieutenant back to unassigned (cityId "").</summary>
        public CoreResult TryDismissLieutenant(string id)
        {
            EnsureState();
            LieutenantState lt = LieutenantRules.Find(State.player, id);
            if (lt == null) return CoreResult.Fail("unknown lieutenant: '" + (id ?? "") + "'");
            if (lt.status != LieutenantStatuses.Active) return CoreResult.Fail("not active: '" + id + "'");
            string cityId = lt.cityId ?? "";
            lt.status = LieutenantStatuses.Unassigned;
            lt.cityId = "";
            LogAndRaise(cityId, WorldEventTypes.LieutenantDismissed, id, id, "Dismissed " + LieutenantRules.DisplayName(lt) + ".");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Pays an active lieutenant their daily wage immediately from clean cash: morale +, loyalty +, grudge -.</summary>
        public CoreResult TryPayLieutenant(string id)
        {
            EnsureState();
            LieutenantState lt = LieutenantRules.Find(State.player, id);
            if (lt == null) return CoreResult.Fail("unknown lieutenant: '" + (id ?? "") + "'");
            if (lt.status != LieutenantStatuses.Active) return CoreResult.Fail("not active: '" + id + "'");
            int wage = lt.wagePerDay > 0 ? lt.wagePerDay : 0;
            if (wage > 0 && State.player.cleanCash < wage)
            {
                return CoreResult.Fail("insufficient clean cash: need $" + wage.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
            }
            if (wage > 0) AddCleanCash(-wage);
            lt.morale = Clamp(lt.morale + Config.lieutenantPaidMoraleGain, 0, 100);
            lt.loyalty = Clamp(lt.loyalty + Config.lieutenantPaidLoyaltyGain, 0, 100);
            lt.grudge = Clamp(lt.grudge - Config.lieutenantPaidGrudgeRelief, 0, 100);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Dispatches a convoy of `units` of `productId` from the fromCityId crate to the toCityId crate (ConvoyRules.Dispatch).</summary>
        public CoreResult TryDispatchConvoy(string fromCityId, string toCityId, string productId, int units)
        {
            EnsureState();
            ConvoyState convoy;
            CoreResult result = ConvoyRules.Dispatch(State, Config, Catalog, fromCityId, toCityId, productId, units, State.tickIndex, out convoy);
            if (!result.success) return result;
            RaiseBottlesChanged();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Bribes one civic pillar (sheriff / judge / mayor / union_boss) in a city: dirty cash -> favor + step, with a cooldown.</summary>
        public CoreResult TryBribePillar(string cityId, string pillarId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            CivicRules.EnsurePillars(city, Config);
            PillarState pillar = CivicRules.FindPillar(city, pillarId);
            if (pillar == null) return CoreResult.Fail("unknown pillar: '" + (pillarId ?? "") + "'");
            string blocker = CivicRules.BribeBlocker(pillar, Config, State.tickIndex);
            if (!string.IsNullOrEmpty(blocker)) return CoreResult.Fail(blocker);
            int cost = BoonRules.BribeCost(Config.pillarBribeCost, State.player, Config, Catalog);
            if (State.player.dirtyCash < cost)
            {
                return CoreResult.Fail("insufficient dirty cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.dirtyCash.ToString(CultureInfo.InvariantCulture));
            }
            AddDirtyCash(-cost);
            CivicRules.ApplyBribe(pillar, Config, State.tickIndex);
            LogAndRaise(cityId, WorldEventTypes.PillarBribed, OwnerIds.Player, pillarId,
                "Bribed " + pillarId + " in " + CityName(cityId) + ": favor " + pillar.favor.ToString(CultureInfo.InvariantCulture) + " (-$" + cost.ToString(CultureInfo.InvariantCulture) + " dirty).");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Claims a completed faction quest: pays its reward (clean / dirty cash, Respect, Heat and
        /// audit heat relief in the current city), marks it claimed, unlocks the next step of the
        /// faction's questline and logs quest_completed. Fails when unknown, already claimed or not
        /// yet complete (re-evaluates first).
        /// </summary>
        public CoreResult TryClaimQuest(string questId)
        {
            EnsureState();
            QuestRules.EnsureQuests(State, Catalog);
            QuestDef def = QuestRules.FindDef(Catalog, questId);
            QuestState q = QuestRules.Find(State.player.quests, questId);
            if (def == null || q == null) return CoreResult.Fail("unknown quest: '" + (questId ?? "") + "'");
            if (q.state == QuestStates.Claimed) return CoreResult.Fail("already claimed: '" + questId + "'");
            if (q.state != QuestStates.Completed)
            {
                QuestRules.Evaluate(State, Config, Catalog);
                if (q.state != QuestStates.Completed) return CoreResult.Fail("quest not complete: '" + questId + "'");
            }
            int questCleanBefore = State.player.cleanCash;
            int questDirtyBefore = State.player.dirtyCash;
            if (def.RewardCleanCash > 0) AddCleanCash(def.RewardCleanCash);
            if (def.RewardDirtyCash > 0) AddDirtyCash(def.RewardDirtyCash);
            if (def.RewardRespect > 0) AddRespect(def.RewardRespect);
            CityState city = State.FindCity(State.player.currentCityId);
            if (city != null)
            {
                int auditMax = Config.auditHeatMax > 0 ? Config.auditHeatMax : AuditRules.AuditHeatCap;
                if (def.RewardHeatRelief > 0) city.heat = Clamp(city.heat - def.RewardHeatRelief, Config.heatMin, Config.heatMax);
                if (def.RewardAuditRelief > 0) city.auditHeat = Clamp(city.auditHeat - def.RewardAuditRelief, 0, auditMax);
            }
            q.state = QuestStates.Claimed;
            EnsureLedgers();
            _ledger.RecordQuest(State.player.cleanCash - questCleanBefore, State.player.dirtyCash - questDirtyBefore);
            if (Config.xpQuestClaimed > 0) AddXp(Config.xpQuestClaimed);
            if (def.SetsFinale) State.player.finaleComplete = true;
            string nextId = QuestRules.NextQuestId(def);
            if (!string.IsNullOrEmpty(nextId))
            {
                QuestState next = QuestRules.Find(State.player.quests, nextId);
                if (next != null && next.state == QuestStates.Locked) next.state = QuestStates.Active;
            }
            LogAndRaise(State.player.currentCityId, WorldEventTypes.QuestCompleted, def.FactionId, def.Id, "Quest complete: " + def.Title + ".");
            QuestRules.Evaluate(State, Config, Catalog);
            if (city != null && def.RewardHeatRelief > 0) GameEvents.RaiseHeatChanged(city.cityId, city.heat);
            RaiseEndingIfAny();
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Resolves the pending procedural crisis with choice 0 (A) or 1 (B): applies the effects, clears pendingCrisisId, logs crisis_resolved.</summary>
        public CoreResult ResolveCrisis(int choiceIndex)
        {
            EnsureState();
            CrisisData crisis;
            int crisisCleanBefore = State.player.cleanCash;
            int crisisDirtyBefore = State.player.dirtyCash;
            CoreResult result = CrisisRules.Resolve(State, Config, Catalog, choiceIndex, out crisis);
            if (!result.success) return result;
            EnsureLedgers();
            _ledger.RecordCrisis(State.player.cleanCash - crisisCleanBefore, State.player.dirtyCash - crisisDirtyBefore);
            string choiceText = choiceIndex == 0 ? crisis.choiceAText : crisis.choiceBText;
            LogAndRaise(State.player.currentCityId, WorldEventTypes.CrisisResolved, "crisis", crisis.id,
                "Crisis resolved: " + (string.IsNullOrEmpty(crisis.title) ? crisis.id : crisis.title) + (string.IsNullOrEmpty(choiceText) ? "." : " - " + choiceText + "."));
            GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            CityState city = State.FindCity(State.player.currentCityId);
            if (city != null) GameEvents.RaiseHeatChanged(city.cityId, city.heat);
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>Ingredient unit cost in the player's current city after the bulk_supply front perk (-1 for an unknown ingredient).</summary>
        public int IngredientCost(string ingredientId)
        {
            EnsureState();
            IngredientData def = Catalog.FindIngredient(ingredientId);
            if (def == null) return -1;
            CityState city = State.FindCity(State.player.currentCityId);
            return FrontPerkRules.IngredientCost(def.cost, city, Catalog);
        }

        /// <summary>
        /// Buys `count` units of an ingredient at the current city's IngredientCost (bulk_supply
        /// store perk applies), paid dirty cash first then clean cash via TrySpend; adds them to
        /// the ingredient inventory under the per-kind cap. Fails atomically.
        /// </summary>
        public CoreResult TryBuyIngredient(string ingredientId, int count = 1)
        {
            EnsureState();
            if (count <= 0) return CoreResult.Fail("count must be >= 1");
            IngredientData def = Catalog.FindIngredient(ingredientId);
            if (def == null) return CoreResult.Fail("unknown ingredient: '" + (ingredientId ?? "") + "'");
            EnsureIngredientLists();
            int cap = Config.ingredientCapPerKind;
            int have = IngredientStocks.CountOf(State.player.ingredients, def.id);
            if (cap > 0 && have + count > cap)
            {
                return CoreResult.Fail("ingredient cap reached (" + cap.ToString(CultureInfo.InvariantCulture) + ") for '" + def.id + "'");
            }
            int unit = IngredientCost(ingredientId);
            long total = (long)unit * count;
            if (total > int.MaxValue) return CoreResult.Fail("cost too large");
            long wallet = (long)State.player.dirtyCash + State.player.cleanCash;
            if (wallet < total)
            {
                return CoreResult.Fail("insufficient cash: need $" + total.ToString(CultureInfo.InvariantCulture) + ", have $" + wallet.ToString(CultureInfo.InvariantCulture));
            }
            if (!TrySpend((int)total)) return CoreResult.Fail("insufficient cash: need $" + total.ToString(CultureInfo.InvariantCulture) + ", have $" + wallet.ToString(CultureInfo.InvariantCulture));
            EnsureLedgers();
            _ledger.RecordSupplies((int)total);
            IngredientStocks.Add(State.player.ingredients, def.id, count);
            GameEvents.RaiseIngredientsChanged(def.id, have + count);
            RefreshStory();
            return CoreResult.Ok();
        }

        // ===================================================================== L8-L10 actions (nemeses, sit-down, shells, case file, endings, storylets)

        /// <summary>
        /// Strikes a nemesis (NemesisRules.Strike): costs nemesisStrikeDirtyCost dirty cash +
        /// nemesisStrikeHeatCost Heat in their city, adds grudge and rolls the defeat chance
        /// (cold_blooded blunts it). A defeat pays the reward, marks them defeated, logs
        /// nemesis_defeated. Fails on unknown / defeated / truce-active nemesis or short cash.
        /// </summary>
        public CoreResult TryStrikeNemesis(string nemesisId)
        {
            EnsureState();
            NemesisState n = NemesisRules.Find(State.player, nemesisId);
            int dirtyBefore = State.player.dirtyCash;
            CoreResult result = NemesisRules.Strike(State, Config, Catalog, nemesisId, State.tickIndex);
            if (!result.success) return result;
            if (State.player.dirtyCash != dirtyBefore) GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            if (n != null)
            {
                CityState city = State.FindCity(n.cityId);
                if (city != null) GameEvents.RaiseHeatChanged(city.cityId, city.heat);
            }
            RefreshStory();
            return result;
        }

        /// <summary>Begins a sit-down negotiation with a nemesis (SitDownRules.Begin): round 1, leverages at sitDownStartLeverage.</summary>
        public CoreResult TryBeginSitDown(string nemesisId)
        {
            EnsureState();
            CoreResult result = SitDownRules.Begin(State, Config, Catalog, nemesisId, State.tickIndex);
            if (result.success) RefreshStory();
            return result;
        }

        /// <summary>Plays one sit-down move (SitDownMoves.*; SitDownRules.Move). Terminal outcomes apply tribute / truce / breakdown.</summary>
        public CoreResult TrySitDownMove(string move)
        {
            EnsureState();
            int dirtyBefore = State.player.dirtyCash;
            CoreResult result = SitDownRules.Move(State, Config, Catalog, move, State.tickIndex);
            if (!result.success) return result;
            if (State.player.dirtyCash != dirtyBefore)
            {
                EnsureLedgers();
                _ledger.RecordSitDown(0, State.player.dirtyCash - dirtyBefore);
            }
            if (!State.player.sitDown.active && State.player.sitDown.lastOutcome == "tribute" && Config.xpSitDownTribute > 0) AddXp(Config.xpSitDownTribute);
            if (State.player.dirtyCash != dirtyBefore) GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            RefreshStory();
            return result;
        }

        /// <summary>
        /// Forms a shell company in a city (ShellRules): tierId one of corner_store / holding_co /
        /// trust / foundation; costs SetupCost clean cash; appends to PlayerProgress.shells and logs
        /// shell_formed. Returns Ok or the reason it failed.
        /// </summary>
        public CoreResult TryFormShell(string cityId, string tierId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            if (city == null) return CoreResult.Fail("unknown city: '" + (cityId ?? "") + "'");
            int index = ShellRules.TierIndex(tierId);
            if (index < 0) return CoreResult.Fail("unknown shell tier: '" + (tierId ?? "") + "'");
            int cost = ShellRules.SetupCost(tierId, Config);
            if (State.player.cleanCash < cost)
            {
                return CoreResult.Fail("insufficient clean cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
            }
            AddCleanCash(-cost);
            if (State.player.shells == null) State.player.shells = new List<ShellState>();
            State.player.shells.Add(new ShellState { tierId = tierId, cityId = cityId, formedTick = State.tickIndex, audited = 0 });
            if (Config.xpShellFormed > 0) AddXp(Config.xpShellFormed);
            LogAndRaise(cityId, WorldEventTypes.ShellFormed, OwnerIds.Player, tierId,
                "Formed a " + ShellRules.LabelOf(tierId) + " in " + CityName(cityId) + " ($" + cost.ToString(CultureInfo.InvariantCulture) + " clean).");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Dismisses one evidence node (ev_01..ev_10) from the case file: costs CaseFileRules.DismissCost
        /// clean cash (halved while any city's judge pillar is friendly), removes it and logs
        /// evidence_dismissed. Fails when the node is not in the case or clean cash is short.
        /// </summary>
        public CoreResult TryDismissEvidence(string evidenceId)
        {
            EnsureState();
            if (!CaseFileRules.HasEvidence(State, evidenceId)) return CoreResult.Fail("no such evidence: '" + (evidenceId ?? "") + "'");
            int cost = CaseFileRules.DismissCost(State, Config, Catalog);
            if (State.player.cleanCash < cost)
            {
                return CoreResult.Fail("insufficient clean cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
            }
            if (cost > 0) AddCleanCash(-cost);
            CaseFileRules.RemoveEvidence(State, evidenceId);
            LogAndRaise(State.player.currentCityId, WorldEventTypes.EvidenceDismissed, OwnerIds.Player, evidenceId,
                "Evidence dismissed: " + evidenceId + " ($" + cost.ToString(CultureInfo.InvariantCulture) + " clean).");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Walks away with the cash: requires dirty cash >= endingGhostDirtyCash and a run still in
        /// progress; sets ending_ghost (terminal), logs ending_reached and raises OnRunEnded.
        /// </summary>
        public CoreResult TryWalkAway()
        {
            EnsureState();
            if (RunOutcomes.IsLadderClosed(State.player.runOutcome)) return CoreResult.Fail("run is already over");
            if (State.player.dirtyCash < Config.endingGhostDirtyCash)
            {
                return CoreResult.Fail("insufficient dirty cash: need $" + Config.endingGhostDirtyCash.ToString(CultureInfo.InvariantCulture) + ", have $" + State.player.dirtyCash.ToString(CultureInfo.InvariantCulture));
            }
            if (!EndingRules.WalkAway(State, Config)) return CoreResult.Fail("cannot walk away right now");
            LogAndRaise(State.player.currentCityId, WorldEventTypes.EndingReached, "ending", Endings.Ghost,
                "Ending reached: " + Endings.LabelFor(Endings.Ghost) + " - " + EndingRules.ReasonFor(Endings.Ghost));
            GameEvents.RaiseRunEnded(State.player.runOutcome, State.player.runOutcomeReason ?? "");
            RefreshStory();
            return CoreResult.Ok();
        }

        /// <summary>
        /// Resolves the pending storylet (StoryletRules.Resolve): storyletId must equal
        /// PlayerProgress.pendingStoryletId, choice 0 (take the deal) or 1 (decline) selects the
        /// effect branch, pending is cleared and storylet_resolved is logged.
        /// </summary>
        public CoreResult TryResolveStorylet(string storyletId, int choice)
        {
            EnsureState();
            int storyletCleanBefore = State.player.cleanCash;
            int storyletDirtyBefore = State.player.dirtyCash;
            CoreResult result = StoryletRules.Resolve(State, Config, Catalog, storyletId, choice, State.tickIndex);
            if (!result.success) return result;
            EnsureLedgers();
            _ledger.RecordStorylet(State.player.cleanCash - storyletCleanBefore, State.player.dirtyCash - storyletDirtyBefore);
            LogAndRaise(State.player.currentCityId, WorldEventTypes.StoryletResolved, "storylet", storyletId ?? "",
                "Storylet resolved: " + (storyletId ?? "") + " (choice " + choice.ToString(CultureInfo.InvariantCulture) + ").");
            GameEvents.RaiseCashChanged(State.player.cleanCash, State.player.dirtyCash);
            CityState city = State.FindCity(State.player.currentCityId);
            if (city != null) GameEvents.RaiseHeatChanged(city.cityId, city.heat);
            QuestRules.Evaluate(State, Config, Catalog);
            RefreshStory();
            return CoreResult.Ok();
        }

        private void RaiseEndingIfAny()
        {
            string ending = EndingRules.Evaluate(State, Config, Catalog, State.tickIndex);
            if (string.IsNullOrEmpty(ending)) return;
            for (int i = State.log.Count - 1; i >= 0; i--)
            {
                WorldEvent e = State.log[i];
                if (e != null && e.type == WorldEventTypes.EndingReached && e.tick == State.tickIndex)
                {
                    GameEvents.RaiseWorldEvent(e);
                    break;
                }
            }
            GameEvents.RaiseRunEnded(State.player.runOutcome, State.player.runOutcomeReason ?? "");
        }

        // ===================================================================== L5-L7 read helpers

        /// <summary>The persistent lieutenant roster (26 entries after NewGame). Read-only view of PlayerProgress.lieutenants.</summary>
        public IReadOnlyList<LieutenantState> Lieutenants
        {
            get
            {
                EnsureState();
                if (State.player.lieutenants == null) State.player.lieutenants = new List<LieutenantState>();
                return State.player.lieutenants;
            }
        }

        public LieutenantState FindLieutenant(string id)
        {
            EnsureState();
            return LieutenantRules.Find(State.player, id);
        }

        public int ActiveLieutenantCount()
        {
            EnsureState();
            return LieutenantRules.ActiveCount(State.player);
        }

        /// <summary>The lieutenants' total daily wage bill in clean dollars.</summary>
        public int LieutenantWagesDue()
        {
            EnsureState();
            return LieutenantRules.TotalWagesDue(State.player, Config);
        }

        /// <summary>A city's tax / audit heat (0..auditHeatMax), or -1 for an unknown city.</summary>
        public int AuditHeat(string cityId)
        {
            EnsureState();
            CityState city = State.FindCity(cityId);
            return city != null ? city.auditHeat : -1;
        }

        /// <summary>The civic pillar state (sheriff / judge / mayor / union_boss) in a city, or null.</summary>
        public PillarState GetPillar(string cityId, string pillarId)
        {
            EnsureState();
            return CivicRules.FindPillar(State.FindCity(cityId), pillarId);
        }

        /// <summary>Dispatched convoys (PlayerProgress.convoys), newest last.</summary>
        public IReadOnlyList<ConvoyState> Convoys
        {
            get
            {
                EnsureState();
                if (State.player.convoys == null) State.player.convoys = new List<ConvoyState>();
                return State.player.convoys;
            }
        }

        /// <summary>Faction quest states (PlayerProgress.quests).</summary>
        public IReadOnlyList<QuestState> Quests
        {
            get
            {
                EnsureState();
                if (State.player.quests == null) State.player.quests = new List<QuestState>();
                return State.player.quests;
            }
        }

        /// <summary>The crisis waiting for ResolveCrisis ("" = none).</summary>
        public string PendingCrisisId
        {
            get
            {
                EnsureState();
                return State.player.pendingCrisisId ?? "";
            }
        }

        /// <summary>Current regional demand modifier for a product in a city (1.0 neutral).</summary>
        public float MarketModifier(string cityId, string productId)
        {
            EnsureState();
            return MarketRules.ModifierFor(State, cityId, productId);
        }

        // ===================================================================== L8-L10 read helpers

        /// <summary>The nemesis roster (PlayerProgress.nemeses).</summary>
        public IReadOnlyList<NemesisState> Nemeses
        {
            get
            {
                EnsureState();
                if (State.player.nemeses == null) State.player.nemeses = new List<NemesisState>();
                return State.player.nemeses;
            }
        }

        public NemesisState FindNemesis(string nemesisId)
        {
            EnsureState();
            return NemesisRules.Find(State.player, nemesisId);
        }

        /// <summary>The current sit-down negotiation state (SitDownState; active == false when idle).</summary>
        public SitDownState SitDown
        {
            get
            {
                EnsureState();
                if (State.player.sitDown == null) State.player.sitDown = new SitDownState();
                return State.player.sitDown;
            }
        }

        /// <summary>Formed shell companies (PlayerProgress.shells).</summary>
        public IReadOnlyList<ShellState> Shells
        {
            get
            {
                EnsureState();
                if (State.player.shells == null) State.player.shells = new List<ShellState>();
                return State.player.shells;
            }
        }

        /// <summary>The RICO case file evidence (PlayerProgress.caseFile).</summary>
        public IReadOnlyList<CaseEvidence> CaseFile
        {
            get
            {
                EnsureState();
                if (State.player.caseFile == null) State.player.caseFile = new List<CaseEvidence>();
                return State.player.caseFile;
            }
        }

        /// <summary>Total case-file weight (CaseFileRules.TotalWeight).</summary>
        public int CaseWeight
        {
            get
            {
                EnsureState();
                return CaseFileRules.TotalWeight(State);
            }
        }

        /// <summary>The storylet waiting for TryResolveStorylet ("" = none).</summary>
        public string PendingStoryletId
        {
            get
            {
                EnsureState();
                return State.player.pendingStoryletId ?? "";
            }
        }

        /// <summary>True once the finale quest q_finale_4 has been claimed.</summary>
        public bool FinaleComplete
        {
            get
            {
                EnsureState();
                return State.player.finaleComplete;
            }
        }

        // ===================================================================== internals

        private WorldEvent LogAndRaise(string cityId, string type, string actorId, string targetId, string summary)
        {
            WorldEvent evt = new WorldEvent(State.tickIndex, cityId, type, actorId, targetId, summary);
            State.AddEvent(evt, Config.maxEventLogEntries);
            GameEvents.RaiseWorldEvent(evt);
            return evt;
        }

        private void EnsureBottleLists()
        {
            if (State.player.bottles == null) State.player.bottles = new List<BottleStock>();
        }

        private void EnsureIngredientLists()
        {
            if (State.player.ingredients == null) State.player.ingredients = new List<IngredientStock>();
        }

        private int TotalIngredients()
        {
            return State != null && State.player != null ? IngredientStocks.Total(State.player.ingredients) : 0;
        }

        private static void EnsureCrate(CityState city)
        {
            if (city != null && city.crate == null) city.crate = new List<BottleStock>();
        }

        private int TotalCarriedBottles()
        {
            return State != null && State.player != null ? BottleStocks.Total(State.player.bottles) : 0;
        }

        private int TotalCrateBottles()
        {
            if (State == null || State.cities == null) return 0;
            int total = 0;
            for (int i = 0; i < State.cities.Count; i++)
            {
                CityState c = State.cities[i];
                if (c != null) total += BottleStocks.Total(c.crate);
            }
            return total;
        }

        private void RaiseBottlesChanged()
        {
            GameEvents.RaiseBottlesChanged(TotalCarriedBottles(), TotalCrateBottles());
        }

        /// <summary>
        /// Bribes a checkpoint/patrol officer to wave the player through without a frisk.
        /// Spends `amount` (dirty cash first, then clean cash via TrySpend), lowers suspicion by 15,
        /// clears a non-lethal warrant (wanted -> clear/investigating), records lastFriskTick, and
        /// logs a world event. Refuses when under_arrest, wanted_dead_or_alive, or short on cash.
        /// </summary>
        public bool TryBribeOfficer(int amount, out string message)
        {
            EnsureState();
            int cost = amount > 0 ? amount : 50;
            PlayerProgress p = State.player;
            string curState = (p.investigationState ?? "").Trim();
            if (string.Equals(curState, InvestigationStates.WantedDeadOrAlive, StringComparison.Ordinal))
            {
                message = "Too hot to bribe — run!";
                return false;
            }
            if (string.Equals(curState, InvestigationStates.UnderArrest, StringComparison.Ordinal))
            {
                message = "Already under arrest.";
                return false;
            }
            long wallet = (long)p.dirtyCash + p.cleanCash;
            if (wallet < cost)
            {
                message = "Need $" + cost.ToString(CultureInfo.InvariantCulture) + " to bribe (have $" + wallet.ToString(CultureInfo.InvariantCulture) + ").";
                return false;
            }
            if (!TrySpend(cost))
            {
                message = "Not enough cash to bribe.";
                return false;
            }
            p.lastFriskTick = State.tickIndex;
            p.investigationHeat = p.investigationHeat > 15 ? p.investigationHeat - 15 : 0;
            if (string.Equals(curState, InvestigationStates.Wanted, StringComparison.Ordinal))
            {
                p.wantedUntilTick = 0;
                p.investigationState = p.investigationHeat >= Config.investigatingThreshold
                    ? InvestigationStates.Investigating
                    : InvestigationStates.Clear;
            }
            string cityId = p.currentCityId ?? "";
            SimLog.Add(State, Config, State.tickIndex, cityId, WorldEventTypes.FriskPassed, "cop", OwnerIds.Player,
                "Bribed trooper ($" + cost.ToString(CultureInfo.InvariantCulture) + ") — waved through.");
            message = "Bribed trooper ($" + cost.ToString(CultureInfo.InvariantCulture) + ") — waved through.";
            return true;
        }

        // ===================================================================== interior grid & placeable furniture

        private void EnsureFurnitureLists()
        {
            if (State.player.furnitureItems == null) State.player.furnitureItems = new List<FurnitureStock>();
            if (State.player.motelFurniture == null) State.player.motelFurniture = new List<PlacedFurniture>();
        }

        /// <summary>True when the player can place/pick up furniture inside `siteId` (Motel Room is always buildable; business sites require Player ownership).</summary>
        public bool IsSiteBuildable(string siteId)
        {
            EnsureState();
            if (string.IsNullOrEmpty(siteId)) return false;
            if (string.Equals(siteId, FurnitureCatalog.MotelRoomSiteId, StringComparison.Ordinal)) return true;
            CityState city;
            BusinessState biz = State.FindBusiness(siteId, out city);
            return biz != null && string.Equals(biz.owner, OwnerIds.Player, StringComparison.Ordinal);
        }

        /// <summary>Count of carried boxed units of `furnitureId` in PlayerProgress.furnitureItems.</summary>
        public int GetFurnitureCount(string furnitureId)
        {
            EnsureState();
            EnsureFurnitureLists();
            return PropertyGridRules.CountOf(State.player.furnitureItems, furnitureId);
        }

        /// <summary>Total carried boxed furniture units across all types.</summary>
        public int TotalFurnitureCount()
        {
            EnsureState();
            EnsureFurnitureLists();
            return PropertyGridRules.Total(State.player.furnitureItems);
        }

        /// <summary>Adds `count` boxed furniture/tool units to PlayerProgress.furnitureItems (validates id against FurnitureCatalog).</summary>
        public CoreResult AddFurniture(string furnitureId, int count = 1)
        {
            EnsureState();
            EnsureFurnitureLists();
            if (count <= 0) return CoreResult.Fail("count must be >= 1");
            FurnitureItemDef def = FurnitureCatalog.Find(furnitureId);
            if (def == null) return CoreResult.Fail("unknown furniture: '" + (furnitureId ?? "") + "'");
            PropertyGridRules.AddStock(State.player.furnitureItems, def.Id, count);
            GameEvents.RaiseFurnitureChanged(def.Id, PropertyGridRules.CountOf(State.player.furnitureItems, def.Id));
            return CoreResult.Ok();
        }

        /// <summary>Read-only list of placed furniture inside `siteId` (Motel Room or a business site); null when site is unknown.</summary>
        public List<PlacedFurniture> GetPlacedFurnitureList(string siteId)
        {
            EnsureState();
            EnsureFurnitureLists();
            if (string.Equals(siteId, FurnitureCatalog.MotelRoomSiteId, StringComparison.Ordinal))
                return State.player.motelFurniture;
            CityState city;
            BusinessState biz = State.FindBusiness(siteId, out city);
            if (biz == null) return null;
            if (biz.placedFurniture == null) biz.placedFurniture = new List<PlacedFurniture>();
            return biz.placedFurniture;
        }

        /// <summary>
        /// Places 1 carried boxed `furnitureId` onto `(gridX, gridZ)` with `rotationSteps` inside
        /// `siteId` (bounds `gridW x gridD`). Validates ownership, carried stock, bounds &amp; collisions,
        /// creates a backing ContainerState for Storage items, persists to WorldState, and raises events.
        /// </summary>
        public CoreResult TryPlaceFurniture(string siteId, string furnitureId, int gridX, int gridZ, int rotationSteps, int gridW, int gridD, out PlacedFurniture placed)
        {
            placed = null;
            EnsureState();
            EnsureFurnitureLists();
            if (!IsSiteBuildable(siteId)) return CoreResult.Fail("you must own this property to place furniture");
            FurnitureItemDef def = FurnitureCatalog.Find(furnitureId);
            if (def == null) return CoreResult.Fail("unknown furniture: '" + (furnitureId ?? "") + "'");
            if (PropertyGridRules.CountOf(State.player.furnitureItems, def.Id) < 1)
                return CoreResult.Fail("none in inventory — buy at the Hardware Store");
            List<PlacedFurniture> list = GetPlacedFurnitureList(siteId);
            if (list == null) return CoreResult.Fail("unknown property: '" + (siteId ?? "") + "'");
            int rot = PropertyGridRules.NormalizeRotation(rotationSteps);
            string err;
            if (!PropertyGridRules.CanPlace(list, def, gridX, gridZ, rot, gridW, gridD, out err))
                return CoreResult.Fail(err);

            if (!PropertyGridRules.TryConsumeStock(State.player.furnitureItems, def.Id, 1))
                return CoreResult.Fail("none in inventory");

            string instanceId = "furn_" + State.tickIndex.ToString(CultureInfo.InvariantCulture) + "_" + (list.Count + 1).ToString(CultureInfo.InvariantCulture) + "_" + gridX.ToString(CultureInfo.InvariantCulture) + "_" + gridZ.ToString(CultureInfo.InvariantCulture);
            string containerId = "";
            if (def.FunctionKind == FurnitureFunctionKind.Storage && def.ContainerSlots > 0)
            {
                string cityId = State.player.currentCityId ?? "";
                string containerSite = string.Equals(siteId, FurnitureCatalog.MotelRoomSiteId, StringComparison.Ordinal) ? "" : siteId;
                CoreResult cr = TryCreateContainer(ContainerKinds.Rack, cityId, containerSite, out string createdId, def.ContainerSlots);
                if (cr.success && !string.IsNullOrEmpty(createdId))
                {
                    containerId = createdId;
                }
            }

            placed = new PlacedFurniture
            {
                instanceId = instanceId,
                furnitureId = def.Id,
                gridX = gridX,
                gridZ = gridZ,
                rotationSteps = rot,
                containerId = containerId
            };
            list.Add(placed);
            GameEvents.RaiseFurnitureChanged(def.Id, PropertyGridRules.CountOf(State.player.furnitureItems, def.Id));
            GameEvents.RaisePropertyGridChanged(siteId);
            return CoreResult.Ok();
        }

        /// <summary>
        /// Picks up a placed furniture item (`instanceId`) from `siteId` and returns +1 boxed item
        /// back into PlayerProgress.furnitureItems so the player can relocate it anywhere.
        /// </summary>
        public CoreResult TryPickupFurniture(string siteId, string instanceId)
        {
            EnsureState();
            EnsureFurnitureLists();
            if (!IsSiteBuildable(siteId)) return CoreResult.Fail("you do not own this property");
            List<PlacedFurniture> list = GetPlacedFurnitureList(siteId);
            if (list == null) return CoreResult.Fail("unknown property");
            for (int i = 0; i < list.Count; i++)
            {
                PlacedFurniture p = list[i];
                if (p == null || !string.Equals(p.instanceId, instanceId, StringComparison.Ordinal)) continue;
                string fid = p.furnitureId;
                list.RemoveAt(i);
                if (!string.IsNullOrEmpty(fid))
                {
                    PropertyGridRules.AddStock(State.player.furnitureItems, fid, 1);
                    GameEvents.RaiseFurnitureChanged(fid, PropertyGridRules.CountOf(State.player.furnitureItems, fid));
                }
                GameEvents.RaisePropertyGridChanged(siteId);
                return CoreResult.Ok();
            }
            return CoreResult.Fail("furniture not found");
        }

        // ===================================================================== fresh-run signature

        /// <summary>
        /// Cheap deterministic fingerprint of everything a player can change in a run (progress
        /// fields + inventories + ownership + roster/list shapes). Captured at NewGame() and
        /// compared by IsFreshNewGame: any purchase, sale, tick, travel, dialogue, recruit, stash
        /// move, etc. changes it. Not saved and not part of WorldState.
        /// </summary>
        private const ulong SignatureSeed = 14695981039346656037UL;
        private const ulong SignaturePrime = 1099511628211UL;

        private static void SigInt(ref ulong hash, long value)
        {
            ulong v = (ulong)value;
            for (int i = 0; i < 8; i++)
            {
                hash ^= (byte)(v >> (i * 8));
                hash *= SignaturePrime;
            }
        }

        private static void SigStr(ref ulong hash, string value)
        {
            if (value == null) { SigInt(ref hash, -1L); return; }
            SigInt(ref hash, value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                hash ^= (byte)(c & 0xFF);
                hash *= SignaturePrime;
                hash ^= (byte)(c >> 8);
                hash *= SignaturePrime;
            }
        }

        private static void SigBottles(ref ulong hash, List<BottleStock> list)
        {
            SigInt(ref hash, list == null ? -1 : list.Count);
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                BottleStock b = list[i];
                if (b == null) { SigStr(ref hash, null); continue; }
                SigStr(ref hash, b.productId);
                SigInt(ref hash, b.qualityPercent);
                SigInt(ref hash, b.count);
                SigStr(ref hash, b.packageTier);
                SigInt(ref hash, b.ingredientIds == null ? -1 : b.ingredientIds.Count);
                if (b.ingredientIds != null)
                {
                    for (int j = 0; j < b.ingredientIds.Count; j++) SigStr(ref hash, b.ingredientIds[j]);
                }
            }
        }

        private static void SigIngredients(ref ulong hash, List<IngredientStock> list)
        {
            SigInt(ref hash, list == null ? -1 : list.Count);
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                IngredientStock s = list[i];
                if (s == null) { SigStr(ref hash, null); continue; }
                SigStr(ref hash, s.ingredientId);
                SigInt(ref hash, s.count);
            }
        }

        private static void SigContainers(ref ulong hash, List<ContainerState> list)
        {
            SigInt(ref hash, list == null ? -1 : list.Count);
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                ContainerState c = list[i];
                if (c == null) { SigStr(ref hash, null); continue; }
                SigStr(ref hash, c.id);
                SigStr(ref hash, c.kind);
                SigStr(ref hash, c.cityId);
                SigStr(ref hash, c.siteId);
                SigStr(ref hash, c.ownerId);
                SigInt(ref hash, c.maxSlots);
                SigInt(ref hash, c.stacks == null ? -1 : c.stacks.Count);
                if (c.stacks == null) continue;
                for (int j = 0; j < c.stacks.Count; j++)
                {
                    ItemStack s = c.stacks[j];
                    if (s == null) { SigStr(ref hash, null); continue; }
                    SigStr(ref hash, s.itemId);
                    SigStr(ref hash, s.productId);
                    SigStr(ref hash, s.effectId);
                    SigInt(ref hash, s.count);
                    SigStr(ref hash, s.packageTier);
                    SigInt(ref hash, BottleStock.QualityPercentOf(s.quality));
                    SigInt(ref hash, s.ingredientIds == null ? -1 : s.ingredientIds.Count);
                    if (s.ingredientIds != null)
                    {
                        for (int k = 0; k < s.ingredientIds.Count; k++) SigStr(ref hash, s.ingredientIds[k]);
                    }
                }
            }
        }

        private static string ProgressSignature(WorldState state)
        {
            ulong h = SignatureSeed;
            if (state == null) return "0";
            SigInt(ref h, state.tickIndex);
            PlayerProgress p = state.player;
            if (p != null)
            {
                SigInt(ref h, p.level);
                SigInt(ref h, p.xp);
                SigInt(ref h, p.respect);
                SigInt(ref h, p.cleanCash);
                SigInt(ref h, p.dirtyCash);
                SigInt(ref h, p.bankBalance);
                SigInt(ref h, p.bankInterestPaid);
                SigInt(ref h, p.strikes);
                SigInt(ref h, p.tributesPaid);
                SigInt(ref h, p.storyStepIndex);
                SigInt(ref h, p.totalLaundered);
                SigInt(ref h, p.jailUntilTick);
                SigInt(ref h, p.wantedUntilTick);
                SigInt(ref h, p.lastFriskTick);
                SigInt(ref h, p.tributeSettledTick);
                SigInt(ref h, p.tributeStallDueTick);
                SigInt(ref h, p.investigationHeat);
                SigInt(ref h, p.crisesResolved);
                SigInt(ref h, p.unitsSold);
                SigInt(ref h, p.totalDirtyEarned);
                SigStr(ref h, p.homeCityId);
                SigStr(ref h, p.currentCityId);
                SigStr(ref h, p.characterId);
                SigStr(ref h, p.runOutcome);
                SigStr(ref h, p.runOutcomeReason);
                SigStr(ref h, p.investigationState);
                SigStr(ref h, p.pendingCrisisId);
                SigStr(ref h, p.pendingStoryletId);
                SigInt(ref h, p.finaleComplete ? 1 : 0);
                SigBottles(ref h, p.bottles);
                SigIngredients(ref h, p.ingredients);
                SigInt(ref h, p.discoveredRecipeIds == null ? -1 : p.discoveredRecipeIds.Count);
                SigInt(ref h, p.capturedCityIds == null ? -1 : p.capturedCityIds.Count);
                SigInt(ref h, p.unlockedCityIds == null ? -1 : p.unlockedCityIds.Count);
                SigInt(ref h, p.rivalClaimants == null ? -1 : p.rivalClaimants.Count);
                SigInt(ref h, p.underlings == null ? -1 : p.underlings.Count);
                if (p.underlings != null)
                {
                    for (int i = 0; i < p.underlings.Count; i++)
                    {
                        UnderlingAssignment u = p.underlings[i];
                        if (u == null) { SigStr(ref h, null); continue; }
                        SigStr(ref h, u.underlingId);
                        SigStr(ref h, u.cityId);
                        SigInt(ref h, u.loyalty);
                        SigInt(ref h, u.wagePerDay);
                        SigInt(ref h, u.daysUnpaid);
                    }
                }
                SigInt(ref h, p.lieutenants == null ? -1 : p.lieutenants.Count);
                SigInt(ref h, p.convoys == null ? -1 : p.convoys.Count);
                SigInt(ref h, p.quests == null ? -1 : p.quests.Count);
                if (p.quests != null)
                {
                    for (int i = 0; i < p.quests.Count; i++)
                    {
                        QuestState q = p.quests[i];
                        if (q == null) { SigStr(ref h, null); continue; }
                        SigStr(ref h, q.questId);
                        SigStr(ref h, q.state);
                        SigInt(ref h, q.progress);
                        SigInt(ref h, q.target);
                    }
                }
                SigInt(ref h, p.nemeses == null ? -1 : p.nemeses.Count);
                if (p.nemeses != null)
                {
                    for (int i = 0; i < p.nemeses.Count; i++)
                    {
                        NemesisState n = p.nemeses[i];
                        if (n == null) { SigStr(ref h, null); continue; }
                        SigStr(ref h, n.id);
                        SigInt(ref h, n.grudge);
                        SigInt(ref h, n.standing);
                        SigInt(ref h, n.coupProgress);
                        SigInt(ref h, n.truceUntilTick);
                        SigInt(ref h, n.defeated ? 1 : 0);
                        SigInt(ref h, n.tributeCooldownUntilTick);
                    }
                }
                if (p.sitDown != null)
                {
                    SigStr(ref h, p.sitDown.nemesisId);
                    SigStr(ref h, p.sitDown.lastOutcome);
                    SigInt(ref h, p.sitDown.round);
                    SigInt(ref h, p.sitDown.playerLeverage);
                    SigInt(ref h, p.sitDown.nemesisLeverage);
                    SigInt(ref h, p.sitDown.active ? 1 : 0);
                }
                SigInt(ref h, p.shells == null ? -1 : p.shells.Count);
                SigInt(ref h, p.caseFile == null ? -1 : p.caseFile.Count);
                SigInt(ref h, p.storyletHistory == null ? -1 : p.storyletHistory.Count);
                SigInt(ref h, p.stashes == null ? -1 : p.stashes.Count);
                if (p.stashes != null)
                {
                    for (int i = 0; i < p.stashes.Count; i++)
                    {
                        StashState s = p.stashes[i];
                        if (s == null) { SigStr(ref h, null); continue; }
                        SigStr(ref h, s.id);
                        SigStr(ref h, s.kind);
                        SigStr(ref h, s.cityId);
                        SigStr(ref h, s.productId);
                        SigInt(ref h, s.count);
                        SigInt(ref h, s.capacity);
                        SigStr(ref h, s.containerId);
                    }
                }
                SigContainers(ref h, p.containers);
                SigInt(ref h, p.dealOffers == null ? -1 : p.dealOffers.Count);
                SigInt(ref h, p.pendingDeals == null ? -1 : p.pendingDeals.Count);
                SigInt(ref h, p.regulars == null ? -1 : p.regulars.Count);
                SigInt(ref h, p.staff == null ? -1 : p.staff.Count);
                if (p.staff != null)
                {
                    for (int i = 0; i < p.staff.Count; i++)
                    {
                        StaffMember m = p.staff[i];
                        if (m == null) { SigStr(ref h, null); continue; }
                        SigStr(ref h, m.id);
                        SigStr(ref h, m.role);
                        SigStr(ref h, m.cityId);
                        SigStr(ref h, m.siteId);
                        SigInt(ref h, m.wagePerDay);
                        SigInt(ref h, m.unpaidDays);
                        SigInt(ref h, m.active ? 1 : 0);
                        SigStr(ref h, m.containerId);
                    }
                }
                if (p.returnTrack != null)
                {
                    SigStr(ref h, p.returnTrack.characterId);
                    SigStr(ref h, p.returnTrack.familyId);
                    SigInt(ref h, p.returnTrack.leverageMinted);
                    SigInt(ref h, p.returnTrack.fragments == null ? -1 : p.returnTrack.fragments.Count);
                    SigInt(ref h, p.returnTrack.proofs == null ? -1 : p.returnTrack.proofs.Count);
                    SigInt(ref h, p.returnTrack.witnessedHeads == null ? -1 : p.returnTrack.witnessedHeads.Count);
                    SigInt(ref h, p.returnTrack.forcedHeads == null ? -1 : p.returnTrack.forcedHeads.Count);
                    SigInt(ref h, p.returnTrack.leverageTokens == null ? -1 : p.returnTrack.leverageTokens.Count);
                }
            }
            SigInt(ref h, state.vehicles == null ? -1 : state.vehicles.Count);
            if (state.vehicles != null)
            {
                for (int i = 0; i < state.vehicles.Count; i++)
                {
                    VehicleState v = state.vehicles[i];
                    if (v == null) { SigStr(ref h, null); continue; }
                    SigStr(ref h, v.id);
                    SigStr(ref h, v.cityId);
                    SigStr(ref h, v.parkedSpotId);
                    SigInt(ref h, v.fuel);
                    SigInt(ref h, v.trips);
                    SigStr(ref h, v.trunkStashId);
                }
            }
            SigInt(ref h, state.contacts == null ? -1 : state.contacts.Count);
            SigInt(ref h, state.log == null ? -1 : state.log.Count);
            if (state.cities != null)
            {
                SigInt(ref h, state.cities.Count);
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c == null) { SigStr(ref h, null); continue; }
                    SigStr(ref h, c.cityId);
                    SigStr(ref h, c.ownerFactionId);
                    SigStr(ref h, c.underlinkId);
                    SigInt(ref h, c.heat);
                    SigInt(ref h, c.unrest);
                    SigInt(ref h, c.rivalAggressionBonus);
                    SigInt(ref h, c.auditHeat);
                    SigInt(ref h, c.undercoverUntilTick);
                    SigInt(ref h, c.wiretapUntilTick);
                    SigInt(ref h, c.launderUsedToday);
                    SigInt(ref h, c.launderUsedTick);
                    SigBottles(ref h, c.crate);
                    SigInt(ref h, c.businesses == null ? -1 : c.businesses.Count);
                    if (c.businesses != null)
                    {
                        for (int j = 0; j < c.businesses.Count; j++)
                        {
                            BusinessState b = c.businesses[j];
                            if (b == null) { SigStr(ref h, null); continue; }
                            SigStr(ref h, b.siteId);
                            SigStr(ref h, b.kind);
                            SigStr(ref h, b.owner);
                            SigInt(ref h, b.integrity);
                            SigInt(ref h, b.stockpile);
                            SigInt(ref h, b.labLevel);
                            SigInt(ref h, b.waste);
                            SigInt(ref h, b.care);
                            SigInt(ref h, b.productionSlots == null ? -1 : b.productionSlots.Count);
                        }
                    }
                    SigInt(ref h, c.pillars == null ? -1 : c.pillars.Count);
                    if (c.pillars != null)
                    {
                        for (int j = 0; j < c.pillars.Count; j++)
                        {
                            PillarState pl = c.pillars[j];
                            if (pl == null) { SigStr(ref h, null); continue; }
                            SigStr(ref h, pl.pillarId);
                            SigInt(ref h, pl.favor);
                            SigStr(ref h, pl.state);
                            SigInt(ref h, pl.receipts);
                        }
                    }
                    SigInt(ref h, c.districtTurf == null ? -1 : c.districtTurf.Count);
                    if (c.districtTurf != null)
                    {
                        for (int j = 0; j < c.districtTurf.Count; j++)
                        {
                            DistrictState d = c.districtTurf[j];
                            if (d == null) { SigStr(ref h, null); continue; }
                            SigStr(ref h, d.districtId);
                            SigStr(ref h, d.ownerFactionId);
                            SigInt(ref h, d.control);
                        }
                    }
                    SigInt(ref h, c.marketDemand == null ? -1 : c.marketDemand.Count);
                    if (c.marketDemand != null)
                    {
                        for (int j = 0; j < c.marketDemand.Count; j++)
                        {
                            ProductDemand d = c.marketDemand[j];
                            if (d == null) { SigStr(ref h, null); continue; }
                            SigStr(ref h, d.productId);
                            SigInt(ref h, (long)Math.Round(d.modifier * 10000.0, MidpointRounding.AwayFromZero));
                        }
                    }
                    SigInt(ref h, c.preferences == null ? -1 : c.preferences.Count);
                    if (c.preferences != null)
                    {
                        for (int j = 0; j < c.preferences.Count; j++)
                        {
                            ProductPreference pref = c.preferences[j];
                            if (pref == null) { SigStr(ref h, null); continue; }
                            SigStr(ref h, pref.productId);
                            SigInt(ref h, (long)Math.Round(pref.weight * 10000.0, MidpointRounding.AwayFromZero));
                        }
                    }
                }
            }
            return h.ToString("x16", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ bar counter stock (persisted in WorldState)

        /// <summary>Total bottles currently stocked on the bar counter (persisted in PlayerProgress.barCounterBottles).</summary>
        public int BarCounterBottleCount
        {
            get
            {
                if (State == null || State.player == null) return 0;
                return BottleStocks.Total(State.player.barCounterBottles);
            }
        }

        /// <summary>Adds a bottle stock entry onto the bar counter (persisted across saves).</summary>
        public bool AddBarCounterBottle(BottleStock bottle)
        {
            if (State == null || State.player == null || bottle == null || string.IsNullOrEmpty(bottle.productId)) return false;
            int count = bottle.count > 0 ? bottle.count : 1;
            if (State.player.barCounterBottles == null) State.player.barCounterBottles = new List<BottleStock>();
            BottleStocks.Add(State.player.barCounterBottles, bottle.productId, bottle.ingredientIds, bottle.qualityPercent, count);
            return true;
        }

        /// <summary>Removes and returns 1 bottle from the front of the persisted bar counter stock.</summary>
        public bool TryTakeBarCounterBottle(out BottleStock taken)
        {
            taken = null;
            if (State == null || State.player == null || State.player.barCounterBottles == null) return false;
            return BottleStocks.TryTakeOne(State.player.barCounterBottles, out taken);
        }

        /// <summary>Clears all persisted bar counter bottles.</summary>
        public void ClearBarCounterBottles()
        {
            if (State == null || State.player == null || State.player.barCounterBottles == null) return;
            State.player.barCounterBottles.Clear();
        }

        private void RaiseStateReplaced()
        {
            GameEvents.RaiseStateReplaced();
            if (State == null) return;
            PlayerProgress p = State.player;
            GameEvents.RaiseCashChanged(p.cleanCash, p.dirtyCash);
            GameEvents.RaiseRespectChanged(p.respect);
            GameEvents.RaiseXpChanged(p.xp, p.level);
            GameEvents.RaiseBottlesChanged(TotalCarriedBottles(), TotalCrateBottles());
            GameEvents.RaiseIngredientsChanged("", TotalIngredients());
            GameEvents.RaiseCrewChanged("", 0, 0);
            if (State.cities != null)
            {
                for (int i = 0; i < State.cities.Count; i++)
                {
                    CityState c = State.cities[i];
                    if (c != null) GameEvents.RaiseHeatChanged(c.cityId, c.heat);
                }
            }
            GameEvents.RaiseTimeChanged(State.tickIndex);
            if (RunOutcomes.IsOver(p.runOutcome)) GameEvents.RaiseRunEnded(p.runOutcome, p.runOutcomeReason ?? "");
            // Autonomy Arc: a loaded/new state may already satisfy the current step (or several —
            // e.g. a legacy save with storyStepIndex 0); advance monotonically, then re-seed the
            // tracker with the resting index either way (RefreshStory raised once per advance).
            bool advanced = RefreshStory();
            if (!advanced) GameEvents.RaiseStoryStepChanged(StoryStepIndex, StoryStep.Id);
            GameEvents.RaiseReturnTrackChanged();
            GameEvents.RaiseContactsChanged();
        }

        private static string DisplayNameOr(string preferred, string fallback)
        {
            return string.IsNullOrEmpty(preferred) ? (fallback ?? "") : preferred;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
