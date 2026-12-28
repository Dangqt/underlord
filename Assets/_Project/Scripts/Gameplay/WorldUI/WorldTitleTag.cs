using UnityEngine;

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// Designer-authored title for one floating world label (T-061, docs/narrative/world-labels-spec.md).
    /// Put it on any object — a character root, an interactable, a business site marker, a prop — and
    /// <see cref="WorldLabelDirector"/> turns every tagged (and every interactable / character) root into ONE
    /// <see cref="WorldLabelWidget"/>: title line, optional subtitle line and — when the root also carries an
    /// <see cref="Underlord.Core.IInteractable"/> — the "[E] ..." interact pill.
    ///
    /// Fields may be changed at runtime (e.g. a site that changes owner); the widget re-reads PromptRange and
    /// ShowPrompt every frame and picks up Title/Subtitle on the next Attach/Refresh of the director.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/World Title Tag")]
    public sealed class WorldTitleTag : MonoBehaviour
    {
        [Header("Text")]
        [Tooltip("Title line, e.g. 'Darlene' or 'The Rusty Spur'. Empty = fall back to the character's DisplayName.")]
        [SerializeField] private string title = "";
        [Tooltip("Optional second line, smaller and muted, e.g. 'Back Room' or 'Dive bar — for sale $300 dirty'.")]
        [SerializeField] private string subtitle = "";

        [Header("Placement")]
        [Tooltip("Metres added to the root position when the root has no HeadAnchor and no collider (anchor = root + offset).")]
        [SerializeField] private float heightOffset = WorldLabelStyle.DefaultHeightOffsetMeters;

        [Header("Interact pill")]
        [Tooltip("Show the '[E] ...' pill for the root's interactable while the viewer is within promptRangeMetres.")]
        [SerializeField] private bool showPrompt = true;
        [Tooltip("Distance in metres from the viewer to the label anchor within which the pill shows (ray range is 3 m).")]
        [SerializeField] private float promptRange = WorldLabelStyle.DefaultPromptRangeMeters;

        /// <summary>Title line (never null; may be empty = use the character DisplayName / no title).</summary>
        public string Title
        {
            get { return title ?? string.Empty; }
            set { title = value ?? string.Empty; }
        }

        /// <summary>Subtitle line (never null; empty = no subtitle).</summary>
        public string Subtitle
        {
            get { return subtitle ?? string.Empty; }
            set { subtitle = value ?? string.Empty; }
        }

        /// <summary>Metres added to the root position when the root has no HeadAnchor and no collider.</summary>
        public float HeightOffset
        {
            get { return heightOffset; }
            set { heightOffset = value; }
        }

        /// <summary>Whether the interact pill may show for this root's interactable.</summary>
        public bool ShowPrompt
        {
            get { return showPrompt; }
            set { showPrompt = value; }
        }

        /// <summary>Distance in metres within which the interact pill shows (default 3.4 m).</summary>
        public float PromptRange
        {
            get { return promptRange; }
            set { promptRange = value; }
        }

        /// <summary>Programmatic setup (tests / runtime-built tags): sets every field in one call.</summary>
        public void Configure(string title, string subtitle, float heightOffsetMetres = 0f, bool showPrompt = true,
            float promptRangeMetres = WorldLabelStyle.DefaultPromptRangeMeters)
        {
            this.title = title ?? string.Empty;
            this.subtitle = subtitle ?? string.Empty;
            this.heightOffset = heightOffsetMetres;
            this.showPrompt = showPrompt;
            this.promptRange = promptRangeMetres;
        }
    }
}
