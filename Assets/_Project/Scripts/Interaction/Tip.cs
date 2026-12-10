using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The short hints the game shows once, the first time the thing they explain happens to a Human Player in a real game.</summary>
    public enum Tip
    {
        /// <summary>The first time the Human Player is asked to pay.</summary>
        FirstPayment,

        /// <summary>The first time a Dual Planet is in their hand.</summary>
        DualPlanet,

        /// <summary>The first time a Rogue Planet is in their hand.</summary>
        RoguePlanet,

        /// <summary>The first time they hold more cards than the Hand limit allows at the end of a turn.</summary>
        HandLimit,

        /// <summary>The first time a Shields Window opens for them.</summary>
        ShieldsWindow,

        /// <summary>The first time an opponent is at Match Point.</summary>
        MatchPoint,
    }

    /// <summary>The words of each <see cref="Tip"/>.</summary>
    public static class TipText
    {
        private static readonly Dictionary<Tip, (string Title, string Body)> Words = new Dictionary<Tip, (string, string)>
        {
            [Tip.FirstPayment] = ("Paying",
                "Pick cards from your Vault or Table worth at least what you owe. No change is given, so extra is lost."),
            [Tip.DualPlanet] = ("Dual Planet",
                "A Dual Planet fits either of the two Star Systems printed on it. You can move it later, as a play."),
            [Tip.RoguePlanet] = ("Rogue Planet",
                "A Rogue Planet fits any Star System with room for it, or waits on your Table. Nobody can take it on its own."),
            [Tip.HandLimit] = ("Hand limit",
                $"You may keep {CoreInfo.MaxHandSizeAtTurnEnd} cards when your turn ends. Play cards first, then discard the rest."),
            [Tip.ShieldsWindow] = ("Shields Window",
                "Raise Shields to cancel this action, or let it through. It waits for your answer; with a Turn Timer it goes through on its own when the ring runs out."),
            [Tip.MatchPoint] = ("Match Point", "An opponent holds two Complete Systems: one more and they win."),
        };

        public static string TitleOf(Tip tip) => WordsOf(tip).Title;

        public static string BodyOf(Tip tip) => WordsOf(tip).Body;

        private static (string Title, string Body) WordsOf(Tip tip) =>
            Words.TryGetValue(tip, out var words) ? words : throw new ArgumentOutOfRangeException(nameof(tip), tip, null);
    }

    /// <summary>
    /// Whether Tips are on and which of them the player has been shown, kept for as long as the game is installed (see
    /// <see cref="Settings"/>). A Tip is shown once: <see cref="MarkSeen"/> remembers it, <see cref="Reset"/> forgets them all.
    /// </summary>
    public sealed class TipBook
    {
        private readonly HashSet<Tip> _seen = new HashSet<Tip>();

        /// <summary>Whether Tips are shown at all; on by default.</summary>
        public bool On { get; set; } = true;

        /// <summary>The Tips shown so far.</summary>
        public IReadOnlyCollection<Tip> Seen => _seen;

        public bool IsSeen(Tip tip) => _seen.Contains(tip);

        public void MarkSeen(Tip tip) => _seen.Add(tip);

        /// <summary>Forgets every Tip shown, so each is shown again. Leaves <see cref="On"/> as it is.</summary>
        public void Reset() => _seen.Clear();

        /// <summary>The seen Tips as they are stored: their names, comma separated.</summary>
        internal string StoreSeen() => string.Join(",", _seen.OrderBy(t => (int)t));

        /// <summary>Takes the Tips named in <paramref name="text"/> as seen; names that are not Tips are left out.</summary>
        internal void LoadSeen(string text)
        {
            foreach (var name in (text ?? "").Split(','))
                if (Enum.TryParse(name.Trim(), out Tip tip) && Enum.IsDefined(typeof(Tip), tip)) _seen.Add(tip);
        }
    }
}
