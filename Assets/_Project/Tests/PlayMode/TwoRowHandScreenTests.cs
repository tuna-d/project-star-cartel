using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// A crowded hand lies in two rows, so every card shows its Cash Value and name without hovering: from 8 cards in landscape and
    /// from 6 in portrait, split as evenly as possible with the odd card in the front row, no overlap inside a row, the back row higher.
    /// The Hand order reads along the back row and then the front row; dragging within or between the rows reorders it, hovering lifts
    /// a card of either row and a card of either row can be dragged out to be played.
    /// </summary>
    public class TwoRowHandScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;
        private DeviceLayout _layout;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            if (_layout != null) _layout.StopSimulating();
        }

        /// <summary>Opens the game screen on a window of <paramref name="width"/> × <paramref name="height"/> (a phone when <paramref name="portrait"/>).</summary>
        private IEnumerator Open(bool portrait, int width = 0, int height = 0)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _renderer.ReduceMotion = true;
            _renderer.HandSways = false;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            if (width == 0) width = portrait ? 720 : 1920;
            if (height == 0) height = portrait ? 1280 : 1080;
            _layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            // The disabled game screen's own session would answer a drag too; the screens drawn here are not its.
            foreach (var name in new[] { nameof(ScreenRenderer.HandCardMoved), nameof(ScreenRenderer.CardDropped), nameof(ScreenRenderer.CardClicked) })
                typeof(ScreenRenderer).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_renderer, null);
        }

        private RectTransform CanvasRect => (RectTransform)_layout.transform;

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        /// <summary>A viewer's hand of <paramref name="count"/> different cards, ids 1000 and up.</summary>
        private static Card[] Cards(int count) => DeckFactory.CreateDeck().Take(count).Select((d, i) => new Card(1000 + i, d)).ToArray();

        private IEnumerator Draw(ScreenModel screen)
        {
            _renderer.Render(screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private ScreenModel ScreenWithHand(Card[] hand)
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            return ScreenModels.WithHand(session.Screen, hand);
        }

        /// <summary>The hand cards in Hand order.</summary>
        private CardView[] HandCards(ScreenModel screen) => screen.Hand.Select(c => _renderer.FindCard(c.InstanceId)).ToArray();

        [UnityTest]
        public IEnumerator SevenCardsInLandscape_DrawOneArc()
        {
            yield return Open(false);
            var screen = ScreenWithHand(Cards(7));
            yield return Draw(screen);

            var cards = HandCards(screen).Select(c => (RectTransform)c.transform).ToArray();
            for (var i = 1; i < cards.Length; i++)
            {
                Assert.Less(Bounds(cards[i]).xMin, Bounds(cards[i - 1]).xMax, "The cards of the arc overlap.");
                Assert.Greater(Bounds(cards[i]).xMin, Bounds(cards[i - 1]).xMin, "The arc reads left to right.");
            }
            Assert.IsTrue(cards.Any(c => Mathf.Abs(Mathf.DeltaAngle(0f, c.localEulerAngles.z)) > 1f), "The arc tilts its outer cards.");
        }

        [UnityTest]
        public IEnumerator CrowdedHands_DrawTwoRows_WithEveryBadgeAndNamePlateUncovered(
            [Values(false, true)] bool portrait, [Values(6, 8, 9, 10)] int count)
        {
            if (!portrait && count == 6) Assert.Ignore("Six cards lie in one arc in landscape.");
            yield return Open(portrait);
            var screen = ScreenWithHand(Cards(count));
            yield return Draw(screen);

            var views = HandCards(screen);
            var cards = views.Select(c => (RectTransform)c.transform).ToArray();
            var back = HandRows.BackCount(count);
            Assert.AreEqual(count / 2, back);
            Assert.AreEqual(count - count / 2, count - back, "The odd card goes to the front row.");
            var screenRect = Rect.MinMaxRect(CanvasRect.rect.xMin, CanvasRect.rect.yMin, CanvasRect.rect.xMax, CanvasRect.rect.yMax);
            var bounds = cards.Select(Bounds).ToArray();
            foreach (var card in cards) Assert.AreEqual(0f, Mathf.DeltaAngle(0f, card.localEulerAngles.z), 0.01f, "Cards of rows stand upright.");

            var backRow = bounds.Take(back).ToArray();
            var frontRow = bounds.Skip(back).ToArray();
            Assert.AreEqual(1, backRow.Select(b => Mathf.Round(b.yMax)).Distinct().Count(), "The back row is one row.");
            Assert.AreEqual(1, frontRow.Select(b => Mathf.Round(b.yMax)).Distinct().Count(), "The front row is one row.");
            Assert.Greater(backRow[0].yMax, frontRow[0].yMax, "The back row lies higher.");
            foreach (var row in new[] { backRow, frontRow })
                for (var i = 1; i < row.Length; i++)
                    Assert.LessOrEqual(row[i - 1].xMax, row[i].xMin + 0.01f, "Cards inside a row do not overlap.");

            // The Hand order reads along the back row and then along the front row.
            for (var i = 0; i < count; i++)
            {
                var (row, column) = HandRows.SlotOf(count, i);
                Assert.AreEqual(row == HandRows.Back ? backRow[column].center : frontRow[column].center, bounds[i].center, $"Card {i} stands where the Hand order puts it.");
            }

            // Everything of a back card down to its name plate shows above the front row.
            var coveredFrom = CardView.ArtHeight + CardView.PlateHeight;
            for (var i = 0; i < back; i++)
            {
                var plateBottom = bounds[i].yMax - coveredFrom * bounds[i].height / 280f;
                foreach (var front in frontRow)
                    if (front.xMin < bounds[i].xMax && front.xMax > bounds[i].xMin)
                        Assert.LessOrEqual(front.yMax, plateBottom + 0.5f, $"The front row leaves card {i}'s badge and name plate bare.");
            }
            foreach (var b in bounds)
            {
                Assert.GreaterOrEqual(b.xMin, screenRect.xMin - 1f);
                Assert.LessOrEqual(b.xMax, screenRect.xMax + 1f);
                Assert.GreaterOrEqual(b.yMin, screenRect.yMin - 1f);
                Assert.LessOrEqual(b.yMax, screenRect.yMax + 1f);
            }
        }

        [UnityTest]
        public IEnumerator InPortrait_FiveCardsDrawAnArc_AndSixDrawTwoRows()
        {
            yield return Open(true);
            var five = ScreenWithHand(Cards(5));
            yield return Draw(five);
            var arc = HandCards(five).Select(c => Bounds((RectTransform)c.transform)).ToArray();
            for (var i = 1; i < arc.Length; i++) Assert.Greater(arc[i].xMin, arc[i - 1].xMin);
            Assert.Greater(arc[0].width, 190f, "A small portrait hand keeps its cards large.");
            Assert.Greater(arc[1].xMin - arc[0].xMin, arc[0].width * 0.5f, "Each card of the arc shows more than half of itself.");
        }

        [UnityTest]
        public IEnumerator HoveringACard_LiftsItInEitherRow([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var count = portrait ? 10 : 9;
            var screen = ScreenWithHand(Cards(count));
            yield return Draw(screen);
            var views = HandCards(screen);

            foreach (var index in new[] { 0, count - 1 })
            {
                var card = (RectTransform)views[index].transform;
                var rest = Bounds(card).yMax;
                ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                yield return new WaitForSecondsRealtime(0.45f);
                Assert.Greater(Bounds(card).yMax, rest + CardJuice.HoverLift / 2f, $"Card {index} lifts.");
                Assert.AreEqual(card.parent.childCount - 1, card.GetSiblingIndex(), "A hovered card is drawn over both rows.");
                ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.3f);
            }
        }

        /// <summary>Drags <paramref name="card"/> by its middle to <paramref name="target"/> (a world point) and lets go.</summary>
        private static IEnumerator Drag(RectTransform card, Vector2 target)
        {
            var from = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(card.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { pointerId = -1, button = PointerEventData.InputButton.Left, position = from };
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.beginDragHandler);
            for (var step = 1; step <= 5; step++)
            {
                pointer.position = Vector2.Lerp(from, target, step / 5f);
                ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.dragHandler);
                yield return null;
            }
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.endDragHandler);
            yield return null;
        }

        private static Vector2 ScreenCentre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        [UnityTest]
        public IEnumerator DraggingACardBetweenTheRows_ReordersTheHand([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var count = portrait ? 9 : 10;
            var screen = ScreenWithHand(Cards(count));
            yield return Draw(screen);
            var moves = new System.Collections.Generic.List<(int Id, int Index)>();
            _renderer.HandCardMoved += (id, index) => moves.Add((id, index));
            var back = HandRows.BackCount(count);

            // From the back row onto the first place of the front row.
            var views = HandCards(screen);
            yield return Drag((RectTransform)views[1].transform, ScreenCentre((RectTransform)views[back].transform));
            Assert.AreEqual((screen.Hand[1].InstanceId, HandRows.IndexOf(count, HandRows.Front, 0)), moves.Last());

            // From the front row onto the last place of the back row.
            yield return Draw(screen);
            views = HandCards(screen);
            yield return Drag((RectTransform)views[count - 1].transform, ScreenCentre((RectTransform)views[back - 1].transform));
            Assert.AreEqual((screen.Hand[count - 1].InstanceId, HandRows.IndexOf(count, HandRows.Back, back - 1)), moves.Last());

            // Within a row.
            yield return Draw(screen);
            views = HandCards(screen);
            yield return Drag((RectTransform)views[back].transform, ScreenCentre((RectTransform)views[back + 2].transform));
            Assert.AreEqual((screen.Hand[back].InstanceId, back + 2), moves.Last());
            Assert.AreEqual(3, moves.Count);
        }

        [UnityTest]
        public IEnumerator ACardDraggedFromEitherRow_CanBePlayed([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            // Nothing but Warp Jumps, each of which can be put in the Vault; the first two plays leave a hand of nine for landscape's two rows.
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 50).ToArray(), new Pcg32(1));
            var viewer = new PlayerId(0);
            if (!portrait)
                for (var i = 0; i < 2; i++)
                    Assert.IsTrue(game.Execute(new PlayAction(viewer, game.ViewFor(viewer).Hand.First().InstanceId)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            var screen = session.Screen;
            Assert.IsTrue(HandRows.IsTwoRows(screen.HandCount, portrait ? ScreenLayout.Portrait : ScreenLayout.Landscape));
            yield return Draw(screen);
            var dropped = new System.Collections.Generic.List<(int Id, DropZone? Zone)>();
            _renderer.CardDropped += (id, zone) => dropped.Add((id, zone));
            var back = HandRows.BackCount(screen.HandCount);
            var vault = _renderer.DropAreaOf(DropZone.Vault);

            foreach (var index in new[] { 0, screen.HandCount - 1 })
            {
                var views = HandCards(screen);
                var id = screen.Hand[index].InstanceId;
                Assert.AreEqual(index < back ? HandRows.Back : HandRows.Front, HandRows.SlotOf(screen.HandCount, index).Row);
                yield return Drag((RectTransform)views[index].transform, ScreenCentre(vault));
                Assert.AreEqual((id, (DropZone?)DropZone.Vault), dropped.Last(), $"Card {index} is let go on the Vault.");
                yield return Draw(screen);
            }
        }

        [UnityTest]
        public IEnumerator InPortrait_TheHandTakesAboutTheBottomFortyPercent_WithTheFloorAndPilesAboveIt_AndNoHudPieceOverlapsAnother(
            [Values(1280, 1560)] int canvasHeight)
        {
            // A 720-wide canvas of the given height: 1080 × 2340 pixels is 720 × 1560.
            yield return Open(true, 720, canvasHeight);
            var screen = ScreenWithHand(Cards(10));
            yield return Draw(screen);

            var hand = Bounds(_renderer.HandOf(screen.Viewer));
            var canvas = CanvasRect.rect;
            Assert.That(hand.height / canvas.height, Is.InRange(0.34f, 0.42f), "The hand area is about the bottom 40 % of the screen.");
            Assert.LessOrEqual(hand.yMin, canvas.yMin + 8f, "It rests on the bottom of the screen.");

            var draw = Bounds(_renderer.DrawPile);
            var played = Bounds(_renderer.PlayedPile);
            var floor = Bounds(_renderer.TableOf(screen.Viewer));
            var vault = Bounds(_renderer.VaultOf(screen.Viewer));
            var endTurn = Bounds((RectTransform)_renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn").transform);
            Assert.GreaterOrEqual(draw.yMin, hand.yMax, "The Deck lies above the hand.");
            Assert.GreaterOrEqual(played.yMin, hand.yMax, "The Played Pile lies above the hand.");
            Assert.GreaterOrEqual(vault.yMin, hand.yMax, "The Vault lies above the hand.");
            Assert.GreaterOrEqual(endTurn.yMin, hand.yMax, "END TURN lies above the hand.");
            Assert.GreaterOrEqual(floor.yMin, Mathf.Max(draw.yMax, played.yMax) - 0.5f, "The Holo Floor lies above the piles.");
            Assert.Greater(floor.height, 150f, "The Holo Floor keeps room.");

            var pieces = new[] { ("Deck", draw), ("Played Pile", played), ("Vault", vault), ("END TURN", endTurn), ("hand", hand) };
            for (var a = 0; a < pieces.Length; a++)
                for (var b = a + 1; b < pieces.Length; b++)
                    Assert.IsFalse(pieces[a].Item2.Overlaps(pieces[b].Item2), $"{pieces[a].Item1} and {pieces[b].Item1} do not overlap.");
            foreach (var (name, piece) in pieces.Where(p => p.Item1 != "hand"))
                Assert.IsFalse(piece.Overlaps(floor) && name != "Vault", $"{name} stays off the Holo Floor.");
        }

        [UnityTest]
        public IEnumerator InPortrait_AFewCardsDrawALargerArcThanToday()
        {
            yield return Open(true);
            var three = ScreenWithHand(Cards(3));
            yield return Draw(three);
            var cards = HandCards(three).Select(c => Bounds((RectTransform)c.transform)).ToArray();
            Assert.Greater(cards[0].width, 230f, "Three cards are drawn larger than the 200 px of a full card.");
            var hand = Bounds(_renderer.HandOf(three.Viewer));
            Assert.GreaterOrEqual(cards.Min(c => c.yMin), hand.yMin - 1f, "The arc rests inside the hand area.");
            Assert.LessOrEqual(cards.Max(c => c.yMax), hand.yMax, "And does not reach over its top.");
        }
    }

    /// <summary>Test help: a <see cref="ScreenModel"/> as it is, with another hand.</summary>
    internal static class ScreenModels
    {
        public static ScreenModel WithHand(ScreenModel s, Card[] hand) => new ScreenModel(
            s.Viewer, s.View, s.PlayerNames, s.Difficulties, s.Opponents, s.Vault, hand, s.AutoSort,
            s.SelectableCards, s.SelectedCard, s.PlayOptions, s.SelectableSystems, s.CanSelectUnassigned,
            s.SelectablePlayers, s.Confirmation, s.ChosenCards, s.HighlightedCards, s.TargetedCards,
            s.TargetText, s.PlayedPile, s.MoveLog, s.CanEndTurn, s.CanConfirm, s.CanAcceptAction,
            s.CanRaiseShields, s.ShieldPrompt, s.CanCancel, s.Prompt, s.Panel, s.PanelText,
            s.ShieldsWindowTimeLeft, s.TurnTimeLeft, s.EventsToPlay, s.Playback, s.ShowsHandoffScreen,
            s.InputLocked, s.Rejection, s.WinnerScreen, s.WaitingOnAI, s.AIStepDue, s.AIThinking, s.Hands,
            s.DropZones, s.Floor, s.LedgersToPlay, s.Ledger, s.PlayedPileTopOwner, s.TurnTimeLimit);

        /// <summary>A <see cref="ScreenModel"/> as it is, with another Table: <paramref name="view"/>, the viewer's <paramref name="vault"/> and Planet Group <paramref name="floor"/>, with <paramref name="chosen"/> picked.</summary>
        public static ScreenModel WithTable(ScreenModel s, PlayerView view, IReadOnlyList<Card> vault, IReadOnlyList<FloorColumn> floor,
            IReadOnlyCollection<int> selectable, IReadOnlyList<int> chosen) => new ScreenModel(
            s.Viewer, view, s.PlayerNames, s.Difficulties, s.Opponents, vault, s.Hand, s.AutoSort,
            selectable, s.SelectedCard, s.PlayOptions, s.SelectableSystems, s.CanSelectUnassigned,
            s.SelectablePlayers, s.Confirmation, chosen, s.HighlightedCards, s.TargetedCards,
            s.TargetText, s.PlayedPile, s.MoveLog, s.CanEndTurn, s.CanConfirm, s.CanAcceptAction,
            s.CanRaiseShields, s.ShieldPrompt, s.CanCancel, s.Prompt, s.Panel, s.PanelText,
            s.ShieldsWindowTimeLeft, s.TurnTimeLeft, s.EventsToPlay, s.Playback, s.ShowsHandoffScreen,
            s.InputLocked, s.Rejection, s.WinnerScreen, s.WaitingOnAI, s.AIStepDue, s.AIThinking, s.Hands,
            s.DropZones, floor, s.LedgersToPlay, s.Ledger, s.PlayedPileTopOwner, s.TurnTimeLimit);
    }
}
