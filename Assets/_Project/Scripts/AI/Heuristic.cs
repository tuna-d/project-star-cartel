using System;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The Normal and Easy policies' hand-written judgement of a <see cref="Position"/> (ADR-0003): how close each player
    /// is to three Complete Systems, how much their Vault and add-ons count, how useful the viewer's hand is (Raise Shields
    /// above all) and how much the opponents threaten, for Normal the one closest to winning most. Higher is better for
    /// the viewer.
    /// </summary>
    internal static class Heuristic
    {
        /// <summary>A player who holds three Complete Systems has won; nothing else comes close.</summary>
        public const double Win = 1000;

        /// <summary>A move a policy scores at least this leads to a win; nothing else comes close.</summary>
        public const double Winning = Win / 2;

        private const double CompleteSystem = 20;

        /// <summary>How sharply a Star System's worth grows as it fills up: each Planet is worth more than the last.</summary>
        private const double ProgressExponent = 1.6;

        /// <summary>What holding one Complete System short of winning adds.</summary>
        private const double OneShortOfWinning = 12;

        /// <summary>Planets beyond a Complete System only start another one.</summary>
        private const double ExtraPlanet = 1;

        /// <summary>
        /// What an Unassigned Rogue Planet counts: as much as one in hand, since it is as safe from theft and waits for a
        /// Planet to join, which it can do without a play of its own.
        /// </summary>
        private const double UnassignedRoguePlanet = 2;

        /// <summary>How much an add-on's Tax counts on top of its Cash Value.</summary>
        private const double AddOnTaxWeight = 0.5;

        /// <summary>How much an opponent's strength counts against the viewer's.</summary>
        private const double OpponentWeight = 0.8;

        /// <summary>How much of the threat comes from the strongest opponent for Normal; the rest from all of them on average.</summary>
        public const double LeaderShare = 0.5;

        /// <summary>A leader share for Easy, which ignores who is about to win: the threat is the opponents' average strength.</summary>
        public const double NoLeaderShare = 0;

        /// <summary>What one hidden card in an opponent's hand is guessed to be worth.</summary>
        private const double OpponentHandCard = 1.5;

        // Crystals in the Vault: the first few protect the table from payments and count the most.
        private const int ScarceCash = 8;
        private const int AmpleCash = 20;
        private const double ScarceCashWeight = 1.3;
        private const double SurplusCashWeight = 0.4;

        private static readonly double[][] Progress = BuildProgress();

        /// <summary>How much a Star System with <c>n</c> Planets that is not complete counts, by size: Progress[size][n].</summary>
        private static double[][] BuildProgress()
        {
            var table = new double[6][];
            for (var size = 1; size < table.Length; size++)
            {
                table[size] = new double[size];
                for (var n = 0; n < size; n++) table[size][n] = CompleteSystem * Math.Pow((double)n / size, ProgressExponent);
            }
            return table;
        }

        /// <summary>How good <paramref name="position"/> is for its viewer: their strength less the opponents' threat.</summary>
        /// <param name="leaderShare">
        /// How much of the threat comes from the strongest opponent, from 0 to 1; the rest from all of them on average.
        /// </param>
        public static double Score(Position position, double leaderShare)
        {
            var mine = Strength(position, position.Me);
            double strongest = 0, total = 0;
            var count = 0;
            foreach (var opponent in position.Opponents())
            {
                var strength = Strength(position, opponent);
                strongest = Math.Max(strongest, strength);
                total += strength;
                count++;
            }
            var threat = count == 0 ? 0 : leaderShare * strongest + (1 - leaderShare) * total / count;
            return mine - OpponentWeight * threat;
        }

        /// <summary>How strong a player is: <see cref="Win"/> once they have won, otherwise how much what they hold counts.</summary>
        public static double Strength(Position position, PlayerId player)
        {
            var seat = position[player];
            double value = 0;
            var completes = 0;
            for (var s = 0; s < Holdings.SystemCount; s++)
            {
                var planets = seat.PlanetsIn(s).Count;
                if (planets == 0) continue;
                var size = StarSystems.All[s].Size;
                if (planets >= size)
                {
                    completes++;
                    value += CompleteSystem + (planets - size) * ExtraPlanet;
                }
                else value += Progress[size][planets];
                foreach (var addOn in seat.AddOnsIn(s)) value += AddOnStrength(addOn);
            }
            if (completes >= CoreInfo.CompleteSystemsToWin) return Win;
            if (completes == CoreInfo.CompleteSystemsToWin - 1) value += OneShortOfWinning;

            value += seat.UnassignedRoguePlanets.Count * UnassignedRoguePlanet;
            value += Cash(seat.VaultValue());
            if (player == position.Me)
            {
                foreach (var card in seat.Hand) value += position.HandFactor * InHand(card.Definition);
                value += seat.DrawnValue;
            }
            else value += position.HandFactor * seat.HandSize * OpponentHandCard;
            return value;
        }

        /// <summary>How much <paramref name="crystals"/> in a Vault count.</summary>
        public static double Cash(int crystals)
        {
            var scarce = Math.Min(crystals, ScarceCash);
            var plain = Math.Min(crystals, AmpleCash) - scarce;
            var surplus = Math.Max(0, crystals - AmpleCash);
            return scarce * ScarceCashWeight + plain + surplus * SurplusCashWeight;
        }

        private static int AddOnTax(Card addOn) =>
            addOn.Definition.ActionType == ActionType.SpaceStation ? CoreInfo.SpaceStationTax : CoreInfo.OrbitalColonyTax;

        private static double AddOnStrength(Card addOn) => addOn.Definition.CashValue + AddOnTaxWeight * AddOnTax(addOn);

        /// <summary>
        /// How much a card counts kept in the viewer's hand, for what it can do later: Raise Shields and System Invasion
        /// most, then cards worth playing for their effect, then Money, which is better in the Vault.
        /// </summary>
        public static double InHand(CardDefinition card)
        {
            switch (card.Kind)
            {
                case CardKind.Money: return 0.9 * card.CashValue;
                case CardKind.Planet:
                case CardKind.DualPlanet:
                    return 1.5;
                case CardKind.RoguePlanet: return 2;
                case CardKind.RegionalTaxLevy: return 1.5;
                case CardKind.UniversalTaxLevy: return 3.5;
            }
            switch (card.ActionType)
            {
                case ActionType.RaiseShields: return 7;
                case ActionType.SystemInvasion: return 6;
                case ActionType.SpySatellite:
                case ActionType.PlanetSwap:
                case ActionType.Bounty:
                case ActionType.SpaceStation:
                    return 3.5;
                case ActionType.OrbitalColony: return 4.5;
                case ActionType.GalacticGala: return 2.5;
                case ActionType.DoubleTax: return 1.5;
                case ActionType.WarpJump: return 1.5;
                default: return card.CashValue;
            }
        }
    }
}
