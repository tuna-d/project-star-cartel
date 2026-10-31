using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Eclipse emblem and the outline-glow wordmark, shared by the splash and the main menu: the one look of the wordmark,
    /// and the hand-off that lets the menu start its emblem and wordmark where the splash left them and rise into place.
    /// </summary>
    public static class BrandHandoff
    {
        public const string WordmarkText = "STAR CARTEL";

        /// <summary>The wide tracking of the wordmark, in TMP character spacing.</summary>
        public const float WordmarkSpacing = 100f * 22f / 120f;

        /// <summary>How long the emblem and the wordmark take to rise from the splash into the menu.</summary>
        public const float RiseDuration = 0.8f;

        /// <summary>Where the splash left the emblem and the wordmark: centres as shares of the screen (0 to 1 from its bottom-left), sizes in canvas units.</summary>
        public readonly struct Left
        {
            public readonly Vector2 EmblemCentre;
            public readonly float EmblemSize;
            public readonly Vector2 WordmarkCentre;
            public readonly float WordmarkFontSize;

            public Left(Vector2 emblemCentre, float emblemSize, Vector2 wordmarkCentre, float wordmarkFontSize)
            {
                EmblemCentre = emblemCentre;
                EmblemSize = emblemSize;
                WordmarkCentre = wordmarkCentre;
                WordmarkFontSize = wordmarkFontSize;
            }
        }

        private static Left? _left;

        /// <summary>Whether the splash left a hand-off the menu has not taken yet.</summary>
        public static bool Pending => _left != null;

        public static void Leave(Left left) => _left = left;

        /// <summary>Takes the hand-off, if there is one; it plays once.</summary>
        public static Left? Take()
        {
            var left = _left;
            _left = null;
            return left;
        }

        public static void Clear() => _left = null;

        /// <summary>The centre of <paramref name="rect"/> as a share of <paramref name="screen"/> (0 to 1 from its bottom-left).</summary>
        public static Vector2 ShareOf(RectTransform rect, RectTransform screen)
        {
            var local = screen.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            var size = screen.rect.size;
            return new Vector2((local.x - screen.rect.xMin) / Mathf.Max(1f, size.x), (local.y - screen.rect.yMin) / Mathf.Max(1f, size.y));
        }

        /// <summary>
        /// Gives <paramref name="text"/> the outline-glow look: no face, an accent outline and a soft accent glow, wide tracking.
        /// Returns the material, which the caller destroys.
        /// </summary>
        public static Material StyleWordmark(TMP_Text text, TMP_FontAsset font, Shader shader)
        {
            text.characterSpacing = WordmarkSpacing;
            text.extraPadding = true;
            var material = new Material(font.material) { name = "Outline glow wordmark", shader = shader != null ? shader : font.material.shader };
            material.SetColor("_FaceColor", Color.clear);
            material.SetColor("_OutlineColor", Tokens.Colors.Accent);
            material.SetFloat("_OutlineWidth", 0.08f);
            material.SetColor("_GlowColor", CardPalette.WithAlpha(Tokens.Colors.Accent, 0.45f));
            material.SetFloat("_GlowOffset", 0f);
            material.SetFloat("_GlowOuter", 0.6f);
            material.SetFloat("_GlowPower", 0.75f);
            material.EnableKeyword("GLOW_ON");
            text.fontSharedMaterial = material;
            text.UpdateMeshPadding();
            return material;
        }
    }
}
