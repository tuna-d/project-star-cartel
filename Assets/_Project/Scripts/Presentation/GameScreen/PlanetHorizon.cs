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
        [SerializeField] private Sprite ambientGlowSprite;
        [Tooltip("One picture per ShipKind, in the order of the enum (Art/Placeholders/ship-*.png).")]
        [SerializeField] private Sprite[] shipSprites;

        private CanvasGroup _stars;
        private Tween _twinkle;
        private ScreenRenderer _renderer;
        private RectTransform _rim;
        private bool _moving;

        private void Awake()
        {
            gameObject.AddComponent<TableSurface>().Build(spaceSprite, starsTexture);
            var ambient = Ui.Stretch(Ui.Rect("Ambient sky", transform));
            ambient.gameObject.AddComponent<HorizonAmbient>().Build(ringedPlanetSprite, ambientMoonSprite,
                asteroidSprite, satelliteSprite, ambientGlowSprite);
            if (shipSprites != null && shipSprites.Length == ShipSpecs.Count)
                Ui.Stretch(Ui.Rect("Sky traffic", transform)).gameObject.AddComponent<SkyTraffic>().Build(shipSprites, ambientGlowSprite);
            var rim = Ui.Panel("Planet rim", transform, Color.white, rimSprite);
            rim.type = Image.Type.Simple;
            rim.rectTransform.anchorMin = Vector2.zero;
            rim.rectTransform.anchorMax = new Vector2(1f, 0f);
            rim.rectTransform.pivot = Vector2.zero;
            rim.rectTransform.offsetMin = Vector2.zero;
            rim.rectTransform.offsetMax = Vector2.zero;
            _rim = rim.rectTransform;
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
            if (_rim == null) return;
            var rect = ((RectTransform)transform).rect;
            _rim.anchorMax = new Vector2(1f, LayoutRule.ForShape(rect.width, rect.height) == ScreenLayout.Portrait ? PortraitRimShare : LandscapeRimShare);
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
