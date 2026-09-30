namespace StarCartel.Interaction
{
    /// <summary>How the game writes Crystal amounts.</summary>
    public static class Crystals
    {
        /// <summary>A Crystal amount, number first (the text fallback of <c>5◆</c>, whose glyph our fonts lack).</summary>
        public static string Format(int amount) => $"{amount} Cr";
    }
}
