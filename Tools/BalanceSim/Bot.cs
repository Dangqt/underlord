using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace BalanceSim
{
    internal sealed class Options
    {
        public int Days = 60;
        public int SalesPerDay = 12;
        public float MixQuality = 1.0f;
        public bool MixIngredients = true;
        public int TableEvery = 5;
        public bool Strict;
        public bool Verbose;
    }

    internal sealed class DayRow
    {
        public int Day;
        public long Tick;
        public int Clean;
        public int Dirty;
        public int Sites;
        public int Cities;
        public int Level;
        public int Xp;
        public int Respect;
        public int MaxHeat;
        public int LaunderedCumulative;
        public int Bank;
        public string Blocker = "";
    }

    internal sealed class Milestones
    {
        public long FirstSiteTick = -1;
        public long FirstLieutenantTick = -1;
        public long FirstShellTick = -1;
        public long FirstSitDownTick = -1;
        public long FirstConvoyTick = -1;
        public long FirstEvidenceTick = -1;
        public long FirstEndingTick = -1;
        public long WonTick = -1;
        public long LostTick = -1;
        public string EndingId = "";
        public int StoryletOffers;
        public int StoryletsResolved;
        public readonly Dictionary<string, int> StoryletCounts = new Dictionary<string, int>();
        public readonly List<string> StoryletIds = new List<string>();
        public int CrisesResolved;
        public int ConvoysDispatched;
        public int StrikesWon;
        public int SitDownsDone;
        public int TributeSitDowns;
        public int QuestsClaimed;
        public int TributesPaid;
        public int TributesMissed;
        public int Takeovers;
        public int Rebuys;
        public int Sales;
        public int ShellsFormed;
        public int Bribes;
        public int LabUpgrades;
        public readonly Dictionary<string, long> CityCapturedTick = new Dictionary<string, long>();
        public readonly List<string> Timeline = new List<string>();
        public readonly List<string> Events = new List<string>();
    }

    /// <summary>
    /// Scripted ladder agent. Every action goes through the public GameManager API (no state
    /// pokes, no Core-internal mutations) and is deterministic (no randomness of its own).
    ///
    /// Explicit bot assumptions (documented in the report):
    ///   - Sales: at most Options.SalesPerDay units per day (default 12 = one full carried load,
    ///     playerBottleCap), sold once per day at hour >= 19 (night phase x1.5). Produced crate
    ///     units are sold first, then base bottles added through GameManager.AddBottle(product,
    ///     quality = MixQuality, default 1.0 — not the 1.2 perfect-mix ceiling).
    ///   - Ingredient mixing is only done when the next planned site is not within reach and clean
    ///     surplus allows it (the best value-add/cost ingredients for the base product).
    ///   - The bot only develops a city once player.level >= CityData.unlockLevel (the intended
    ///     gate) and travels there once before working it; it repairs previously captured cities
    ///     when a rival flips a site (re-buys the missing sites).
    ///   - Stockpiles are collected just-in-time before a purchase (keeps dirty cash low -> small
    ///     forensic-audit seizures); laundering is left to the daily rollover (no manual Launder
    ///     spam; one front capacity per day).
    /// </summary>
    internal sealed class Bot
    {
        private readonly GameManager _gm;
        private readonly BalanceConfig _cfg;
        private readonly WorldCatalog _cat;
        private readonly Options _opt;
        private readonly Milestones _ms;

        private sealed class CityPlan
        {
            public CityData City;
            public int Needed;
            public List<string> Order = new List<string>();
        }

        private readonly List<CityPlan> _plans = new List<CityPlan>();
        private long _lastSaleDay = -1;
        private long _lastAdminDay = -1;
        private int _prevStrikes;
        private int _prevTributes;
        private string _prevPendingStorylet = "";
        private int _prevCrewCount;
        private long _lastProgressTick;
        private long _firstStuckTick = -1;
        private string _firstStuckReason = "";
        private long _lastLadderTick;
        private int _lastLevel = 1;
        private long _firstStallTick = -1;
        private string _firstStallReason = "";
        private bool _stallRecorded;
        private readonly HashSet<string> _everBought = new HashSet<string>();
        private string _lastBlocker = "";
        private readonly Dictionary<string, int> _blockers = new Dictionary<string, int>();
        private bool _shellFormedCorner, _shellFormedHolding, _shellFormedTrust, _shellFormedFoundation;
        private bool _mixedThisCall;
        private long _lastConvoyDay = -1;
        private long _lastBribeDay = -1;
        private long _lastWiretapDay = -1;

        public Bot(GameManager gm, BalanceConfig cfg, WorldCatalog catalog, Options opt, Milestones milestones)
        {
            _gm = gm;
            _cfg = cfg;
            _cat = catalog;
            _opt = opt;
            _ms = milestones;
            _prevStrikes = gm.State.player.strikes;
            _prevTributes = gm.State.player.tributesPaid;
            _lastProgressTick = gm.State.tickIndex;
            _lastLadderTick = gm.State.tickIndex;
            _lastLevel = gm.State.player.level;
            _prevCrewCount = gm.State.player.underlings.Count;
            BuildPlans();
        }

        public Milestones Milestones { get { return _ms; } }
        public string FirstStuckReason { get { return _firstStuckReason; } }
        public long FirstStuckTick { get { return _firstStuckTick; } }
        public string FirstStallReason { get { return _firstStallReason; } }
        public long FirstStallTick { get { return _firstStallTick; } }
        public string LastBlocker { get { return _lastBlocker; } }
        public int PeakHeat { get { return _peakHeat; } }
        public int PeakAuditHeat { get { return _peakAudit; } }
        public int PeakCaseWeight { get { return _peakWeight; } }
        private int _peakHeat;
        private int _peakAudit;
        private int _peakWeight;
        public IReadOnlyDictionary<string, int> BlockerCounts { get { return _blockers; } }

        private long Tick { get { return _gm.State.tickIndex; } }
        private int Day { get { return GameClock.DayOf(Tick, _cfg); } }
        private int Hour { get { return GameClock.HourOf(Tick, _cfg); } }
        private PlayerProgress Player { get { return _gm.State.player; } }

        private void NoteBlocker(string reason)
        {
            _lastBlocker = reason ?? "";
            if (string.IsNullOrEmpty(_lastBlocker)) return;
            string key = _lastBlocker;
            int at = key.IndexOf('$');
            if (at >= 0) key = key.Substring(0, at) + "$…";
            int count;
            _blockers.TryGetValue(key, out count);
            _blockers[key] = count + 1;
        }

        private void Timeline(string text)
        {
            _ms.Timeline.Add("d" + Day + " t" + Tick + ": " + text);
        }

        // ================================================================== ladder planning

        private void BuildPlans()
        {
            int count = EmpireRules.LadderCityCount(_cat);
            for (int rank = 0; rank < count; rank++)
            {
                CityData city = EmpireRules.LadderCity(_cat, rank);
                if (city == null) continue;
                CityPlan plan = new CityPlan();
                plan.City = city;
                List<BusinessSiteData> sites = new List<BusinessSiteData>();
                List<BusinessSiteData> hq = new List<BusinessSiteData>();
                for (int i = 0; i < city.businessSites.Count; i++)
                {
                    BusinessSiteData site = _cat.FindSite(city.businessSites[i]);
                    if (site == null) continue;
                    if (site.isHQ) hq.Add(site); else sites.Add(site);
                }
                int total = sites.Count + hq.Count;
                int needed = 0;
                for (int k = 1; k <= total; k++)
                {
                    if (k * 100 >= total * _cfg.captureControlPercent) { needed = k; break; }
                }
                plan.Needed = needed;
                sites.Sort(delegate (BusinessSiteData a, BusinessSiteData b)
                {
                    int pa = AskPrice(a);
                    int pb = AskPrice(b);
                    if (pa != pb) return pa.CompareTo(pb);
                    return string.CompareOrdinal(a.siteId, b.siteId);
                });
                int nonHqNeeded = needed - hq.Count;
                for (int i = 0; i < sites.Count && i < nonHqNeeded; i++) plan.Order.Add(sites[i].siteId);
                for (int i = 0; i < hq.Count && plan.Order.Count < needed; i++) plan.Order.Add(hq[i].siteId);
                _plans.Add(plan);
            }
        }

        private int AskPrice(BusinessSiteData site)
        {
            if (site == null) return 0;
            BusinessData def = _cat.FindBusinessByKind(site.kind);
            return def != null && def.askPrice > 0 ? def.askPrice : 0;
        }

        private int PlannedSitesOwned(CityPlan plan)
        {
            int owned = 0;
            CityState cs = _gm.State.FindCity(plan.City.id);
            if (cs == null || cs.businesses == null) return 0;
            for (int i = 0; i < plan.Order.Count; i++)
            {
                if (IsOwned(cs, plan.Order[i])) owned++;
            }
            return owned;
        }

        private bool PlanComplete(CityPlan plan)
        {
            return PlannedSitesOwned(plan) >= plan.Needed;
        }

        private static bool IsOwned(CityState city, string siteId)
        {
            if (city == null || city.businesses == null) return false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.siteId == siteId && b.owner == OwnerIds.Player) return true;
            }
            return false;
        }

        private static bool OwnsHq(CityState city, WorldCatalog catalog)
        {
            if (city == null || city.businesses == null) return false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessSiteData site = catalog.FindSite(b.siteId);
                if (site != null && site.isHQ) return true;
            }
            return false;
        }

        private CityPlan NextIncompletePlan(int level)
        {
            for (int i = 0; i < _plans.Count; i++)
            {
                if (!PlanComplete(_plans[i])) return _plans[i];
            }
            return null;
        }

        // ================================================================== main tick action

        public void Act()
        {
            if (_gm.State == null || Player == null) return;
            TrackStatus();
            int h = MaxHeat(); if (h > _peakHeat) _peakHeat = h;
            int a = MaxAuditHeat(); if (a > _peakAudit) _peakAudit = a;
            int w = _gm.CaseWeight; if (w > _peakWeight) _peakWeight = w;
            string outcome = Player.runOutcome ?? RunOutcomes.InProgress;
            if (RunOutcomes.IsEnding(outcome) || outcome == RunOutcomes.Lost)
            {
                // The run is over (terminal ending / lost): stop taking actions.
                CheckStuck();
                return;
            }

            ClaimQuests();
            if (!string.IsNullOrEmpty(Player.pendingCrisisId)) ResolveCrisis();
            ResolveStoryletIfPending();
            DismissEvidenceIfNeeded();
            AdvanceSitDown();
            TryStrikes();

            if (Hour >= 19 && _lastSaleDay != Day) { SellNight(); _lastSaleDay = Day; }
            if (_lastAdminDay != Day && (Hour == 0 || _lastAdminDay < 0)) Admin();
            BuyNextSites();
            TryUpgradeLabs();
            TrackProgress();
            CheckStuck();
        }

        private void TrackStatus()
        {
            string outcome = Player.runOutcome ?? RunOutcomes.InProgress;
            if (Player.tributesPaid != _prevTributes)
            {
                int delta = Player.tributesPaid - _prevTributes;
                _prevTributes = Player.tributesPaid;
                if (delta > 0) { _ms.TributesPaid += delta; Timeline("tribute PAID (tributesPaid=" + Player.tributesPaid + ", quota now $" + _gm.TributeQuota() + ")"); }
            }
            if (Player.strikes != _prevStrikes)
            {
                int delta = Player.strikes - _prevStrikes;
                _prevStrikes = Player.strikes;
                if (delta > 0) { _ms.TributesMissed += delta; Timeline("tribute MISSED (strikes=" + Player.strikes + " of " + _cfg.strikesBeforeLoss + ")"); }
            }
            if (_ms.WonTick < 0 && outcome == RunOutcomes.Won) { _ms.WonTick = Tick; Timeline("run outcome -> Won (first tribute paid)"); }
            if (_ms.LostTick < 0 && outcome == RunOutcomes.Lost) { _ms.LostTick = Tick; Timeline("run outcome -> Lost (" + (Player.runOutcomeReason ?? "") + ")"); }
            if (RunOutcomes.IsEnding(outcome) && _ms.FirstEndingTick < 0)
            {
                _ms.FirstEndingTick = Tick;
                _ms.EndingId = outcome;
                Timeline("ENDING " + outcome + " (" + (Player.runOutcomeReason ?? "") + ")");
            }
            if (Player.underlings != null && Player.underlings.Count != _prevCrewCount) _prevCrewCount = Player.underlings.Count;

            string pending = Player.pendingStoryletId ?? "";
            if (!string.IsNullOrEmpty(pending) && pending != _prevPendingStorylet)
            {
                _ms.StoryletOffers++;
                if (!_ms.StoryletIds.Contains(pending)) _ms.StoryletIds.Add(pending);
                int sc;
                _ms.StoryletCounts.TryGetValue(pending, out sc);
                _ms.StoryletCounts[pending] = sc + 1;
            }
            _prevPendingStorylet = pending;

            // city captures
            for (int i = 0; i < _gm.State.cities.Count; i++)
            {
                CityState c = _gm.State.cities[i];
                if (c == null || c.ownerFactionId != OwnerIds.Player) continue;
                if (!_ms.CityCapturedTick.ContainsKey(c.cityId))
                {
                    _ms.CityCapturedTick[c.cityId] = Tick;
                    Timeline("captured " + c.cityId);
                }
            }
        }

        // ================================================================== quests / crisis / storylets / evidence

        private void ClaimQuests()
        {
            for (int pass = 0; pass < 24; pass++)
            {
                string claimId = null;
                List<QuestState> quests = Player.quests;
                if (quests == null) return;
                for (int i = 0; i < quests.Count; i++)
                {
                    QuestState q = quests[i];
                    if (q != null && q.state == QuestStates.Completed) { claimId = q.questId; break; }
                }
                if (claimId == null)
                {
                    // TryClaimQuest re-evaluates, so a quest that just became satisfiable can complete now.
                    break;
                }
                CoreResult r = _gm.TryClaimQuest(claimId);
                if (!r.success) break;
                _ms.QuestsClaimed++;
                QuestDef def = QuestRules.FindDef(_cat, claimId);
                if (def != null && (claimId.StartsWith("q_finale", StringComparison.Ordinal) || claimId.EndsWith("_4", StringComparison.Ordinal)))
                {
                    Timeline("quest " + claimId + " claimed (" + def.Title + ")");
                }
            }
        }

        private static int ParseDelta(string text)
        {
            int value;
            if (int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
            return 0;
        }

        private void ResolveCrisis()
        {
            string pending = Player.pendingCrisisId ?? "";
            CrisisData crisis = _cat.FindCrisis(pending);
            if (crisis == null) return;
            int bestChoice = 0;
            int bestScore = int.MinValue;
            for (int choice = 0; choice < 2; choice++)
            {
                CrisisEffect e = CrisisRules.EffectFor(crisis, choice);
                if (e == null) continue;
                int score = e.cleanCash + e.dirtyCash - 4 * e.heat - 3 * e.auditHeat + 2 * e.morale + 2 * e.siteIntegrity - 20 * e.unitLoss;
                if (score > bestScore) { bestScore = score; bestChoice = choice; }
            }
            if (_gm.ResolveCrisis(bestChoice).success)
            {
                _ms.CrisesResolved++;
                Timeline("crisis " + crisis.id + " resolved choice " + bestChoice);
            }
        }

        private void ResolveStoryletIfPending()
        {
            string pending = Player.pendingStoryletId ?? "";
            if (string.IsNullOrEmpty(pending)) return;
            StoryletData def = _cat.FindStorylet(pending);
            if (def == null) return;
            int bestChoice = 0;
            int bestScore = int.MinValue;
            for (int choice = 0; choice < 2; choice++)
            {
                int score = ScoreStoryletBranch(def, choice);
                if (score > bestScore) { bestScore = score; bestChoice = choice; }
            }
            if (_gm.TryResolveStorylet(pending, bestChoice).success)
            {
                _ms.StoryletsResolved++;
                Timeline("storylet " + pending + " resolved choice " + bestChoice + " (score " + bestScore + ")");
            }
        }

        private int ScoreStoryletBranch(StoryletData def, int choice)
        {
            int score = 0;
            if (def.worldEffects == null) return 0;
            for (int i = 0; i < def.worldEffects.Count; i++)
            {
                string raw = def.worldEffects[i];
                if (string.IsNullOrEmpty(raw)) continue;
                string effect = raw.Trim();
                bool alt = effect.StartsWith("alt:", StringComparison.Ordinal);
                if (alt) effect = effect.Substring(4);
                if (alt != (choice == 1)) continue;
                if (effect.StartsWith("evidence:", StringComparison.Ordinal)) { score -= 15; continue; }
                if (effect.StartsWith("units:", StringComparison.Ordinal))
                {
                    string[] parts = effect.Split(':');
                    if (parts.Length >= 3) score += ParseDelta(parts[2]) * 25;
                    continue;
                }
                int colon = effect.IndexOf(':');
                if (colon <= 0) continue;
                string key = effect.Substring(0, colon);
                int value = ParseDelta(effect.Substring(colon + 1));
                switch (key)
                {
                    case "dirty": score += value; break;
                    case "clean": score += value; break;
                    case "heat": score -= 4 * value; break;
                    case "audit": score -= 3 * value; break;
                    case "respect": score += 3 * value; break;
                    case "morale": score += 2 * value; break;
                    case "grudge": score -= 2 * value; break;
                    case "standing": score += 2 * value; break;
                }
            }
            return score;
        }

        private void DismissEvidenceIfNeeded()
        {
            int weight = _gm.CaseWeight;
            if (weight <= 7) return;
            string dismissId = null;
            int bestW = -1;
            bool friendlyPillar = AnyFriendlyPillar();
            List<CaseEvidence> file = Player.caseFile;
            if (file == null) return;
            for (int i = 0; i < file.Count; i++)
            {
                CaseEvidence e = file[i];
                if (e == null) continue;
                // ev_06 (bribe receipts) re-files every rollover while a pillar is friendly: leave it in.
                if (friendlyPillar && e.id == "ev_06") continue;
                if (e.weight > bestW) { bestW = e.weight; dismissId = e.id; }
            }
            if (dismissId == null && friendlyPillar)
            {
                // Only ev_06 left; weight <= 2 then, fine.
                return;
            }
            if (dismissId == null) return;
            int cost = CaseFileRules.DismissCost(_gm.State, _cfg, _cat);
            bool urgent = weight >= 11;
            int cleanAvailable = Player.cleanCash + _gm.BankBalance;
            if (cleanAvailable < cost) { if (urgent) NoteBlocker("clean $" + cleanAvailable + " < dismissal $" + cost); return; }
            if (!urgent && cleanAvailable < cost + 100) { NoteBlocker("clean reserve for evidence dismissal"); return; }
            EnsureClean(cost + 100);
            CoreResult r = _gm.TryDismissEvidence(dismissId);
            if (r.success) Timeline("dismissed evidence " + dismissId + " ($" + cost + " clean, weight " + weight + " -> " + _gm.CaseWeight + ")");
        }

        private bool AnyFriendlyPillar()
        {
            for (int ci = 0; ci < _gm.State.cities.Count; ci++)
            {
                CityState c = _gm.State.cities[ci];
                if (c == null || c.pillars == null) continue;
                for (int p = 0; p < c.pillars.Count; p++)
                {
                    if (c.pillars[p] != null && c.pillars[p].favor >= _cfg.pillarFavorThreshold) return true;
                }
            }
            return false;
        }

        // ================================================================== sit-downs

        private void AdvanceSitDown()
        {
            SitDownState sit = _gm.SitDown;
            if (sit != null && sit.active)
            {
                string move = sit.round <= 1 ? SitDownMoves.RevealLeverage : SitDownMoves.DemandTribute;
                CoreResult r = _gm.TrySitDownMove(move);
                if (r.success && !_gm.SitDown.active)
                {
                    _ms.SitDownsDone++;
                    if (sit.lastOutcome == "tribute") _ms.TributeSitDowns++;
                    Timeline("sit-down with " + sit.nemesisId + " ended: " + sit.lastOutcome);
                }
                return;
            }
            // Start a sit-down with a harmless-traited nemesis when nobody is bound by a truce (tribute = $250 + truce).
            List<NemesisState> nemeses = Player.nemeses;
            if (nemeses == null || nemeses.Count == 0) return;
            for (int i = 0; i < nemeses.Count; i++)
            {
                NemesisState n = nemeses[i];
                if (n == null || !n.active || n.defeated || NemesisRules.InTruce(n, Tick) || NemesisRules.InTributeCooldown(n, Tick)) continue;
                if (n.traitId != NemesisTraits.GrudgeKeeper && n.traitId != NemesisTraits.ColdBlooded) continue;
                if (_gm.TryBeginSitDown(n.id).success)
                {
                    if (_ms.FirstSitDownTick < 0) _ms.FirstSitDownTick = Tick;
                    Timeline("sit-down began with " + n.id + " (" + n.displayName + ")");
                    break;
                }
            }
        }

        // ================================================================== strikes

        private void TryStrikes()
        {
            List<NemesisState> nemeses = Player.nemeses;
            if (nemeses == null || nemeses.Count == 0) return;
            string[] priority = { NemesisTraits.Skimmer, NemesisTraits.Snitch, NemesisTraits.CoupPlotter, NemesisTraits.Kingmaker };
            for (int p = 0; p < priority.Length; p++)
            {
                NemesisState target = null;
                for (int i = 0; i < nemeses.Count; i++)
                {
                    NemesisState n = nemeses[i];
                    if (n != null && n.active && !n.defeated && n.traitId == priority[p]) { target = n; break; }
                }
                if (target == null) continue;
                if (NemesisRules.InTruce(target, Tick)) return;
                CityState city = _gm.State.FindCity(target.cityId);
                if (city != null && city.heat >= 45) return;
                int cost = _cfg.nemesisStrikeDirtyCost;
                bool spare = Player.dirtyCash >= cost + 100;
                bool desperate = priority[p] == NemesisTraits.Skimmer || priority[p] == NemesisTraits.Snitch;
                if (!spare && !(desperate && Player.dirtyCash >= cost + 30)) return;
                int before = Player.dirtyCash;
                CoreResult r = _gm.TryStrikeNemesis(target.id);
                if (!r.success) { NoteBlocker("strike " + target.id + ": " + r.error); return; }
                if (target.defeated)
                {
                    _ms.StrikesWon++;
                    Timeline("defeated nemesis " + target.id + " (" + target.displayName + ")");
                }
                else
                {
                    Timeline("strike on " + target.id + " failed (-$" + (before - Player.dirtyCash) + ", grudge " + target.grudge + ")");
                }
                return; // one attempt per call
            }
        }

        // ================================================================== night sales

        private string BaseProductId()
        {
            ProductData best = null;
            for (int i = 0; i < _cat.products.Count; i++)
            {
                ProductData p = _cat.products[i];
                if (p == null || p.harvestQuality) continue;
                if (best == null) best = p;
            }
            return best != null ? best.id : "";
        }

        private void SellNight()
        {
            int budget = _opt.SalesPerDay;
            int sold = 0;
            CityState cur = _gm.State.FindCity(Player.currentCityId);
            if (cur == null) return;

            // Undercover buyer active in the current city: suppress with a wiretap when clean allows.
            if (UndercoverRules.IsActive(cur, Tick) && !WiretapRules.IsActive(cur, Tick) && _lastWiretapDay != Day)
            {
                _lastWiretapDay = Day;
                if (CleanSpendable() >= _cfg.wiretapCost + 100)
                {
                    EnsureClean(_cfg.wiretapCost + 100 + QuotaReserve());
                    if (_gm.TryPlaceWiretap(cur.cityId).success) Timeline("wiretap placed in " + cur.cityId + " (undercover buyer active)");
                }
            }

            if (_gm.CollectCrate(cur.cityId) > 0) { }
            BottleStock unit;
            while (sold < budget && _gm.BottleCount > 0)
            {
                if (!_gm.TryTakeBottle(out unit).success) break;
                SaleResult r = _gm.Sell(unit.ToMixedBatch());
                if (!r.success) { NoteBlocker("sell unit: " + r.error); break; }
                _ms.Sales++;
                sold++;
            }
            string baseProduct = BaseProductId();
            if (string.IsNullOrEmpty(baseProduct)) return;
            ProductData baseDef = _cat.FindProduct(baseProduct);
            int maxIng = baseDef != null && baseDef.maxIngredients > 0 ? baseDef.maxIngredients : 0;
            while (sold < budget)
            {
                CoreResult add;
                List<string> ingredients = MixIngredientsNow(baseProduct, maxIng);
                if (ingredients != null && ingredients.Count > 0)
                {
                    add = _gm.AddBottle(new MixedBatch(baseProduct, ingredients, _opt.MixQuality));
                }
                else
                {
                    add = _gm.AddBottle(baseProduct, _opt.MixQuality);
                }
                if (!add.success) { NoteBlocker("add bottle: " + add.error); break; }
                if (!_gm.TryTakeBottle(out unit).success) break;
                SaleResult r = _gm.Sell(unit.ToMixedBatch());
                if (!r.success) { NoteBlocker("sell base: " + r.error); break; }
                _ms.Sales++;
                sold++;
            }
        }

        private List<string> MixIngredientsNow(string productId, int maxIngredients)
        {
            if (!_opt.MixIngredients || maxIngredients <= 0) return null;
            if (!_mixedThisCall)
            {
                _mixedThisCall = true;
                if (CleanSpendable() < 80) return null;
                // Only when the next planned site is not within easy reach (don't divert dirty from site saving).
                int price = NextSiteAskPrice();
                if (price > 0 && Player.dirtyCash + 60 >= price) return null;
            }
            float phase = _cfg.nightPhaseMultiplier;
            List<KeyValuePair<double, string>> candidates = new List<KeyValuePair<double, string>>();
            for (int i = 0; i < _cat.ingredients.Count; i++)
            {
                IngredientData ing = _cat.ingredients[i];
                if (ing == null || ing.valueAdd <= 0) continue;
                int cost = _gm.IngredientCost(ing.id);
                double gain = (double)ing.valueAdd * _opt.MixQuality * phase - cost;
                if (gain > 0.5) candidates.Add(new KeyValuePair<double, string>(gain, ing.id));
            }
            if (candidates.Count == 0) return null;
            candidates.Sort(delegate (KeyValuePair<double, string> a, KeyValuePair<double, string> b)
            {
                int g = b.Key.CompareTo(a.Key);
                if (g != 0) return g;
                return string.CompareOrdinal(a.Value, b.Value);
            });
            List<string> picked = new List<string>();
            for (int i = 0; i < candidates.Count && picked.Count < maxIngredients; i++)
            {
                string id = candidates[i].Value;
                int cost = _gm.IngredientCost(id);
                if (Player.dirtyCash + Player.cleanCash + _gm.BankBalance < cost) continue;
                if (_gm.TryBuyIngredient(id, 1).success) picked.Add(id);
            }
            return picked;
        }

        private int NextSiteAskPrice()
        {
            string siteId = NextSiteToBuy(out CityPlan plan, out bool levelBlocked);
            if (siteId == null) return 0;
            return AskPrice(_cat.FindSite(siteId));
        }

        private string NextSiteToBuy(out CityPlan targetPlan, out bool levelBlocked)
        {
            targetPlan = null;
            levelBlocked = false;
            int level = Player.level;
            // 1. Repair pass: any plan already started (at least one site owned) and incomplete, unlocked.
            for (int i = 0; i < _plans.Count; i++)
            {
                CityPlan plan = _plans[i];
                if (plan.City.unlockLevel > level) { if (i == FirstIncompleteIndex() || IsStarted(plan)) levelBlocked = true; continue; }
                if (PlanComplete(plan)) continue;
                bool started = IsStarted(plan);
                if (!started) continue;
                string next = NextMissingInPlan(plan);
                if (next != null) { targetPlan = plan; return next; }
            }
            // 2. Forward: the first incomplete plan in ladder order (only if unlocked).
            for (int i = 0; i < _plans.Count; i++)
            {
                CityPlan plan = _plans[i];
                if (PlanComplete(plan)) continue;
                if (plan.City.unlockLevel > level)
                {
                    levelBlocked = true;
                    string unlockBlocker = "level " + level + " < " + plan.City.unlockLevel + " for " + plan.City.id;
                    NoteBlocker(unlockBlocker);
                    return null;
                }
                targetPlan = plan;
                return NextMissingInPlan(plan);
            }
            return null;
        }

        private int FirstIncompleteIndex()
        {
            for (int i = 0; i < _plans.Count; i++)
            {
                if (!PlanComplete(_plans[i])) return i;
            }
            return -1;
        }

        private bool IsStarted(CityPlan plan)
        {
            CityState cs = _gm.State.FindCity(plan.City.id);
            if (cs == null || cs.businesses == null) return false;
            for (int i = 0; i < plan.Order.Count; i++)
            {
                if (IsOwned(cs, plan.Order[i])) return true;
            }
            return false;
        }

        private string NextMissingInPlan(CityPlan plan)
        {
            CityState cs = _gm.State.FindCity(plan.City.id);
            if (cs == null) return null;
            for (int i = 0; i < plan.Order.Count; i++)
            {
                if (!IsOwned(cs, plan.Order[i])) return plan.Order[i];
            }
            return null;
        }

        private void SellHeldUnits()
        {
            BottleStock unit;
            while (_gm.BottleCount > 0)
            {
                if (!_gm.TryTakeBottle(out unit).success) break;
                if (!_gm.Sell(unit.ToMixedBatch()).success) break;
            }
        }

        // ================================================================== site buying

        private void BuyNextSites()
        {
            CityPlan plan;
            bool levelBlocked;
            string siteId = NextSiteToBuy(out plan, out levelBlocked);
            if (siteId == null)
            {
                if (levelBlocked) { /* blocker already noted */ }
                else if (AllPlansComplete()) NoteBlocker("ladder plans complete");
                return;
            }
            BusinessSiteData site = _cat.FindSite(siteId);
            int price = AskPrice(site);
            if (Player.dirtyCash < price) EnsureDirty(price);
            if (Player.dirtyCash < price)
            {
                // If a rival holds the site the ask price is the same; blocked purely on dirty cash.
                NoteBlocker("dirty $" + Player.dirtyCash + " < $" + price + " for " + siteId);
                return;
            }
            long progressBefore = _lastProgressTick;
            CoreResult r = _gm.TryBuyBusiness(siteId);
            if (!r.success) { NoteBlocker("buy " + siteId + ": " + r.error); return; }
            _lastProgressTick = Tick;
            _ms.Takeovers++;
            if (!_everBought.Add(siteId)) _ms.Rebuys++;
            if (_ms.FirstSiteTick < 0)
            {
                _ms.FirstSiteTick = Tick;
                Timeline("first site " + siteId + " ($" + price + " dirty)");
            }
            if (progressBefore >= 0) Timeline("bought " + siteId + " for $" + price + " dirty (owned " + PlannedSitesOwned(plan) + "/" + plan.Needed + " in " + plan.City.id + ")");
        }

        private bool AllPlansComplete()
        {
            for (int i = 0; i < _plans.Count; i++) if (!PlanComplete(_plans[i])) return false;
            return true;
        }

        private void EnsureDirty(int need)
        {
            if (Player.dirtyCash >= need) return;
            for (int guard = 0; guard < 64 && Player.dirtyCash < need; guard++)
            {
                int shortfall = need - Player.dirtyCash;
                string bestSite = null;
                int bestStock = int.MaxValue;
                bool foundAdequate = false;
                string largestSite = null;
                int largestStock = 0;
                for (int ci = 0; ci < _gm.State.cities.Count; ci++)
                {
                    CityState c = _gm.State.cities[ci];
                    if (c == null || c.businesses == null) continue;
                    for (int bi = 0; bi < c.businesses.Count; bi++)
                    {
                        BusinessState b = c.businesses[bi];
                        if (b == null || b.owner != OwnerIds.Player || b.stockpile <= 0) continue;
                        if (b.stockpile > largestStock) { largestStock = b.stockpile; largestSite = b.siteId; }
                        if (b.stockpile >= shortfall && b.stockpile < bestStock) { bestStock = b.stockpile; bestSite = b.siteId; foundAdequate = true; }
                    }
                }
                string pick = foundAdequate ? bestSite : largestSite;
                if (pick == null) return;
                int got = _gm.CollectSite(pick);
                if (got <= 0) return;
            }
        }

        private bool AllPlansCompleteNoBlocker()
        {
            return AllPlansComplete();
        }

        // ================================================================== daily admin (hour 0)

        private void Admin()
        {
            _lastAdminDay = Day;
            TravelToTargetCity();
            ManageCrew();
            ManageLieutenants();
            ManageShells();
            ManageBribes();
            ManageConvoys();
            ManageBank();
        }

        // ---------------------------------------------------------------- bank (Wave F)

        /// <summary>Clean cash kept liquid for the next payroll and any standing tribute quota; everything above is banked.</summary>
        private int BankReserve()
        {
            int reserve = 500;
            int wages = (int)Math.Ceiling(DailyWages());
            if (2 * wages + 100 > reserve) reserve = 2 * wages + 100;
            return reserve + QuotaReserve();
        }

        /// <summary>Deposits clean cash above the reserve once per day (Admin, hour 0).</summary>
        private void ManageBank()
        {
            int reserve = BankReserve();
            int surplus = Player.cleanCash - reserve;
            if (surplus < 100) return;
            if (_gm.TryBankDeposit(surplus).success) Timeline("banked $" + surplus + " clean (bank $" + _gm.BankBalance + ", interest $" + _gm.BankInterestPerDay + "/day)");
        }

        /// <summary>Withdraws from the bank when a clean-cash purchase needs more than the wallet holds.</summary>
        private void EnsureClean(int need)
        {
            if (Player.cleanCash >= need) return;
            int shortfall = need - Player.cleanCash;
            if (shortfall <= 0 || _gm.BankBalance <= 0) return;
            int take = Math.Min(_gm.BankBalance, shortfall);
            if (take > 0) _gm.TryBankWithdraw(take);
        }

        private void TravelToTargetCity()
        {
            if (_gm.IsJailed) { NoteBlocker("jailed until tick " + _gm.JailUntilTick); return; }
            CityPlan target = null;
            int level = Player.level;
            for (int i = 0; i < _plans.Count; i++)
            {
                if (PlanComplete(_plans[i])) continue;
                target = _plans[i];
                break;
            }
            if (target == null) return;
            if (target.City.unlockLevel > level) return;
            if (Player.currentCityId == target.City.id) return;
            CoreResult r = _gm.Travel(target.City.id);
            if (r.success) Timeline("traveled to " + target.City.id);
            else NoteBlocker("travel " + target.City.id + ": " + r.error);
        }

        private double DailyCleanCapacity()
        {
            return LaunderRules.DailyCapacity(_gm.State, _cat, _cfg) + ShellRules.TotalDailyCapacity(_gm.State, _cfg);
        }

        private double DailyWages()
        {
            return _gm.CrewWagesDue() + _gm.LieutenantWagesDue();
        }

        private double DailyTributeCost()
        {
            if (RunOutcomes.IsOver(Player.runOutcome)) return 0.0;
            return _gm.TributeQuota() / 7.0;
        }

        private int QuotaReserve()
        {
            if (RunOutcomes.IsOver(Player.runOutcome)) return 0;
            return _gm.TributeQuota();
        }

        private int CleanSpendable()
        {
            return Player.cleanCash + _gm.BankBalance - QuotaReserve();
        }

        private bool CanAffordNewWage(int wage)
        {
            double headroom = DailyCleanCapacity() - DailyWages() - DailyTributeCost();
            if (headroom >= wage) return true;
            return CleanSpendable() >= 260;
        }

        // ---------------------------------------------------------------- crew

        private int ExpectedNightUnitPrice(UnderlinkData def)
        {
            if (def == null || string.IsNullOrEmpty(def.productionProductId)) return 0;
            ProductData p = _cat.FindProduct(def.productionProductId);
            if (p == null) return 0;
            float q = CrewRules.ProductionQuality(def, _cat, _cfg);
            return MixCalculator.RoundPrice(MixCalculator.ComputeRawPrice(p.baseValue, 0, q, _cfg.nightPhaseMultiplier));
        }

        private void ManageCrew()
        {
            List<UnderlinkData> producers = new List<UnderlinkData>();
            for (int i = 0; i < _cat.underlinks.Count; i++)
            {
                UnderlinkData u = _cat.underlinks[i];
                if (u != null && u.bottlesPerDay > 0 && !string.IsNullOrEmpty(u.productionProductId)) producers.Add(u);
            }
            producers.Sort(delegate (UnderlinkData a, UnderlinkData b)
            {
                // Prefer producers whose front gate is scarce in the catalog (Rosa/Darlene are
                // Ashford-only) so a producer with only one possible city is not crowded out.
                int ga = PlannedGateCityCount(a);
                int gb = PlannedGateCityCount(b);
                if (ga != gb) return ga.CompareTo(gb);
                int pa = ExpectedNightUnitPrice(a);
                int pb = ExpectedNightUnitPrice(b);
                if (pa != pb) return pb.CompareTo(pa);
                return string.CompareOrdinal(a.id, b.id);
            });
            for (int i = 0; i < producers.Count; i++)
            {
                UnderlinkData def = producers[i];
                if (FindHired(def.id) != null) continue;
                string cityId = AssignmentCityFor(def);
                if (cityId == null) continue;
                int wage = CrewRules.ResolveStartingWage(def, _cfg);
                if (!CanAffordNewWage(wage)) { NoteBlocker("wage $" + wage + "/day for " + def.displayName + " not in clean headroom"); continue; }
                if (!_gm.TryRecruitWorker(def.id).success) continue;
                CoreResult assign = _gm.TryAssignUnderling(def.id, cityId);
                if (!assign.success)
                {
                    Timeline("recruited " + def.id + " but assign failed: " + assign.error);
                    continue;
                }
                Timeline("recruited " + def.id + " (" + def.displayName + ") -> " + cityId + " (wage $" + wage + "/day, ~$" + ExpectedNightUnitPrice(def) + "/unit night)");
            }
        }

        private int PlannedGateCityCount(UnderlinkData def)
        {
            int count = 0;
            for (int ci = 0; ci < _cat.cities.Count; ci++)
            {
                CityData cd = _cat.cities[ci];
                if (cd == null || cd.businessSites == null) continue;
                bool gate = false;
                for (int i = 0; i < cd.businessSites.Count; i++)
                {
                    BusinessSiteData site = _cat.FindSite(cd.businessSites[i]);
                    if (site == null) continue;
                    if (string.IsNullOrEmpty(def.productionSiteKind))
                    {
                        BusinessData b = _cat.FindBusinessByKind(site.kind);
                        if (b != null && b.launderPerDay > 0) { gate = true; break; }
                    }
                    else if (site.kind == def.productionSiteKind) { gate = true; break; }
                }
                if (gate) count++;
            }
            return count;
        }

        private UnderlingAssignment FindHired(string underlingId)
        {
            List<UnderlingAssignment> list = Player.underlings;
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].underlingId == underlingId) return list[i];
            }
            return null;
        }

        private bool CityHasUnderling(CityState city)
        {
            List<UnderlingAssignment> list = Player.underlings;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                UnderlingAssignment a = list[i];
                if (a != null && a.cityId == city.cityId) return true;
            }
            return false;
        }

        private string AssignmentCityFor(UnderlinkData def)
        {
            int count = EmpireRules.LadderCityCount(_cat);
            for (int rank = 0; rank < count; rank++)
            {
                CityData cd = EmpireRules.LadderCity(_cat, rank);
                if (cd == null || cd.unlockLevel > Player.level) continue;
                CityState city = _gm.State.FindCity(cd.id);
                if (city == null || CityHasUnderling(city)) continue;
                if (string.IsNullOrEmpty(def.productionSiteKind))
                {
                    // Laundering front gate (Darlene): any owned site whose business launders.
                    if (CityOwnsLaunderingFront(city)) return city.cityId;
                }
                else
                {
                    if (CityOwnsKind(city, def.productionSiteKind)) return city.cityId;
                }
            }
            return null;
        }

        private bool CityOwnsLaunderingFront(CityState city)
        {
            if (city == null || city.businesses == null) return false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessData def = _cat.FindBusinessByKind(b.kind);
                if (def != null && def.launderPerDay > 0) return true;
            }
            return false;
        }

        private bool CityOwnsKind(CityState city, string kind)
        {
            if (city == null || city.businesses == null) return false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.owner == OwnerIds.Player && b.kind == kind) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- lieutenants

        private void ManageLieutenants()
        {
            List<LieutenantState> lieutenants = Player.lieutenants;
            if (lieutenants == null || lieutenants.Count == 0) return;
            if (_gm.ActiveLieutenantCount() >= _cfg.lieutenantMaxActive) return;
            string[] archetypes = { LieutenantArchetypes.Bookkeeper, LieutenantArchetypes.Connector, LieutenantArchetypes.Chemist, LieutenantArchetypes.Enforcer, LieutenantArchetypes.Muscle, LieutenantArchetypes.Driver };
            for (int a = 0; a < archetypes.Length; a++)
            {
                string archetype = archetypes[a];
                bool alreadyActive = false;
                for (int i = 0; i < lieutenants.Count; i++)
                {
                    LieutenantState lt = lieutenants[i];
                    if (lt != null && lt.status == LieutenantStatuses.Active && lt.archetypeId == archetype) { alreadyActive = true; break; }
                }
                if (alreadyActive) continue;
                LieutenantState candidate = null;
                for (int i = 0; i < lieutenants.Count; i++)
                {
                    LieutenantState lt = lieutenants[i];
                    if (lt == null || lt.archetypeId != archetype) continue;
                    if (lt.status == LieutenantStatuses.Betrayed) continue;
                    if (lt.status == LieutenantStatuses.Active) continue;
                    candidate = lt;
                    break;
                }
                if (candidate == null) continue;
                int wage = candidate.wagePerDay > 0 ? candidate.wagePerDay : LieutenantRules.WageFor(archetype, _cfg);
                if (!CanAffordNewWage(wage)) { NoteBlocker("lieutenant wage $" + wage + "/day (" + archetype + ") not in clean headroom"); return; }
                string cityId = LieutenantCityFor(archetype);
                if (cityId == null) continue;
                CoreResult r = _gm.TryHireLieutenant(candidate.id, cityId);
                if (!r.success) { NoteBlocker("hire " + candidate.id + ": " + r.error); return; }
                if (_ms.FirstLieutenantTick < 0) _ms.FirstLieutenantTick = Tick;
                Timeline("hired lieutenant " + candidate.id + " (" + archetype + ", wage $" + wage + "/day) -> " + cityId);
                return; // one hire per admin
            }
        }

        private string LieutenantCityFor(string archetype)
        {
            string current = Player.currentCityId;
            if (archetype == LieutenantArchetypes.Enforcer || archetype == LieutenantArchetypes.Muscle)
            {
                string bestCity = null;
                int bestCount = -1;
                for (int ci = 0; ci < _gm.State.cities.Count; ci++)
                {
                    CityState c = _gm.State.cities[ci];
                    if (c == null || c.businesses == null) continue;
                    int owned = 0;
                    for (int bi = 0; bi < c.businesses.Count; bi++) if (c.businesses[bi] != null && c.businesses[bi].owner == OwnerIds.Player) owned++;
                    if (owned > bestCount) { bestCount = owned; bestCity = c.cityId; }
                }
                return bestCity ?? current;
            }
            return current;
        }

        // ---------------------------------------------------------------- shells

        private void ManageShells()
        {
            string[] tiers = { ShellTiers.CornerStore, ShellTiers.HoldingCo, ShellTiers.Trust, ShellTiers.Foundation };
            bool[] formed = { _shellFormedCorner, _shellFormedHolding, _shellFormedTrust, _shellFormedFoundation };
            for (int i = 0; i < tiers.Length; i++)
            {
                if (formed[i]) continue;
                int cost = ShellRules.SetupCost(tiers[i], _cfg);
                if (CleanSpendable() < cost + 150) { NoteBlocker("clean $" + Player.cleanCash + " < $" + cost + " + reserve for shell " + tiers[i]); return; }
                EnsureClean(cost + 150);
                string cityId = Player.currentCityId;
                CoreResult r = _gm.TryFormShell(cityId, tiers[i]);
                if (!r.success) { NoteBlocker("shell " + tiers[i] + ": " + r.error); return; }
                if (i == 0) _shellFormedCorner = true;
                else if (i == 1) _shellFormedHolding = true;
                else if (i == 2) _shellFormedTrust = true;
                else _shellFormedFoundation = true;
                _ms.ShellsFormed++;
                if (_ms.FirstShellTick < 0)
                {
                    _ms.FirstShellTick = Tick;
                    Timeline("first shell " + tiers[i] + " formed in " + cityId + " ($" + cost + " clean, +" + ShellRules.DailyCapacity(tiers[i], _cfg) + "/day)");
                }
                else Timeline("formed shell " + tiers[i] + " in " + cityId + " ($" + cost + " clean)");
                return;
            }
        }

        // ---------------------------------------------------------------- civic bribes

        private void ManageBribes()
        {
            if (_lastBribeDay == Day) return;
            if (Player.dirtyCash < 100 + 250) return;
            string current = Player.currentCityId;
            // 1. judge in the current city (cheaper evidence dismissal), 2. sheriff in the hottest owned city, 3. mayor in the richest city.
            string targetCity = current;
            string pillar = null;
            if (PillarFavor(current, PillarIds.Judge) < _cfg.pillarFavorThreshold) { pillar = PillarIds.Judge; }
            else
            {
                string hottest = HottestOwnedCity();
                if (hottest != null && HottestHeat(hottest) >= 25 && PillarFavor(hottest, PillarIds.Sheriff) < _cfg.pillarFavorThreshold)
                {
                    targetCity = hottest; pillar = PillarIds.Sheriff;
                }
                else
                {
                    string richest = RichestOwnedCity();
                    if (richest != null && PillarFavor(richest, PillarIds.Mayor) < _cfg.pillarFavorThreshold) { targetCity = richest; pillar = PillarIds.Mayor; }
                }
            }
            if (pillar == null) return;
            CoreResult r = _gm.TryBribePillar(targetCity, pillar);
            if (r.success)
            {
                _lastBribeDay = Day;
                _ms.Bribes++;
                PillarState p = _gm.GetPillar(targetCity, pillar);
                Timeline("bribed " + pillar + " in " + targetCity + " -> favor " + (p != null ? p.favor : -1) + " ($100 dirty)");
            }
        }

        private int PillarFavor(string cityId, string pillarId)
        {
            PillarState p = _gm.GetPillar(cityId, pillarId);
            return p != null ? p.favor : 0;
        }

        private string HottestOwnedCity()
        {
            string best = null;
            int bestHeat = -1;
            for (int i = 0; i < _gm.State.cities.Count; i++)
            {
                CityState c = _gm.State.cities[i];
                if (c == null || !LawRules.PlayerOwnsAnySite(c)) continue;
                if (c.heat > bestHeat) { bestHeat = c.heat; best = c.cityId; }
            }
            return best;
        }

        private int HottestHeat(string cityId)
        {
            CityState c = _gm.State.FindCity(cityId);
            return c != null ? c.heat : 0;
        }

        private string RichestOwnedCity()
        {
            string best = null;
            long bestIncome = -1;
            for (int i = 0; i < _gm.State.cities.Count; i++)
            {
                CityState c = _gm.State.cities[i];
                if (c == null || c.businesses == null) continue;
                long income = 0;
                bool any = false;
                for (int b = 0; b < c.businesses.Count; b++)
                {
                    BusinessState bs = c.businesses[b];
                    if (bs == null || bs.owner != OwnerIds.Player) continue;
                    BusinessSiteData site = _cat.FindSite(bs.siteId);
                    if (site != null && site.incomePerTick > 0) { income += site.incomePerTick; any = true; }
                }
                if (any && income > bestIncome) { bestIncome = income; best = c.cityId; }
            }
            return best;
        }

        // ---------------------------------------------------------------- convoys

        private void ManageConvoys()
        {
            if (_lastConvoyDay == Day) return;
            string current = Player.currentCityId;
            for (int ci = 0; ci < _gm.State.cities.Count; ci++)
            {
                CityState c = _gm.State.cities[ci];
                if (c == null || c.cityId == current || c.crate == null) continue;
                // Collect the products in this city's crate and ship each to the current city.
                List<string> products = new List<string>();
                for (int i = 0; i < c.crate.Count; i++)
                {
                    BottleStock stack = c.crate[i];
                    if (stack != null && stack.count > 0 && !products.Contains(stack.productId)) products.Add(stack.productId);
                }
                for (int p = 0; p < products.Count; p++)
                {
                    string productId = products[p];
                    int units = ConvoyRules.UnitsOf(c.crate, productId);
                    if (units < 4) continue;
                    int before = units;
                    CoreResult r = _gm.TryDispatchConvoy(c.cityId, current, productId, units);
                    if (!r.success) continue;
                    _ms.ConvoysDispatched++;
                    if (_ms.FirstConvoyTick < 0) _ms.FirstConvoyTick = Tick;
                    Timeline("convoy " + (before) + " x " + productId + " " + c.cityId + " -> " + current);
                    _lastConvoyDay = Day;
                    return;
                }
            }
            _lastConvoyDay = Day;
        }

        // ---------------------------------------------------------------- labs

        private void TryUpgradeLabs()
        {
            for (int ci = 0; ci < _gm.State.cities.Count; ci++)
            {
                CityState c = _gm.State.cities[ci];
                if (c == null || c.businesses == null) continue;
                for (int bi = 0; bi < c.businesses.Count; bi++)
                {
                    BusinessState b = c.businesses[bi];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessData def = _cat.FindBusinessByKind(b.kind);
                    if (def == null || !def.hasLab) continue;
                    if (b.labLevel >= 1) continue; // L1 is the only useful level for the current producers (quality cap 1.2)
                    int cost = LabRules.UpgradeCost(b.labLevel, _cfg);
                    if (cost < 0) continue;
                    if (Player.dirtyCash < cost + 300) continue;
                    CoreResult r = _gm.TryUpgradeLab(b.siteId);
                    if (r.success) { _ms.LabUpgrades++; Timeline("lab upgraded: " + b.siteId + " -> level " + b.labLevel + " ($" + cost + " dirty)"); }
                    return;
                }
            }
        }

        // ================================================================== progress / stuck tracking

        private void TrackProgress()
        {
            if (Player.level != _lastLevel)
            {
                _lastLevel = Player.level;
                _lastLadderTick = Tick;
            }
            for (int i = 0; i < _gm.State.cities.Count; i++)
            {
                CityState c = _gm.State.cities[i];
                if (c != null && _ms.CityCapturedTick.ContainsKey(c.cityId) && _ms.CityCapturedTick[c.cityId] == Tick) _lastLadderTick = Tick;
            }
            if (!_stallRecorded && Tick - _lastLadderTick >= 7L * 24L)
            {
                _stallRecorded = true;
                _firstStallTick = _lastLadderTick + 7L * 24L;
                _firstStallReason = _lastBlocker.Length > 0 ? _lastBlocker : "no new city or level for 7 days";
                Timeline("STALLED 7 days at level " + Player.level + " (no new city / level-up since tick " + _lastLadderTick + "): " + _firstStallReason);
            }
            // Any of: site bought, city captured, crew/lieutenant/shell added, or an asset bought -> progress.
            int sites = OwnedSiteCount();
            if (sites > _lastProgressSites || _gm.Shells.Count > _lastProgressShells || _gm.ActiveLieutenantCount() > _lastProgressLieutenants
                || (Player.underlings != null && Player.underlings.Count > _lastProgressCrew) || _gm.State.cities != null && OwnedCities() > _lastProgressCities)
            {
                _lastProgressTick = Tick;
                _lastProgressSites = sites;
                _lastProgressShells = _gm.Shells.Count;
                _lastProgressLieutenants = _gm.ActiveLieutenantCount();
                _lastProgressCrew = Player.underlings != null ? Player.underlings.Count : 0;
                _lastProgressCities = OwnedCities();
            }
        }

        private int _lastProgressSites;
        private int _lastProgressShells;
        private int _lastProgressLieutenants;
        private int _lastProgressCrew;
        private int _lastProgressCities;

        private void CheckStuck()
        {
            if (_firstStuckTick >= 0) return;
            if (Player.runOutcome == RunOutcomes.Lost) return;
            if (RunOutcomes.IsEnding(Player.runOutcome ?? "")) return;
            long staleTicks = Tick - _lastProgressTick;
            if (staleTicks < 7L * 24L) return;
            _firstStuckTick = _lastProgressTick + 7L * 24L;
            _firstStuckReason = _lastBlocker.Length > 0 ? _lastBlocker : "no progress recorded";
            Timeline("STUCK for 7 days (since tick " + _lastProgressTick + "): " + _firstStuckReason);
        }

        public int OwnedSiteCount()
        {
            int owned = 0;
            for (int ci = 0; ci < _gm.State.cities.Count; ci++)
            {
                CityState c = _gm.State.cities[ci];
                if (c == null || c.businesses == null) continue;
                for (int bi = 0; bi < c.businesses.Count; bi++)
                {
                    if (c.businesses[bi] != null && c.businesses[bi].owner == OwnerIds.Player) owned++;
                }
            }
            return owned;
        }

        public int OwnedCities()
        {
            return TributeRules.OwnedCityCount(_gm.State);
        }

        public int MaxHeat()
        {
            int max = 0;
            for (int i = 0; i < _gm.State.cities.Count; i++)
            {
                CityState c = _gm.State.cities[i];
                if (c != null && c.heat > max) max = c.heat;
            }
            return max;
        }

        public int MaxAuditHeat()
        {
            int max = 0;
            for (int i = 0; i < _gm.State.cities.Count; i++)
            {
                CityState c = _gm.State.cities[i];
                if (c != null && c.auditHeat > max) max = c.auditHeat;
            }
            return max;
        }

        public DayRow Sample()
        {
            DayRow row = new DayRow();
            row.Day = Day;
            row.Tick = Tick;
            row.Clean = Player.cleanCash;
            row.Dirty = Player.dirtyCash;
            row.Sites = OwnedSiteCount();
            row.Cities = OwnedCities();
            row.Level = Player.level;
            row.Xp = Player.xp;
            row.Respect = Player.respect;
            row.MaxHeat = MaxHeat();
            row.LaunderedCumulative = (int)Math.Min(int.MaxValue, Player.totalLaundered);
            row.Bank = _gm.BankBalance;
            row.Blocker = _lastBlocker;
            return row;
        }
    }
}
