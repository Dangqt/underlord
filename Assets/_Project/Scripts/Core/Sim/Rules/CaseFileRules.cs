using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// RICO case file (L9). Pure, engine-free, deterministic.
    ///
    /// PlayerProgress.caseFile holds CaseEvidence { id, weight, tickAcquired } entries. The 10
    /// evidence nodes are ev_01..ev_10 with weights from BalanceConfig.evidenceWeights (default
    /// { 3, 2, 2, 3, 2, 2, 2, 2, 1, 1 } — total 20; index 0 = ev_01). WeightOf / EvidenceId helpers.
    ///
    /// Sources wired in Core (each call adds at most one node; AddEvidence de-dupes by id —
    /// a node already in the case is ignored and returns false):
    ///   ev_01  wiretap transcript          a wiretap expires (CaseFileRules.RolloverSources)
    ///   ev_02  undercover buyer            a sale flips to an undercover buyer (UndercoverRules)
    ///   ev_03  convoy manifest             an intercepted convoy (ConvoyRules)
    ///   ev_04  informant statement         a snitch nemesis leaks (NemesisRules)
    ///   ev_05  shell ledger                a shell company is audited (ShellRules)
    ///   ev_06  bribe receipts               a friendly civic pillar's receipts (RolloverSources)
    ///   ev_07  RICO seizure record         a rico_task_force seizure (LawTierRules)
    ///   ev_08  coup witness statement      a nemesis coup (NemesisRules)
    ///   ev_09  sit-down witness            a sit-down breakdown (SitDownRules)
    ///   ev_10  booking sheet               a jail booking (LawRules.ProcessRollover)
    ///
    /// AddEvidence(state, cfg, id, tick) adds the node with its configured weight, logs an
    /// EvidenceFiled event ("Evidence filed: ev_XX (weight W) - label.") and returns true.
    /// AddNextUnfiled finds the lowest-index node not currently in the case (for sources that do
    /// not own a dedicated node). TotalWeight(state) sums the weights in the case file.
    /// GameManager.TryDismissEvidence(evId) pays the dismissal cost (clean cash) and removes the
    /// node (EvidenceDismissed event); CaseFileRules.DismissCost(state, cfg, catalog) is
    /// evidenceDismissCostClean, or evidenceDismissCostJudgeFriendly while any city has a friendly
    /// judge pillar (favor >= pillarFavorThreshold).
    /// </summary>
    public static class CaseFileRules
    {
        public const int NodeCount = 10;

        private static readonly string[] Labels =
        {
            "wiretap transcript", "undercover buyer", "convoy manifest", "informant statement", "shell ledger",
            "bribe receipts", "RICO seizure record", "coup witness statement", "sit-down witness", "booking sheet"
        };

        /// <summary>Evidence id for a 1-based node index (1..10 -> "ev_01".."ev_10"); "" out of range.</summary>
        public static string EvidenceIdFor(int nodeIndex)
        {
            if (nodeIndex < 1 || nodeIndex > NodeCount) return "";
            return "ev_" + (nodeIndex < 10 ? "0" + nodeIndex : nodeIndex.ToString());
        }

        /// <summary>1-based node index for an evidence id ("ev_03" -> 3), or 0 when unknown.</summary>
        public static int IndexOf(string evidenceId)
        {
            if (string.IsNullOrEmpty(evidenceId) || evidenceId.Length != 5) return 0;
            if (!evidenceId.StartsWith("ev_0", StringComparison.Ordinal) && !evidenceId.StartsWith("ev_1", StringComparison.Ordinal)) return 0;
            int tens = evidenceId[3] - '0';
            int ones = evidenceId[4] - '0';
            if (tens < 0 || tens > 9 || ones < 0 || ones > 9) return 0;
            int index = tens * 10 + ones;
            return index >= 1 && index <= NodeCount ? index : 0;
        }

        /// <summary>Configured weight of an evidence node (1..3; 0 for an unknown id).</summary>
        public static int WeightOf(string evidenceId, BalanceConfig cfg)
        {
            int index = IndexOf(evidenceId);
            if (index == 0 || cfg == null || cfg.evidenceWeights == null || index > cfg.evidenceWeights.Count) return 0;
            int w = cfg.evidenceWeights[index - 1];
            return w < 0 ? 0 : w;
        }

        /// <summary>Readable label for the event log ("wiretap transcript", ...), or "evidence".</summary>
        public static string LabelOf(string evidenceId)
        {
            int index = IndexOf(evidenceId);
            return index == 0 ? "evidence" : Labels[index - 1];
        }

        /// <summary>True when the node is in the player's case file.</summary>
        public static bool HasEvidence(WorldState state, string evidenceId)
        {
            return Find(state, evidenceId) != null;
        }

        public static CaseEvidence Find(WorldState state, string evidenceId)
        {
            if (state == null || state.player == null || state.player.caseFile == null || string.IsNullOrEmpty(evidenceId)) return null;
            List<CaseEvidence> file = state.player.caseFile;
            for (int i = 0; i < file.Count; i++)
            {
                CaseEvidence e = file[i];
                if (e != null && e.id == evidenceId) return e;
            }
            return null;
        }

        /// <summary>Sum of the weights currently in the case file.</summary>
        public static int TotalWeight(WorldState state)
        {
            if (state == null || state.player == null || state.player.caseFile == null) return 0;
            int total = 0;
            List<CaseEvidence> file = state.player.caseFile;
            for (int i = 0; i < file.Count; i++)
            {
                CaseEvidence e = file[i];
                if (e != null && e.weight > 0) total += e.weight;
            }
            return total;
        }

        /// <summary>Number of evidence nodes currently in the case file.</summary>
        public static int Count(WorldState state)
        {
            return state != null && state.player != null && state.player.caseFile != null ? state.player.caseFile.Count : 0;
        }

        /// <summary>
        /// Files one evidence node: de-dupes by id (already filed -> false, no change), weight from
        /// the config, logs an EvidenceFiled event. Returns true when the node was added.
        /// </summary>
        public static bool AddEvidence(WorldState state, BalanceConfig cfg, string evidenceId, long tick)
        {
            if (state == null || state.player == null || cfg == null) return false;
            int index = IndexOf(evidenceId);
            if (index == 0) return false;
            if (state.player.caseFile == null) state.player.caseFile = new List<CaseEvidence>();
            if (Find(state, evidenceId) != null) return false;
            int weight = WeightOf(evidenceId, cfg);
            if (weight <= 0) return false;
            state.player.caseFile.Add(new CaseEvidence { id = evidenceId, weight = weight, tickAcquired = tick < 0 ? 0 : tick });
            SimLog.Add(state, cfg, tick, state.player.currentCityId, WorldEventTypes.EvidenceFiled, "case", evidenceId,
                "Evidence filed: " + evidenceId + " (weight " + SimLog.N(weight) + ") - " + LabelOf(evidenceId) + ".");
            return true;
        }

        /// <summary>Files the lowest-index evidence node not currently in the case file. Returns the id filed, or "" when all 10 are in.</summary>
        public static string AddNextUnfiled(WorldState state, BalanceConfig cfg, long tick)
        {
            if (state == null || state.player == null || cfg == null) return "";
            for (int i = 1; i <= NodeCount; i++)
            {
                string id = EvidenceIdFor(i);
                if (Find(state, id) != null) continue;
                return AddEvidence(state, cfg, id, tick) ? id : "";
            }
            return "";
        }

        /// <summary>Removes one evidence node from the case file. Returns true when it was present.</summary>
        public static bool RemoveEvidence(WorldState state, string evidenceId)
        {
            if (state == null || state.player == null || state.player.caseFile == null || string.IsNullOrEmpty(evidenceId)) return false;
            List<CaseEvidence> file = state.player.caseFile;
            for (int i = 0; i < file.Count; i++)
            {
                CaseEvidence e = file[i];
                if (e != null && e.id == evidenceId)
                {
                    file.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Clean-cash cost to dismiss one evidence node: evidenceDismissCostClean, halved to evidenceDismissCostJudgeFriendly while any city's judge pillar is friendly.</summary>
        public static int DismissCost(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (cfg == null) return 0;
            if (state != null && state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    if (CivicRules.FavorActive(state.cities[i], PillarIds.Judge, cfg))
                    {
                        return Math.Max(0, cfg.evidenceDismissCostJudgeFriendly);
                    }
                }
            }
            return Math.Max(0, cfg.evidenceDismissCostClean);
        }

        /// <summary>
        /// Day-rollover evidence sources that need no other rule's hook: an expired wiretap
        /// (ev_01, transcript) and friendly civic bribe receipts (ev_06). Called from EconomySim's
        /// day rollover. Returns the number of nodes filed.
        /// </summary>
        public static int RolloverSources(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null || state.cities == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int filed = 0;
            bool friendlyPillar = false;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;
                if (city.wiretapUntilTick > 0 && tick >= city.wiretapUntilTick)
                {
                    if (AddEvidence(state, cfg, "ev_01", tick)) filed++;
                    city.wiretapUntilTick = 0; // expire once
                }
                if (!friendlyPillar && city.pillars != null)
                {
                    for (int p = 0; p < city.pillars.Count; p++)
                    {
                        PillarState pillar = city.pillars[p];
                        if (pillar != null && pillar.favor >= cfg.pillarFavorThreshold) { friendlyPillar = true; break; }
                    }
                }
            }
            if (friendlyPillar && AddEvidence(state, cfg, "ev_06", tick)) filed++;
            return filed;
        }
    }
}
