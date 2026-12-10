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
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// A crowded hand lies in two rows, so every card shows its Cash Value and name without hovering: from 8 cards in landscape and
    /// from 6 in portrait or a narrow landscape window, split as evenly as possible with the odd card in the front row,
    /// no overlap inside a row, the back row higher.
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

        /// <summary>Opens the game screen at the requested size, using desktop for the narrow window.</summary>
        private IEnumerator Open(bool portrait, int width = 0, int height = 0)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.OpenGameScene();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _renderer.ReduceMotion = true;
            _renderer.HandSways = false;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            if (width == 0) width = portrait ? 720 : 1920;
            if (height == 0) height = portrait ? 1280 : 1080;
            var layoutVersion = _layout.Version;
            var draws = _renderer.DrawCount;
            var phone = portrait && width != 552;
            _layout.Simulate(phone ? DevicePlatform.Mobile : DevicePlatform.Desktop, phone ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return PlayModeWait.ForRedrawAfterSimulating(layoutVersion, draws);
            // From here on the test draws the screens; the game screen would draw its own over them.
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            // The game screen's own redraw for the simulated screen has applied its motion setting again: the cards must not sway while measured.
            _renderer.HandSways = false;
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
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(screen, false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the screen to be drawn");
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
            AssertTwoRows(screen);
        }

        [UnityTest]
        public IEnumerator InNarrowLandscape_TheHandShowsEveryNamePlateInTwoRows([Values(6, 7)] int count)
        {
            yield return Open(false, 900, 1000);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            var screen = ScreenWithHand(Cards(count));
            yield return Draw(screen);
            AssertTwoRows(screen);
        }

        private void AssertTwoRows(ScreenModel screen)
        {
            var count = screen.Hand.Count;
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
        public IEnumerator InPortrait_SmallArcLeavesEveryNamePlateAndCashValueBadgeUncovered(
            [Values(720, 552)] int width, [Values(4, 5)] int count)
        {
            yield return Open(true, width, width == 720 ? 1280 : 900);
            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            var screen = ScreenWithHand(Cards(count));
            yield return Draw(screen);
            var cards = HandCards(screen).Select(c => (RectTransform)c.transform).ToArray();
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0f, cards[0].localEulerAngles.z)), 1f, "The outer card follows the arc.");
            for (var i = 1; i < cards.Length; i++)
                Assert.LessOrEqual(Bounds(cards[i - 1]).xMax, Bounds(cards[i]).xMin,
                    "The tilted cards leave the full-width name plates and Cash Value badges clear.");
        }

        [UnityTest]
        public IEnumerator PlayingBelowTheRowThreshold_KeepsTwoRowsUntilTheNextTurn([Values(1920, 720, 900)] int width)
        {
            var portrait = width == 720;
            var wide = width == 1920;
            yield return Open(portrait, width, width == 900 ? 1000 : 0);
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 50).ToArray(), new Pcg32(1));
            var viewer = game.ActivePlayer;
            if (wide)
                Assert.IsTrue(game.Execute(new PlayAction(viewer, game.ViewFor(viewer).Hand.First().InstanceId)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            if (!wide)
                session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            Assert.AreEqual(wide ? 8 : 6, session.Screen.HandCount);
            yield return Draw(session.Screen);
            Assert.IsTrue(HandCards(session.Screen).All(c => c.transform.localEulerAngles.z == 0f));

            session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            Assert.AreEqual(wide ? 7 : 5, session.Screen.HandCount);
            yield return Draw(session.Screen);
            var afterPlay = HandCards(session.Screen);
            Assert.IsTrue(afterPlay.All(c => c.transform.localEulerAngles.z == 0f), "The hand still has two rows after the play.");
            Assert.Greater(Bounds((RectTransform)afterPlay[0].transform).yMax,
                Bounds((RectTransform)afterPlay.Last().transform).yMax);

            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreNotEqual(viewer, session.Screen.Viewer);
            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreEqual(viewer, session.Screen.Viewer);
            // The next turn lays the hand out by its own size: this one starts from the cards it was dealt now, not from the last turn's peak.
            Assert.AreEqual(session.Screen.HandCount, session.Screen.HandPeakThisTurn);
            yield return Draw(session.Screen);
            var crowded = session.Screen.HandCount >= (wide ? 8 : 6);
            Assert.AreEqual(crowded, HandCards(session.Screen).All(c => c.transform.localEulerAngles.z == 0f),
                "The new turn's hand is two rows or an arc by its size.");
        }

        [UnityTest]
        public IEnumerator PortraitHints_StayAboveEveryCard([Values(720, 552)] int width)
        {
            yield return Open(true, width, width == 720 ? 1280 : 900);
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 50).ToArray(), new Pcg32(1));
            Assert.IsTrue(game.Execute(new PlayAction(game.ActivePlayer, game.ViewFor(game.ActivePlayer).Hand[0].InstanceId)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.EndTurnBlocked);
            yield return Draw(session.Screen);

            var key = _renderer.GetComponentInChildren<ThrusterKey>();
            ExecuteEvents.Execute(key.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return PlayModeWait.Until(() => key.ShowsLockTip, "the Over the Hand limit hint to show");
            var tip = key.GetComponentsInChildren<TMPro.TMP_Text>()
                .Single(t => t.text.StartsWith("Over the Hand limit"));
            AssertAboveCards((RectTransform)tip.transform.parent, session.Screen);
            AssertAboveCards((RectTransform)_renderer.HandOf(session.Screen.Viewer).Find("AutoSort"), session.Screen);

            var vsAi = HotSeatSession.Start(2, 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            vsAi.PlaybackFinished();
            vsAi.EndTurn();
            vsAi.PlaybackFinished();
            var waiting = ScreenModels.WithHand(vsAi.Screen, Cards(9));
            yield return Draw(waiting);
            var speed = _renderer.GetComponentsInChildren<RectTransform>().Single(t => t.name == ScreenRenderer.SpeedUpHintName);
            AssertAboveCards(speed, waiting);
        }

        private void AssertAboveCards(RectTransform control, ScreenModel screen)
        {
            var top = HandCards(screen).Max(c => Bounds((RectTransform)c.transform).yMax);
            Assert.GreaterOrEqual(Bounds(control).yMin, top, $"{control.name} stays above the hand.");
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
                yield return PlayModeWait.Until(() => Bounds(card).yMax > rest + CardJuice.HoverLift / 2f, $"card {index} to lift");
                Assert.Greater(Bounds(card).yMax, rest + CardJuice.HoverLift / 2f, $"Card {index} lifts.");
                Assert.AreEqual(card.parent.childCount - 1, card.GetSiblingIndex(), "A hovered card is drawn over both rows.");
                ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
                yield return PlayModeWait.Until(() => Bounds(card).yMax < rest + 1f, $"card {index} to settle back");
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
            Assert.That(hand.height / canvas.height, canvasHeight == 1280 ? Is.InRange(0.28f, 0.32f) : Is.InRange(0.36f, 0.42f),
                "The hand area is about the bottom 40 % of the screen (a little less on the shortest phone, where the Holo Floor keeps the rest).");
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
        public IEnumerator InPortrait_ASmallArcStaysInsideTheHandArea()
        {
            yield return Open(true);
            var three = ScreenWithHand(Cards(3));
            yield return Draw(three);
            var cards = HandCards(three).Select(c => Bounds((RectTransform)c.transform)).ToArray();
            var hand = Bounds(_renderer.HandOf(three.Viewer));
            Assert.GreaterOrEqual(cards.Min(c => c.yMin), hand.yMin - 1f, "The arc rests inside the hand area.");
            Assert.LessOrEqual(cards.Max(c => c.yMax), hand.yMax, "And does not reach over its top.");
        }
    }

    /// <summary>Test help: a <see cref="ScreenModel"/> as it is, with another hand.</summary>
    internal static class ScreenModels
    {
        public static ScreenModel WithHand(ScreenModel s, IReadOnlyList<Card> hand) => s.With(hand: hand);

        /// <summary>A <see cref="ScreenModel"/> as it is, with another Table: <paramref name="view"/>, the viewer's <paramref name="vault"/> and Planet Group <paramref name="floor"/>, with <paramref name="chosen"/> picked.</summary>
        public static ScreenModel WithTable(ScreenModel s, PlayerView view, IReadOnlyList<Card> vault, IReadOnlyList<FloorColumn> floor,
            IReadOnlyCollection<int> selectable, IReadOnlyList<int> chosen) =>
            s.With(view: view, vault: vault, floor: floor, selectableCards: selectable, chosenCards: chosen);
    }
}
