using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Fills its rectangle with the table: deep space lit from the middle, and two layers of stars that tile at different
    /// scales. Built when the scene starts from the art it is given, or else from the generated <see cref="Surfaces"/>.
    /// </summary>
    public sealed class TableSurface : MonoBehaviour
    {
        /// <summary>How many times the star tile repeats across the canvas (width, height) for the far and the near layer.</summary>
        private static readonly Vector2 FarTiles = new Vector2(11f, 6.2f);
        private static readonly Vector2 NearTiles = new Vector2(5.5f, 3.1f);

        public void Build(Sprite space, Texture stars)
        {
            if (transform.childCount > 0) return;
            var image = Ui.Panel("Space", transform, Color.white);
            image.sprite = space != null ? space : Surfaces.Table;
            Ui.Stretch(image.rectTransform);
            if (stars == null) stars = Surfaces.Stars;
            Stars("Stars far", stars, FarTiles, new Vector2(0.37f, 0.21f), 0.45f);
            Stars("Stars near", stars, NearTiles, Vector2.zero, 0.9f);
        }

        private void Stars(string name, Texture texture, Vector2 tiles, Vector2 offset, float alpha)
        {
            var stars = Ui.Rect(name, transform, typeof(RawImage)).GetComponent<RawImage>();
            stars.texture = texture;
            stars.uvRect = new Rect(offset, tiles);
            stars.color = new Color(1f, 1f, 1f, alpha);
            stars.raycastTarget = false;
            Ui.Stretch(stars.rectTransform);
        }
    }
}
