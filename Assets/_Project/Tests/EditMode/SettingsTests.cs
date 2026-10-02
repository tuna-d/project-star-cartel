using System.Collections.Generic;
using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>The player's settings: their defaults, and saving them to a store and loading them back.</summary>
    public class SettingsTests
    {
        [Test]
        public void ByDefault_ThePlayerNameIsBlank()
        {
            Assert.AreEqual("", new Settings().PlayerName);
        }

        [Test]
        public void LoadingFromAnEmptyStore_GivesTheDefaults()
        {
            Assert.AreEqual("", Settings.Load(new InMemorySettingsStore()).PlayerName);
        }

        [Test]
        public void SavedSettings_LoadBackTheSame()
        {
            var store = new InMemorySettingsStore();

            new Settings { PlayerName = "Ada" }.Save(store);

            Assert.AreEqual("Ada", Settings.Load(store).PlayerName);
            Assert.AreEqual(1, store.Saves, "Saving writes the store out once.");
        }

        [Test]
        public void ByDefault_AutoEndTurnIsOn()
        {
            Assert.IsTrue(new Settings().AutoEndTurn);
            Assert.IsTrue(Settings.Load(new InMemorySettingsStore()).AutoEndTurn);
        }

        [Test]
        public void AutoEndTurn_TurnedOff_LoadsBackOff()
        {
            var store = new InMemorySettingsStore();

            new Settings { AutoEndTurn = false }.Save(store);

            Assert.IsFalse(Settings.Load(store).AutoEndTurn);
        }

        [Test]
        public void AnUnreadableAutoEndTurn_LoadsAsTheDefault()
        {
            var store = new InMemorySettingsStore();
            store.Set("AutoEndTurn", "maybe");

            Assert.IsTrue(Settings.Load(store).AutoEndTurn);
        }

        [Test]
        public void PrefilledNames_PutThePlayerNameInTheFirstHumanPlayerSeat()
        {
            var settings = new Settings { PlayerName = "Ada" };
            var seats = new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer, SeatKind.HumanPlayer };

            CollectionAssert.AreEqual(new[] { null, "Ada", null }, settings.PrefilledNames(seats));
        }

        [Test]
        public void PrefilledNames_AreEmpty_WithoutAHumanPlayerSeat()
        {
            var settings = new Settings { PlayerName = "Ada" };

            CollectionAssert.AreEqual(new string[] { null, null }, settings.PrefilledNames(new[] { SeatKind.AIPlayer, SeatKind.AIPlayer }));
        }

        [Test]
        public void RememberPlayerName_TakesTheFirstHumanPlayersName()
        {
            var settings = new Settings();
            var seats = new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer, SeatKind.HumanPlayer };

            settings.RememberPlayerName(new GameSetup(3, new[] { "Ziggy", " Ada ", "Grace" }, seats: seats));

            Assert.AreEqual("Ada", settings.PlayerName);
        }

        [Test]
        public void RememberPlayerName_ForgetsTheName_WhenTheSeatKeptItsDefaultName()
        {
            var settings = new Settings { PlayerName = "Ada" };

            settings.RememberPlayerName(new GameSetup(2, new[] { "  " }));

            Assert.AreEqual("", settings.PlayerName, "\"Player 1\" is the default, not a name to prefill.");
        }

        [Test]
        public void RememberPlayerName_KeepsTheName_WithoutAHumanPlayer()
        {
            var settings = new Settings { PlayerName = "Ada" };

            settings.RememberPlayerName(new GameSetup(2, aiPlayersOnly: true));

            Assert.AreEqual("Ada", settings.PlayerName);
        }

        /// <summary>A store kept in memory, counting how often it was written out.</summary>
        private sealed class InMemorySettingsStore : ISettingsStore
        {
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

            public int Saves { get; private set; }

            public bool TryGet(string key, out string value) => _values.TryGetValue(key, out value);

            public void Set(string key, string value) => _values[key] = value;

            public void Save() => Saves++;
        }
    }
}
