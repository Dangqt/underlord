using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// One of the 20 playable main characters (story-bible section 4-6). Engine-free content
    /// contract; the Unity PlayableCharacterAsset wraps it and CoreDataSeeder fills the 20
    /// authored entries. Never saved: a save stores only PlayerProgress.characterId (the id).
    ///
    /// Fields:
    ///   id               stable snake_case key ("mac_tulley" ... "mo_baptiste") — the id saved in
    ///                    PlayerProgress.characterId and the key CharacterSelectRules.Apply takes
    ///   displayName      full name as shown on the card ("Cormac \"Mac\" Tulley")
    ///   shortName        one-word name used in HUD/banners ("Mac")
    ///   roleTag          the character's card title ("The Still Hand")
    ///   age              years at the start of the game (19..70)
    ///   pronoun          "he/him", "she/her", ...
    ///   familyId         "okane" | "beaumont" | "halloran"
    ///   familyDisplay    "O'Kane" | "Beaumont" | "Halloran"
    ///   mainScheme       the family's money scheme (MoneyScheme.Alcohol / Gambling / Bud)
    ///   homeProductId    the family's base product id (product catalog id)
    ///   startCityId      CityData.id the character starts in (pre-unlocked by CharacterSelectRules)
    ///   tier             difficulty tier 1..6 (T1 star .. T6 five stars)
    ///   standingBand     "Bottom 10%" | "Lower" | "Middle" | "Upper" | "Top 10%"
    ///   standingLine     one-line meaning of the standing band ("out last week after seven years...")
    ///   skill            the character's core skill (data copy)
    ///   boonId           stable key resolved by BoonRules ("still_hand" ... "rare_palate")
    ///   boonName         card name of the start boon ("Still Hand")
    ///   boonText         card rules text of the start boon (some clauses are copy-only / proposal)
    ///   bondName         display name of the bonded side character (kept for the first contract)
    ///   bondCityId       CityData.id where the bond lives
    ///   bondId           bond character id: the playable id for the 4 cross-links, otherwise one
    ///                    of the 16 NPC bond ids (story-bible section 6)
    ///   bondIsPlayable   true for the 4 playable cross-links (Mac-&gt;Bridie, Dash-&gt;Connie,
    ///                    Simone-&gt;Desmond, Desmond-&gt;Simone); false for the 16 NPC bonds
    ///   bondDisplayName  display name of the bond character (mirrors bondName)
    ///   bondModelKey     Resources/Characters key: "Char_&lt;bondId&gt;" (cross-links reuse the
    ///                    playable model; the 16 NPCs have their own Char_&lt;bondId&gt; models)
    ///   bondGlance       one-line role of the bond (story-bible section 6 recognition column)
    ///   secret           the character's card secret (data copy)
    ///   bio              short biography (data copy)
    ///   voiceLine        one representative voice line (data copy)
    ///   modelKey         Resources/Characters key: "Char_&lt;id&gt;"
    /// </summary>
    [Serializable]
    public class PlayableCharacterData
    {
        public string id = "";
        public string displayName = "";
        public string shortName = "";
        public string roleTag = "";
        public int age = 0;
        public string pronoun = "";
        public string familyId = "";
        public string familyDisplay = "";
        public MoneyScheme mainScheme = MoneyScheme.None;
        public string homeProductId = "";
        public string startCityId = "";
        public int tier = 1;
        public string standingBand = "";
        public string standingLine = "";
        public string skill = "";
        public string boonId = "";
        public string boonName = "";
        public string boonText = "";
        public string bondName = "";
        public string bondCityId = "";
        public string bondId = "";
        public bool bondIsPlayable = false;
        public string bondDisplayName = "";
        public string bondModelKey = "";
        public string bondGlance = "";
        public string secret = "";
        public string bio = "";
        public string voiceLine = "";
        public string modelKey = "";
    }

    /// <summary>
    /// One of the 16 NPC side characters (bonds) of the playable mains (story-bible section 6).
    /// Not saved and authored separately: GameDatabaseAsset.BuildCatalog derives WorldCatalog.
    /// bondCharacters from the playable entries whose bondIsPlayable is false (one per main).
    /// id = bondId, displayName = bondDisplayName, cityId = bondCityId, glance = bondGlance,
    /// modelKey = "Char_&lt;bondId&gt;", ownedBy = the main character id the bond belongs to.
    /// (The 4 playable cross-links are not listed here - they live in WorldCatalog.playableCharacters.)
    /// </summary>
    [Serializable]
    public class BondCharacterData
    {
        public string id = "";
        public string displayName = "";
        public string cityId = "";
        public string glance = "";
        public string modelKey = "";
        public string ownedBy = "";
    }

    /// <summary>
    /// One rival claimant recorded at character select: the other 19 playable characters and the
    /// start city they claim (their PlayableCharacterData.startCityId). Saved in
    /// PlayerProgress.rivalClaimants (flat list, string ids only).
    /// </summary>
    [Serializable]
    public class RivalClaimant
    {
        public string characterId = "";
        public string cityId = "";
    }
}
