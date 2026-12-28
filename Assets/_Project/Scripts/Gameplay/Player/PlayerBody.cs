using System;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// First-person playable body (T-023): spawns "The Suit" through the procedural character
    /// generator (CharacterAssembler.SpawnPlayer -> CharacterArchetype.Player, IsPlayer == true,
    /// so ProceduralCharacter never calls NameplateAttacher for the player's own body).
    ///
    /// Wiring: put this on the player root object that already has PlayerController +
    /// PlayerInteractor (CharacterController + child Camera). In Start (when spawnOnStart) or on
    /// Spawn() it builds the body once under `bodyParent` (default: this.transform) with its
    /// feet at the player root's origin and its front facing the root's yaw. PlayerController
    /// rotates/moves the root, so the body follows: root = mover, body = visual only.
    ///
    /// First person: the generator puts the body mesh on the body root (Renderers[0]) and the
    /// head — head, hair, facial hair, hat, glasses — on the child "Head" (Renderers[1],
    /// ProceduralCharacter.HeadTransform) with its own MeshRenderer. With hideHeadInFirstPerson
    /// that head renderer is disabled so a camera sitting inside the head never sees its inside;
    /// the body renderer (torso, arms, legs) stays enabled. The generated CapsuleCollider on the
    /// body root is disabled by default: the player root's CharacterController is the physical
    /// collider and a second moving capsule would be hit by other raycasts (e.g. interaction).
    ///
    /// Playable-character model: optional serialized modelKey ("Char_<id>", set by
    /// PlayerCharacterVisual or SetModelKey) spawns the body from that imported model instead of
    /// the default "Player" model through CharacterAssembler.SpawnPlayer(parent, pos, yaw, key);
    /// when the model is missing the default Player model is used. Presentation only: no
    /// gameplay state, no GameManager / WorldState access. Guards:
    /// first Spawn wins — a PlayerBody that spawns while another enabled PlayerBody on the same
    /// GameObject or an ancestor already owns a body no-ops with one warning; generator failure
    /// (exception / null result / missing ProceduralCharacter) -> one warning, HasBody stays
    /// false, nothing is thrown. `Rebuild()` replaces the body (old one destroyed, fresh one
    /// spawned with the current serialized settings).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerBody : MonoBehaviour
    {
        [Header("Playable body (The Suit)")]
        [Tooltip("Build the procedural body automatically in Start().")]
        [SerializeField] private bool spawnOnStart = true;

        [Tooltip("Parent for the generated body. Empty = this.transform (the player root).")]
        [SerializeField] private Transform bodyParent;

        [Tooltip("Disable the head renderer for the first-person camera (hides the inside of the head/hair/hat mesh); the body stays visible.")]
        [SerializeField] private bool hideHeadInFirstPerson = true;

        [Tooltip("Disable the CapsuleCollider that CharacterAssembler adds to the body root (the player root's CharacterController is the real collider).")]
        [SerializeField] private bool disableGeneratedCollider = true;

        [Tooltip("Optional playable-character model key (e.g. \"Char_mac_tulley\" from Resources/Characters/). Empty = the default \"Player\" model. A key with no imported model falls back to the default Player model.")]
        [SerializeField] private string modelKey = "";

        private GameObject _body;
        private ProceduralCharacter _character;
        private bool _warned;

        /// <summary>The generated body GameObject (null before Spawn and after Rebuild's destroy step).</summary>
        public GameObject Body { get { return _body; } }

        /// <summary>ProceduralCharacter on the generated body (Recipe = CharacterPresets.Player(), IsPlayer == true).</summary>
        public ProceduralCharacter Character { get { return _character; } }

        /// <summary>True while a live generated body exists.</summary>
        public bool HasBody { get { return _body != null && _character != null; } }

        /// <summary>Model key requested for the playable body ("" = the default "Player" model).</summary>
        public string ModelKey { get { return modelKey ?? ""; } }

        /// <summary>The model key the live body was built from: "Player" by default, or the Char_* key when that model exists ("" when no body).</summary>
        public string AppliedModelKey { get { return _character != null ? (_character.ModelKey ?? "") : ""; } }

        /// <summary>
        /// Sets the playable-character model key ("" = default "Player"). When a body already
        /// exists and the effective model would change, the body is rebuilt in place (same
        /// parent/position/yaw, same settings). Returns true when a rebuild happened. A key with
        /// no imported model falls back to the default Player model (no rebuild when already Player).
        /// </summary>
        public bool SetModelKey(string key)
        {
            string next = key == null ? "" : key.Trim();
            if (next == (modelKey ?? "")) return false;
            modelKey = next;
            if (!HasBody) return false;
            string want = EffectiveModelKey();
            string have = _character.ModelKey ?? "";
            if (have == (want.Length > 0 ? want : CharacterModelLibrary.PlayerKey)) return false;
            return Rebuild();
        }

        /// <summary>The key actually handed to the generator: modelKey when its model is imported, else "" (the default Player model).</summary>
        private string EffectiveModelKey()
        {
            string key = modelKey == null ? "" : modelKey.Trim();
            if (key.Length == 0) return "";
            return CharacterModelLibrary.Load(key) != null ? key : "";
        }

        private void Start()
        {
            if (spawnOnStart) Spawn();
        }

        /// <summary>
        /// Builds the playable body once. Idempotent: returns true without spawning again when a
        /// body already exists. Returns false (and warns once) for a duplicate PlayerBody on the
        /// same player root or when the generator fails.
        /// </summary>
        public bool Spawn()
        {
            if (HasBody) return true;
            if (IsDuplicateOnRoot())
            {
                WarnOnce("another PlayerBody already owns this player root; this one does nothing.");
                return false;
            }

            Transform parent = bodyParent != null ? bodyParent : transform;
            GameObject go;
            try
            {
                // SpawnPlayer: CharacterPresets.Player(), IsPlayer = true, no nameplate,
                // feet at the root origin, front = local +Z, yaw = the player root's yaw.
                // A non-empty effective model key (a playable-character model that exists) is
                // used instead of the default "Player" model; missing models fall back to Player.
                go = CharacterAssembler.SpawnPlayer(parent, transform.position, transform.eulerAngles.y, EffectiveModelKey());
            }
            catch (Exception ex)
            {
                WarnOnce("could not spawn the player body (" + ex.GetType().Name + ": " + ex.Message + ").");
                return false;
            }
            if (go == null)
            {
                WarnOnce("could not spawn the player body (CharacterAssembler returned null).");
                return false;
            }

            ProceduralCharacter character = go.GetComponent<ProceduralCharacter>();
            if (character == null)
            {
                WarnOnce("spawned player body has no ProceduralCharacter; removing it.");
                go.SetActive(false);
                Destroy(go);
                return false;
            }

            _body = go;
            _character = character;
            ApplySettings(go, character);
            return true;
        }

        /// <summary>
        /// Replaces the generated body: destroys the current one (if any) and spawns a fresh one
        /// with the current serialized settings (hideHeadInFirstPerson, collider flag, bodyParent).
        /// Returns true when a body exists afterwards.
        /// </summary>
        public bool Rebuild()
        {
            if (IsDuplicateOnRoot())
            {
                WarnOnce("another PlayerBody already owns this player root; this one does nothing.");
                return false;
            }
            DestroyBody();
            return Spawn();
        }

        // ------------------------------------------------------------------ internals

        private void ApplySettings(GameObject body, ProceduralCharacter character)
        {
            Renderer headRenderer = FindHeadRenderer(character);
            if (headRenderer != null) headRenderer.enabled = !hideHeadInFirstPerson;

            if (disableGeneratedCollider && body != null)
            {
                Collider collider = body.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
            }
        }

        private static Renderer FindHeadRenderer(ProceduralCharacter character)
        {
            if (character == null) return null;
            Transform head = character.HeadTransform;
            if (head != null)
            {
                Renderer renderer = head.GetComponent<Renderer>();
                if (renderer != null) return renderer;
            }
            Renderer[] renderers = character.Renderers;
            if (renderers != null && renderers.Length > 1 && renderers[1] != null) return renderers[1];
            return null;
        }

        /// <summary>
        /// True when another enabled PlayerBody on this GameObject or an ancestor already owns
        /// a body (first Spawn wins). A PlayerBody that has not spawned yet never blocks another.
        /// </summary>
        private bool IsDuplicateOnRoot()
        {
            PlayerBody[] bodies = GetComponentsInParent<PlayerBody>(true);
            if (bodies == null) return false;
            for (int i = 0; i < bodies.Length; i++)
            {
                PlayerBody other = bodies[i];
                if (other != null && !ReferenceEquals(other, this) && other.enabled && other.HasBody) return true;
            }
            return false;
        }

        private void DestroyBody()
        {
            GameObject old = _body;
            _body = null;
            _character = null;
            if (old == null) return;
            old.SetActive(false);
            Destroy(old);
        }

        private void WarnOnce(string message)
        {
            if (_warned) return;
            _warned = true;
            Debug.LogWarning("PlayerBody: " + message);
        }
    }
}
