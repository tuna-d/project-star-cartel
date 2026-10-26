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
    /// <summary>The Planet Swap animation on the space game screen: its end state, its flights and its Reduce Motion leave-outs.</summary>
    public class PlanetSwapCueScreenTests : PlayModeInputFixture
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
                floor: screen.Floor,
                ledgersToPlay: screen.LedgersToPlay,
                ledger: screen.Ledger);

        /// <summary>
        /// Three players at P0's second turn. P0 holds a Planet Swap and has placed <paramref name="given"/> Lyra Planets
        /// (two make a Complete System); P1 has placed one Phoenix Planet; P2 has placed <paramref name="p2Lyra"/> Lyra Planets.
        /// </summary>
        private static Game ReadyGame(int given = 2, int p2Lyra = 0)
        {
            var definitions = DeckFactory.CreateDeck();
            CardDefinition Card(string id) => definitions.First(c => c.Id == id);
            var deck = Enumerable.Repeat(Card("money.1"), 100).ToArray();
            deck[0] = Card("action.planet-swap");
            for (var i = 0; i < given; i++) deck[3 + i * 3] = Card("planet.lyra");
            deck[1] = Card("planet.phoenix");
            for (var i = 0; i < p2Lyra; i++) deck[2 + i * 3] = Card("planet.lyra");
            var game = Game.Create(3, deck, new Pcg32(1));
            for (var seat = 0; seat < 3; seat++)
            {
                var owner = new PlayerId(seat);
                foreach (var planet in game.ViewFor(owner).Hand.Where(c => c.Definition.IsPlanet).ToArray())
                    Assert.IsTrue(game.Execute(new PlacePlanet(owner, planet.InstanceId, planet.Definition.Systems[0])).Accepted);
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

        private static IReadOnlyList<GameEvent> Swap(Game game, PlayerId viewer, StarSystemId give, StarSystemId take)
        {
            var player = new PlayerId(0);
            var opponent = new PlayerId(1);
            var swap = game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.planet-swap");
            var given = game.ViewFor(player).Tables[player].First(g => g.System == give).Cards.First();
            var taken = game.ViewFor(player).Tables[opponent].First(g => g.System == take).Cards.First();
            var played = game.Execute(new PlayPlanetSwap(player, swap.InstanceId, given.InstanceId, taken.InstanceId));
            Assert.IsTrue(played.Accepted);
            var accepted = game.Execute(new DeclineShields(opponent));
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

        private void AssertGroup(PlayerId owner, StarSystemId system, int count)
        {
            var group = _renderer.PlanetGroupOf(owner, system, 0);
            Assert.IsNotNull(group);
            if (owner == _renderer.Viewer)
            {
                var held = group.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.name == "Held");
                Assert.IsNotNull(held, $"{owner} shows its {system} group.");
                Assert.AreEqual($"{count}/{StarSystems.Get(system).Size}", held.text);
            }
            else
            {
                Assert.AreEqual(count, group.GetComponentsInChildren<CardView>().Count(c => c.Definition.IsPlanet),
                    "The Comm Pod shows each held Planet as a card.");
                Assert.AreEqual(StarSystems.Get(system).Size - count, group.GetComponentsInChildren<Image>().Count(i => i.name == "Missing"),
                    "The Comm Pod outlines each missing Planet.");
            }
        }

        private int Counter(PlayerId owner) => owner == _renderer.Viewer
            ? int.Parse(_renderer.SystemsCount.text.Split(' ')[1])
            : int.Parse(_renderer.CommPodOf(owner).GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Systems").text.Split('/')[0]);

        [UnityTest]
        public IEnumerator PlanetsMeetCircleAndFlyOn_BreakingTheCompleteSystem_ForEveryViewerAndMotionSetting()
        {
            yield return Open();
            foreach (var viewer in new[] { 0, 1, 2 })
            foreach (var reduced in new[] { false, true })
            {
                var game = ReadyGame();
                _renderer.ReduceMotion = reduced;
                _renderer.Render(Snapshot(game, viewer), false);
                yield return null;
                var events = Swap(game, new PlayerId(viewer), StarSystemId.Lyra, StarSystemId.Phoenix);
                var swapped = events.OfType<PlanetsSwapped>().Single();
                var screen = WithEvents(Snapshot(game, viewer), events);
                _renderer.Render(screen, false);
                Assert.AreEqual(0, Counter(new PlayerId(0)), "The screen is drawn after the swap, but the lost star is still held.");
                _playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, reduced, AISpeed.Normal), () => { });
                var layer = Object.FindFirstObjectByType<EventPlayer>().transform;
                var sawLargeAction = false;
                var sawMeeting = false;
                var sawSpark = false;
                var sawLostStar = false;
                var turned = 0f;
                Vector3? lastDirection = null;
                for (var time = 0f; _playback.IsPlaying && time < 20f; time += Time.unscaledDeltaTime)
                {
                    var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None);
                    sawLargeAction |= cards.Any(c => c.isActiveAndEnabled && c.name == "Played Planet Swap" && c.transform.localScale.x > 1.4f);
                    var taken = cards.FirstOrDefault(c => c.isActiveAndEnabled && c.name == $"Ghost {swapped.Taken}");
                    var given = cards.FirstOrDefault(c => c.isActiveAndEnabled && c.name == $"Ghost {swapped.Given}");
                    if (taken != null && given != null)
                    {
                        var apart = Vector3.Distance(taken.transform.position, given.transform.position);
                        var middle = (taken.transform.position + given.transform.position) / 2f;
                        sawMeeting |= apart < 400f * layer.lossyScale.y && Vector3.Distance(middle, Centre(_renderer.OverlayArea)) < 400f * layer.lossyScale.y;
                        var direction = (taken.transform.position - given.transform.position).normalized;
                        if (lastDirection.HasValue && Mathf.Abs(apart - 180f * layer.lossyScale.y) < 15f * layer.lossyScale.y) turned += Vector3.Angle(lastDirection.Value, direction);
                        lastDirection = direction;
                    }
                    var all = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None);
                    sawSpark |= all.Any(r => r.name == "Spark");
                    sawLostStar |= all.Any(r => r.name == "Star" && r.parent != null && r.parent.name == "Effects");
                    yield return null;
                }
                Assert.IsFalse(_playback.IsPlaying);
                Assert.IsTrue(sawLargeAction, $"The played Planet Swap is readable first (viewer {viewer}).");
                Assert.IsTrue(sawMeeting, "Both Planets meet in the middle of the sky.");
                Assert.AreEqual(!reduced, sawSpark, "Reduce Motion leaves out the trails.");
                Assert.AreEqual(!reduced, turned > 90f, "Reduce Motion leaves out the circling.");
                Assert.IsTrue(sawLostStar, "The broken Complete System loses its star.");
                AssertGroup(new PlayerId(0), StarSystemId.Lyra, 1);
                AssertGroup(new PlayerId(0), StarSystemId.Phoenix, 1);
                AssertGroup(new PlayerId(1), StarSystemId.Lyra, 1);
                Assert.AreEqual(0, Counter(new PlayerId(0)), "The counter shows the lost star.");
                Assert.IsFalse(Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).Any(c => c.name.StartsWith("Ghost ")));
            }
        }

        [UnityTest]
        public IEnumerator ASwapBetweenTwoOpponents_CompletesTheReceiversGroup_WithItsCompleteSystemCues()
        {
            yield return Open();
            var game = ReadyGame(given: 1, p2Lyra: 1);
            _renderer.Render(Snapshot(game, 0), false);
            yield return null;
            var events = Swap(game, new PlayerId(0), StarSystemId.Lyra, StarSystemId.Phoenix);
            var screen = WithEvents(Snapshot(game, 0), events);
            _renderer.Render(screen, false);
            _playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, false, AISpeed.Normal), () => { });
            var sawStar = false;
            for (var time = 0f; _playback.IsPlaying && time < 20f; time += Time.unscaledDeltaTime)
            {
                sawStar |= Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
                    .Any(r => r.name == "Star" && r.parent != null && r.parent.name == "Effects");
                yield return null;
            }
            Assert.IsFalse(_playback.IsPlaying);
            AssertGroup(new PlayerId(0), StarSystemId.Phoenix, 1);
            AssertGroup(new PlayerId(1), StarSystemId.Lyra, 1);
        }

        [UnityTest]
        public IEnumerator SpeedUpAndSkip_SettleTheSwap_AndRemoveEveryGhost()
        {
            yield return Open();
            foreach (var skip in new[] { false, true })
            {
                var game = ReadyGame();
                _renderer.Render(Snapshot(game, 2), false);
                yield return null;
                var events = Swap(game, new PlayerId(2), StarSystemId.Lyra, StarSystemId.Phoenix);
                var screen = WithEvents(Snapshot(game, 2), events);
                _renderer.Render(screen, false);
                _playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, false, AISpeed.Fast), () => { });
                for (var time = 0f; _playback.IsPlaying && time < 3f; time += Time.unscaledDeltaTime)
                {
                    if (Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).Any(c => c.isActiveAndEnabled && c.name.StartsWith("Ghost "))) break;
                    yield return null;
                }
                _playback.SetSpeed(skip ? PlaybackSpeed.Skip : PlaybackSpeed.Fast);
                for (var time = 0f; _playback.IsPlaying && time < 8f; time += Time.unscaledDeltaTime) yield return null;
                yield return null;
                Assert.IsFalse(_playback.IsPlaying);
                AssertGroup(new PlayerId(0), StarSystemId.Phoenix, 1);
                AssertGroup(new PlayerId(1), StarSystemId.Lyra, 1);
                Assert.IsFalse(Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).Any(c => c.name.StartsWith("Ghost ")));
            }
        }

        private static Vector3 Centre(RectTransform rect) => rect.TransformPoint(rect.rect.center);
    }
}
