using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A left-to-right rainbow gradient for the right half of an assigned Rogue Planet's band, at any size.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RainbowBand : MaskableGraphic
    {
        private static readonly Color[] Stops =
        {
            CardPalette.Hex("#FF4D4D"), CardPalette.Hex("#FFB547"), CardPalette.Hex("#FFE14D"),
            CardPalette.Hex("#5FD36A"), CardPalette.Hex("#4CC9F0"), CardPalette.Hex("#8C7BFF"),
            CardPalette.Hex("#E257C8"),
        };

        /// <summary>
        /// The gradient cut into its segments between neighbouring colour stops, evenly spaced from <paramref name="left"/> to
        /// <paramref name="right"/>: each is the span of x it covers and the colours at its two ends.
        /// </summary>
        public static IEnumerable<(float Left, float Right, Color LeftColour, Color RightColour)> Segments(float left, float right)
        {
            var last = Stops.Length - 1;
            for (var i = 0; i < last; i++)
                yield return (Mathf.Lerp(left, right, (float)i / last), Mathf.Lerp(left, right, (float)(i + 1) / last), Stops[i], Stops[i + 1]);
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            foreach (var (left, right, leftColour, rightColour) in Segments(rect.xMin, rect.xMax))
            {
                var start = vertices.currentVertCount;
                vertices.AddVert(new Vector3(left, rect.yMin), leftColour, Vector2.zero);
                vertices.AddVert(new Vector3(left, rect.yMax), leftColour, Vector2.zero);
                vertices.AddVert(new Vector3(right, rect.yMax), rightColour, Vector2.zero);
                vertices.AddVert(new Vector3(right, rect.yMin), rightColour, Vector2.zero);
                vertices.AddTriangle(start, start + 1, start + 2);
                vertices.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
