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
        /// <summary>
        /// Starts or stops the indicator. <paramref name="after"/> says where to draw it while thinking: just after the
        /// end of the status text.
        /// </summary>
        void Set(bool thinking, ThinkingSpot after);
    }

    /// <summary>
    /// Where the status text ends, as fractions of the game's display with the origin at the top left: the point
    /// <see cref="X"/>, <see cref="Y"/> is the end of the text, vertically centred on it, and <see cref="Height"/> is
    /// the text's line height.
    /// </summary>
    public readonly struct ThinkingSpot
    {
        public readonly float X, Y, Height;

        public ThinkingSpot(float x, float y, float height)
        {
            X = x;
            Y = y;
            Height = height;
        }
    }

    /// <summary>For platforms with nothing to tell: does nothing.</summary>
    public sealed class NoThinkingSignal : IThinkingSignal
    {
        public void Set(bool thinking, ThinkingSpot after) { }
    }

    /// <summary>
    /// The web build: calls the page through the plugin <c>Assets/Plugins/WebGL/StarCartelThinking.jslib</c>, which shows
    /// or hides the page's CSS spinner. Only created in the browser, the one place the import exists, so nothing else
    /// ever calls it and no platform conditional is needed.
    /// </summary>
    public sealed class WebThinkingSignal : IThinkingSignal
    {
        [DllImport("__Internal")]
        private static extern void StarCartel_SetThinking(int thinking, float x, float y, float height);

        public void Set(bool thinking, ThinkingSpot after) =>
            StarCartel_SetThinking(thinking ? 1 : 0, after.X, after.Y, after.Height);
    }
}
