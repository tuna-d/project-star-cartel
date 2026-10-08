using System.Runtime.InteropServices;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Tells whatever hosts the game that an AI Player is thinking, so it can show an indicator of its own that keeps
    /// moving while the game's main thread is busy. Presentation picks the implementation once from the platform
    /// (<see cref="GameLaunch.ThinkingSignal"/>), like <see cref="GameLaunch.Capabilities"/>.
    /// </summary>
    public interface IThinkingSignal
    {
        void Set(bool thinking);
    }

    /// <summary>For platforms with nothing to tell: does nothing.</summary>
    public sealed class NoThinkingSignal : IThinkingSignal
    {
        public void Set(bool thinking) { }
    }

    /// <summary>
    /// The web build: calls the page through the plugin <c>Assets/Plugins/WebGL/StarCartelThinking.jslib</c>, which shows
    /// or hides the page's CSS spinner. Only created in the browser, the one place the import exists, so nothing else
    /// ever calls it and no platform conditional is needed.
    /// </summary>
    public sealed class WebThinkingSignal : IThinkingSignal
    {
        [DllImport("__Internal")]
        private static extern void StarCartel_SetThinking(int thinking);

        public void Set(bool thinking) => StarCartel_SetThinking(thinking ? 1 : 0);
    }
}
