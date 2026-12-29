using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Walks one authored DialogueTree (docs/narrative/dialogue-trees.md) through
    /// GameManager.ApplyDialogueOption and publishes UI events. Drop-in IInteractable for the
    /// Darlene and Randy NPC objects (no Editor assets needed: the tree is looked up by
    /// `treeId` in GameManager.Instance.Catalog.FindDialogueTree, which GameDatabaseAsset fills
    /// from Data/Dialogue/*.json).
    ///
    /// Inspector wiring:
    ///   Darlene NPC: treeId "recruit_darlene", targetId "darlene", displayName "Darlene"
    ///   Randy NPC:   treeId "buy_the_spur",  targetId "ashford_spur", displayName "Randy"
    ///   contextCityId: optional; empty = the player's current city (Core's default for heatDelta).
    ///
    /// Flow: Interact()/StartDialogue() opens at the first node; the UI calls
    /// IsOptionAvailable(option, out lockReason) per option and Select(index) on click/press.
    /// Select applies the option atomically in Core: on failure the state is untouched, the
    /// runner stays on the node, sets LastError and raises DialogueFailed. On success it raises
    /// DialogueActionApplied, then follows option.nextId within the same tree (raising
    /// NodeChanged) or closes when the action is End (or nextId is empty) — so deal options land
    /// on their reaction node (charm_accept / cut_accept / intimidated_accept) and that node's
    /// End option closes. The runner never mutates WorldState itself and holds no gameplay
    /// state: only the open tree / current node, which are view state. IsOptionAvailable is a
    /// read-only UI gate (Respect + dirty-cash affordability for negative cashDelta, mirroring
    /// docs/narrative/dialogue-trees.md:174); Select still sends every chosen option straight
    /// to Core, which remains the atomic authority ("insufficient dirty cash: ...").
    /// </summary>
    public sealed class DialogueRunner : MonoBehaviour, IInteractable
    {
        [Header("Dialogue identity")]
        [Tooltip("DialogueTree.treeId looked up in WorldCatalog (e.g. \"recruit_darlene\" or \"buy_the_spur\").")]
        [SerializeField] private string treeId = "";

        [Tooltip("Action target for the tree: underling id for RecruitWorker (e.g. \"darlene\"), site id for BuyBusiness (e.g. \"ashford_spur\").")]
        [SerializeField] private string targetId = "";

        [Tooltip("Optional heatDelta city; empty = the player's current city.")]
        [SerializeField] private string contextCityId = "";

        [Header("Prompt")]
        [Tooltip("\"{name}\" is replaced by the resolved display name. Empty = \"Talk to {name}\".")]
        [SerializeField] private string promptText = "Talk to {name}";

        [Tooltip("Fallback speaker name for {name}; empty = derive from the catalog (underlink, then business/site, then targetId).")]
        [SerializeField] private string displayName = "";

        [Tooltip("Reason returned by CanStart once the tree's one-time outcome is done (recruited / site owned). Empty = Core-style message.")]
        [SerializeField] private string doneMessage = "";

        private static readonly List<DialogueOption> NoOptions = new List<DialogueOption>();

        private DialogueTree _tree;
        private DialogueNode _node;

        // ------------------------------------------------------------------ read-only state

        /// <summary>True between StartDialogue and Close.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Tree being walked; null while closed.</summary>
        public DialogueTree Tree { get { return _tree; } }

        /// <summary>Node currently shown; null while closed.</summary>
        public DialogueNode CurrentNode { get { return _node; } }

        /// <summary>Options of CurrentNode (empty while closed); read-only view of the node's list.</summary>
        public IReadOnlyList<DialogueOption> CurrentOptions
        {
            get { return _node != null && _node.options != null ? (IReadOnlyList<DialogueOption>)_node.options : NoOptions; }
        }

        /// <summary>Last failed reason (CanStart / StartDialogue / Select / IsOptionAvailable do not clear it except on success).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Action target passed to GameManager.ApplyDialogueOption (underling id or site id).</summary>
        public string TargetId { get { return targetId; } }

        /// <summary>Tree id configured on this runner.</summary>
        public string TreeId { get { return treeId; } }

        // ------------------------------------------------------------------ events (UI subscribes in OnEnable, unsubscribes in OnDisable)

        /// <summary>Dialogue opened on a tree: (treeId). Followed by NodeChanged.</summary>
        public event Action<string> DialogueOpened;

        /// <summary>Current node changed (opened / option advanced): (node, node options).</summary>
        public event Action<DialogueNode, IReadOnlyList<DialogueOption>> NodeChanged;

        /// <summary>An option was applied successfully in Core: (DialogueResult incl. action, deltas, nextId). Raised before NodeChanged / DialogueClosed.</summary>
        public event Action<DialogueResult> DialogueActionApplied;

        /// <summary>An option could not be applied (e.g. "insufficient dirty cash: ...", "requires Respect N"); the node did not change.</summary>
        public event Action<string> DialogueFailed;

        /// <summary>Dialogue closed (End option, missing nextId, Close(), or state replaced).</summary>
        public event Action DialogueClosed;

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            if (IsOpen) Close();
        }

        private void HandleStateReplaced()
        {
            if (IsOpen) Close();
        }

        // ------------------------------------------------------------------ IInteractable

        /// <summary>Prompt while the dialogue can start; "" while open or when CanStart is false.</summary>
        public string GetPromptText()
        {
            if (IsOpen) return "";
            string reason;
            if (!CanStart(out reason)) return "";

            GameManager manager;
            WorldState state;
            if (!TryGetContext(out manager, out state)) return "";

            string template = string.IsNullOrEmpty(promptText) ? "Talk to {name}" : promptText;
            if (template.IndexOf("{name}", StringComparison.Ordinal) < 0) return template;
            DialogueTree tree = manager.Catalog.FindDialogueTree(treeId);
            return template.Replace("{name}", ResolveDisplayName(manager, state, tree));
        }

        /// <summary>Interact starts the dialogue when it can start; while open the UI drives Select().</summary>
        public void Interact()
        {
            if (IsOpen) return;
            StartDialogue();
        }

        // ------------------------------------------------------------------ public API (UI / tests)

        /// <summary>
        /// True when the dialogue can be opened now. Gates the whole tree on its one-time
        /// outcome (derived from the options): a tree with RecruitWorker options is closed once
        /// targetId is in player.underlings; a tree with BuyBusiness options is closed once the
        /// site targetId is owned by the player. Also fails when there is no active game, the
        /// tree/node is missing, or targetId is not set/unknown. Side-effect free.
        /// </summary>
        public bool CanStart(out string reason)
        {
            reason = "";
            if (IsOpen)
            {
                reason = "dialogue already open";
                return false;
            }

            GameManager manager;
            WorldState state;
            if (!TryGetContext(out manager, out state))
            {
                reason = "no active game";
                return false;
            }

            DialogueTree tree = manager.Catalog.FindDialogueTree(treeId);
            if (tree == null)
            {
                reason = "unknown dialogue tree: '" + (treeId ?? "") + "'";
                return false;
            }
            if (tree.nodes == null || tree.nodes.Count == 0 || tree.nodes[0] == null)
            {
                reason = "dialogue tree '" + (tree.treeId ?? treeId ?? "") + "' has no nodes";
                return false;
            }

            TreeNeeds needs = ScanTree(tree);
            string id = targetId ?? "";
            if (needs.recruit)
            {
                if (string.IsNullOrEmpty(id))
                {
                    reason = "targetId is not set";
                    return false;
                }
                if (manager.Catalog.FindUnderlink(id) == null)
                {
                    reason = "unknown underlink: '" + id + "'";
                    return false;
                }
                if (manager.FindAssignment(id) != null)
                {
                    // Keep NPCs talkable after recruitment: StartDialogue opens a live post-deal check-in tree.
                    return true;
                }
            }
            if (needs.buy)
            {
                if (string.IsNullOrEmpty(id))
                {
                    reason = "targetId is not set";
                    return false;
                }
                BusinessState business = state.FindBusiness(id, out _);
                if (business == null)
                {
                    reason = "unknown site: '" + id + "'";
                    return false;
                }
                if (business.owner == OwnerIds.Player)
                {
                    // Keep NPCs talkable after buying their business: StartDialogue opens a live check-in tree.
                    return true;
                }
            }
            return true;
        }

        private DialogueTree BuildPostDealTree(GameManager manager, WorldState state, TreeNeeds needs)
        {
            string speaker = string.IsNullOrEmpty(displayName) ? "Local" : displayName;
            string cityId = state.player != null ? (state.player.currentCityId ?? "") : "";
            int crateCount = manager.CrateBottleCount(cityId);
            string id = targetId ?? "";

            string greeting;
            string statusReply;
            if (needs.recruit)
            {
                UnderlingAssignment a = manager.FindAssignment(id);
                bool assigned = a != null && !string.IsNullOrEmpty(a.cityId);
                greeting = assigned
                    ? "Back room's running smooth, boss. Four fresh bottles a day straight into the crate."
                    : "I'm on your payroll, boss — head behind the bar and press [E] at the crate to put me to work.";
                statusReply = assigned
                    ? "Crate currently holds " + crateCount + " bottle(s). Collect anytime or sleep overnight for the next batch."
                    : "Just point me at the Back-Room Crate behind the Rusty Spur bar and I'll start brewing 4 bottles a day.";
            }
            else
            {
                BusinessState bs = state.FindBusiness(id, out _);
                int stock = bs != null ? bs.stockpile : 0;
                greeting = "The place is all yours, boss. Regulars are happy and the front's humming.";
                statusReply = "Stockpile has $" + stock + " ready to collect (check your Phone -> Businesses tab), and the bar launders up to $250/day overnight.";
            }

            DialogueTree dt = new DialogueTree { treeId = (treeId ?? "npc") + "_postdeal" };
            DialogueNode nStart = new DialogueNode
            {
                id = "start",
                speaker = speaker,
                text = greeting,
                options = new List<DialogueOption>
                {
                    new DialogueOption { text = "How's business looking?", action = "None", nextId = "status" },
                    new DialogueOption { text = "Keep up the good work. (Leave)", action = "End", nextId = "" }
                }
            };
            DialogueNode nStatus = new DialogueNode
            {
                id = "status",
                speaker = speaker,
                text = statusReply,
                options = new List<DialogueOption>
                {
                    new DialogueOption { text = "Sounds good. See you around.", action = "End", nextId = "" }
                }
            };
            dt.nodes.Add(nStart);
            dt.nodes.Add(nStatus);
            return dt;
        }

        /// <summary>
        /// Opens the dialogue at the first node of the tree. On success clears LastError and
        /// raises DialogueOpened(treeId) then NodeChanged(node, options).
        /// </summary>
        public bool StartDialogue()
        {
            string reason;
            if (!CanStart(out reason))
            {
                LastError = reason;
                return false;
            }

            GameManager manager;
            WorldState state;
            if (!TryGetContext(out manager, out state))
            {
                LastError = "no active game";
                return false;
            }

            DialogueTree tree = manager.Catalog.FindDialogueTree(treeId);
            if (tree != null)
            {
                TreeNeeds needs = ScanTree(tree);
                string id = targetId ?? "";
                bool alreadyDone = (needs.recruit && !string.IsNullOrEmpty(id) && manager.FindAssignment(id) != null)
                    || (needs.buy && !string.IsNullOrEmpty(id) && state.FindBusiness(id, out _) is BusinessState b && b.owner == OwnerIds.Player);
                if (alreadyDone)
                {
                    tree = BuildPostDealTree(manager, state, needs);
                }
            }
            DialogueNode first = tree != null && tree.nodes != null && tree.nodes.Count > 0 ? tree.nodes[0] : null;
            if (tree == null || first == null)
            {
                LastError = "dialogue tree '" + (treeId ?? "") + "' has no nodes";
                return false;
            }

            _tree = tree;
            _node = first;
            IsOpen = true;
            LastError = "";

            Action<string> opened = DialogueOpened;
            if (opened != null) opened(string.IsNullOrEmpty(_tree.treeId) ? (treeId ?? "") : _tree.treeId);
            RaiseNodeChanged();
            return true;
        }

        /// <summary>
        /// Read-only UI gate for one option (docs/narrative/dialogue-trees.md:174):
        ///   Respect: option.requiresRespect &gt; 0 and respect &lt; requiresRespect
        ///            -&gt; locked, "Requires Respect N";
        ///   Cash:    option.cashDelta &lt; 0 and dirtyCash &lt; -cashDelta
        ///            -&gt; locked, "Requires $N cash" (purchases are dirty-cash-only, so clean
        ///            cash never unlocks the row).
        /// Respect is checked first when an option has both. This only feeds the disabled-row
        /// reason in the UI; Select does not consult it and Core still fails atomically
        /// ("insufficient dirty cash: need $N, have $M"). Null option / no active game are also
        /// reported as locked.
        /// </summary>
        public bool IsOptionAvailable(DialogueOption option, out string lockReason)
        {
            lockReason = "";
            if (option == null)
            {
                lockReason = "option is null";
                return false;
            }

            GameManager manager;
            WorldState state;
            if (!TryGetContext(out manager, out state) || state.player == null)
            {
                lockReason = "no active game";
                return false;
            }

            if (option.requiresRespect > 0 && state.player.respect < option.requiresRespect)
            {
                lockReason = "Requires Respect " + option.requiresRespect.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            if (option.cashDelta < 0)
            {
                long cost = -(long)option.cashDelta;
                if (state.player.dirtyCash < cost)
                {
                    lockReason = "Requires $" + cost.ToString(CultureInfo.InvariantCulture) + " dirty cash (have $" + state.player.dirtyCash.ToString(CultureInfo.InvariantCulture) + ")";
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Applies CurrentOptions[optionIndex] through GameManager.ApplyDialogueOption(option,
        /// TargetId, contextCityId). On Core failure: LastError = result.error, raises
        /// DialogueFailed, stays on the current node, returns false. On success: raises
        /// DialogueActionApplied(result); then closes when the action is End or nextId is empty,
        /// otherwise moves to tree.FindNode(nextId) and raises NodeChanged (a missing node
        /// closes the dialogue and records LastError).
        /// </summary>
        public bool Select(int optionIndex)
        {
            if (!IsOpen || _node == null || _tree == null)
            {
                return Fail("dialogue is not open");
            }

            IReadOnlyList<DialogueOption> options = CurrentOptions;
            if (optionIndex < 0 || optionIndex >= options.Count)
            {
                return Fail("option index out of range: " + optionIndex.ToString(CultureInfo.InvariantCulture));
            }
            DialogueOption option = options[optionIndex];
            if (option == null)
            {
                return Fail("option is null");
            }

            GameManager manager;
            WorldState state;
            if (!TryGetContext(out manager, out state))
            {
                return Fail("no active game");
            }

            DialogueResult result = manager.ApplyDialogueOption(option, targetId, string.IsNullOrEmpty(contextCityId) ? null : contextCityId);
            if (result == null || !result.success)
            {
                string error = result != null && !string.IsNullOrEmpty(result.error) ? result.error : "dialogue option failed";
                return Fail(error);
            }

            LastError = "";
            Action<DialogueResult> applied = DialogueActionApplied;
            if (applied != null) applied(result);

            if (result.action == DialogueAction.End || string.IsNullOrEmpty(option.nextId))
            {
                Close();
                return true;
            }

            DialogueNode next = _tree.FindNode(option.nextId);
            if (next == null)
            {
                string error = "missing dialogue node: '" + option.nextId + "'";
                Close();
                LastError = error;
                return true;
            }

            _node = next;
            RaiseNodeChanged();
            return true;
        }

        /// <summary>Closes the open dialogue (no-op when closed) and raises DialogueClosed. Keeps LastError.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _tree = null;
            _node = null;
            Action handler = DialogueClosed;
            if (handler != null) handler();
        }

        // ------------------------------------------------------------------ internals

        private struct TreeNeeds
        {
            public bool recruit;
            public bool buy;
        }

        private static TreeNeeds ScanTree(DialogueTree tree)
        {
            TreeNeeds needs = new TreeNeeds();
            if (tree == null || tree.nodes == null) return needs;
            for (int n = 0; n < tree.nodes.Count; n++)
            {
                DialogueNode node = tree.nodes[n];
                if (node == null || node.options == null) continue;
                for (int o = 0; o < node.options.Count; o++)
                {
                    DialogueOption option = node.options[o];
                    if (option == null) continue;
                    DialogueAction action;
                    if (!option.TryGetAction(out action)) continue;
                    if (action == DialogueAction.RecruitWorker) needs.recruit = true;
                    else if (action == DialogueAction.BuyBusiness) needs.buy = true;
                }
            }
            return needs;
        }

        private string ResolveDisplayName(GameManager manager, WorldState state, DialogueTree tree)
        {
            if (!string.IsNullOrEmpty(displayName)) return displayName;

            string id = targetId ?? "";
            if (!string.IsNullOrEmpty(id))
            {
                UnderlinkData underlink = manager.Catalog.FindUnderlink(id);
                if (underlink != null && !string.IsNullOrEmpty(underlink.displayName)) return underlink.displayName;
            }
            if (tree != null)
            {
                UnderlinkData byTree = manager.Catalog.FindUnderlinkByDialogueTreeId(tree.treeId);
                if (byTree != null && !string.IsNullOrEmpty(byTree.displayName)) return byTree.displayName;
            }
            if (!string.IsNullOrEmpty(id) && state != null)
            {
                BusinessState business = state.FindBusiness(id, out _);
                if (business != null)
                {
                    BusinessData def = manager.Catalog.FindBusinessByKind(business.kind);
                    if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
                    BusinessSiteData site = manager.Catalog.FindSite(business.siteId);
                    if (site != null && !string.IsNullOrEmpty(site.sceneBindingId)) return site.sceneBindingId;
                }
            }
            return string.IsNullOrEmpty(id) ? "them" : id;
        }

        private void RaiseNodeChanged()
        {
            Action<DialogueNode, IReadOnlyList<DialogueOption>> handler = NodeChanged;
            if (handler != null) handler(_node, CurrentOptions);
        }

        private bool Fail(string error)
        {
            LastError = error ?? "";
            Action<string> handler = DialogueFailed;
            if (handler != null) handler(LastError);
            return false;
        }

        private static bool TryGetContext(out GameManager manager, out WorldState state)
        {
            manager = GameManager.Instance;
            state = null;
            if (manager == null || manager.Catalog == null || manager.State == null) return false;
            state = manager.State;
            return true;
        }
    }
}
