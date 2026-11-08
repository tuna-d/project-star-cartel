using System.Collections.Generic;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>The Tutorial Game is offered on the first launch only, and the offer is remembered across runs.</summary>
    public class TutorialOfferTests
    {
        [Test]
        public void OnTheFirstLaunch_TheTutorialGameIsOffered()
        {
            Assert.IsTrue(Settings.Load(new InMemorySettingsStore()).OffersTutorial);
        }

        [Test]
        public void OnceOffered_ItIsNotOfferedAgain_InAnotherRun()
        {
            var store = new InMemorySettingsStore();
            var settings = Settings.Load(store);
            settings.MarkTutorialOffered();
            settings.Save(store);

            Assert.IsFalse(settings.OffersTutorial);
            Assert.IsFalse(Settings.Load(store).OffersTutorial);
        }

        [Test]
        public void ANeverSavedOffer_IsStillOfferedNextRun()
        {
            var store = new InMemorySettingsStore();
            Settings.Load(store).MarkTutorialOffered();

            Assert.IsTrue(Settings.Load(store).OffersTutorial, "Only saving settings remembers the offer.");
        }

        [Test]
        public void TheTutorialGameSetup_StartsTheTutorialGame_AndRealMatchesStayReal()
        {
            var tutorial = GameSetup.ForTutorialGame("Ada");
            var session = tutorial.Start(0UL);

            Assert.IsTrue(tutorial.IsTutorialGame);
            Assert.IsTrue(session.IsTutorialGame);
            Assert.AreEqual("Ada", session.Screen.NameOf(new PlayerId(0)));
            Assert.AreSame(tutorial, tutorial.ForNextGame(), "Play again never turns into a shuffled game by accident.");

            var real = new GameSetup(2);
            Assert.IsFalse(real.IsTutorialGame);
            Assert.IsFalse(real.Start(1UL).IsTutorialGame);
        }

        private sealed class InMemorySettingsStore : ISettingsStore
        {
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

            public bool TryGet(string key, out string value) => _values.TryGetValue(key, out value);

            public void Set(string key, string value) => _values[key] = value;

            public void Save() { }
        }
    }
}
