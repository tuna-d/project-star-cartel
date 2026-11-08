namespace StarCartel.Interaction
{
    /// <summary>The hint shown during AI turns that names how to make them go faster.</summary>
    public static class SpeedUpHint
    {
        /// <summary>
        /// "Hold SPACE to speed up", naming <paramref name="key"/> (as the input binding displays it); on a touch screen, or
        /// without a key, "Hold to speed up".
        /// </summary>
        public static string Text(string key, bool touch) =>
            touch || string.IsNullOrEmpty(key) ? "Hold to speed up" : $"Hold {key.ToUpperInvariant()} to speed up";
    }
}
