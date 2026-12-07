using PrimeTween;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The backdrop reaches outside the safe area; all interactive scene elements remain inside it.</summary>
    public sealed class PlanetHorizon : MonoBehaviour
    {
        [Tooltip("Placeholders in Art/Placeholders, see docs/art-list.md.")]
        [SerializeField] private Sprite spaceSprite;
        [SerializeField] private Texture2D starsTexture;
        [SerializeField] private Sprite rimSprite;
        [SerializeField] private Sprite ringedPlanetSprite;
        [SerializeField] private Sprite ambientMoonSprite;
        [SerializeField] private Sprite asteroidSprite;
        [SerializeField] private Sprite satelliteSprite;
        public Sprite SatelliteSprite => satelliteSprite;
        [SerializeField] private Sprite ambientGlowSprite;
        [Tooltip("One picture per ShipKind, in the order of the enum (Art/Placeholders/ship-*.png).")]
        [SerializeField] private Sprite[] shipSprites;

        private CanvasGroup _stars;
        private Tween _twinkle;
        private ScreenRenderer _renderer;
        private RectTransform _rim;
        private bool _moving;

        /// <summary>
        /// The backdrop's layers draw from Canvases of their own, bottom to top, all behind the screen's own content (order 0):
        /// the moving ones (the ambience, Sky Traffic) no longer rebuild the main game Canvas every frame. They catch no clicks,
        /// so none has a raycaster.
        /// </summary>
        private const int SurfaceOrder = -40, AmbientOrder = -39, TrafficOrder = -38, RimOrder = -37;

        private void Awake()
        {
            Ui.OwnCanvas(gameObject, SurfaceOrder);
            gameObject.AddComponent<TableSurface>().Build(spaceSprite, starsTexture);
            var ambient = Ui.Stretch(Ui.Rect("Ambient sky", transform));
            Ui.OwnCanvas(ambient.gameObject, AmbientOrder);
            ambient.gameObject.AddComponent<HorizonAmbient>().Build(ringedPlanetSprite, ambientMoonSprite,
                asteroidSprite, satelliteSprite, ambientGlowSprite);
            if (shipSprites != null && shipSprites.Length == ShipSpecs.Count)
            {
                var traffic = Ui.Stretch(Ui.Rect("Sky traffic", transform));
                Ui.OwnCanvas(traffic.gameObject, TrafficOrder);
                traffic.gameObject.AddComponent<SkyTraffic>().Build(shipSprites, ambientGlowSprite);
            }
            var rim = Ui.Panel("Planet rim", transform, Color.white, rimSprite);
            rim.type = Image.Type.Simple;
            rim.rectTransform.anchorMin = rim.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            rim.rectTransform.pivot = new Vector2(0.5f, 0f);
            rim.rectTransform.anchoredPosition = Vector2.zero;
            _rim = rim.rectTransform;
            Ui.OwnCanvas(rim.gameObject, RimOrder);
            FitRim();
            // TableSurface builds its layers in Awake; the rim stays above them.
            rim.transform.SetAsLastSibling();
            _stars = transform.Find("Stars near").gameObject.AddComponent<CanvasGroup>();
            _renderer = GetComponentInParent<ScreenRenderer>();
        }

        /// <summary>The planet fills this share of the screen's height, so the hand rests on its rim in both layouts.</summary>
        private const float LandscapeRimShare = 0.40f;
        private const float PortraitRimShare = 0.29f;

        private void OnRectTransformDimensionsChange() => FitRim();

        private void FitRim()
        {
            if (_rim == null || rimSprite == null) return;
            var rect = ((RectTransform)transform).rect;
            _rim.sizeDelta = RimSize(rect.size, rimSprite, DeviceLayout.LayoutOf(this, rect.width, rect.height));
        }

        /// <summary>The same centred, evenly scaled planet rim on the game screen and the splash.</summary>
        public static Vector2 RimSize(Vector2 screen, Sprite sprite, ScreenLayout? layout = null)
        {
            // The planet keeps its picture's shape and sits centred on the bottom edge, so its curve is symmetric. It stands at
            // the share of the height that the hand rests on, and grows evenly (never stretches) if that would leave a side edge in view.
            var share = (layout ?? LayoutRule.ForGameShape(screen.x, screen.y)) == ScreenLayout.Portrait ? PortraitRimShare : LandscapeRimShare;
            var aspect = sprite.rect.width / sprite.rect.height;
            var width = Mathf.Max(screen.y * share * aspect, screen.x);
            return new Vector2(width, width / aspect);
        }

        private void Update()
        {
            var moving = _renderer != null && !_renderer.ReduceMotion;
            if (moving == _moving) return;
            _moving = moving;
            _twinkle.Stop();
            _stars.alpha = 1f;
            if (moving) _twinkle = Tween.Alpha(_stars, 0.55f, 1f, 3f, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);
        }

        private void OnDestroy() => _twinkle.Stop();
    }

}
