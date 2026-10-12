using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Softens the long edges of a card's colour strip (the name plate, a Tax Levy's ribbon). The strip's bands are plain
    /// rectangles with hard edges; when the card sways they turn into pixel stairs that crawl along the outline. The bands stop
    /// <see cref="Inset"/> short of the strip's top and bottom (a padding on its layout group) and this draws, in their colours,
    /// a ramp from solid to clear across <see cref="Inset"/> + <see cref="Reach"/> instead, so the edge is smooth at any angle.
    /// It reaches <see cref="Reach"/> beyond the strip at most, and not at all sideways, so it stays inside the card.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StripEdge : MaskableGraphic
    {
        /// <summary>How far, in canvas units, the bands stop short of the strip's top and bottom.</summary>
        public const float Inset = 1f;

        /// <summary>How far, in canvas units, the ramp reaches beyond the strip's top and bottom.</summary>
        public const float Reach = 0.5f;

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            for (var i = 0; i < transform.childCount; i++)
            {
                var child = (RectTransform)transform.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                var left = child.localPosition.x + child.rect.xMin;
                var right = child.localPosition.x + child.rect.xMax;
                if (child.TryGetComponent<RainbowBand>(out _))
                {
                    var last = RainbowBand.StopCount - 1;
                    for (var stop = 0; stop < last; stop++)
                        Ramp(vertices, rect, Mathf.Lerp(left, right, (float)stop / last), Mathf.Lerp(left, right, (float)(stop + 1) / last),
                            RainbowBand.Stop(stop), RainbowBand.Stop(stop + 1));
                }
                else if (child.TryGetComponent<Image>(out var band))
                    Ramp(vertices, rect, left, right, band.color, band.color);
            }
        }

        /// <summary>The two ramps, above and below the strip, over x from <paramref name="left"/> to <paramref name="right"/>.</summary>
        private static void Ramp(VertexHelper vertices, Rect rect, float left, float right, Color leftColour, Color rightColour)
        {
            Quad(vertices, left, right, rect.yMax - Inset, rect.yMax + Reach, leftColour, rightColour);
            Quad(vertices, left, right, rect.yMin + Inset, rect.yMin - Reach, leftColour, rightColour);
        }

        /// <summary>A quad solid at <paramref name="solidY"/> and clear at <paramref name="clearY"/>.</summary>
        private static void Quad(VertexHelper vertices, float left, float right, float solidY, float clearY, Color leftColour, Color rightColour)
        {
            var start = vertices.currentVertCount;
            vertices.AddVert(new Vector3(left, solidY), leftColour, Vector2.zero);
            vertices.AddVert(new Vector3(left, clearY), Clear(leftColour), Vector2.zero);
            vertices.AddVert(new Vector3(right, clearY), Clear(rightColour), Vector2.zero);
            vertices.AddVert(new Vector3(right, solidY), rightColour, Vector2.zero);
            vertices.AddTriangle(start, start + 1, start + 2);
            vertices.AddTriangle(start, start + 2, start + 3);
        }

        private static Color Clear(Color colour) => new Color(colour.r, colour.g, colour.b, 0f);

        /// <summary>The bands came or went, or took a new place: draw again.</summary>
        private void OnTransformChildrenChanged() => SetVerticesDirty();
    }
}
