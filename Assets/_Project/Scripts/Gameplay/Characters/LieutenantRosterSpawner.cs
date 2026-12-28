using System;
using System.Collections.Generic;
using UnityEngine;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.WorldUI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Puts the player's assigned lieutenants into the loaded city as real characters (Leap 2 / L6
    /// "lieutenants in the world"): one child per lieutenant that is ACTIVE (<see cref="LieutenantStatuses.Active"/>)
    /// in this city, first <see cref="maxVisible"/> in roster order (PlayerProgress.lieutenants order).
    ///
    /// Put ONE on a scene object per city (Mika's SceneWiringBuilder: e.g. "GameRoot/LieutenantRoster"
    /// positioned at a clear spot — Ashford near the Rusty Spur front, City_B near the bar). Serialized
    /// fields: anchor (optional Transform the line-up is placed around; empty = this transform),
    /// spacing (metres between neighbours along anchor.right, default 1.4), maxVisible (default 6),
    /// cityIdOverride (empty = State.player.currentCityId), followGameClock (throttled periodic refresh,
    /// default true), refreshSeconds (default 1.5, minimum 0.05).
    ///
    /// Slot i of n stands at anchor.position + anchor.right * ((i - (n-1)/2) * spacing), facing the anchor yaw.
    /// Each spawned child is "Lieutenant_&lt;id&gt;" carrying a NpcCharacterPresenter configured through
    /// LieutenantVisualLibrary.Apply(presenter, visualIndex, lieutenant.name):
    ///   - visualIndex = LieutenantVisualLibrary.IndexOfId(lt.id) (lt_01 -> 0 ... lt_26 -> 25); an
    ///     unknown id is skipped with ONE warning per id (never throws);
    ///   - the recipe is built through the presenter's public EnsureCharacter() right away (the same call
    ///     Awake makes in play mode — so it also works in EditMode tests where Awake never runs); the
    ///     model, 4-limb CharacterWalkAnimator, palette paint and T-021 nameplate (display name = the
    ///     lieutenant's real roster name, LieutenantRules.DisplayName) come from the normal spawn path;
    ///   - a WorldTitleTag (title = name, subtitle = archetype, e.g. "Bookkeeper") is added so a
    ///     WorldLabelDirector scan can show the unified world label instead of the T-021 nameplate;
    ///   - decorative only: no DialogueRunner, no IInteractable, no gameplay component, never writes
    ///     WorldState (the spawned body keeps the default CapsuleCollider CharacterAssembler.Spawn adds,
    ///     exactly like Darlene / Randy / Shopkeeper presenter NPCs; the child root itself has none).
    ///     The presenter root is the child itself, so gameplay code can find it by name
    ///     ("Lieutenant_lt_07") or via its NpcCharacterPresenter.Character.DisplayName.
    ///
    /// Refresh: OnEnable (subscribes + RefreshNow), GameEvents.OnStateReplaced (immediate RefreshNow),
    /// GameEvents.OnWorldEvent for lieutenant_hired / lieutenant_dismissed / lieutenant_betrayed /
    /// lieutenant_quit (immediate RefreshNow), and — while followGameClock is on — Update every
    /// refreshSeconds (catches city travel and any silent roster edit). RefreshNow() despawns children
    /// whose roster entry is no longer active in this city (quit / betrayed / moved / dismissed / over
    /// the cap) and spawns or repositions the rest (existing children are reused, not rebuilt).
    /// No GameManager / no state -> zero visible (all despawned). Public <see cref="RefreshNow"/> returns
    /// the number of spawned lieutenants; <see cref="SpawnedCount"/> is the same count. OnDestroy
    /// unsubscribes and destroys the spawned children.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Lieutenant Roster Spawner")]
    public sealed class LieutenantRosterSpawner : MonoBehaviour
    {
        /// <summary>Name prefix of the spawned children: "Lieutenant_" + lieutenant id ("Lieutenant_lt_07").</summary>
        public const string SpawnedPrefix = "Lieutenant_";

        public const float DefaultSpacing = 1.4f;
        public const int DefaultMaxVisible = 6;
        public const float DefaultRefreshSeconds = 1.5f;
        public const float MinRefreshSeconds = 0.05f;

        [Header("Placement")]
        [Tooltip("Where the lieutenants stand. Empty = this object's transform. Slots spread along the anchor's right axis, facing the anchor yaw.")]
        [SerializeField] private Transform anchor;
        [Tooltip("Metres between neighbouring lieutenants along the anchor's right axis.")]
        [SerializeField] private float spacing = DefaultSpacing;
        [Tooltip("Maximum number of lieutenants shown (the first ones in roster order).")]
        [SerializeField] private int maxVisible = DefaultMaxVisible;
        [Tooltip("Show the lieutenants of this city id instead of the player's current city. Empty = State.player.currentCityId.")]
        [SerializeField] private string cityIdOverride = "";

        [Header("Refresh")]
        [Tooltip("Throttled periodic refresh in Update every refreshSeconds (catches city travel / silent roster edits). Off = only OnEnable, state-replaced / lieutenant events and manual RefreshNow().")]
        [SerializeField] private bool followGameClock = true;
        [Tooltip("Seconds between periodic refreshes (minimum 0.05). Hire / dismiss / betray / quit events and state replacement refresh immediately.")]
        [SerializeField] private float refreshSeconds = DefaultRefreshSeconds;

        private readonly SortedDictionary<int, GameObject> _spawned = new SortedDictionary<int, GameObject>();
        private readonly HashSet<string> _warnedUnknownIds = new HashSet<string>(StringComparer.Ordinal);
        private float _timer;
        private bool _subscribed;

        /// <summary>Number of lieutenant characters currently spawned by this component.</summary>
        public int SpawnedCount { get { return _spawned.Count; } }

        /// <summary>Transform the line-up is placed around (the serialized anchor, else this transform).</summary>
        public Transform Anchor { get { return anchor != null ? anchor : transform; } }

        public float Spacing { get { return spacing; } }
        public int MaxVisible { get { return maxVisible; } }
        public string CityIdOverride { get { return cityIdOverride ?? string.Empty; } }
        public bool FollowGameClock { get { return followGameClock; } }
        public float RefreshSeconds { get { return refreshSeconds; } }

        /// <summary>Programmatic setup (scene wiring builder / tests); call before the first RefreshNow or activation.</summary>
        public void Configure(Transform anchor, float spacing = DefaultSpacing, int maxVisible = DefaultMaxVisible,
            string cityIdOverride = "", bool followGameClock = true, float refreshSeconds = DefaultRefreshSeconds)
        {
            this.anchor = anchor;
            this.spacing = spacing;
            this.maxVisible = maxVisible;
            this.cityIdOverride = cityIdOverride ?? string.Empty;
            this.followGameClock = followGameClock;
            this.refreshSeconds = refreshSeconds;
        }

        /// <summary>
        /// Pure, engine-free selection: 0-based indices into <c>state.player.lieutenants</c> of the
        /// lieutenants whose status is active (<see cref="LieutenantStatuses.Active"/>) and whose cityId
        /// equals <paramref name="cityId"/>, in roster order, at most <paramref name="maxVisible"/>.
        /// Null state / null player / empty city / maxVisible &lt;= 0 -> empty list.
        /// </summary>
        public static IReadOnlyList<int> VisibleRosterIndices(WorldState state, string cityId, int maxVisible)
        {
            List<int> result = new List<int>();
            if (state == null || state.player == null || state.player.lieutenants == null) return result;
            if (string.IsNullOrEmpty(cityId) || maxVisible <= 0) return result;
            List<LieutenantState> roster = state.player.lieutenants;
            for (int i = 0; i < roster.Count && result.Count < maxVisible; i++)
            {
                LieutenantState lt = roster[i];
                if (lt == null) continue;
                if (lt.status != LieutenantStatuses.Active) continue;
                if (!string.Equals(lt.cityId ?? string.Empty, cityId, StringComparison.Ordinal)) continue;
                result.Add(i);
            }
            return result;
        }

        /// <summary>World position of visible slot <paramref name="slot"/> (0-based) of <paramref name="count"/>: anchor.position + anchor.right * ((slot - (count-1)/2) * spacing).</summary>
        public static Vector3 SlotPosition(Transform anchor, int slot, int count, float spacing)
        {
            if (anchor == null) return Vector3.zero;
            float offset = (slot - (count - 1) * 0.5f) * spacing;
            return anchor.position + anchor.right * offset;
        }

        /// <summary>
        /// Re-reads the roster and reconciles the spawned children with it: despawns lieutenants that
        /// are no longer active in this city (quit / betrayed / moved / dismissed / beyond maxVisible)
        /// and spawns or repositions the rest. Returns the number of spawned lieutenants
        /// (<see cref="SpawnedCount"/>). Never throws; safe to call every frame.
        /// </summary>
        public int RefreshNow()
        {
            _timer = 0f;
            WorldState state = CurrentState();
            string cityId = ResolveCityId(state);
            IReadOnlyList<int> visible = VisibleRosterIndices(state, cityId, maxVisible);
            Transform a = Anchor;

            // 1. despawn what is no longer visible (or whose child was destroyed externally)
            List<int> stale = null;
            foreach (KeyValuePair<int, GameObject> pair in _spawned)
            {
                bool keep = pair.Value != null;
                if (keep)
                {
                    keep = false;
                    for (int i = 0; i < visible.Count; i++)
                    {
                        if (visible[i] == pair.Key)
                        {
                            keep = true;
                            break;
                        }
                    }
                }
                if (!keep)
                {
                    if (stale == null) stale = new List<int>();
                    stale.Add(pair.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++) Despawn(stale[i]);
            }

            // 2. spawn or reuse in slot order
            int count = visible.Count;
            for (int slot = 0; slot < count; slot++)
            {
                int rosterIndex = visible[slot];
                GameObject existing;
                if (_spawned.TryGetValue(rosterIndex, out existing) && existing != null)
                {
                    existing.transform.position = SlotPosition(a, slot, count, spacing);
                    existing.transform.rotation = Quaternion.Euler(0f, a.eulerAngles.y, 0f);
                    continue;
                }
                LieutenantState lt = state.player.lieutenants[rosterIndex];
                GameObject go = SpawnOne(rosterIndex, slot, count, lt, a);
                if (go != null) _spawned[rosterIndex] = go;
            }
            return _spawned.Count;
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
            DespawnAll();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
        }

        private void HandleStateReplaced()
        {
            // NewGame / LoadGame swapped the state object: reconcile immediately.
            RefreshNow();
        }

        private void HandleWorldEvent(WorldEvent worldEvent)
        {
            if (worldEvent == null) return;
            string type = worldEvent.type ?? string.Empty;
            if (type == WorldEventTypes.LieutenantHired || type == WorldEventTypes.LieutenantDismissed
                || type == WorldEventTypes.LieutenantBetrayed || type == WorldEventTypes.LieutenantQuit)
            {
                RefreshNow();
            }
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

        private string ResolveCityId(WorldState state)
        {
            string over = cityIdOverride ?? string.Empty;
            if (over.Length > 0) return over;
            if (state == null || state.player == null) return string.Empty;
            return state.player.currentCityId ?? string.Empty;
        }

        private GameObject SpawnOne(int rosterIndex, int slot, int count, LieutenantState lt, Transform a)
        {
            string lieutenantId = lt.id ?? string.Empty;
            int visualIndex = LieutenantVisualLibrary.IndexOfId(lieutenantId);
            if (visualIndex < 0)
            {
                if (_warnedUnknownIds.Add(lieutenantId))
                {
                    Debug.LogWarning("[LieutenantRosterSpawner] unknown lieutenant id '" + lieutenantId + "' (no look in Resources/Characters/lieutenants.json) — skipped");
                }
                return null;
            }
            string displayName = LieutenantRules.DisplayName(lt);
            if (string.IsNullOrEmpty(displayName)) displayName = lieutenantId;

            GameObject go = new GameObject(SpawnedPrefix + lieutenantId);
            go.SetActive(false); // AddComponent on an active object would run Awake before Apply (default preset)
            go.transform.SetParent(a, false);
            go.transform.position = SlotPosition(a, slot, count, spacing);
            go.transform.rotation = Quaternion.Euler(0f, a.eulerAngles.y, 0f);

            NpcCharacterPresenter presenter = go.AddComponent<NpcCharacterPresenter>();
            if (!LieutenantVisualLibrary.Apply(presenter, visualIndex, displayName))
            {
                DestroyObject(go);
                return null;
            }
            // Build now through the presenter's public hook: Awake calls the same EnsureCharacter() in play
            // mode (and reuses this character on activation); EditMode never runs Awake, so the body must
            // exist without it. Model (CustomerA/B), 4-limb walk animator, palette paint and the T-021
            // nameplate all come from the normal spawn path inside EnsureCharacter().
            ProceduralCharacter pc = presenter.EnsureCharacter();
            if (pc == null)
            {
                DestroyObject(go);
                return null;
            }
            // Optional unified world-label metadata: title = roster name, subtitle = archetype label.
            WorldTitleTag tag = go.AddComponent<WorldTitleTag>();
            tag.Configure(displayName, ArchetypeLabel(LieutenantVisualLibrary.ArchetypeFor(rosterIndex)));
            go.SetActive(true);
            return go;
        }

        private void Despawn(int rosterIndex)
        {
            GameObject go;
            if (!_spawned.TryGetValue(rosterIndex, out go)) return;
            _spawned.Remove(rosterIndex);
            DestroyObject(go);
        }

        private void DespawnAll()
        {
            if (_spawned.Count == 0) return;
            List<GameObject> all = new List<GameObject>(_spawned.Values);
            _spawned.Clear();
            for (int i = 0; i < all.Count; i++) DestroyObject(all[i]);
        }

        private static void DestroyObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private static string ArchetypeLabel(string archetype)
        {
            if (string.IsNullOrEmpty(archetype)) return string.Empty;
            if (char.IsUpper(archetype[0])) return archetype;
            return archetype.Substring(0, 1).ToUpperInvariant() + archetype.Substring(1);
        }
    }
}
