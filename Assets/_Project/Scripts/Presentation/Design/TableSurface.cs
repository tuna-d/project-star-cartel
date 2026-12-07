using StarCartel.Interaction;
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
        /// <summary>How many times the star tile repeats along the longer side of the canvas for the far and the near layer; the tiles stay square.</summary>
        private const float FarTiles = 11f;
        private const float NearTiles = 5.5f;

        /// <summary>In a tall window the space image is this wide as a share of the height (centred, the sides cut off), so the nebulae are not squeezed into streaks.</summary>
        private const float PortraitSpaceWidthShare = 0.75f;

        /// <summary>Where the far layer starts in the star tile (as a share of it), so the two layers do not line up their brightest stars.</summary>
        private static readonly Vector2 FarLayerOffset = new Vector2(0.37f, 0.21f);

        private RawImage _far, _near;
        private RectTransform _space;

        public void Build(Sprite space, Texture stars)
        {
            if (transform.childCount > 0) return;
            var image = Ui.Panel("Space", transform, Color.white);
            image.sprite = space != null ? space : Surfaces.Table;
            Ui.Stretch(image.rectTransform);
            _space = image.rectTransform;
            if (stars == null) stars = Surfaces.Stars;
            _far = Stars("Stars far", stars, 0.35f);
            _near = Stars("Stars near", stars, 0.75f);
            Fit();
        }

        private RawImage Stars(string name, Texture texture, float alpha)
        {
            var stars = Ui.Rect(name, transform, typeof(RawImage)).GetComponent<RawImage>();
            stars.texture = texture;
            stars.color = new Color(1f, 1f, 1f, alpha);
            stars.raycastTarget = false;
            Ui.Stretch(stars.rectTransform);
            return stars;
        }

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (_far == null) return;
            var rect = ((RectTransform)transform).rect;
            var longer = Mathf.Max(rect.width, rect.height, 1f);
            if (_space != null)
            {
                var portrait = DeviceLayout.LayoutOf(this, rect.width, rect.height) == ScreenLayout.Portrait;
                var width = portrait ? Mathf.Max(rect.width, rect.height * PortraitSpaceWidthShare) : rect.width;
                _space.anchorMin = _space.anchorMax = _space.pivot = new Vector2(0.5f, 0.5f);
                _space.anchoredPosition = Vector2.zero;
                _space.sizeDelta = new Vector2(width, rect.height);
            }
            _far.uvRect = new Rect(FarLayerOffset.x, FarLayerOffset.y, rect.width / longer * FarTiles, rect.height / longer * FarTiles);
            _near.uvRect = new Rect(0f, 0f, rect.width / longer * NearTiles, rect.height / longer * NearTiles);
        }
    }
}
