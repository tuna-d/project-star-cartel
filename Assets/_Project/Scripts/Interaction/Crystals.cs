using System.Text.RegularExpressions;

namespace StarCartel.Interaction
{
    /// <summary>How the game writes Crystal amounts.</summary>
    public static class Crystals
    {
        private const string Gem = "<sprite=\"CutGem\" name=\"cut-gem\" tint=1>";
        private static readonly Regex PlainAmount = new Regex(@"(?<![\p{L}\p{N}])(?<amount>\d+)(?:[ \t]+Cr\b|◆)");
        /// <summary>A Crystal amount followed by the Cut Gem sprite, inheriting its TMP text colour.</summary>
        public static string Format(int amount) => $"{amount}{Gem}";

        /// <summary>The Cut Gem in its own colour (<paramref name="gemHex"/>, "RRGGBB"), then the amount in the text colour: the Cash Value badge.</summary>
        public static string FormatGemFirst(int amount, string gemHex) => $"<color=#{gemHex}>{Gem}</color>{amount}";

        /// <summary>For text without TMP sprites: the symbol, or ASCII when even that glyph is unavailable.</summary>
        public static string FormatPlainText(int amount, bool useSymbol = true) => useSymbol ? $"{amount}◆" : $"{amount} Cr";

        /// <summary>Existing card and scenario prose may still store plain amounts; preserve its words when displaying it.</summary>
        public static string ToTmp(string text) => PlainAmount.Replace(text, match => match.Groups["amount"].Value + Gem);
    }
}
