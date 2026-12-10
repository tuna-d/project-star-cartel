using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>One player's public Game Summary numbers.</summary>
    public sealed class GameSummaryRow
    {
        public PlayerId Player { get; }
        public int TurnsPlayed { get; }
        public int CrystalsCollected { get; }
        public int PlanetsTaken { get; }
        public int ActionsBlocked { get; }
        public int CompleteSystems { get; }
        public int VaultValue { get; }

        internal GameSummaryRow(PlayerId player, int turnsPlayed, int crystalsCollected, int planetsTaken, int actionsBlocked,
            int completeSystems, int vaultValue)
        {
            Player = player;
            TurnsPlayed = turnsPlayed;
            CrystalsCollected = crystalsCollected;
            PlanetsTaken = planetsTaken;
            ActionsBlocked = actionsBlocked;
            CompleteSystems = completeSystems;
            VaultValue = vaultValue;
        }
    }

    /// <summary>Folds only public events into counters; never retains hands or event history.</summary>
    internal sealed class GameSummary
    {
        private readonly int[] _turns;
        private readonly int[] _crystals;
        private readonly int[] _planets;
        private readonly int[] _blocked;
        public GameSummary(int playerCount)
        {
            _turns = new int[playerCount];
            _crystals = new int[playerCount];
            _planets = new int[playerCount];
            _blocked = new int[playerCount];
        }

        public GameSummaryRow Row(int index, int completeSystems, int vaultValue) =>
            new GameSummaryRow(new PlayerId(index), _turns[index], _crystals[index], _planets[index], _blocked[index],
                completeSystems, vaultValue);

        public GameSummary Copy()
        {
            var copy = new GameSummary(_turns.Length);
            _turns.CopyTo(copy._turns, 0);
            _crystals.CopyTo(copy._crystals, 0);
            _planets.CopyTo(copy._planets, 0);
            _blocked.CopyTo(copy._blocked, 0);
            return copy;
        }
        public void Record(IEnumerable<GameEvent> events)
        {
            foreach (var e in events)
            {
                // Only the player who played Planet Swap took a Planet; its target had one forced on them.
                if (e is PlanetsSwapped swap) _planets[swap.Player.Index]++;
                if (e is SystemInvaded invaded) _planets[invaded.Player.Index] += invaded.Group.Cards.Count;
                // A cancelled chain ends with its target's shield; restored chains emit ActionAccepted instead.
                if (e is ActionCancelled cancelled) _blocked[cancelled.Action.Target.Index]++;
                if (e is PlanetStolen stolen) _planets[stolen.Player.Index]++;
                if (e is TurnStarted turn) _turns[turn.Player.Index]++;
                // PaymentMade is the public settlement of Tax Levies, Bounty and Galactic Gala.
                if (e is PaymentMade payment)
                    _crystals[payment.Creditor.Index] += payment.Cards.Sum(c => c.Definition.CashValue);
            }
        }
    }
}
