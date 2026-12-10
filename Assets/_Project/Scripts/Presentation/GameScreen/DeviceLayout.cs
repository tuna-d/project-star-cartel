using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Fits the game screen to the device: asks the <see cref="LayoutRule"/> which <see cref="ScreenLayout"/> to use from
    /// the real platform, screen and window, places the <see cref="GameAreas"/> for it, sets the canvas scaling for it,
    /// locks the orientation of a phone or tablet, and keeps everything inside the safe area (notch, rounded corners,
    /// system bars). A computer or a browser window follows resizing live; a phone or tablet decides once at start and
    /// stays in the orientation it locked, so turning the device does not reflow the screen.
    /// <see cref="Simulate"/> stands in for the device in tests.
    /// </summary>
    public sealed class DeviceLayout : MonoBehaviour
    {
        /// <summary>The canvas units a landscape screen is designed in: the height and width it is scaled from.</summary>
        public static readonly Vector2 LandscapeReference = new Vector2(1920f, 1080f);

        /// <summary>The canvas units a portrait screen is designed in; a tall phone gets more height than this, never less width.</summary>
        public static readonly Vector2 PortraitReference = new Vector2(720f, 1280f);

        private const float WideHandMinAspect = 1.5f;

        [Tooltip("Holds every control; sized to the safe area.")]
        [SerializeField] private RectTransform safeArea;
        [Tooltip("Holds the Handoff Screen and the pause menu over everything else; sized to the safe area like the other, so their controls stay inside it while their backdrops reach over the whole screen.")]
        [SerializeField] private RectTransform overlaySafeArea;
        [SerializeField] private CanvasScaler scaler;
        [SerializeField] private GameAreas areas;

        private bool _applied;
        private bool _simulating;
        private DevicePlatform _simulatedPlatform;
        private float _simulatedShorterSideDp;
        private Vector2Int _simulatedWindow;
        private Rect _simulatedSafeArea;
        private LayoutChoice? _mobileChoice;
        private Rect _normalizedSafeArea = new Rect(0f, 0f, 1f, 1f);
        private bool _orientationLocked;

        /// <summary>The layout in use.</summary>
        public ScreenLayout Layout { get; private set; }

        /// <summary>Whether the window uses landscape controls with less horizontal room for the hand.</summary>
        public bool IsNarrowLandscape { get; private set; }

        /// <summary>The orientation the device is locked to, or <see cref="OrientationLock.None"/>.</summary>
        public OrientationLock Lock { get; private set; }

        /// <summary>Grows each time the layout or the safe area changes, so a screen can tell it must be drawn again.</summary>
        public int Version { get; private set; }

        /// <summary>The safe area as it was last applied, as fractions of the screen with the origin at the bottom left.</summary>
        public Rect SafeAreaFraction => _normalizedSafeArea;

        /// <summary>The container of the controls, as large as the safe area.</summary>
        public RectTransform SafeArea => safeArea;

        public GameAreas Areas => areas;

        /// <summary>
        /// The layout of the game screen that <paramref name="part"/> is a part of, so a part placed for a layout agrees with the one
        /// <see cref="LayoutRule.Choose"/> picked for the device (a tablet held portrait keeps its rule). A part outside any game screen
        /// (the splash, a test) goes by the shape of its area, with the rule a computer's window follows.
        /// </summary>
        public static ScreenLayout LayoutOf(Component part, float width, float height) =>
            part != null && part.GetComponentInParent<DeviceLayout>(true) is DeviceLayout device
                ? device.Layout
                : LayoutRule.ForGameShape(width, height);

        private void Awake() => Refresh();

        private void OnDestroy()
        {
            // The menus are drawn for a landscape screen: leaving the game gives a phone's screen back to them.
            if (_orientationLocked) Screen.orientation = ScreenOrientation.LandscapeLeft;
        }

        /// <summary>
        /// Takes in the device as it is now. Returns whether the layout or the safe area changed, in which case
        /// <see cref="Version"/> grew and the screen must be drawn again.
        /// </summary>
        public bool Refresh()
        {
            var platform = _simulating ? _simulatedPlatform : CurrentPlatform();
            var window = _simulating ? _simulatedWindow : new Vector2Int(Screen.width, Screen.height);
            var choice = Choose(platform, window);
            var changed = false;
            Lock = choice.Lock;

            if (!_applied || choice.Layout != Layout)
            {
                Layout = choice.Layout;
                ApplyLayout();
                changed = true;
            }
            var narrowLandscape = Layout == ScreenLayout.Landscape && window.y > 0 && window.x < WideHandMinAspect * window.y;
            if (narrowLandscape != IsNarrowLandscape)
            {
                IsNarrowLandscape = narrowLandscape;
                changed = true;
            }
            if (!_applied) ApplyOrientationLock();
            _applied = true;

            var safe = SafeFraction(window);
            if (!Approximately(safe, _normalizedSafeArea) || changed)
            {
                _normalizedSafeArea = safe;
                FitToSafeArea(safeArea, safe);
                FitToSafeArea(overlaySafeArea, safe);
                changed = true;
            }
            if (changed) Version++;
            return changed;
        }

        /// <summary>Stands in for the device: its platform, the shorter side of its screen in dp, its window in pixels and its safe area in window pixels.</summary>
        public void Simulate(DevicePlatform platform, float shorterSideDp, Vector2Int window, Rect safeAreaPixels)
        {
            _simulating = true;
            _simulatedPlatform = platform;
            _simulatedShorterSideDp = shorterSideDp;
            _simulatedWindow = window;
            _simulatedSafeArea = safeAreaPixels;
            _mobileChoice = null;
            Refresh();
        }

        /// <summary>Goes back to the real device.</summary>
        public void StopSimulating()
        {
            _simulating = false;
            _mobileChoice = null;
            Refresh();
        }

        private LayoutChoice Choose(DevicePlatform platform, Vector2Int window)
        {
            // A phone or tablet decides once. The orientation lock holds the screen in one shape, so turning the device must
            // not reflow the screen; the window may still report the other shape for a moment while the rotation is in flight.
            if (platform == DevicePlatform.Mobile && _mobileChoice.HasValue) return _mobileChoice.Value;
            var choice = LayoutRule.Choose(platform, ShorterSideDp(window), window.x, window.y);
            if (platform == DevicePlatform.Mobile) _mobileChoice = choice;
            return choice;
        }

        private float ShorterSideDp(Vector2Int window)
        {
            if (_simulating) return _simulatedShorterSideDp;
            var dpi = Screen.dpi > 0f ? Screen.dpi : 160f;
            return Mathf.Min(window.x, window.y) / (dpi / 160f);
        }

        private static DevicePlatform CurrentPlatform()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.Android:
                case RuntimePlatform.IPhonePlayer:
                    return DevicePlatform.Mobile;
                case RuntimePlatform.WebGLPlayer:
                    return DevicePlatform.Web;
                default:
                    return DevicePlatform.Desktop;
            }
        }

        private Rect SafeFraction(Vector2Int window)
        {
            if (window.x <= 0 || window.y <= 0) return new Rect(0f, 0f, 1f, 1f);
            var pixels = _simulating ? _simulatedSafeArea : Screen.safeArea;
            var min = new Vector2(Mathf.Clamp01(pixels.xMin / window.x), Mathf.Clamp01(pixels.yMin / window.y));
            var max = new Vector2(Mathf.Clamp01(pixels.xMax / window.x), Mathf.Clamp01(pixels.yMax / window.y));
            if (max.x <= min.x || max.y <= min.y) return new Rect(0f, 0f, 1f, 1f);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void FitToSafeArea(RectTransform container, Rect safe)
        {
            if (container == null) return;
            container.anchorMin = safe.min;
            container.anchorMax = safe.max;
            container.offsetMin = container.offsetMax = Vector2.zero;
        }

        private static bool Approximately(Rect a, Rect b) =>
            Mathf.Approximately(a.xMin, b.xMin) && Mathf.Approximately(a.yMin, b.yMin)
            && Mathf.Approximately(a.xMax, b.xMax) && Mathf.Approximately(a.yMax, b.yMax);

        private void ApplyLayout()
        {
            var portrait = Layout == ScreenLayout.Portrait;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = portrait ? PortraitReference : LandscapeReference;
            // A portrait screen keeps its width, so text stays as readable as on the narrowest phone; a landscape one balances both sides.
            scaler.matchWidthOrHeight = portrait ? 0f : 0.5f;
            areas.Apply(Layout);
            var renderer = GetComponent<ScreenRenderer>();
            if (renderer != null) renderer.RememberTurnRow();
        }

        private void ApplyOrientationLock()
        {
            if (_simulating || Lock == OrientationLock.None || Application.isEditor) return;
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = false;
            Screen.orientation = Lock == OrientationLock.Portrait ? ScreenOrientation.Portrait : ScreenOrientation.LandscapeLeft;
            _orientationLocked = true;
        }
    }
}
