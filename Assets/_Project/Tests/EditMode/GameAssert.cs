using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>Assertions shared by the <see cref="Game"/> tests.</summary>
    internal static class GameAssert
    {
        public static GameResult Accepted(Game game, Command command)
        {
            var result = game.Execute(command);
            Assert.IsTrue(result.Accepted, result.RejectionReason);
            return result;
        }

        public static void RejectedWithoutChange(Game game, Command command)
        {
            var before = Snapshot(game);
            var result = game.Execute(command);

            Assert.IsFalse(result.Accepted);
            Assert.IsNotEmpty(result.RejectionReason);
            Assert.IsEmpty(result.Events);
            Assert.AreEqual(before, Snapshot(game));
        }

        /// <summary>Everything any player can see, flattened into one comparable string.</summary>
        private static string Snapshot(Game game)
        {
            var parts = new List<string>
            {
                game.ActivePlayer.ToString(),
                game.PendingDecision?.ToString() ?? "-",
                game.Winner?.ToString() ?? "-",
                game.ViewFor(new PlayerId(0)).PlaysThisTurn.ToString(),
            };
            for (var i = 0; i < game.PlayerCount; i++)
            {
                var player = new PlayerId(i);
                var view = game.ViewFor(player);
                parts.Add(Ids(view.Hand));
                parts.Add($"{view.DrawPileSize}/{view.DiscardPileSize}");
                parts.Add(Ids(view.Vaults[player]));
                parts.Add(string.Join(";", view.Tables[player].Select(g => $"{g.System}:{Ids(g.Cards)}+{g.SpaceStation?.InstanceId}+{g.OrbitalColony?.InstanceId}")));
            }
            return string.Join("|", parts);
        }

        private static string Ids(IEnumerable<Card> cards) => string.Join(",", cards.Select(c => c.InstanceId));
    }
}
