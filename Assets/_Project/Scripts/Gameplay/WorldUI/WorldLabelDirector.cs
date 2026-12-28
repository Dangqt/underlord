using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// Scene-level builder for the floating world labels (T-061, docs/narrative/world-labels-spec.md).
    /// Put ONE on the child object "WorldLabels" under RuntimeRoot (Mika's scene wiring). Nothing else is
    /// needed in the scene: the labels are built in code at runtime.
    ///
    /// Start() scans the loaded scene once (WorldTitleTag, ProceduralCharacter, NpcCharacterPresenter and every
    /// IInteractable implementer), groups the hits by LABEL ROOT and creates one child "WorldLabel"
    /// (WorldLabelWidget) per root:
    ///   - characters: the nearest ancestor-or-self carrying NpcCharacterPresenter (Darlene / Randy /
    ///     Shopkeeper roots), else the topmost ProceduralCharacter (spawned customers / cops); title = the
    ///     WorldTitleTag when present, else ProceduralCharacter.DisplayName (then NpcCharacterPresenter
    ///     preset name); subtitle = the tag's subtitle;
    ///   - other objects: the nearest ancestor-or-self carrying a WorldTitleTag (a tag on a parent covers the
    ///     interactables under it), else the interactable's own transform; title/subtitle from the tag;
    ///   - interactable = the first IInteractable found for that root (on it or under it); a root with only a
    ///     tag (e.g. a BusinessSite marker) gets title/subtitle and no pill; an interactable without a tag gets
    ///     a pill and no title.
    /// Player roots (a ProceduralCharacter with IsPlayer) are skipped. A CharacterNameplate on any label root
    /// (the T-021 nameplate) is disabled — not destroyed — so the unified label is the only name shown.
    /// Idempotent: a root that already has a widget is left untouched. Public static <see cref="Scan"/> is
    /// callable from tests (root = null: whole scene; root = transform: that subtree) and from spawners for
    /// runtime-spawned characters.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/World Label Director")]
    public sealed class WorldLabelDirector : MonoBehaviour
    {
        /// <summary>Name of the scene object that carries the director (RuntimeRoot/WorldLabels).</summary>
        public const string DirectorObjectName = "WorldLabels";

        /// <summary>Name of the child object that carries each WorldLabelWidget.</summary>
        public const string WidgetObjectName = "WorldLabel";

        [Tooltip("Run one scene scan in Start(). Off = call WorldLabelDirector.Scan() yourself (tests).")]
        [SerializeField] private bool scanOnStart = true;

        private readonly List<WorldLabelWidget> _widgets = new List<WorldLabelWidget>();

        /// <summary>Widgets created/found by the last scan (read-only view; do not mutate).</summary>
        public IReadOnlyList<WorldLabelWidget> Widgets { get { return _widgets; } }

        private sealed class RootRecord
        {
            public Transform root;
            public WorldTitleTag tag;
            public ProceduralCharacter character;
            public NpcCharacterPresenter presenter;
            public IInteractable interactable;
        }

        private void Start()
        {
            if (scanOnStart) Scan();
        }

        /// <summary>
        /// Scan the scene (or the subtree under <paramref name="root"/>) and give every labelled / interactable
        /// label root exactly one <see cref="WorldLabelWidget"/>. Returns the number of widgets CREATED by this
        /// call (0 when everything already had one). Safe to call repeatedly. Also refreshes <see cref="Widgets"/>
        /// on every WorldLabelDirector in the scene.
        /// </summary>
        public static int Scan(Transform root = null)
        {
            List<MonoBehaviour> behaviours = CollectBehaviours(root);
            List<WorldLabelWidget> existing = CollectWidgets(root);
            List<RootRecord> records = new List<RootRecord>();

            for (int i = 0; i < behaviours.Count; i++)
            {
                MonoBehaviour b = behaviours[i];
                if (b == null) continue;

                WorldTitleTag tag = b as WorldTitleTag;
                if (tag != null)
                {
                    Transform r = ResolveLabelRoot(tag.transform);
                    RootRecord rec = GetOrAdd(records, r);
                    // A tag on the label root itself wins over a tag inherited from a child.
                    if (rec.tag == null || (rec.tag.transform != rec.root && tag.transform == rec.root)) rec.tag = tag;
                }

                NpcCharacterPresenter presenter = b as NpcCharacterPresenter;
                if (presenter != null)
                {
                    RootRecord rec = GetOrAdd(records, ResolveLabelRoot(presenter.transform));
                    if (rec.presenter == null) rec.presenter = presenter;
                }

                ProceduralCharacter pc = b as ProceduralCharacter;
                if (pc != null)
                {
                    RootRecord rec = GetOrAdd(records, ResolveLabelRoot(pc.transform));
                    if (rec.character == null) rec.character = pc;
                }

                IInteractable interactable = b as IInteractable;
                if (interactable != null)
                {
                    RootRecord rec = GetOrAdd(records, ResolveLabelRoot(b.transform));
                    if (rec.interactable == null) rec.interactable = interactable;
                }
            }

            int created = 0;
            for (int i = 0; i < records.Count; i++)
            {
                RootRecord rec = records[i];
                Transform labelRoot = rec.root;
                if (labelRoot == null) continue;
                if (IsPlayerRoot(labelRoot)) continue;

                // One unified label per root: switch off the T-021 nameplate component (OnDisable hides its TextMeshes).
                CharacterNameplate[] plates = labelRoot.GetComponentsInChildren<CharacterNameplate>(true);
                for (int p = 0; p < plates.Length; p++)
                {
                    if (plates[p] != null && plates[p].enabled) plates[p].enabled = false;
                }

                if (HasWidgetFor(existing, labelRoot)) continue;

                ProceduralCharacter character = rec.character;
                if (character == null) character = FindCharacter(labelRoot);

                // Best-fit caps (WorldLabelFit: title <= 30, subtitle <= 44 chars) so an over-long tag or name never
                // grows a line past the label's line budget; short text (all 37 wired labels) passes through unchanged.
                string title = rec.tag != null ? WorldLabelFit.Title(rec.tag.Title) : string.Empty;
                if (title.Length == 0 && character != null) title = WorldLabelFit.Title(character.DisplayName ?? string.Empty);
                if (title.Length == 0 && rec.presenter != null) title = WorldLabelFit.Title(NpcCharacterPresenter.DisplayNameFor(rec.presenter.Preset));
                string subtitle = rec.tag != null ? WorldLabelFit.Subtitle(rec.tag.Subtitle) : string.Empty;

                IInteractable interactable = rec.interactable;
                if (interactable == null) interactable = FindInteractableUnder(labelRoot);

                if (title.Length == 0 && subtitle.Length == 0 && interactable == null) continue;

                GameObject go = new GameObject(WidgetObjectName);
                go.transform.SetParent(labelRoot, false);
                WorldLabelWidget widget = go.AddComponent<WorldLabelWidget>();
                widget.Attach(rec.tag, interactable, title, subtitle);
                existing.Add(widget);
                created++;
            }

            SyncDirectors();
            return created;
        }

        /// <summary>Replaces this director's <see cref="Widgets"/> view (called by Scan).</summary>
        internal void SetWidgets(List<WorldLabelWidget> widgets)
        {
            _widgets.Clear();
            if (widgets != null) _widgets.AddRange(widgets);
        }

        private static void SyncDirectors()
        {
            WorldLabelWidget[] all = Object.FindObjectsByType<WorldLabelWidget>(FindObjectsInactive.Exclude);
            List<WorldLabelWidget> list = new List<WorldLabelWidget>(all.Length);
            for (int i = 0; i < all.Length; i++) if (all[i] != null) list.Add(all[i]);

            WorldLabelDirector[] directors = Object.FindObjectsByType<WorldLabelDirector>(FindObjectsInactive.Exclude);
            for (int i = 0; i < directors.Length; i++)
            {
                if (directors[i] != null) directors[i].SetWidgets(list);
            }
        }

        private static List<MonoBehaviour> CollectBehaviours(Transform root)
        {
            List<MonoBehaviour> list = new List<MonoBehaviour>();
            if (root == null)
            {
                MonoBehaviour[] found = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
                for (int i = 0; i < found.Length; i++) if (found[i] != null) list.Add(found[i]);
            }
            else
            {
                MonoBehaviour[] found = root.GetComponentsInChildren<MonoBehaviour>(false);
                for (int i = 0; i < found.Length; i++) if (found[i] != null) list.Add(found[i]);
            }
            return list;
        }

        private static List<WorldLabelWidget> CollectWidgets(Transform root)
        {
            List<WorldLabelWidget> list = new List<WorldLabelWidget>();
            if (root == null)
            {
                WorldLabelWidget[] found = Object.FindObjectsByType<WorldLabelWidget>(FindObjectsInactive.Include);
                for (int i = 0; i < found.Length; i++) if (found[i] != null) list.Add(found[i]);
            }
            else
            {
                WorldLabelWidget[] found = root.GetComponentsInChildren<WorldLabelWidget>(true);
                for (int i = 0; i < found.Length; i++) if (found[i] != null) list.Add(found[i]);
            }
            return list;
        }

        private static RootRecord GetOrAdd(List<RootRecord> records, Transform root)
        {
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].root == root) return records[i];
            }
            RootRecord rec = new RootRecord();
            rec.root = root;
            records.Add(rec);
            return rec;
        }

        /// <summary>
        /// Label root for a candidate: the nearest ancestor-or-self with an NpcCharacterPresenter (NPC roots
        /// such as RuntimeRoot/Npcs/Darlene, whose body — and HeadAnchor — lives on a generated child), else the
        /// topmost ancestor-or-self with a ProceduralCharacter (spawned customer / cop body), else the nearest
        /// ancestor-or-self with a WorldTitleTag (a parent tag covers the interactables under it), else the
        /// candidate's own transform.
        /// </summary>
        private static Transform ResolveLabelRoot(Transform t)
        {
            if (t == null) return null;
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.GetComponent<NpcCharacterPresenter>() != null) return p;
            }
            Transform topCharacter = null;
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.GetComponent<ProceduralCharacter>() != null) topCharacter = p;
            }
            if (topCharacter != null) return topCharacter;
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.GetComponent<WorldTitleTag>() != null) return p;
            }
            return t;
        }

        private static bool IsPlayerRoot(Transform root)
        {
            ProceduralCharacter[] chars = root.GetComponentsInChildren<ProceduralCharacter>(true);
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] != null && chars[i].IsPlayer) return true;
            }
            return false;
        }

        private static ProceduralCharacter FindCharacter(Transform root)
        {
            ProceduralCharacter[] chars = root.GetComponentsInChildren<ProceduralCharacter>(true);
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] != null && !chars[i].IsPlayer) return chars[i];
            }
            return null;
        }

        private static IInteractable FindInteractableUnder(Transform root)
        {
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour b = behaviours[i];
                if (b == null) continue;
                IInteractable it = b as IInteractable;
                if (it != null) return it;
            }
            return null;
        }

        private static bool HasWidgetFor(List<WorldLabelWidget> widgets, Transform labelRoot)
        {
            for (int i = 0; i < widgets.Count; i++)
            {
                WorldLabelWidget w = widgets[i];
                if (w != null && w.LabelRoot == labelRoot) return true;
            }
            return false;
        }
    }
}
