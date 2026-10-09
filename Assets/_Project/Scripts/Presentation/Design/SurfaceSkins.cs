using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Gives the <see cref="Image"/> it sits on the glass panel sprite when the scene starts. The sprite is generated in
    /// code, so a scene built in the Editor cannot keep it; this component puts it on at runtime.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class GlassSkin : MonoBehaviour
    {
        private void Awake()
        {
            var image = GetComponent<Image>();
            image.sprite = Surfaces.Glass;
            image.type = Image.Type.Sliced;
        }
    }

    /// <summary>
    /// Fills its rectangle with the table: deep space lit from the middle, and two layers of stars that tile at different
    /// scales. Built when the scene starts, from the generated <see cref="Surfaces"/>.
    /// </summary>
    public sealed class TableSurface : MonoBehaviour
    {
        /// <summary>How many times the star tile repeats across the canvas (width, height) for the far and the near layer.</summary>
        private static readonly Vector2 FarTiles = new Vector2(11f, 6.2f);
        private static readonly Vector2 NearTiles = new Vector2(5.5f, 3.1f);

        private void Awake()
        {
            if (transform.childCount > 0) return;
            var space = Ui.Panel("Space", transform, Color.white);
            space.sprite = Surfaces.Table;
            Ui.Stretch(space.rectTransform);
            Stars("Stars far", FarTiles, new Vector2(0.37f, 0.21f), 0.45f);
            Stars("Stars near", NearTiles, Vector2.zero, 0.9f);
        }

        private void Stars(string name, Vector2 tiles, Vector2 offset, float alpha)
        {
            var stars = Ui.Rect(name, transform, typeof(RawImage)).GetComponent<RawImage>();
            stars.texture = Surfaces.Stars;
            stars.uvRect = new Rect(offset, tiles);
            stars.color = new Color(1f, 1f, 1f, alpha);
            stars.raycastTarget = false;
            Ui.Stretch(stars.rectTransform);
        }
    }
}
