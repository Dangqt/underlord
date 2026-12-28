using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Dialogue tree authored as JSON in Assets/_Project/Data/Dialogue/*.json and parsed with
    /// the engine JSON utility. Field names are identical to the JSON keys:
    /// { "treeId": "...", "nodes": [ { "id", "speaker", "text",
    ///   "options": [ { "text", "requiresRespect", "cashDelta", "respectDelta", "heatDelta",
    ///                  "action", "nextId" } ] } ] }
    /// `action` is the wire-name string ("None" | "RecruitWorker" | "BuyBusiness" | "End") and is
    /// mapped to the DialogueAction enum through DialogueActions.TryParse.
    /// </summary>
    [Serializable]
    public class DialogueTree
    {
        public string treeId = "";
        public List<DialogueNode> nodes = new List<DialogueNode>();

        public DialogueNode FindNode(string nodeId)
        {
            if (nodes == null || string.IsNullOrEmpty(nodeId)) return null;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null && nodes[i].id == nodeId) return nodes[i];
            }
            return null;
        }
    }

    [Serializable]
    public class DialogueNode
    {
        public string id = "";
        public string speaker = "";
        public string text = "";
        public List<DialogueOption> options = new List<DialogueOption>();
    }

    [Serializable]
    public class DialogueOption
    {
        public string text = "";
        public int requiresRespect = 0;
        public int cashDelta = 0;
        public int respectDelta = 0;
        public int heatDelta = 0;
        public string action = DialogueActions.NoneName;
        public string nextId = "";

        /// <summary>Parsed action enum (false when `action` is not one of the four wire names).</summary>
        public bool TryGetAction(out DialogueAction parsed)
        {
            return DialogueActions.TryParse(action, out parsed);
        }
    }
}
