using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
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
        public static IReadOnlyList<DisplayResolution> Choices => Settings.ResolutionChoices(Supported, WindowedClientArea);

        private static IEnumerable<DisplayResolution> Supported =>
            Screen.resolutions.Select(r => new DisplayResolution(r.width, r.height));

        /// <summary>The monitor's native size, independent of the current game window.</summary>
        public static DisplayResolution Native => new DisplayResolution(Display.main.systemWidth, Display.main.systemHeight);

        private static DisplayResolution WindowedClientArea
        {
            get
            {
                var workArea = Screen.mainWindowDisplayInfo.workArea;
                var size = workArea.width > 0 && workArea.height > 0
                    ? new DisplayResolution(workArea.width, workArea.height) : Native;
                var frame = WindowFrameSize();
                return new DisplayResolution(Mathf.Max(1, size.Width - frame.x), Mathf.Max(1, size.Height - frame.y));
            }
        }

        /// <summary>
        /// Sets the window to <paramref name="settings"/>' display mode and resolution, as far as <paramref name="capabilities"/>
        /// allow. Fullscreen always fills the monitor at native resolution. A window uses its saved size if it fits,
        /// otherwise its current size or the largest supported smaller size, so the title bar remains visible.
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
            var resolution = fullscreen ? Native
                : settings.DisplayResolutionFor(Native, Current, Supported.ToArray(), WindowedClientArea);
            Screen.SetResolution(resolution.Width, resolution.Height, mode);
        }

        private static Vector2Int WindowFrameSize()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Ask for the resizable Windows player frame even when the current window is still fullscreen.
            const uint overlappedWindow = 0x00CF0000;
            var frame = new WindowRect();
            try
            {
                var dpi = GetDpiForWindow(GetActiveWindow());
                if (dpi != 0 && AdjustWindowRectExForDpi(ref frame, overlappedWindow, false, 0, dpi))
                    return frame.Size;
            }
            catch (EntryPointNotFoundException)
            {
                // Older Windows releases provide the system-DPI variant.
            }
            frame = new WindowRect();
            if (AdjustWindowRectEx(ref frame, overlappedWindow, false, 0)) return frame.Size;
#endif
            return Vector2Int.zero;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect
        {
            public int Left, Top, Right, Bottom;
            public Vector2Int Size => new Vector2Int(Right - Left, Bottom - Top);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool AdjustWindowRectExForDpi(ref WindowRect rect, uint style, bool menu, uint exStyle, uint dpi);

        [DllImport("user32.dll")]
        private static extern bool AdjustWindowRectEx(ref WindowRect rect, uint style, bool menu, uint exStyle);
#endif
    }
}
