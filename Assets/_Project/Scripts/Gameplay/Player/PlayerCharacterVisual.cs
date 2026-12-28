using System;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.UI;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Playable-character visual (narrative update: the 20 playable characters). Reads
    /// PlayerProgress.characterId (Core v4: "" = legacy run) on enable, on Start, on
    /// GameEvents.OnStateReplaced (raised by NewGame(characterId) / LoadGame) and on RefreshNow(),
    /// and maps it to the model key Char_&lt;id&gt; (CharacterSelectFormat.ModelKey).
    ///
    /// When Resources/Characters/Char_&lt;id&gt; is imported (CharacterModelLibrary.Load(key) != null)
    /// the player's PlayerBody is switched to that model: PlayerBody.SetModelKey(key) ->
    /// CharacterAssembler.SpawnPlayer(parent, pos, yaw, key) -> recipe.ModelKey ->
    /// CharacterModelLibrary.ModelKeyFor -> the same player setup (CharacterPresets.Player(),
    /// IsPlayer = true, no nameplate, CapsuleCollider, HeadAnchor, first-person head hiding,
    /// scale 1). When the model is missing or the id is empty/unknown the body falls back to the
    /// default "Player" model. Never throws; never writes WorldState; presentation only.
    ///
    /// Wiring: put it on the player root next to PlayerBody (leave `body` empty to auto-find the
    /// PlayerBody on this object / the first PlayerBody in the scene, or drag it in the
    /// Inspector). On a GameRoot object instead, drag the player's PlayerBody into `body`.
    /// Order with PlayerBody.Start is irrelevant: before Spawn it just stores the key (Spawn uses
    /// it); after Spawn it rebuilds the body once with the right model.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCharacterVisual : MonoBehaviour
    {
        [Tooltip("PlayerBody to drive. Empty = the PlayerBody on this object, else the first PlayerBody in the scene.")]
        [SerializeField] private PlayerBody body;

        [Tooltip("Apply the chosen character's model as soon as the component is enabled and whenever the state is replaced (NewGame / LoadGame).")]
        [SerializeField] private bool applyOnEnable = true;

        private PlayerBody _resolvedBody;

        /// <summary>The character id last read from PlayerProgress.characterId ("" = legacy run / no game).</summary>
        public string CurrentCharacterId { get; private set; } = "";

        /// <summary>The model key for the current character ("Char_&lt;id&gt;"), "" when there is no character id.</summary>
        public string ModelKey { get; private set; } = "";

        /// <summary>True when Resources/Characters/Char_&lt;id&gt; is imported for the current character.</summary>
        public bool ModelAvailable { get; private set; }

        /// <summary>The model key handed to PlayerBody: ModelKey when the model exists, else "" (default "Player" model).</summary>
        public string EffectiveKey { get; private set; } = "";

        /// <summary>The model key the live body reports after the last apply ("Player" default, or the Char_* key; "" when no body exists yet).</summary>
        public string AppliedKey { get; private set; } = "";

        /// <summary>True when the current character's own model is the one on the player body.</summary>
        public bool UsingCharacterModel { get { return ModelAvailable && AppliedKey.Length > 0 && AppliedKey == ModelKey; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            if (applyOnEnable) RefreshNow();
        }

        private void Start()
        {
            if (applyOnEnable) RefreshNow();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void HandleStateReplaced()
        {
            if (applyOnEnable) RefreshNow();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>The Resources model key for a character id ("Char_&lt;id&gt;"); "" when the id is empty.</summary>
        public static string KeyFor(string characterId)
        {
            return CharacterSelectFormat.ModelKey(characterId);
        }

        /// <summary>True when the imported model for this character id exists (CharacterModelLibrary.Load never throws).</summary>
        public static bool HasModelFor(string characterId)
        {
            string key = KeyFor(characterId);
            return key.Length > 0 && CharacterModelLibrary.Load(key) != null;
        }

        /// <summary>
        /// Re-reads PlayerProgress.characterId and applies the matching model to the PlayerBody
        /// (or falls back to the default "Player" model). Safe with no GameManager, no state, no
        /// body or a missing model.
        /// </summary>
        public void RefreshNow()
        {
            string id = "";
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.State != null && gm.State.player != null) id = gm.State.player.characterId ?? "";
            }
            catch (Exception)
            {
                id = "";
            }
            id = id.Trim();
            CurrentCharacterId = id;
            string key = KeyFor(id);
            ModelKey = key;
            ModelAvailable = key.Length > 0 && CharacterModelLibrary.Load(key) != null;
            EffectiveKey = ModelAvailable ? key : "";

            PlayerBody target = ResolveBody();
            if (target == null)
            {
                AppliedKey = "";
                return;
            }
            target.SetModelKey(EffectiveKey);
            AppliedKey = target.HasBody ? (target.AppliedModelKey ?? "") : "";
        }

        /// <summary>Optional explicit body assignment (Inspector / tests / runtime wiring).</summary>
        public void SetBody(PlayerBody playerBody)
        {
            body = playerBody;
            _resolvedBody = playerBody;
        }

        // ------------------------------------------------------------------ internals

        private PlayerBody ResolveBody()
        {
            if (body != null) { _resolvedBody = body; return body; }
            if (_resolvedBody != null) return _resolvedBody;
            PlayerBody local = GetComponent<PlayerBody>();
            if (local != null) { _resolvedBody = local; return local; }
            PlayerBody[] all = FindObjectsByType<PlayerBody>(FindObjectsInactive.Include);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) { _resolvedBody = all[i]; return _resolvedBody; }
                }
            }
            return null;
        }
    }
}
