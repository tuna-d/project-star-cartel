using System.Collections.Generic;
using System.Linq;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Applies the display mode and resolution of the <see cref="Settings"/> to the game's window, and tells the Settings
    /// screen what the screen supports. What can be changed depends on the <see cref="PlatformCapabilities"/> it is given: a mobile screen is
    /// always the device's own, and a browser only goes fullscreen or back.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>The resolution the game runs at now.</summary>
        public static DisplayResolution Current => new DisplayResolution(Screen.width, Screen.height);

        /// <summary>The resolutions the Settings screen offers: those the screen supports, each once, from the smallest.</summary>
        public static IReadOnlyList<DisplayResolution> Choices =>
            Settings.ResolutionChoices(Screen.resolutions.Select(r => new DisplayResolution(r.width, r.height)));

        /// <summary>
        /// Sets the window to <paramref name="settings"/>' display mode and resolution, as far as <paramref name="capabilities"/>
        /// allow. With no resolution chosen it fills
        /// the screen at the screen's own when fullscreen, and in a window keeps the size it runs at, unless that is the
        /// whole screen: then it takes the largest resolution smaller than the screen, so the window's title bar shows.
        /// </summary>
        public static void Apply(Settings settings, PlatformCapabilities capabilities)
        {
            if (!capabilities.CanChangeDisplayMode) return;
            var fullscreen = settings.DisplayMode == DisplayMode.Fullscreen;
            var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (!capabilities.CanChooseResolution)
            {
                Screen.fullScreenMode = mode;
                return;
            }
            var screen = new DisplayResolution(Display.main.systemWidth, Display.main.systemHeight);
            var resolution = settings.Resolution ?? (fullscreen ? screen : WindowSize(screen));
            Screen.SetResolution(resolution.Width, resolution.Height, mode);
        }

        private static DisplayResolution WindowSize(DisplayResolution screen)
        {
            var current = Current;
            if (current.Width < screen.Width && current.Height < screen.Height) return current;
            var smaller = Choices.Where(r => r.Width < screen.Width && r.Height < screen.Height).ToList();
            return smaller.Count > 0 ? smaller[smaller.Count - 1] : current;
        }
    }
}
