using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// What the Shields Window shows on the table, through the <see cref="HotSeatSession"/>: the Planets the action would take
    /// and give, who the bar is about, the played card, and the bar's words at every link of a Shield Chain.
    /// </summary>
    public class ShieldsWindowTableSessionTests
    {
        private static readonly string[] Names = { "Ada", "Vex" };

        private static void Settle(HotSeatSession session)
        {
            for (var i = 0; i < 8; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.ShowsHandoffScreen) session.ConfirmHandoff();
                else break;
            }
        }

        /// <summary>
        /// Ada (P0) holds the Planets <paramref name="planet"/> twice on her Table; Vex (P1) plays <paramref name="action"/> on them
        /// (a Planet Swap gives his Draco). Both are Human Players, each holding a Raise Shields, and Ada is asked.
        /// </summary>
        private static (HotSeatSession Session, int[] AdasPlanets, int Given, int PlayedCard) VexPlays(ActionType action)
        {
            var actionCard = action == ActionType.SpySatellite ? SpySatellite
                : action == ActionType.PlanetSwap ? PlanetSwap : SystemInvasion;
            var planet = action == ActionType.SystemInvasion ? Draco : Andromeda;
            var system = action == ActionType.SystemInvasion ? StarSystemId.Draco : StarSystemId.Andromeda;
            var game = GameWhere(new[] { planet, planet, RaiseShields }, new[] { actionCard, Draco, RaiseShields });
            var first = InHand(game, P0, planet).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, first, system));
            var second = InHand(game, P0, planet).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, second, system));
            GameAssert.Accepted(game, new EndTurn(P0));

            var actionId = InHand(game, P1, actionCard).InstanceId;
            var given = InHand(game, P1, Draco).InstanceId;
            if (action == ActionType.PlanetSwap) GameAssert.Accepted(game, new PlacePlanet(P1, given, StarSystemId.Draco));
            Command play = action switch
            {
                ActionType.SpySatellite => new PlaySpySatellite(P1, actionId, first),
                ActionType.PlanetSwap => new PlayPlanetSwap(P1, actionId, given, first),
                _ => new PlaySystemInvasion(P1, actionId, first)
            };
            GameAssert.Accepted(game, play);
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Settle(session);
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            return (session, new[] { first, second }, given, actionId);
        }

        [Test]
        public void ASpySatellite_MarksTheOnePlanetItTakes_AndGivesNone()
        {
            var (session, planets, _, played) = VexPlays(ActionType.SpySatellite);

            var prompt = session.Screen.ShieldPrompt;
            CollectionAssert.AreEquivalent(new[] { planets[0] }, prompt.TakenPlanets);
            Assert.IsNull(prompt.GivenPlanet);
            Assert.AreEqual(P1, prompt.Counterpart);
            Assert.AreEqual(played, prompt.PlayedCard.InstanceId);
        }

        [Test]
        public void APlanetSwap_MarksThePlanetItTakes_AndThePlanetItGives()
        {
            var (session, planets, given, played) = VexPlays(ActionType.PlanetSwap);

            var prompt = session.Screen.ShieldPrompt;
            CollectionAssert.AreEquivalent(new[] { planets[0] }, prompt.TakenPlanets);
            Assert.AreEqual(given, prompt.GivenPlanet);
            Assert.AreEqual(P1, prompt.Counterpart);
            Assert.AreEqual(played, prompt.PlayedCard.InstanceId);
        }

        [Test]
        public void ASystemInvasion_MarksTheWholePlanetGroup()
        {
            var (session, planets, _, _) = VexPlays(ActionType.SystemInvasion);

            var prompt = session.Screen.ShieldPrompt;
            CollectionAssert.AreEquivalent(planets, prompt.TakenPlanets);
            Assert.IsNull(prompt.GivenPlanet);
        }

        [TestCase(ActionType.SpySatellite, "VEX · SPY SATELLITE", "Vex takes your Andromeda")]
        [TestCase(ActionType.PlanetSwap, "VEX · PLANET SWAP", "Your Andromeda ⇄ Vex's Draco")]
        [TestCase(ActionType.SystemInvasion, "VEX · SYSTEM INVASION", "Vex takes your Complete System Draco")]
        public void TheBarsWords_AtTheFirstLink_NameWhoActsTheActionAndWhatItDoes(ActionType action, string title, string text)
        {
            var (session, _, _, _) = VexPlays(action);

            Assert.AreEqual(title, session.Screen.ShieldPrompt.BarTitle);
            Assert.AreEqual(text, session.Screen.ShieldPrompt.BarText);
        }

        [Test]
        public void TheMarkedPlanets_AndTheBarsWords_AreTheSameWhetherOrNotTheViewerHoldsRaiseShields()
        {
            var with = VexPlays(ActionType.PlanetSwap).Session.Screen.ShieldPrompt;
            var game = GameWhere(new[] { Andromeda, Andromeda }, new[] { PlanetSwap, Draco });
            var first = InHand(game, P0, Andromeda).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, first, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P0));
            var given = InHand(game, P1, Draco).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P1, given, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlayPlanetSwap(P1, InHand(game, P1, PlanetSwap).InstanceId, given, first));
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            Settle(session);

            var without = session.Screen.ShieldPrompt;
            Assert.IsFalse(session.Screen.CanRaiseShields);
            Assert.AreEqual(with.BarTitle, without.BarTitle);
            Assert.AreEqual(with.BarText, without.BarText);
            Assert.AreEqual(with.TakenPlanets.Count, without.TakenPlanets.Count);
        }

        [Test]
        public void TheBarsWords_AtEveryLaterLinkOfAShieldChain_ChangeButTheTableDoesNot()
        {
            var (session, planets, given, played) = VexPlays(ActionType.PlanetSwap);
            var first = session.Screen.ShieldPrompt;

            // Link 2: Ada raised shields, so Vex is asked whether to restore his Planet Swap.
            session.RaiseShields();
            Settle(session);
            Assert.AreEqual(P1, session.Screen.Viewer);
            var second = session.Screen.ShieldPrompt;
            Assert.AreEqual("Ada raised shields against your Planet Swap. Raise yours to restore it, or let it go.", second.BarText);
            Assert.AreEqual("ADA · SHIELDS RAISED", second.BarTitle);
            Assert.AreEqual(P0, second.Counterpart);
            CollectionAssert.AreEquivalent(first.TakenPlanets, second.TakenPlanets);
            Assert.AreEqual(given, second.GivenPlanet);
            Assert.AreEqual(played, second.PlayedCard.InstanceId);

            // Link 3: Vex restored it, so Ada is asked again.
            session.RaiseShields();
            Settle(session);
            Assert.AreEqual(P0, session.Screen.Viewer);
            var third = session.Screen.ShieldPrompt;
            Assert.AreEqual("VEX · PLANET SWAP", third.BarTitle);
            StringAssert.StartsWith("Vex restored Planet Swap", third.BarText);
            Assert.AreEqual(P1, third.Counterpart);
            CollectionAssert.AreEquivalent(new[] { planets[0] }, third.TakenPlanets);
            Assert.AreEqual(given, third.GivenPlanet);
        }

        [Test]
        public void ThePlayerRestoringASpySatellite_SeesTheSamePlanetMarked_WhereItLiesOnTheirOpponentsTable()
        {
            var (session, planets, _, _) = VexPlays(ActionType.SpySatellite);

            session.RaiseShields();
            Settle(session);

            var prompt = session.Screen.ShieldPrompt;
            Assert.AreEqual(P1, session.Screen.Viewer);
            CollectionAssert.AreEquivalent(new[] { planets[0] }, prompt.TakenPlanets);
            Assert.AreEqual("Ada raised shields against your Spy Satellite. Raise yours to restore it, or let it go.", prompt.BarText);
        }

        [Test]
        public void WithoutAShieldsWindow_NothingIsMarked()
        {
            var (session, _, _, _) = VexPlays(ActionType.SpySatellite);
            session.AcceptAction();
            Settle(session);

            Assert.IsNull(session.Screen.ShieldPrompt);
        }
    }
}
