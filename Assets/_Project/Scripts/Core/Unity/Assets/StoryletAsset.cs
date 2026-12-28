using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>Level 10 hook: empty-schema StoryletData asset (plan.html sections 9.8, 9.9). No v2 logic reads it.</summary>
    [CreateAssetMenu(fileName = "Storylet", menuName = "Underlord/Data/Level 10/Storylet", order = 22)]
    public sealed class StoryletAsset : ScriptableObject
    {
        public string id;
        public List<string> preconditions = new List<string>();
        public int cooldownTicks;
        public int priority;
        public string dialogueTreeId;
        public List<string> worldEffects = new List<string>();

        public StoryletData ToData()
        {
            StoryletData data = new StoryletData();
            data.id = id ?? "";
            data.preconditions = preconditions != null ? new List<string>(preconditions) : new List<string>();
            data.cooldownTicks = cooldownTicks;
            data.priority = priority;
            data.dialogueTreeId = dialogueTreeId ?? "";
            data.worldEffects = worldEffects != null ? new List<string>(worldEffects) : new List<string>();
            return data;
        }
    }
}
