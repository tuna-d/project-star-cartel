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
    public class SpySatelliteCueScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;
        private EventPlayer _playback;

        [TearDown] public void Clean() => GameLaunch.Setup = null;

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
                playedPile: screen.PlayedPile,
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
                floor: screen.Floor,
                ledgersToPlay: screen.LedgersToPlay,
                ledger: screen.Ledger);

        private static Game ReadyGame(int thiefPlanets = 1, int victimPlanets = 2)
        {
            var definitions = DeckFactory.CreateDeck();
            CardDefinition Card(string id) => definitions.First(c => c.Id == id);
            var deck = Enumerable.Repeat(Card("money.1"), 100).ToArray();
            deck[0] = Card("action.spy-satellite");
            for (var i = 0; i < thiefPlanets; i++) deck[3 + i * 3] = Card("planet.orion");
            for (var i = 0; i < victimPlanets; i++) deck[1 + i * 3] = Card("planet.orion");
            var game = Game.Create(3, deck, new Pcg32(1));
            foreach (var owner in new[] { new PlayerId(0), new PlayerId(1), new PlayerId(2) })
            {
                var count = owner.Index == 0 ? thiefPlanets : owner.Index == 1 ? victimPlanets : 0;
                for (var i = 0; i < count; i++)
                {
                    var card = game.ViewFor(owner).Hand.First(c => c.Definition.Id == "planet.orion");
                    Assert.IsTrue(game.Execute(new PlacePlanet(owner, card.InstanceId, StarSystemId.Orion)).Accepted);
                }
                Assert.IsTrue(game.Execute(new EndTurn(owner)).Accepted);
            }
            return game;
        }

        private static ScreenModel Snapshot(Game game, int viewer)
        {
            var seats = Enumerable.Range(0, 3).Select(i => i == viewer ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            var screen = HotSeatSession.Start(game, seats: seats).Screen;
            Assert.AreEqual(new PlayerId(viewer), screen.Viewer);
            return screen;
        }

        private static IReadOnlyList<GameEvent> Steal(Game game, PlayerId viewer)
        {
            var player = new PlayerId(0);
            var victim = new PlayerId(1);
            var spy = game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.spy-satellite");
            var target = game.ViewFor(player).Tables[victim].Single().Cards.First();
            var played = game.Execute(new PlaySpySatellite(player, spy.InstanceId, target.InstanceId));
            Assert.IsTrue(played.Accepted);
            var accepted = game.Execute(new DeclineShields(victim));
            Assert.IsTrue(accepted.Accepted);
            return played.Events.Concat(accepted.Events).Select(e => e.SeenBy(viewer)).ToArray();
        }

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var time = 0f; _playback.IsPlaying && time < 20f; time += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(_playback.IsPlaying);
        }

        private void AssertGroup(PlayerId owner, int count, int tax)
        {
            var group = _renderer.PlanetGroupOf(owner, StarSystemId.Orion, 0);
            Assert.IsNotNull(group);
            // A Holo Floor column's label, not its face-up cards, states what it holds and its Tax.
            var labels = (owner == _renderer.Viewer ? group.Find("Label") : group).GetComponentsInChildren<TMP_Text>();
            if (owner == _renderer.Viewer)
                Assert.AreEqual($"{count}/4", labels.Single(t => t.name == "Held").text);
            else
            {
                Assert.AreEqual(count, group.GetComponentsInChildren<CardView>().Count(c => c.Definition.IsPlanet),
                    "The Comm Pod shows each held Planet as a card.");
                Assert.AreEqual(0, group.GetComponentsInChildren<Image>().Count(i => i.name == "Missing"),
                    "A Comm Pod miniature draws no missing-Planet ghosts.");
            }
            var amount = owner == _renderer.Viewer ? labels.Single(t => t.name == "Amount" && t.transform.parent.name == "Tax")
                : labels.Single(t => t.name == "Amount" && t.transform.parent == group);
            // A Comm Pod miniature shows only held/size; Tax stays in the drawer.
            if (owner == _renderer.Viewer) Assert.AreEqual(Crystals.Format(tax), amount.text);
            else Assert.AreEqual($"{count}/4", amount.text);
        }

        [UnityTest]
        public IEnumerator SatelliteLaunches_BeamsUpThePlanet_AndCarriesItBack_ForAllDirectionsAndMotionSettings()
        {
            yield return Open();
            var backgroundSatellite = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.name == "Satellite");
            Assert.IsNotNull(backgroundSatellite.sprite);
            foreach (var viewer in new[] { 0, 1, 2 })
            foreach (var reduced in new[] { false, true })
            {
                var game = ReadyGame();
                _renderer.ReduceMotion = reduced;
                _renderer.Render(Snapshot(game, viewer), false);
                yield return null;
                var actor = new PlayerId(0);
                var victim = new PlayerId(1);
                var launchArea = _renderer.PlanetGroupOf(actor, StarSystemId.Orion, 0);
                var launch = launchArea.TransformPoint(launchArea.rect.center);
                var events = Steal(game, new PlayerId(viewer));
                var stolen = events.OfType<PlanetStolen>().Single();
                var screen = WithEvents(Snapshot(game, viewer), events);
                _renderer.Render(screen, false);
                _playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, reduced, AISpeed.Normal), () => { });
                var sawLaunch = false;
                var sawSatelliteTravel = false;
                var sawPlanetTravel = false;
                var sawLargeAction = false;
                var sawBeam = false;
                var sawSpark = false;
                var sawPopup = false;
                Vector3? planetStart = null;
                for (var time = 0f; _playback.IsPlaying && time < 15f; time += Time.unscaledDeltaTime)
                {
                    var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None);
                    sawLargeAction |= cards.Any(c => c.isActiveAndEnabled && c.Definition.ActionType == ActionType.SpySatellite && c.transform.localScale.x > 1.4f);
                    var satellite = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                        .FirstOrDefault(i => i.isActiveAndEnabled && i.name == "Spy Satellite");
                    if (satellite != null)
                    {
                        Assert.AreSame(backgroundSatellite.sprite, satellite.sprite, "The cue uses the sky's satellite image.");
                        sawLaunch |= Vector3.Distance(launch, satellite.transform.position) < 20f;
                        if (Vector3.Distance(launch, satellite.transform.position) > 20f)
                        {
                            Assert.IsTrue(sawLargeAction, "The played action is readable before the Satellite starts its trip.");
                            sawSatelliteTravel = true;
                        }
                    }
                    var planet = cards.FirstOrDefault(c => c.isActiveAndEnabled && c.name == $"Ghost {stolen.Card}");
                    if (planet != null)
                    {
                        if (satellite != null)
                        {
                            Assert.AreSame(planet.transform.parent, satellite.transform.parent);
                            Assert.Greater(satellite.transform.GetSiblingIndex(), planet.transform.GetSiblingIndex(),
                                "The Satellite stays drawn above the Planet throughout its trip.");
                        }
                        if (planetStart == null) planetStart = planet.transform.position;
                        sawPlanetTravel |= Vector3.Distance(planetStart.Value, planet.transform.position) > 20f;
                    }
                    var images = Object.FindObjectsByType<Image>(FindObjectsSortMode.None);
                    sawBeam |= images.Any(i => i.isActiveAndEnabled && i.name == "Spy Satellite beam");
                    sawSpark |= images.Any(i => i.isActiveAndEnabled && i.name == "Spark");
                    sawPopup |= Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => t.isActiveAndEnabled && t.text == "+1 Planet");
                    yield return null;
                }
                Assert.IsFalse(_playback.IsPlaying);
                Assert.IsTrue(sawLaunch, $"The Satellite launches at the thief's matching group (viewer {viewer}).");
                Assert.IsTrue(sawSatelliteTravel);
                Assert.IsTrue(sawPlanetTravel);
                Assert.IsTrue(sawPopup);
                Assert.IsTrue(sawBeam, "The beam shows with Reduce Motion too; only its flicker is left out.");
                Assert.AreEqual(!reduced, sawSpark);
                AssertGroup(actor, 2, 2);
                AssertGroup(victim, 1, 1);
                foreach (var opponent in screen.Opponents)
                    CollectionAssert.AreEquivalent(
                        screen.View.Tables[opponent.Player].SelectMany(g => g.Cards.Concat(g.AddOns))
                            .Concat(screen.View.UnassignedRoguePlanets[opponent.Player]).Select(c => c.ToString()),
                        _renderer.CommPodOf(opponent.Player).GetComponentsInChildren<CardView>().Select(c => c.name),
                        "A transfer shows only public Table cards, never opponents' hands.");
                Assert.IsFalse(Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Any(i => i.name == "Spy Satellite" || i.name == "Spy Satellite beam"));
            }
        }

        [UnityTest]
        public IEnumerator StealingTheLastPlanet_RemovesItsOldGroup_AndCompletesTheReceiversGroup()
        {
            yield return Open();
            var game = ReadyGame(3, 1);
            _renderer.Render(Snapshot(game, 0), false);
            yield return null;
            var events = Steal(game, new PlayerId(0));
            var screen = WithEvents(Snapshot(game, 0), events);
            _renderer.Render(screen, false);
            _playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, false, AISpeed.Normal), () => { });
            for (var time = 0f; _playback.IsPlaying && time < 15f; time += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(_playback.IsPlaying);
            // The completion star lands and the Tax pill changes after playback ended: effects never hold the game back.
            for (var time = 0f; time < 2f; time += Time.unscaledDeltaTime) yield return null;
            AssertGroup(new PlayerId(0), 4, 4);
            Assert.IsFalse(_renderer.CommPodOf(new PlayerId(1)).GetComponentsInChildren<RectTransform>().Any(t => t.name == "Orion"),
                "The Orion mini card disappears after its last Planet is taken.");
        }

        [UnityTest]
        public IEnumerator SpeedUpAndSkip_SettleThePlanet_AndRemoveEverySatelliteDrawing()
        {
            yield return Open();
            foreach (var skip in new[] { false, true })
            {
                var game = ReadyGame();
                _renderer.Render(Snapshot(game, 2), false);
                yield return null;
                var events = Steal(game, new PlayerId(2));
                var screen = WithEvents(Snapshot(game, 2), events);
                _renderer.Render(screen, false);
                _playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, false, AISpeed.Fast), () => { });
                for (var time = 0f; _playback.IsPlaying && time < 3f; time += Time.unscaledDeltaTime)
                {
                    if (Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Any(i => i.name == "Spy Satellite" && i.isActiveAndEnabled)) break;
                    yield return null;
                }
                _playback.SetSpeed(skip ? PlaybackSpeed.Skip : PlaybackSpeed.Fast);
                for (var time = 0f; _playback.IsPlaying && time < 5f; time += Time.unscaledDeltaTime) yield return null;
                yield return null;
                Assert.IsFalse(_playback.IsPlaying);
                AssertGroup(new PlayerId(0), 2, 2);
                AssertGroup(new PlayerId(1), 1, 1);
                Assert.IsFalse(Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Any(i => i.name == "Spy Satellite" || i.name == "Spy Satellite beam"));
                Assert.IsFalse(Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).Any(c => c.name.StartsWith("Ghost ")));
            }
        }
    }
}
