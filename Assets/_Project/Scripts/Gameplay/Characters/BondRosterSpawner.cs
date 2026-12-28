using System;
using System.Globalization;
using UnityEngine;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.WorldUI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// The bond side character resolved for one city (pure data, see <see cref="BondRosterSpawner.ResolveBond"/>):
    /// the owning main, the bond, the nameplate text, the model key and the one-line glance.
    /// </summary>
    public sealed class BondSpawnInfo
    {
        /// <summary>Core id of the playable main whose bond this is ("mac_tulley").</summary>
        public string CharacterId = "";
        /// <summary>Core id of the bond side character ("bridie_okane", "griff_doyle").</summary>
        public string BondId = "";
        /// <summary>Nameplate / world-label title ("Bridie O'Kane", "Griff Doyle").</summary>
        public string DisplayName = "";
        /// <summary>City id where the bond lives (the city id passed to ResolveBond when it returned this).</summary>
        public string CityId = "";
        /// <summary>Resources/Characters model key: "Char_&lt;bondId&gt;".</summary>
        public string ModelKey = "";
        /// <summary>True for the 4 playable cross-links (Mac-&gt;Bridie, Dash-&gt;Connie, Simone-&gt;Desmond, Desmond-&gt;Simone).</summary>
        public bool IsPlayable = false;
        /// <summary>One-line role of the bond (story-bible.md §6 recognition column, e.g. "The cousin who really runs her still").</summary>
        public string Glance = "";
    }

    /// <summary>
    /// Puts the player character's BOND (personal side character, story-bible.md §6) into the loaded
    /// city as a real presenter NPC — ONLY in the bond's own city (the bond lives in one city; every
    /// other city shows nobody).
    ///
    /// Put ONE on a scene object per city (SceneWiringBuilder: e.g. "GameRoot/BondRoster" next to
    /// "LieutenantRoster"). Serialized fields: anchor (optional Transform the NPC is placed around;
    /// empty = this transform), spacing (metres to the RIGHT of the anchor, default 1.4), cityIdOverride
    /// (empty = State.player.currentCityId), followGameClock (throttled periodic refresh, default true),
    /// refreshSeconds (default 1.5, minimum 0.05).
    ///
    /// Which bond: <see cref="ResolveBond"/> reads State.player.characterId -> catalog.FindPlayableCharacter
    /// (PlayableCharacterData: bondId, bondCityId, bondDisplayName, bondModelKey, bondIsPlayable,
    /// bondGlance, story-bible.md §6). No characterId (legacy run), unknown character, empty bondId or
    /// bondCityId != this city -> nobody. The four playable cross-links (Bridie O'Kane, Simone Beaumont,
    /// Connie Duchamp, Desmond O'Kane) are still spawned here as the SAME decorative NPC with their
    /// Char_&lt;playable id&gt; model — the playable body is the player's own character select, the claim
    /// that the cross-link person is a rival claimant in her city is story text (she may later be wired
    /// as something more; this component never treats her differently).
    ///
    /// Spawn: child "Bond_&lt;bondId&gt;" under the anchor at anchor.position + anchor.right * spacing,
    /// rotated to the anchor yaw, carrying NpcCharacterPresenter in fixed-model mode
    /// (ConfigureCustomModel(bondModelKey, bondDisplayName, height)) -> EnsureCharacter() builds the
    /// static 2-renderer Char_* model (root Body + Head, no limbs, no walk animator, palette baked in the
    /// FBX, nameplate = bondDisplayName) right away (the same public call Awake makes in play mode, so
    /// it also works in EditMode tests where Awake never runs). Height = the model's "height" from
    /// Resources/Characters/character-models.json (TextAsset; 0 -> the presenter's 1.76 m default) so
    /// the capsule collider / HeadAnchor match the model, which renders at scale 1 (its authored height).
    /// A WorldTitleTag (title = bondDisplayName, subtitle = "Bond · " + bondGlance, fitted with
    /// WorldLabelFit.Subtitle to the 44-char subtitle cap) is added so a WorldLabelDirector scan shows
    /// the unified world label. Decorative only: no DialogueRunner, no IInteractable, no gameplay
    /// component, never writes WorldState (the spawned body keeps the default CapsuleCollider
    /// CharacterAssembler.Spawn adds; the child root has none).
    ///
    /// Refresh: OnEnable (subscribes + RefreshNow), GameEvents.OnStateReplaced (NewGame / LoadGame ->
    /// immediate RefreshNow: a different character or a legacy run swaps or clears the bond), and —
    /// while followGameClock is on — Update every refreshSeconds (catches city travel). RefreshNow()
    /// despawns the child when no bond resolves for this city (left the bond city / legacy run /
    /// unknown character) and spawns or repositions it otherwise (the existing child is reused, not
    /// rebuilt). No GameManager / no state -> zero visible. Public <see cref="RefreshNow"/> returns the
    /// number of spawned bond NPCs (0 or 1); <see cref="SpawnedCount"/> is the same number;
    /// <see cref="CurrentBondId"/> is the bond id of the live NPC ("" when none). OnDisable unsubscribes;
    /// OnDestroy unsubscribes and destroys the child.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Bond Roster Spawner")]
    public sealed class BondRosterSpawner : MonoBehaviour
    {
        /// <summary>Name prefix of the spawned child: "Bond_" + bond id ("Bond_griff_doyle").</summary>
        public const string SpawnedPrefix = "Bond_";
        /// <summary>Metres to the right of the anchor where the bond NPC stands (default).</summary>
        public const float DefaultOffset = 1.4f;
        public const float DefaultRefreshSeconds = 1.5f;
        public const float MinRefreshSeconds = 0.05f;
        /// <summary>Resources path of the model manifest (Assets/_Project/Resources/Characters/character-models.json, a TextAsset).</summary>
        public const string ManifestResourcePath = "Characters/character-models";
        /// <summary>Prefix of the world-label subtitle: "Bond · &lt;bondGlance&gt;".</summary>
        public const string SubtitlePrefix = "Bond \u00B7 ";
        /// <summary>Subtitle used when the bond has no glance text.</summary>
        public const string SubtitleBare = "Bond";

        [Header("Placement")]
        [Tooltip("Where the bond NPC stands. Empty = this object's transform. The NPC stands 'spacing' metres to the right of the anchor, facing the anchor yaw.")]
        [SerializeField] private Transform anchor;
        [Tooltip("Metres to the right of the anchor where the bond NPC stands (default 1.4).")]
        [SerializeField] private float spacing = DefaultOffset;
        [Tooltip("Show the bond of this city id instead of the player's current city. Empty = State.player.currentCityId.")]
        [SerializeField] private string cityIdOverride = "";

        [Header("Refresh")]
        [Tooltip("Throttled periodic refresh in Update every refreshSeconds (catches city travel). Off = only OnEnable, state replacement and manual RefreshNow().")]
        [SerializeField] private bool followGameClock = true;
        [Tooltip("Seconds between periodic refreshes (minimum 0.05). State replacement (NewGame / LoadGame) refreshes immediately.")]
        [SerializeField] private float refreshSeconds = DefaultRefreshSeconds;

        private GameObject _spawned;
        private string _spawnedBondId = "";
        private string _spawnedCharacterId = "";
        private float _timer;
        private bool _subscribed;

        /// <summary>Number of bond NPCs currently spawned by this component (0 or 1).</summary>
        public int SpawnedCount { get { return _spawned != null ? 1 : 0; } }

        /// <summary>Bond id of the spawned NPC ("" when none).</summary>
        public string CurrentBondId { get { return _spawned != null ? _spawnedBondId : string.Empty; } }

        /// <summary>Core id of the main whose bond is spawned ("" when none).</summary>
        public string CurrentCharacterId { get { return _spawned != null ? _spawnedCharacterId : string.Empty; } }

        /// <summary>The spawned child ("Bond_&lt;bondId&gt;"), or null.</summary>
        public GameObject SpawnedChild { get { return _spawned; } }

        /// <summary>Transform the NPC is placed around (the serialized anchor, else this transform).</summary>
        public Transform Anchor { get { return anchor != null ? anchor : transform; } }

        public float Spacing { get { return spacing; } }
        public string CityIdOverride { get { return cityIdOverride ?? string.Empty; } }
        public bool FollowGameClock { get { return followGameClock; } }
        public float RefreshSeconds { get { return refreshSeconds; } }

        /// <summary>Programmatic setup (scene wiring builder / tests); call before the first RefreshNow or activation.</summary>
        public void Configure(Transform anchor, string cityIdOverride = "", bool followGameClock = true,
            float refreshSeconds = DefaultRefreshSeconds, float spacing = DefaultOffset)
        {
            this.anchor = anchor;
            this.cityIdOverride = cityIdOverride ?? string.Empty;
            this.followGameClock = followGameClock;
            this.refreshSeconds = refreshSeconds;
            this.spacing = spacing;
        }

        /// <summary>
        /// Pure, engine-free bond resolution for <paramref name="cityId"/>: State.player.characterId ->
        /// catalog.FindPlayableCharacter -> the bond of that main. Returns null when there is no
        /// catalog / state / player, no characterId (legacy run), the character is unknown, the bond id
        /// or bond city is empty, or the bond's city is not <paramref name="cityId"/> (only the bond's
        /// OWN city shows the NPC; an empty cityId resolves nobody). Fields: CharacterId = the owning
        /// main, BondId, DisplayName (bondDisplayName, else bondName, else the bond id), CityId =
        /// bondCityId, ModelKey (bondModelKey, else "Char_" + bondId), IsPlayable = bondIsPlayable
        /// (the 4 playable cross-links), Glance = bondGlance. Missing name / glance / model key fields
        /// fall back to catalog.bondCharacters (the 16 NPC bonds) when one is listed there.
        /// </summary>
        public static BondSpawnInfo ResolveBond(WorldCatalog catalog, WorldState state, string cityId)
        {
            if (catalog == null || state == null || state.player == null) return null;
            if (string.IsNullOrEmpty(cityId)) return null;
            string characterId = state.player.characterId ?? string.Empty;
            if (characterId.Length == 0) return null; // legacy run: no playable character -> no bond
            PlayableCharacterData main = catalog.FindPlayableCharacter(characterId);
            if (main == null) return null;
            string bondId = main.bondId ?? string.Empty;
            if (bondId.Length == 0) return null;
            string bondCity = main.bondCityId ?? string.Empty;
            if (bondCity.Length == 0 || !string.Equals(bondCity, cityId, StringComparison.Ordinal)) return null;

            BondCharacterData listed = catalog.FindBondCharacter(bondId);

            BondSpawnInfo info = new BondSpawnInfo();
            info.CharacterId = !string.IsNullOrEmpty(main.id) ? main.id : characterId;
            info.BondId = bondId;
            string name = main.bondDisplayName ?? string.Empty;
            if (name.Length == 0) name = main.bondName ?? string.Empty;
            if (name.Length == 0 && listed != null) name = listed.displayName ?? string.Empty;
            if (name.Length == 0) name = bondId;
            info.DisplayName = name;
            info.CityId = bondCity;
            string modelKey = main.bondModelKey ?? string.Empty;
            if (modelKey.Length == 0 && listed != null) modelKey = listed.modelKey ?? string.Empty;
            if (modelKey.Length == 0) modelKey = "Char_" + bondId;
            info.ModelKey = modelKey;
            info.IsPlayable = main.bondIsPlayable;
            string glance = main.bondGlance ?? string.Empty;
            if (glance.Length == 0 && listed != null) glance = listed.glance ?? string.Empty;
            info.Glance = glance;
            return info;
        }

        /// <summary>
        /// World position of the bond NPC: anchor.position + anchor.right * spacing (1.4 m to the
        /// right of the anchor by default). Vector3.zero for a null anchor. The spawner faces the
        /// child with Quaternion.Euler(0, anchor.eulerAngles.y, 0) (the anchor yaw).
        /// </summary>
        public static Vector3 SlotPosition(Transform anchor, float spacing)
        {
            if (anchor == null) return Vector3.zero;
            return anchor.position + anchor.right * spacing;
        }

        /// <summary>
        /// Pure world-label subtitle for a bond glance: "Bond · &lt;glance&gt;" fitted with
        /// WorldLabelFit.Subtitle (44-character subtitle cap; long glances / the 45-char
        /// "Her old partner-in-shifts; keeps her daughter" are cut on a word boundary with "…").
        /// No glance -> "Bond".
        /// </summary>
        public static string SubtitleFor(string glance)
        {
            string g = glance != null ? glance.Trim() : string.Empty;
            if (g.Length == 0) return SubtitleBare;
            return WorldLabelFit.Subtitle(SubtitlePrefix + g);
        }

        /// <summary>
        /// Pure: the "height" (metres) of <paramref name="modelKey"/> in the character-models.json
        /// text, or 0 when the text is null / the key is absent / the number cannot be parsed. Looks
        /// for the entry's own "key": "&lt;modelKey&gt;" field, then the "height": number after it.
        /// </summary>
        public static float HeightFromManifest(string manifestJson, string modelKey)
        {
            if (string.IsNullOrEmpty(manifestJson) || string.IsNullOrEmpty(modelKey)) return 0f;
            int pos = 0;
            while (true)
            {
                int k = manifestJson.IndexOf("\"key\"", pos, StringComparison.Ordinal);
                if (k < 0) return 0f;
                int colon = manifestJson.IndexOf(':', k + 5);
                if (colon < 0) return 0f;
                int q1 = manifestJson.IndexOf('"', colon + 1);
                if (q1 < 0) return 0f;
                int q2 = manifestJson.IndexOf('"', q1 + 1);
                if (q2 < 0) return 0f;
                string found = manifestJson.Substring(q1 + 1, q2 - q1 - 1);
                pos = q2 + 1;
                if (!string.Equals(found, modelKey, StringComparison.Ordinal)) continue;

                int h = manifestJson.IndexOf("\"height\"", pos, StringComparison.Ordinal);
                if (h < 0) return 0f;
                int nextKey = manifestJson.IndexOf("\"key\"", pos, StringComparison.Ordinal);
                if (nextKey >= 0 && nextKey < h) return 0f; // the height is missing in this entry
                int hc = manifestJson.IndexOf(':', h + 8);
                if (hc < 0) return 0f;
                int i = hc + 1;
                while (i < manifestJson.Length && char.IsWhiteSpace(manifestJson[i])) i++;
                int start = i;
                while (i < manifestJson.Length && (char.IsDigit(manifestJson[i]) || manifestJson[i] == '.' || manifestJson[i] == '-'
                    || manifestJson[i] == '+' || manifestJson[i] == 'e' || manifestJson[i] == 'E'))
                {
                    i++;
                }
                if (i <= start) return 0f;
                float value;
                if (!float.TryParse(manifestJson.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return 0f;
                return value > 0f ? value : 0f;
            }
        }

        /// <summary>
        /// Re-reads the player's character + city and reconciles the spawned child: despawns when no
        /// bond resolves for the city (left the bond city / legacy run / different character) and
        /// spawns or repositions it otherwise (an existing child is reused, not rebuilt). Returns the
        /// number of spawned bond NPCs (0 or 1, == <see cref="SpawnedCount"/>). Never throws.
        /// </summary>
        public int RefreshNow()
        {
            _timer = 0f;
            WorldState state = CurrentState();
            WorldCatalog catalog = CurrentCatalog();
            string cityId = ResolveCityId(state);
            BondSpawnInfo info = ResolveBond(catalog, state, cityId);

            if (info == null)
            {
                Despawn();
                return 0;
            }

            Transform a = Anchor;
            if (_spawned != null
                && string.Equals(_spawnedBondId, info.BondId, StringComparison.Ordinal)
                && string.Equals(_spawnedCharacterId, info.CharacterId, StringComparison.Ordinal))
            {
                _spawned.transform.position = SlotPosition(a, spacing);
                _spawned.transform.rotation = Quaternion.Euler(0f, a.eulerAngles.y, 0f);
                return 1;
            }

            Despawn();
            GameObject go = SpawnOne(info, a);
            if (go == null) return 0;
            _spawned = go;
            _spawnedBondId = info.BondId;
            _spawnedCharacterId = info.CharacterId;
            return 1;
        }

        // ------------------------------------------------------------------ events

        private void OnEnable()
        {
            Subscribe();
            RefreshNow();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            Despawn();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void HandleStateReplaced()
        {
            // NewGame(characterId) / NewGame() / LoadGame swapped the state: a different character (or a
            // legacy run) has a different bond / none -> reconcile immediately.
            RefreshNow();
        }

        private void Update()
        {
            if (!followGameClock) return;
            _timer += Time.deltaTime;
            float interval = refreshSeconds > MinRefreshSeconds ? refreshSeconds : MinRefreshSeconds;
            if (_timer >= interval) RefreshNow();
        }

        // ------------------------------------------------------------------ internals

        private static WorldState CurrentState()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return null;
            return gm.State;
        }

        private static WorldCatalog CurrentCatalog()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return null;
            return gm.Catalog;
        }

        private string ResolveCityId(WorldState state)
        {
            string over = cityIdOverride ?? string.Empty;
            if (over.Length > 0) return over;
            if (state == null || state.player == null) return string.Empty;
            return state.player.currentCityId ?? string.Empty;
        }

        private static string ManifestText()
        {
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(ManifestResourcePath);
                return asset != null ? asset.text : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private GameObject SpawnOne(BondSpawnInfo info, Transform a)
        {
            GameObject go = new GameObject(SpawnedPrefix + info.BondId);
            go.SetActive(false); // AddComponent on an active object would run Awake before ConfigureCustomModel (preset Darlene)
            go.transform.SetParent(a, false);
            go.transform.position = SlotPosition(a, spacing);
            go.transform.rotation = Quaternion.Euler(0f, a.eulerAngles.y, 0f);

            float height = HeightFromManifest(ManifestText(), info.ModelKey);
            NpcCharacterPresenter presenter = go.AddComponent<NpcCharacterPresenter>();
            presenter.ConfigureCustomModel(info.ModelKey, info.DisplayName, height);

            // Build now through the presenter's public hook: Awake calls the same EnsureCharacter() in play
            // mode (and reuses this character on activation); EditMode never runs Awake, so the body must
            // exist without it. The static 2-renderer Char_* model, the T-021 nameplate and (for a missing
            // model) the procedural Customer fallback all come from this call.
            ProceduralCharacter pc = presenter.EnsureCharacter();
            if (pc == null)
            {
                DestroyObject(go);
                return null;
            }

            // Unified world-label metadata: title = bond name, subtitle = "Bond · <glance>" (fitted).
            WorldTitleTag tag = go.AddComponent<WorldTitleTag>();
            tag.Configure(info.DisplayName, SubtitleFor(info.Glance));

            go.SetActive(true);
            return go;
        }

        private void Despawn()
        {
            if (_spawned != null) DestroyObject(_spawned);
            _spawned = null;
            _spawnedBondId = string.Empty;
            _spawnedCharacterId = string.Empty;
        }

        private static void DestroyObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
