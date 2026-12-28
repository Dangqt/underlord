using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Drift check between authored dialogue trees and the slice's design-intent offer values in
    /// BalanceConfig (the "Dialogue offer defaults" group). The JSON files in
    /// Assets/_Project/Data/Dialogue are the shop of record; these defaults exist so retuning one
    /// without the other is caught: GameDatabaseAsset logs every warning returned here at load,
    /// and HarnessOnlyTests.DialogueJson_MatchesBalanceConfigDefaults asserts the shipped trees
    /// produce zero warnings. Read-only; never mutates the tree.
    ///
    /// Rules checked:
    ///   RecruitWorker with requiresRespect &gt; 0  -> requiresRespect == darleneCharmThreshold
    ///   RecruitWorker with requiresRespect == 0 -> -cashDelta == darleneCutInCost
    ///   BuyBusiness   with requiresRespect &gt; 0  -> requiresRespect == randyCharmThreshold
    ///   BuyBusiness   with requiresRespect == 0 -> -cashDelta is randyCutInCost (cut in) or
    ///                                               randyCutInCost - randyIntimidateDiscount (intimidated)
    ///   any option with heatDelta != 0             -> heatDelta == heatOnIntimidate
    ///   any option whose action is not one of None/RecruitWorker/BuyBusiness/End
    /// </summary>
    public static class DialogueOfferRules
    {
        public static List<string> CheckDrift(DialogueTree tree, BalanceConfig cfg)
        {
            List<string> warnings = new List<string>();
            if (tree == null || cfg == null || tree.nodes == null) return warnings;

            int intimidatedPrice = cfg.randyCutInCost - cfg.randyIntimidateDiscount;
            for (int n = 0; n < tree.nodes.Count; n++)
            {
                DialogueNode node = tree.nodes[n];
                if (node == null || node.options == null) continue;
                for (int o = 0; o < node.options.Count; o++)
                {
                    DialogueOption option = node.options[o];
                    if (option == null) continue;
                    string where = (tree.treeId ?? "") + "." + (node.id ?? "?") + "[" + o.ToString(CultureInfo.InvariantCulture) + "]";

                    DialogueAction action;
                    if (!DialogueActions.TryParse(option.action, out action))
                    {
                        warnings.Add(where + ": unknown action '" + (option.action ?? "") + "'");
                        continue;
                    }

                    if (action == DialogueAction.RecruitWorker)
                    {
                        if (option.requiresRespect > 0)
                        {
                            if (option.requiresRespect != cfg.darleneCharmThreshold)
                            {
                                warnings.Add(where + ": RecruitWorker charm requiresRespect " + option.requiresRespect.ToString(CultureInfo.InvariantCulture) + " != darleneCharmThreshold " + cfg.darleneCharmThreshold.ToString(CultureInfo.InvariantCulture));
                            }
                        }
                        else if (-(long)option.cashDelta != cfg.darleneCutInCost)
                        {
                            warnings.Add(where + ": RecruitWorker cashDelta " + option.cashDelta.ToString(CultureInfo.InvariantCulture) + " != -darleneCutInCost (-" + cfg.darleneCutInCost.ToString(CultureInfo.InvariantCulture) + ")");
                        }
                    }
                    else if (action == DialogueAction.BuyBusiness)
                    {
                        if (option.requiresRespect > 0)
                        {
                            if (option.requiresRespect != cfg.randyCharmThreshold)
                            {
                                warnings.Add(where + ": BuyBusiness charm requiresRespect " + option.requiresRespect.ToString(CultureInfo.InvariantCulture) + " != randyCharmThreshold " + cfg.randyCharmThreshold.ToString(CultureInfo.InvariantCulture));
                            }
                        }
                        else
                        {
                            long price = -(long)option.cashDelta;
                            if (price != cfg.randyCutInCost && price != intimidatedPrice)
                            {
                                warnings.Add(where + ": BuyBusiness cashDelta " + option.cashDelta.ToString(CultureInfo.InvariantCulture) + " is neither -randyCutInCost (-" + cfg.randyCutInCost.ToString(CultureInfo.InvariantCulture) + ") nor the intimidated price (-" + intimidatedPrice.ToString(CultureInfo.InvariantCulture) + ")");
                            }
                        }
                    }

                    if (option.heatDelta != 0 && option.heatDelta != cfg.heatOnIntimidate)
                    {
                        warnings.Add(where + ": heatDelta " + option.heatDelta.ToString(CultureInfo.InvariantCulture) + " != heatOnIntimidate " + cfg.heatOnIntimidate.ToString(CultureInfo.InvariantCulture));
                    }
                }
            }
            return warnings;
        }
    }
}
