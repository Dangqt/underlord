using System;
using System.Globalization;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Leap 2 (L5) lab bench: upgrades a lab-capable business site (BusinessData.hasLab, e.g. the
    /// Back-Room Grow site `ashford_grow`) through Core's multi-stage lab. Put it on a lab bench
    /// proxy near the grow room (BoxCollider on the Interactable layer + optional WorldTitleTag).
    ///
    /// Serialized `siteId` = BusinessState.siteId of the lab site (e.g. "ashford_grow").
    ///
    /// Prompt (GetPromptText(), "" without an active game, with a blank siteId, or while a
    /// minigame is running):
    ///   site missing / not owned by the player -> "Not your site"
    ///   owned, not a lab kind (hasLab false)  -> "Not a lab site"
    ///   owned, labLevel >= LabRules.MaxLevel  -> "Lab — maxed (Lv 3)"      (level from state)
    ///   owned, upgrade possible               -> "Upgrade lab — $150 dirty" (LabRules.UpgradeCost)
    ///
    /// Interact() -> GameManager.TryUpgradeLab(siteId) (Core validates ownership, kind, max level
    /// and dirty cash; Core spends the money and logs lab_upgraded). The outcome is kept in
    /// LastResult (the CoreResult) and LastError (Core's error text, "" on success). On success
    /// Upgraded(siteId, newLevel) is raised with the labLevel read back from State. A no-op while
    /// a minigame is running. No WorldState field is written here and no cost is hardcoded:
    /// costs and the level cap come from BalanceConfig through LabRules (labUpgradeCosts,
    /// labMaxLevel).
    ///
    /// Optional copy-table prompts (all default "" = the built-in wording above; filled with
    /// Leap2PromptFormat.Fill): `promptUpgrade` ({cost} = "$150"), `promptMaxed` ({level}),
    /// `promptNotOwned`, `promptNotLab`. E.g. world-labels-spec §7 wording: "Upgrade the lab" /
    /// "Lab at max level — Level {level}".
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class LabBenchInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("BusinessState.siteId of the lab-capable site (assign the grow-op site id in the Inspector).")]
        [SerializeField] private string siteId = "";
        [Tooltip("When a recipe bench screen (Underlord.UI.RecipeBenchUI) exists in the scene, Interact() opens it instead of upgrading the lab. No screen in the scene = legacy lab upgrade (unchanged).")]
        [SerializeField] private bool openScreenOnInteract = true;

        /// <summary>Full type name of the recipe bench screen (UL.Gameplay cannot reference UL.UI; duck-typed like WorldTicker's AwayDigestUI).</summary>
        private const string RecipeBenchTypeName = "Underlord.UI.RecipeBenchUI";
        /// <summary>Public instance method on RecipeBenchUI: bool OpenForBench(LabBenchInteractable bench).</summary>
        private const string RecipeBenchOpenMethod = "OpenForBench";

        [Header("Optional copy-table prompts (empty = built-in wording)")]
        [Tooltip("Optional template for the upgrade prompt; {cost} = \"$150\". Empty = \"Upgrade lab — $150 dirty\". Copy-table (world-labels-spec §7): \"Upgrade the lab\".")]
        [SerializeField] private string promptUpgrade = "";

        [Tooltip("Optional template for the maxed prompt; {level} = lab level. Empty = \"Lab — maxed (Lv 3)\". Copy-table: \"Lab at max level — Level {level}\".")]
        [SerializeField] private string promptMaxed = "";

        [Tooltip("Optional prompt when the site is missing or not owned by the player. Empty = \"Not your site\".")]
        [SerializeField] private string promptNotOwned = "";

        [Tooltip("Optional prompt when the owned site is not a lab kind. Empty = \"Not a lab site\".")]
        [SerializeField] private string promptNotLab = "";

        /// <summary>Raised after a successful upgrade: (siteId, new labLevel read from State).</summary>
        public event Action<string, int> Upgraded;

        /// <summary>CoreResult of the last Interact (default(CoreResult) before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful upgrade).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Serialized site id.</summary>
        public string SiteId { get { return siteId; } }

        /// <summary>Current lab level of <see cref="SiteId"/> in the world state (0 when unknown / no game).</summary>
        public int LabLevel
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.State == null || string.IsNullOrEmpty(siteId)) return 0;
                BusinessState business = manager.State.FindBusiness(siteId, out _);
                return business != null ? business.labLevel : 0;
            }
        }

        /// <summary>Lab level cap from BalanceConfig (LabRules.MaxLevel; 0 without a game).</summary>
        public int MaxLevel
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.Config == null) return 0;
                return LabRules.MaxLevel(manager.Config);
            }
        }

        /// <summary>Dirty-cash cost of the next upgrade (LabRules.UpgradeCost), or -1 when maxed / unavailable.</summary>
        public int NextUpgradeCost
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.Config == null || manager.State == null || string.IsNullOrEmpty(siteId)) return -1;
                BusinessState business = manager.State.FindBusiness(siteId, out _);
                if (business == null || business.owner != OwnerIds.Player) return -1;
                BusinessData def = manager.Catalog != null ? manager.Catalog.FindBusinessByKind(business.kind) : null;
                if (!LabRules.IsLabCapable(def)) return -1;
                return LabRules.UpgradeCost(business.labLevel, manager.Config);
            }
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Catalog == null || manager.Config == null) return "";
            if (string.IsNullOrEmpty(siteId)) return "";

            BusinessState business = manager.State.FindBusiness(siteId, out _);
            if (business == null || business.owner != OwnerIds.Player)
                return Leap2PromptFormat.Fill(promptNotOwned, Leap2PromptFormat.LabNotYourSite);

            BusinessData def = manager.Catalog.FindBusinessByKind(business.kind);
            if (!LabRules.IsLabCapable(def))
                return Leap2PromptFormat.Fill(promptNotLab, Leap2PromptFormat.LabNotALab);

            int maxLevel = LabRules.MaxLevel(manager.Config);
            int level = business.labLevel;
            if (level >= maxLevel) return MaxedPrompt(level);

            int cost = LabRules.UpgradeCost(level, manager.Config);
            if (cost < 0) return MaxedPrompt(level);
            return Leap2PromptFormat.Fill(promptUpgrade, Leap2PromptFormat.LabUpgrade(cost),
                "{cost}", Leap2PromptFormat.Money(cost));
        }

        private string MaxedPrompt(int level)
        {
            return Leap2PromptFormat.Fill(promptMaxed, Leap2PromptFormat.LabMaxed(level),
                "{level}", level.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Opens the scene's recipe bench screen (Underlord.UI.RecipeBenchUI) through reflection
        /// (UL.Gameplay cannot reference UL.UI): scans FindObjectsByType&lt;MonoBehaviour&gt; for the
        /// full type name and invokes bool OpenForBench(LabBenchInteractable). Returns true when the
        /// screen opened (Interact stops there), false to fall through to the legacy lab upgrade.
        /// </summary>
        private bool TryOpenRecipeBench()
        {
            if (!openScreenOnInteract) return false;
            MonoBehaviour[] all;
            try { all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include); }
            catch (Exception) { return false; }
            if (all == null) return false;
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null || mb.GetType().FullName != RecipeBenchTypeName) continue;
                MethodInfo open;
                try
                {
                    open = mb.GetType().GetMethod(RecipeBenchOpenMethod, BindingFlags.Instance | BindingFlags.Public,
                        null, new Type[] { typeof(LabBenchInteractable) }, null);
                }
                catch (Exception) { open = null; }
                if (open == null) continue;
                object result;
                try { result = open.Invoke(mb, new object[] { this }); }
                catch (Exception) { continue; }
                if (result is bool && (bool)result) return true;
            }
            return false;
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            // Additive Phase 2 hook: when a RecipeBenchUI exists in the scene, Interact opens the
            // mixing bench instead of upgrading the lab (untick openScreenOnInteract to keep the
            // lab upgrade on this prop). No screen / a screen that declines -> legacy upgrade.
            if (TryOpenRecipeBench())
            {
                LastError = "";
                LastResult = CoreResult.Ok();
                return;
            }
            if (string.IsNullOrEmpty(siteId))
            {
                LastError = "no site assigned";
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            CoreResult result = manager.TryUpgradeLab(siteId);
            LastResult = result;
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not upgrade lab" : result.error;
                return;
            }

            LastError = "";
            int newLevel = 0;
            BusinessState business = manager.State.FindBusiness(siteId, out _);
            if (business != null) newLevel = business.labLevel;
            Action<string, int> handler = Upgraded;
            if (handler != null) handler(siteId, newLevel);
        }
    }
}
