using UnityEngine;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// Narrative update — playable main character asset (one of 20 in
    /// GameDatabase.playableCharacters). Wraps the engine-free PlayableCharacterData contract;
    /// CoreDataSeeder authors the 20 entries (story-bible sections 4-6).
    /// </summary>
    [CreateAssetMenu(fileName = "PlayableCharacter", menuName = "Underlord/Data/PlayableCharacter", order = 26)]
    public sealed class PlayableCharacterAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public string shortName;
        public string roleTag;
        public int age;
        public string pronoun;
        public string familyId;
        public string familyDisplay;
        public MoneyScheme mainScheme = MoneyScheme.None;
        public string homeProductId;
        public string startCityId;
        public int tier = 1;
        public string standingBand;
        public string standingLine;
        public string skill;
        public string boonId;
        public string boonName;
        public string boonText;
        public string bondName;
        public string bondCityId;
        public string bondId;
        public bool bondIsPlayable;
        public string bondDisplayName;
        public string bondModelKey;
        public string bondGlance;
        public string secret;
        public string bio;
        public string voiceLine;
        public string modelKey;

        public PlayableCharacterData ToData()
        {
            PlayableCharacterData data = new PlayableCharacterData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.shortName = shortName ?? "";
            data.roleTag = roleTag ?? "";
            data.age = age;
            data.pronoun = pronoun ?? "";
            data.familyId = familyId ?? "";
            data.familyDisplay = familyDisplay ?? "";
            data.mainScheme = mainScheme;
            data.homeProductId = homeProductId ?? "";
            data.startCityId = startCityId ?? "";
            data.tier = tier;
            data.standingBand = standingBand ?? "";
            data.standingLine = standingLine ?? "";
            data.skill = skill ?? "";
            data.boonId = boonId ?? "";
            data.boonName = boonName ?? "";
            data.boonText = boonText ?? "";
            data.bondName = bondName ?? "";
            data.bondCityId = bondCityId ?? "";
            data.bondId = bondId ?? "";
            data.bondIsPlayable = bondIsPlayable;
            data.bondDisplayName = bondDisplayName ?? "";
            data.bondModelKey = bondModelKey ?? "";
            data.bondGlance = bondGlance ?? "";
            data.secret = secret ?? "";
            data.bio = bio ?? "";
            data.voiceLine = voiceLine ?? "";
            data.modelKey = modelKey ?? "";
            return data;
        }

        /// <summary>Fills every field from an engine-free PlayableCharacterData (seeder helper).</summary>
        public void CopyFrom(PlayableCharacterData data)
        {
            if (data == null) return;
            id = data.id ?? "";
            displayName = data.displayName ?? "";
            shortName = data.shortName ?? "";
            roleTag = data.roleTag ?? "";
            age = data.age;
            pronoun = data.pronoun ?? "";
            familyId = data.familyId ?? "";
            familyDisplay = data.familyDisplay ?? "";
            mainScheme = data.mainScheme;
            homeProductId = data.homeProductId ?? "";
            startCityId = data.startCityId ?? "";
            tier = data.tier;
            standingBand = data.standingBand ?? "";
            standingLine = data.standingLine ?? "";
            skill = data.skill ?? "";
            boonId = data.boonId ?? "";
            boonName = data.boonName ?? "";
            boonText = data.boonText ?? "";
            bondName = data.bondName ?? "";
            bondCityId = data.bondCityId ?? "";
            bondId = data.bondId ?? "";
            bondIsPlayable = data.bondIsPlayable;
            bondDisplayName = data.bondDisplayName ?? "";
            bondModelKey = data.bondModelKey ?? "";
            bondGlance = data.bondGlance ?? "";
            secret = data.secret ?? "";
            bio = data.bio ?? "";
            voiceLine = data.voiceLine ?? "";
            modelKey = data.modelKey ?? "";
        }
    }
}
