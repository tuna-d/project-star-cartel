using PrimeTween;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Splash scene, the first the game opens: the emblem and the wordmark animate in on the background colour, and after
    /// <see cref="Duration"/> seconds the game fades on to the main menu. Any click, tap or key skips the wait. Built in code on
    /// start, in the canvas laid out by Star Cartel → Build Splash Scene.
    /// </summary>
    public sealed class SplashScreen : MonoBehaviour
    {
        /// <summary>How long the splash stays before it moves on by itself.</summary>
        public const float Duration = 2f;

        private const float EmblemSize = 300f;
        private const float WordmarkHeight = 100f;
        private const float Gap = Tokens.Space.Xl;

        /// <summary>The longest step the wait counts, so that the slow first frames of a start do not eat the splash.</summary>
        private const float LongestFrame = 0.1f;

        [Header("Brand")]
        [SerializeField] private Sprite emblem;
        [SerializeField] private Sprite wordmark;

        [Tooltip("The main menu's layered key art, behind the emblem and wordmark; the splash is a plain background while a layer is empty.")]
        [SerializeField] private MenuKeyArtSprites keyArt;

        [Header("Areas")]
        [Tooltip("Covers the whole screen.")]
        [SerializeField] private RectTransform root;

        private InputAction _skip;
        private float _shown;
        private bool _leaving;
        private Sequence _animation;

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
            if (_animation.isAlive) _animation.Stop();
        }

        private void Update()
        {
            _shown += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            if (_shown >= Duration) Leave();
        }

        /// <summary>Fades on to the main menu, once.</summary>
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
            if (keyArt != null && keyArt.Complete) MenuKeyArt.Build(root, keyArt);
            else Ui.Stretch(Ui.Panel("Background", root, Tokens.Colors.Background).rectTransform);

            var wordmarkWidth = WordmarkHeight * wordmark.rect.width / wordmark.rect.height;
            var width = root.rect.width;
            var top = (root.rect.height - (EmblemSize + Gap + WordmarkHeight)) / 2f;

            var emblemImage = Image("Emblem", emblem, (width - EmblemSize) / 2f, top, EmblemSize, EmblemSize);
            var wordmarkImage = Image("Wordmark", wordmark, (width - wordmarkWidth) / 2f, top + EmblemSize + Gap, wordmarkWidth, WordmarkHeight);
            _animation = Animate(emblemImage, wordmarkImage);
        }

        private Image Image(string name, Sprite sprite, float x, float y, float width, float height)
        {
            var image = Ui.Panel(name, root, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            Ui.Place(image.rectTransform, x, y, width, height);
            return image;
        }

        /// <summary>The emblem pops in, the wordmark follows and settles, and the last stretch is left to rest.</summary>
        private static Sequence Animate(Image emblemImage, Image wordmarkImage)
        {
            var clear = new Color(1f, 1f, 1f, 0f);
            emblemImage.color = clear;
            wordmarkImage.color = clear;
            emblemImage.rectTransform.localScale = Vector3.one * 0.7f;
            var settled = wordmarkImage.rectTransform.anchoredPosition;
            wordmarkImage.rectTransform.anchoredPosition = settled + new Vector2(0f, -Tokens.Space.Xl);

            return Sequence.Create(useUnscaledTime: true)
                .Insert(0.1f, Tween.Color(emblemImage, Color.white, 0.45f, Ease.OutCubic, useUnscaledTime: true))
                .Insert(0.1f, Tween.Scale(emblemImage.rectTransform, Vector3.one * 0.7f, Vector3.one, 0.6f, Ease.OutBack, useUnscaledTime: true))
                .Insert(0.6f, Tween.Color(wordmarkImage, Color.white, 0.45f, Ease.OutCubic, useUnscaledTime: true))
                .Insert(0.6f, Tween.UIAnchoredPosition(wordmarkImage.rectTransform, settled, 0.5f, Ease.OutCubic, useUnscaledTime: true));
        }
    }
}
