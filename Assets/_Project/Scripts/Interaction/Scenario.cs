using System;
using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// A named situation to start a game from, for checking one behaviour by hand: an ordered deck and the commands that
    /// lead from the deal to the situation. See <see cref="Scenarios"/>.
    /// </summary>
    public sealed class Scenario
    {
        /// <summary>Seeds the random source that reshuffles the discard pile once the ordered deck runs out.</summary>
        private const ulong ReshuffleSeed = 1;

        public string Name { get; }

        /// <summary>What the scenario opens on, and what to check with it.</summary>
        public string Description { get; }

        public int PlayerCount { get; }

        /// <summary>The draw pile, index 0 on top.</summary>
        public IReadOnlyList<CardDefinition> Deck { get; }

        /// <summary>The commands to execute in order after the deal, each built from the game as it is by then.</summary>
        public IReadOnlyList<Func<Game, Command>> Script { get; }

        public Scenario(string name, string description, int playerCount, IReadOnlyList<CardDefinition> deck,
            IReadOnlyList<Func<Game, Command>> script)
        {
            Name = name;
            Description = description;
            PlayerCount = playerCount;
            Deck = deck;
            Script = script;
        }

        /// <summary>Deals the deck and runs the script. Throws if GameCore rejects a scripted command.</summary>
        public Game CreateGame()
        {
            var game = Game.Create(PlayerCount, Deck, new Pcg32(ReshuffleSeed));
            for (var i = 0; i < Script.Count; i++)
            {
                var result = game.Execute(Script[i](game));
                if (!result.Accepted)
                    throw new InvalidOperationException($"Scenario \"{Name}\", step {i + 1}: {result.RejectionReason}");
            }
            return game;
        }

        public override string ToString() => Name;
    }
}
