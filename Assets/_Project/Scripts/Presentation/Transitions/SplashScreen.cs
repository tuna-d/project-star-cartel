using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The Eclipse emblem and outline wordmark over the game-screen horizon. Input skips to the main menu.</summary>
    public sealed class SplashScreen : MonoBehaviour
    {
        public const float Duration = 2f;
        private const float EmblemSize = 260f;
        private const float WordmarkSize = 120f;
        private const float Gap = 44f;
        private const float LongestFrame = 0.1f;

        [Header("Brand")]
        [Tooltip("The one replaceable Eclipse placeholder sprite; the app icons and other screens keep their own art.")]
        [SerializeField] private Sprite emblem;
        [SerializeField] private TMP_FontAsset wordmarkFont;
        [SerializeField] private Shader wordmarkShader;
        [Header("Game-screen background")]
        [SerializeField] private Sprite spaceSprite;
        [SerializeField] private Texture2D starsTexture;
        [SerializeField] private Sprite rimSprite;
        [Header("Areas")]
        [SerializeField] private RectTransform root;

        private InputAction _skip;
        private float _shown;
        private bool _leaving;
        private Sequence _animation;
        private Material _wordmarkMaterial;
        private RectTransform _brand, _rim;
        private Image _emblemImage;
        private TMP_Text _wordmark;

        private void Awake()
        {
            Build();
            _skip = new InputAction("Skip", InputActionType.Button);
            _skip.AddBinding("<Keyboard>/anyKey");
            _skip.AddBinding("<Pointer>/press");
            _skip.AddBinding("<Mouse>/leftButton");
            _skip.AddBinding("<Mouse>/rightButton");
            _skip.AddBinding("<Gamepad>/buttonSouth");
            _skip.AddBinding("<Gamepad>/start");
            _skip.performed += _ => Leave();
        }

        private void OnEnable() => _skip.Enable();
        private void OnDisable() => _skip.Disable();

        private void OnDestroy()
        {
            _skip.Dispose();
            _animation.Stop();
            if (_wordmarkMaterial != null) Destroy(_wordmarkMaterial);
        }

        private void Update()
        {
            _shown += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            if (_shown >= Duration) Leave();
        }

        private void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            ScreenFade.Load(GameLaunch.MainMenuScene);
        }

        private void Build()
        {
            Canvas.ForceUpdateCanvases();
            Ui.Clear(root);
            var backdrop = Ui.Stretch(Ui.Rect("Horizon background", root));
            backdrop.gameObject.AddComponent<TableSurface>().Build(spaceSprite, starsTexture);
            var rim = Ui.Panel("Planet rim", backdrop, Color.white, rimSprite);
            rim.type = Image.Type.Simple;
            _rim = rim.rectTransform;
            _rim.anchorMin = _rim.anchorMax = _rim.pivot = new Vector2(0.5f, 0f);
            _rim.anchoredPosition = Vector2.zero;

            _brand = Ui.Rect("Brand", root);
            _brand.anchorMin = _brand.anchorMax = _brand.pivot = new Vector2(0.5f, 0.5f);
            _emblemImage = Ui.Panel("Emblem", _brand, Color.white, emblem);
            _emblemImage.type = Image.Type.Simple;
            _emblemImage.preserveAspect = true;
            _wordmark = Ui.Text("Wordmark", _brand, wordmarkFont, WordmarkSize, Color.white,
                TextAlignmentOptions.Center, "STAR CARTEL");
            _wordmark.characterSpacing = 100f * 22f / WordmarkSize;
            _wordmark.extraPadding = true;
            _wordmarkMaterial = new Material(wordmarkFont.material) { name = "Splash outline glow", shader = wordmarkShader };
            _wordmarkMaterial.SetColor("_FaceColor", Color.clear);
            _wordmarkMaterial.SetColor("_OutlineColor", Tokens.Colors.Accent);
            _wordmarkMaterial.SetFloat("_OutlineWidth", 0.08f);
            _wordmarkMaterial.SetColor("_GlowColor", CardPalette.WithAlpha(Tokens.Colors.Accent, 0.45f));
            _wordmarkMaterial.SetFloat("_GlowOffset", 0f);
            _wordmarkMaterial.SetFloat("_GlowOuter", 0.6f);
            _wordmarkMaterial.SetFloat("_GlowPower", 0.75f);
            _wordmarkMaterial.EnableKeyword("GLOW_ON");
            _wordmark.fontSharedMaterial = _wordmarkMaterial;
            _wordmark.UpdateMeshPadding();
            Fit();

            var group = _brand.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            _brand.localScale = Vector3.one * 0.92f;
            _animation = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(group, 0f, 1f, 0.8f, Ease.OutCubic, useUnscaledTime: true))
                .Group(Tween.Scale(_brand, Vector3.one * 0.92f, Vector3.one, 1.1f, Ease.OutCubic, useUnscaledTime: true));
        }

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (_brand == null) return;
            var size = root.rect.size;
            _rim.sizeDelta = PlanetHorizon.RimSize(size, rimSprite);
            var width = Mathf.Max(1f, Mathf.Min(1600f, size.x - 48f));
            _wordmark.fontSize = WordmarkSize;
            var preferred = _wordmark.GetPreferredValues("STAR CARTEL", Mathf.Infinity, Mathf.Infinity);
            var scale = Mathf.Min(1f, (width - 32f) / Mathf.Max(1f, preferred.x));
            _wordmark.fontSize = WordmarkSize * scale;
            var wordmarkHeight = WordmarkSize * 1.3f * scale;
            var emblemSize = Mathf.Min(EmblemSize, width * 0.5f);
            var gap = Gap * Mathf.Min(1f, size.x / 720f);
            _brand.sizeDelta = new Vector2(width, emblemSize + gap + wordmarkHeight);
            _brand.anchoredPosition = new Vector2(0f, size.y * (80f / 1080f));
            Ui.Place(_emblemImage.rectTransform, (width - emblemSize) / 2f, 0f, emblemSize, emblemSize);
            Ui.Place(_wordmark.rectTransform, 0f, emblemSize + gap, width, wordmarkHeight);
        }
    }
}
