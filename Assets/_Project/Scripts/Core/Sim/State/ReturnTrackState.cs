using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Phase 3 (v13) — the Return track behind the Charter &amp; Evidence Board and The Reading.
    /// Saved on PlayerProgress.returnTrack (flat lists of string ids only; JsonUtility-safe).
    ///
    ///   characterId   the run's playable character id ("" on a legacy run)
    ///   familyId      "okane" | "beaumont" | "halloran" (from PlayableCharacterData.familyId)
    ///   fragments     Charter strips held: charter_1..charter_8 (one per corridor city, ladder order)
    ///   proofs        counter-con proofs held: proof_box_118, proof_exhibit_14, proof_yvette_tape
    ///   witnessedHeads  head_1..head_3 standing of their own accord (witness condition met)
    ///   forcedHeads     head_1..head_3 forced past with a leverage token (ruthless reading)
    ///   leverageTokens  house ids (okane / beaumont / halloran) — one per defeated nemesis
    ///   leverageMinted  leverage tokens already granted (counts defeated nemeses)
    ///
    /// Everything here is filled through play by ReturnTrackRules.Refresh (called from
    /// GameManager) — see ReturnTrackRules for the real gameplay triggers.
    /// </summary>
    [Serializable]
    public class ReturnTrackState
    {
        public string characterId = "";
        public string familyId = "";
        public List<string> fragments = new List<string>();
        public List<string> proofs = new List<string>();
        public List<string> witnessedHeads = new List<string>();
        public List<string> forcedHeads = new List<string>();
        public List<string> leverageTokens = new List<string>();
        public int leverageMinted = 0;
    }
}
