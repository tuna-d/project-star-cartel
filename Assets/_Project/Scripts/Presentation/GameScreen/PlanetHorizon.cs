using PrimeTween;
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

        private CanvasGroup _stars;
        private Tween _twinkle;
        private ScreenRenderer _renderer;
        private bool _moving;

        private void Awake()
        {
            gameObject.AddComponent<TableSurface>().Build(spaceSprite, starsTexture);
            var rim = Ui.Panel("Planet rim", transform, Color.white, rimSprite);
            rim.type = Image.Type.Simple;
            rim.rectTransform.anchorMin = Vector2.zero;
            rim.rectTransform.anchorMax = new Vector2(1f, 0f);
            rim.rectTransform.pivot = Vector2.zero;
            rim.rectTransform.offsetMin = Vector2.zero;
            rim.rectTransform.offsetMax = new Vector2(0f, 360f);
            // TableSurface builds its layers in Awake; the rim stays above them.
            rim.transform.SetAsLastSibling();
            _stars = transform.Find("Stars near").gameObject.AddComponent<CanvasGroup>();
            _renderer = GetComponentInParent<ScreenRenderer>();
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
