using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class SystemInvasionCueScreenTests : PlayModeInputFixture
    {
        [TearDown] public void Clean() => GameLaunch.Setup = null;

        private static ScreenModel Snapshot(Game game, int viewer)
        {
            var seats = Enumerable.Range(0, 3).Select(i => i == viewer ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            var screen = HotSeatSession.Start(game, openHands: true, seats: seats).Screen;
            Assert.AreEqual(new PlayerId(viewer), screen.Viewer);
            return screen;
        }

        private static ScreenModel WithEvents(ScreenModel screen, IReadOnlyList<GameEvent> events) =>
            new ScreenModel(
                viewer: screen.Viewer,
                view: screen.View,
                playerNames: screen.PlayerNames,
                difficulties: screen.Difficulties,
                opponents: screen.Opponents,
                vault: screen.Vault,
                hand: screen.Hand,
                autoSort: screen.AutoSort,
                selectableCards: screen.SelectableCards,
                selectedCard: screen.SelectedCard,
                playOptions: screen.PlayOptions,
                selectableSystems: screen.SelectableSystems,
                canSelectUnassigned: screen.CanSelectUnassigned,
                selectablePlayers: screen.SelectablePlayers,
                confirmation: screen.Confirmation,
                chosenCards: screen.ChosenCards,
                highlightedCards: screen.HighlightedCards,
                targetedCards: screen.TargetedCards,
                targetText: screen.TargetText,
                discardPile: screen.DiscardPile,
                moveLog: screen.MoveLog,
                canEndTurn: screen.CanEndTurn,
                canConfirm: screen.CanConfirm,
                canAcceptAction: screen.CanAcceptAction,
                canRaiseShields: screen.CanRaiseShields,
                shieldPrompt: screen.ShieldPrompt,
                canCancel: screen.CanCancel,
                prompt: screen.Prompt,
                panel: screen.Panel,
                panelText: screen.PanelText,
                shieldsWindowTimeLeft: screen.ShieldsWindowTimeLeft,
                turnTimeLeft: screen.TurnTimeLeft,
                eventsToPlay: events,
                playback: PlaybackSpeed.Normal,
                showsHandoffScreen: screen.ShowsHandoffScreen,
                inputLocked: screen.InputLocked,
                rejection: screen.Rejection,
                winnerScreen: screen.WinnerScreen,
                waitingOnAI: screen.WaitingOnAI,
                aiStepDue: screen.AIStepDue,
                aiThinking: screen.AIThinking,
                hands: screen.Hands,
                dropZones: screen.DropZones,
                rail: screen.Rail,
                payments: screen.Payments,
                openPaymentDemand: screen.OpenPaymentDemand);

        [UnityTest]
        public IEnumerator InvasionMovesTheTakenOrbit_ThenLightsItsCounter_AndLeavesBothTablesCorrect()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 20f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            renderer.Render(Snapshot(game, 0), false);
            yield return null;
            var player = new PlayerId(0);
            var victim = new PlayerId(2);
            var group = game.ViewFor(player).Tables[victim].Single(g => g.System == StarSystemId.Draco);
            var card = game.ViewFor(player).Hand.Single(c => c.Definition.Id == "action.system-invasion");
            var played = game.Execute(new PlaySystemInvasion(player, card.InstanceId, group.Cards[0].InstanceId));
            Assert.IsTrue(played.Accepted);
            var accepted = game.Execute(new DeclineShields(victim));
            Assert.IsTrue(accepted.Accepted);
            var events = played.Events.Concat(accepted.Events).Select(e => e.SeenBy(player)).ToArray();
            var screen = WithEvents(Snapshot(game, 0), events);
            renderer.Render(screen, false);
            var done = false;
            playback.Play(screen, "Space", 0f, FeedbackContext.For(screen, false, AISpeed.Normal), () => done = true);
            var sawOrbit = false;
            var sawLargeAction = false;
            var sawArrivalStar = false;
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 10f; elapsed += Time.unscaledDeltaTime)
            {
                var orbit = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
                    .FirstOrDefault(r => r.name == "System Invasion orbit" && r.gameObject.activeInHierarchy);
                sawOrbit |= orbit != null;
                sawLargeAction |= Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                    .Any(c => c.name == "Played System Invasion" && c.transform.localScale.x > 1.4f);
                var star = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
                    .FirstOrDefault(r => r.name == "Star" && r.parent != null && r.parent.name == "Effects");
                if (star != null)
                {
                    Assert.IsTrue(sawLargeAction, "The public action card was readable before its effect.");
                    Assert.IsTrue(orbit == null, "The orbit settles before the arrival star flies.");
                    sawArrivalStar = true;
                }
                yield return null;
            }
            Assert.IsTrue(done);
            Assert.IsTrue(sawOrbit, "The taken Complete System travels as one visible orbit.");
            Assert.IsTrue(sawLargeAction);
            Assert.IsTrue(sawArrivalStar);
            Assert.IsTrue(renderer.RailNodes.Any(n => n.name == "Node Draco"));
            Assert.IsFalse(renderer.CommPodOf(victim).GetComponentsInChildren<TMP_Text>().Any(t => t.text == "Draco"));
            var stars = renderer.TurnText.parent.Find("Complete Systems").GetComponentsInChildren<Image>();
            Assert.AreEqual(2, stars.Count(i => i.color == Tokens.Colors.Accent));
        }
        private static int Counter(ScreenRenderer renderer, PlayerId owner) => owner == renderer.Viewer
            ? renderer.TurnText.parent.Find("Complete Systems").GetComponentsInChildren<Image>().Count(i => i.color == Tokens.Colors.Accent)
            : int.Parse(renderer.CommPodOf(owner).GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Systems").text.Split('/')[0]);

        private static IReadOnlyList<GameEvent> Invade(Game game, PlanetGroup group)
        {
            var actor = new PlayerId(0);
            var card = game.ViewFor(actor).Hand.Single(c => c.Definition.Id == "action.system-invasion");
            var played = game.Execute(new PlaySystemInvasion(actor, card.InstanceId, group.Cards[0].InstanceId));
            Assert.IsTrue(played.Accepted);
            var accepted = game.Execute(new DeclineShields(new PlayerId(2)));
            Assert.IsTrue(accepted.Accepted);
            return played.Events.Concat(accepted.Events).ToArray();
        }

        private IEnumerator OpenScene()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 20f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
        }

        [UnityTest]
        public IEnumerator InvasionMovesToAnOpponentsCommPod_FromTheViewersRailOrAnotherCommPod_WithOrWithoutReduceMotion()
        {
            foreach (var viewer in new[] { 2, 1 })
            foreach (var reduced in new[] { false, true })
            {
                yield return OpenScene();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                renderer.ReduceMotion = reduced;
                var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
                renderer.Render(Snapshot(game, viewer), false);
                yield return null;
                var victim = new PlayerId(2);
                var winner = new PlayerId(0);
                var group = game.ViewFor(winner).Tables[victim].Single(g => g.System == StarSystemId.Draco);
                var before = renderer.PlanetGroupOf(victim, StarSystemId.Draco, 0);
                var source = before.TransformPoint(before.rect.center);
                var events = Invade(game, group);
                var screen = WithEvents(Snapshot(game, viewer), events);
                renderer.Render(screen, false);
                var playback = Object.FindFirstObjectByType<EventPlayer>();
                playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, reduced, AISpeed.Normal), () => { });
                var orbit = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Single(r => r.name == "System Invasion orbit");
                Assert.Less(Vector3.Distance(source, orbit.position), 1f, "The orbit begins at the losing group's actual drawing.");
                Assert.AreEqual(1, Counter(renderer, winner), "The winner's new star is held until it arrives.");
                var sawMoving = false;
                var sawSpark = false;
                var sawImpact = false;
                var sawVictimShake = false;
                var victimArea = renderer.TableOf(victim);
                var victimHome = victimArea.anchoredPosition;
                var other = renderer.CommPodOf(winner);
                var otherHome = other.anchoredPosition;
                for (var elapsed = 0f; playback.IsPlaying && elapsed < 12f; elapsed += Time.unscaledDeltaTime)
                {
                    if (orbit != null && Vector3.Distance(source, orbit.position) > 20f)
                    {
                        sawMoving = true;
                        sawVictimShake |= Vector2.Distance(victimHome, victimArea.anchoredPosition) > 0.1f;
                        Assert.Less(Vector2.Distance(otherHome, other.anchoredPosition), 0.1f,
                            "The victim's impact does not shake an unrelated commPod.");
                    }
                    var all = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None);
                    sawSpark |= all.Any(r => r.name == "Spark");
                    sawImpact |= all.Any(r => r.name == "Flash" || r.name == "Burst");
                    yield return null;
                }
                Assert.IsFalse(playback.IsPlaying);
                Assert.IsTrue(sawMoving);
                Assert.AreEqual(!reduced, sawSpark);
                Assert.AreEqual(!reduced, sawImpact);
                Assert.AreEqual(!reduced, sawVictimShake);
                Assert.AreEqual(2, Counter(renderer, winner));
                Assert.AreEqual(0, Counter(renderer, victim));
                Assert.Greater(renderer.PlanetGroupOf(winner, StarSystemId.Draco, 0).GetComponent<CanvasGroup>().alpha, 0f);
            }
        }

        private static Game TwoDracoGroups()
        {
            var money = DeckFactory.CreateDeck().First(c => c.Id == "money.1");
            var draco = DeckFactory.CreateDeck().First(c => c.Id == "planet.draco");
            var invasion = DeckFactory.CreateDeck().First(c => c.Id == "action.system-invasion");
            var deck = Enumerable.Repeat(money, 100).ToArray();
            deck[0] = invasion;
            foreach (var at in new[] { 2, 5, 8, 11 }) deck[at] = draco;
            var game = Game.Create(3, deck, new Pcg32(1));
            End(game, new PlayerId(0));
            End(game, new PlayerId(1));
            var victim = new PlayerId(2);
            for (var i = 0; i < 3; i++) PlaceDraco(game, victim);
            End(game, victim);
            End(game, new PlayerId(0));
            End(game, new PlayerId(1));
            PlaceDraco(game, victim);
            End(game, victim);
            return game;
        }

        private static void PlaceDraco(Game game, PlayerId player)
        {
            var card = game.ViewFor(player).Hand.First(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(game.Execute(new PlacePlanet(player, card.InstanceId, StarSystemId.Draco)).Accepted);
        }

        private static void End(Game game, PlayerId player)
        {
            Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            if (game.PendingDecision is DiscardDecision discard)
                Assert.IsTrue(game.Execute(new DiscardCards(player,
                    game.ViewFor(player).Hand.Where(c => c.Definition.Kind == CardKind.Money).Take(discard.Count).Select(c => c.InstanceId).ToArray())).Accepted);
        }

        [UnityTest]
        public IEnumerator ASecondGroupOfTheSameSystem_LeavesFromItsOwnOrbit_AndSkipOrDisableRestoresTheDestination()
        {
            foreach (var disable in new[] { false, true })
            {
                yield return OpenScene();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var game = TwoDracoGroups();
                renderer.Render(Snapshot(game, 0), false);
                yield return null;
                var victim = new PlayerId(2);
                var group = game.ViewFor(new PlayerId(0)).Tables[victim].Where(g => g.System == StarSystemId.Draco).Last();
                var source = renderer.PlanetGroupOf(victim, StarSystemId.Draco, 1);
                var centre = source.TransformPoint(source.rect.center);
                var events = Invade(game, group);
                var screen = WithEvents(Snapshot(game, 0), events);
                renderer.Render(screen, false);
                var playback = Object.FindFirstObjectByType<EventPlayer>();
                playback.Play(screen, "Space", 0f, FeedbackContext.For(screen, false, AISpeed.Normal), () => { });
                var orbit = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Single(r => r.name == "System Invasion orbit");
                Assert.Less(Vector3.Distance(centre, orbit.position), 1f);
                var destination = renderer.PlanetGroupOf(new PlayerId(0), StarSystemId.Draco, 0);
                Assert.AreEqual(0f, destination.GetComponent<CanvasGroup>().alpha);
                if (disable) playback.enabled = false;
                else playback.SetSpeed(PlaybackSpeed.Skip);
                yield return null;
                Assert.IsFalse(playback.IsPlaying);
                Assert.AreEqual(1f, destination.GetComponent<CanvasGroup>().alpha);
                Assert.IsFalse(Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "System Invasion orbit"));
            }
        }

        [UnityTest]
        public IEnumerator FastAISpeedAndTheSpeedUpControl_ShortenTheOrbitPlayback()
        {
            var times = new List<float>();
            for (var mode = 0; mode < 3; mode++)
            {
                yield return OpenScene();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                renderer.ReduceMotion = true;
                var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
                renderer.Render(Snapshot(game, 1), false);
                yield return null;
                var group = game.ViewFor(new PlayerId(0)).Tables[new PlayerId(2)].Single(g => g.System == StarSystemId.Draco);
                var events = Invade(game, group);
                var screen = WithEvents(Snapshot(game, 1), events);
                renderer.Render(screen, false);
                var playback = Object.FindFirstObjectByType<EventPlayer>();
                var start = Time.realtimeSinceStartup;
                playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, true, mode == 1 ? AISpeed.Fast : AISpeed.Normal), () => { });
                if (mode == 2) playback.SetSpeed(PlaybackSpeed.Fast);
                for (var elapsed = 0f; playback.IsPlaying && elapsed < 12f; elapsed += Time.unscaledDeltaTime) yield return null;
                Assert.IsFalse(playback.IsPlaying);
                times.Add(Time.realtimeSinceStartup - start);
                Assert.AreEqual(2, Counter(renderer, new PlayerId(0)));
            }
            Assert.Less(times[1], times[0], "Fast AI speed shortens its action reveal, orbit transfer and arrival star.");
            Assert.Less(times[2], times[0] * 0.65f, "The speed-up control accelerates playback already in progress.");
        }
    }
}
