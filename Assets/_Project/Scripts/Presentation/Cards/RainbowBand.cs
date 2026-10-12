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

        /// <summary>The number of colour stops, evenly spaced from the band's left edge to its right.</summary>
        public static int StopCount => Stops.Length;

        /// <summary>The colour at stop <paramref name="index"/>.</summary>
        public static Color Stop(int index) => Stops[index];

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            for (var i = 0; i < Stops.Length - 1; i++)
            {
                var left = Mathf.Lerp(rect.xMin, rect.xMax, (float)i / (Stops.Length - 1));
                var right = Mathf.Lerp(rect.xMin, rect.xMax, (float)(i + 1) / (Stops.Length - 1));
                var start = vertices.currentVertCount;
                vertices.AddVert(new Vector3(left, rect.yMin), Stops[i], Vector2.zero);
                vertices.AddVert(new Vector3(left, rect.yMax), Stops[i], Vector2.zero);
                vertices.AddVert(new Vector3(right, rect.yMax), Stops[i + 1], Vector2.zero);
                vertices.AddVert(new Vector3(right, rect.yMin), Stops[i + 1], Vector2.zero);
                vertices.AddTriangle(start, start + 1, start + 2);
                vertices.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
