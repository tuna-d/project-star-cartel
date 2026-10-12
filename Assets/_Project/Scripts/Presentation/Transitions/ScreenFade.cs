using PrimeTween;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The shared fade between scenes: the screen fades to the background colour, the scene changes under it, and the new scene
    /// fades in. Lives on its own overlay canvas that survives scene changes and is made the first time a fade is asked for.
    /// While the screen fades out it keeps clicks from the scene about to go; while the next scene fades in it lets them through.
    /// Timed on the unscaled clock: a game paused when it is left has game time stopped.
    /// </summary>
    public sealed class ScreenFade : MonoBehaviour
    {
        /// <summary>How long the screen takes to fade out, and the next scene to fade in.</summary>
        public const float Duration = Tokens.Motion.SceneFadeDuration;

        /// <summary>A short wait after the new scene loaded, so that the time the load took is not counted as fade.</summary>
        private const float SettleTime = 0.05f;

        private static ScreenFade _instance;

        private CanvasGroup _group;
        private GraphicRaycaster _blocker;
        private Tween _tween;
        private string _scene;

        /// <summary>Whether a scene change is under way: the screen fading out, or the next scene fading in.</summary>
        public static bool IsFading => _instance != null && _instance._busy;

        /// <summary>How covered the screen is: 0 clear, 1 the background colour.</summary>
        public static float Alpha => _instance != null ? _instance._group.alpha : 0f;

        private bool _busy;

        /// <summary>Fades out, opens <paramref name="scene"/>, and fades in. Does nothing while another change is under way.</summary>
        public static void Load(string scene)
        {
            if (_instance == null) _instance = Create();
            _instance.Begin(scene);
        }

        private static ScreenFade Create()
        {
            var canvasObject = new GameObject("Screen fade", typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(ScreenFade));
            DontDestroyOnLoad(canvasObject);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            var cover = Ui.Panel("Cover", canvasObject.transform, Tokens.Colors.Background);
            cover.raycastTarget = true;
            Ui.Stretch(cover.rectTransform);

            var fade = canvasObject.GetComponent<ScreenFade>();
            fade._group = canvasObject.GetComponent<CanvasGroup>();
            fade._group.alpha = 0f;
            fade._blocker = canvasObject.GetComponent<GraphicRaycaster>();
            fade._blocker.enabled = false;
            return fade;
        }

        private void Begin(string scene)
        {
            if (_busy) return;
            _busy = true;
            _scene = scene;
            _blocker.enabled = true;
            _tween = Tween.Alpha(_group, _group.alpha, 1f, Duration, Ease.OutCubic, useUnscaledTime: true);
            _tween.OnComplete(OpenScene, warnIfTargetDestroyed: false);
        }

        private void OpenScene()
        {
            SceneManager.sceneLoaded += FadeIn;
            SceneManager.LoadScene(_scene);
        }

        private void FadeIn(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= FadeIn;
            _blocker.enabled = false;
            _tween = Tween.Alpha(_group, 1f, 0f, Duration, Ease.InCubic, startDelay: SettleTime, useUnscaledTime: true);
            _tween.OnComplete(() => _busy = false, warnIfTargetDestroyed: false);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= FadeIn;
            if (_tween.isAlive) _tween.Stop();
            if (_instance == this) _instance = null;
        }
    }
}
