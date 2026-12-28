using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Dusk fill light carried in front of every NPC / character body (no shadows, realtime, never baked).
    /// URP Lit characters only receive the sun + ambient probe; at dusk (sun low behind the buildings,
    /// ambient 1.55) they rendered as black silhouettes on the street and went dark indoors between lamps.
    /// The fill sits 1.15 m in front of the character at 1.9 m height (range 5 m, warm neutral, low intensity)
    /// so the body reads as a soft-lit figure consistent with the grade without lighting up the whole street.
    /// Attached automatically by <see cref="CharacterAssembler.Spawn"/> for every non-player character.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterFillLight : MonoBehaviour
    {
        public const string ChildName = "CharacterFillLight";
        public const float FillIntensity = 0.8f;
        public const float FillRange = 5.0f;
        public static readonly Color FillColor = new Color(1.0f, 0.92f, 0.82f, 1f);
        public static readonly Vector3 FillLocalOffset = new Vector3(0f, 1.9f, 1.15f);

        /// <summary>The point light this fill drives (null when the component was added by hand).</summary>
        public Light Fill { get; private set; }

        /// <summary>Idempotent: adds (or returns) a "CharacterFillLight" child with a shadowless realtime point light.</summary>
        public static CharacterFillLight Attach(GameObject characterRoot)
        {
            if (characterRoot == null) return null;
            CharacterFillLight[] existing = characterRoot.GetComponentsInChildren<CharacterFillLight>(true);
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++) if (existing[i] != null) return existing[i];
            }
            GameObject go = new GameObject(ChildName);
            go.transform.SetParent(characterRoot.transform, false);
            go.transform.localPosition = FillLocalOffset;
            go.transform.localRotation = Quaternion.identity;
            go.layer = characterRoot.layer;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = FillColor;
            l.intensity = FillIntensity;
            l.range = FillRange;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            CharacterFillLight fill = go.AddComponent<CharacterFillLight>();
            fill.Fill = l;
            return fill;
        }

        private void Awake()
        {
            if (Fill == null) Fill = GetComponent<Light>();
        }
    }
}
