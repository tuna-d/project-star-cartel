using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Whether the developer tools are offered: the main menu's developer settings (fixed seed, open hands, auto-play,
    /// scenarios) and the auto-play key in game. They are in the Editor and in development builds, and left out of a
    /// release build, so a normal game there never meets them.
    /// </summary>
    public static class DeveloperTools
    {
        public static bool Available => Debug.isDebugBuild;
    }
}
