using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class HorizonHandScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;
        private DeviceLayout _layout;

        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private IEnumerator Open(bool portrait = false)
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
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            _layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, height);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator HandPipStrip_ShowsCardsEmptyPlacesAndAmberExcess_AboveTheArc([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            var definition = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            foreach (var count in new[] { 0, 3, 7, 9, 6 })
            {
                var cards = Enumerable.Range(0, count).Select(i => new Card(1000 + i, definition)).ToArray();
                _renderer.Render(WithHand(session.Screen, cards), false);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var hand = _renderer.HandOf(_renderer.Viewer);
                var strip = (RectTransform)hand.Find("Hand pip strip");
                Assert.IsNotNull(strip, "The viewer can read their hand size beside the hand.");
                Assert.AreEqual("HAND", strip.Find("Heading").GetComponent<TMP_Text>().text);
                Assert.AreEqual($"{count}/7", strip.Find("Count").GetComponent<TMP_Text>().text);
                var pips = strip.Find("Pips").Cast<Transform>().Select(p => p.GetComponent<Image>()).ToArray();
                Assert.AreEqual(Mathf.Max(7, count), pips.Length);
                Assert.AreEqual(Mathf.Min(7, count), pips.Count(p => p.name == "Filled pip"));
                Assert.AreEqual(Mathf.Max(0, 7 - count), pips.Count(p => p.name == "Empty pip"));
                Assert.AreEqual(Mathf.Max(0, count - 7), pips.Count(p => p.name == "Excess pip"));
                Assert.IsTrue(pips.Where(p => p.name == "Excess pip").All(p => p.color == Tokens.Colors.Warning));
                Assert.AreEqual(Bounds(hand).center.x, Bounds(strip).center.x, 0.5f);
                Assert.IsTrue(_layout.SafeArea.rect.width >= strip.rect.width);
                if (count == 0) continue;
                // The topmost card: the middle of an arc's crest, or a card of a crowded hand's back row.
                var middle = hand.GetComponentsInChildren<CardView>()
                    .OrderByDescending(c => Bounds((RectTransform)c.transform).yMax)
                    .ThenBy(c => Mathf.Abs(Bounds((RectTransform)c.transform).center.x - Bounds(hand).center.x)).First();
                Assert.Greater(Bounds(strip).yMin, Bounds((RectTransform)middle.transform).yMax,
                    "The strip rests just above the top of the hand's arc or back row.");
                Assert.Less(Bounds(strip).yMin - Bounds((RectTransform)middle.transform).yMax, 28f);
                Assert.Greater(middle.transform.GetSiblingIndex(), strip.GetSiblingIndex(), "Cards draw over the strip when lifted.");
                if (count == 7)
                {
                    var pointer = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(middle.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    yield return new WaitForSecondsRealtime(0.35f);
                    Assert.IsTrue(Bounds(strip).Overlaps(Bounds((RectTransform)middle.transform)),
                        "A lifted middle card covers the strip rather than the strip covering the card.");
                    Assert.Greater(middle.transform.GetSiblingIndex(), strip.GetSiblingIndex());
                    ExecuteEvents.Execute(middle.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                }
            }
        }

        [UnityTest]
        public IEnumerator OpponentTurn_HandStaysBrightAndCardsCannotBePlayed()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreNotEqual(session.Screen.Viewer, session.Screen.View.ActivePlayer);
            _renderer.Render(session.Screen, false);
            yield return null;
            var hand = _renderer.HandOf(session.Screen.Viewer);
            Assert.AreEqual(1f, hand.TryGetComponent<CanvasGroup>(out var group) ? group.alpha : 1f);
            var cards = hand.GetComponentsInChildren<CardView>();
            Assert.IsNotEmpty(cards);
            var clicked = false;
            _renderer.CardClicked += _ => clicked = true;
            foreach (var card in cards)
            {
                Assert.IsTrue(card.GetComponents<CanvasGroup>().All(g => g.alpha == 1f));
                ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            }
            Assert.IsFalse(clicked, "Off-turn cards cannot be played.");
        }

        [UnityTest]
        public IEnumerator LandscapeHand_LeavesFourFifthsOfEveryCardVisible_WhenThereIsRoom()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            _renderer.Render(WithHand(session.Screen, session.Screen.Hand.Take(3).ToArray()), false);
            Canvas.ForceUpdateCanvases();
            var cards = _renderer.HandOf(_renderer.Viewer).GetComponentsInChildren<CardView>()
                .Select(c => (RectTransform)c.transform).OrderBy(c => CentreOf(c).x).ToArray();
            Assert.AreEqual(3, cards.Length);
            for (var i = 1; i < cards.Length; i++)
            {
                var reveal = CentreOf(cards[i]).x - CentreOf(cards[i - 1]).x;
                Assert.GreaterOrEqual(reveal, cards[i - 1].rect.width * 0.78f,
                    "The name band stays readable: only about a fifth of the card overlaps.");
                Assert.LessOrEqual(reveal, cards[i - 1].rect.width * 0.82f);
            }
        }
        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        [UnityTest]
        public IEnumerator AutoSort_SitsBesideTheHandOrBetweenDiscardAndVault_WithHorizontalArrows([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var hand = _renderer.HandOf(_renderer.Viewer);
            var toggle = (RectTransform)hand.Find("AutoSort");
            var icon = Bounds(toggle);
            if (portrait)
            {
                var discard = Bounds(_renderer.PlayedPile);
                var vault = Bounds(_renderer.VaultOf(_renderer.Viewer));
                Assert.Greater(icon.xMin, discard.xMax, "Auto-sort sits after the Played Pile in the bottom row.");
                Assert.Less(icon.xMax, vault.xMin, "Auto-sort leaves the Vault clear.");
                Assert.Greater(icon.center.y, discard.yMin);
                Assert.Less(icon.center.y, discard.yMax);
            }
            else
            {
                var endTurn = _renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn");
                Assert.Less(icon.xMax, Bounds((RectTransform)endTurn.transform).xMin);
                Assert.LessOrEqual(Mathf.Abs(icon.center.y - Bounds(hand).yMax), icon.height / 2f + 1f,
                    "The round control straddles the hand's top edge.");
            }
            var arrows = toggle.GetComponentsInChildren<Image>().Where(i => i.name == "Sort arrow").ToArray();
            Assert.AreEqual(2, arrows.Length);
            Assert.IsTrue(arrows.All(a => a.rectTransform.rect.width > a.rectTransform.rect.height),
                "The two arrows point along the row of hand cards.");
            bool? requested = null;
            _renderer.AutoSortToggled += value => requested = value;
            toggle.GetComponent<HoloButton>().onClick.Invoke();
            Assert.AreEqual(true, requested);
        }
        private static ScreenModel WithHand(ScreenModel s, Card[] hand) => new ScreenModel(
            s.Viewer, s.View, s.PlayerNames, s.Difficulties, s.Opponents, s.Vault, hand, s.AutoSort,
            s.SelectableCards, s.SelectedCard, s.PlayOptions, s.SelectableSystems, s.CanSelectUnassigned,
            s.SelectablePlayers, s.Confirmation, s.ChosenCards, s.HighlightedCards, s.TargetedCards,
            s.TargetText, s.PlayedPile, s.MoveLog, s.CanEndTurn, s.CanConfirm, s.CanAcceptAction,
            s.CanRaiseShields, s.ShieldPrompt, s.CanCancel, s.Prompt, s.Panel, s.PanelText,
            s.ShieldsWindowTimeLeft, s.TurnTimeLeft, s.EventsToPlay, s.Playback, s.ShowsHandoffScreen,
            s.InputLocked, s.Rejection, s.WinnerScreen, s.WaitingOnAI, s.AIStepDue, s.AIThinking, s.Hands,
            s.DropZones, s.Floor, s.LedgersToPlay, s.Ledger, s.PlayedPileTopOwner, s.TurnTimeLimit);

        private static Vector2 CentreOf(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            // In the hand's own units, whatever the canvas scale.
            return (Vector2)rect.parent.InverseTransformPoint((corners[0] + corners[2]) / 2f);
        }

        private void AssertOnOneArc(int count)
        {
            var cards = _renderer.HandOf(_renderer.Viewer).GetComponentsInChildren<CardView>()
                .Select(c => (RectTransform)c.transform).OrderBy(c => CentreOf(c).x).ToArray();
            Assert.AreEqual(count, cards.Length);
            var centres = cards.Select(CentreOf).ToArray();
            // The circle through the first, the last and the card nearest the middle (in double precision, from the first card).
            var origin = centres[0];
            double bx = centres[count / 2].x - origin.x, by = centres[count / 2].y - origin.y;
            double cx = centres[count - 1].x - origin.x, cy = centres[count - 1].y - origin.y;
            var d = 2.0 * (bx * cy - by * cx);
            Assert.AreNotEqual(0.0, d, "The cards are not in a straight line.");
            var b2 = bx * bx + by * by;
            var c2 = cx * cx + cy * cy;
            var ux = (cy * b2 - by * c2) / d;
            var uy = (bx * c2 - cx * b2) / d;
            var radius = System.Math.Sqrt(ux * ux + uy * uy);
            for (var i = 0; i < count; i++)
            {
                double px = centres[i].x - origin.x - ux, py = centres[i].y - origin.y - uy;
                var distance = System.Math.Sqrt(px * px + py * py);
                Assert.AreEqual(radius, distance, 0.5, $"Card {i} of {count} centres on the arc.");
                // The card's up direction points away from the circle's middle.
                var tangentAngle = (float)(System.Math.Atan2(-px, py) * 180.0 / System.Math.PI);
                Assert.AreEqual(0f, Mathf.DeltaAngle(cards[i].eulerAngles.z, tangentAngle), 0.5f, $"Card {i} of {count} follows the arc's tangent.");
            }
        }

        [UnityTest]
        public IEnumerator HandCards_EndCardsIncluded_CentreOnOneArcAndFollowItsTangent([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            var definition = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            foreach (var count in new[] { 3, 5, 7, 9, 12 })
            {
                var hand = Enumerable.Range(0, count).Select(i => new Card(1000 + i, definition)).ToArray();
                _renderer.Render(WithHand(session.Screen, hand), false);
                yield return null;
                Canvas.ForceUpdateCanvases();
                AssertOnOneArc(count);
            }
        }

        [UnityTest]
        public IEnumerator PortraitHand_KeepsOneThroughTwelveCardsInsideTheSafeAreaWidth()
        {
            yield return Open(true);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            var definition = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            var safe = Bounds(_layout.SafeArea);
            for (var count = 1; count <= 12; count++)
            {
                // The renderer's public input also accepts a large hand without a game rule permitting one.
                var hand = Enumerable.Range(0, count).Select(i => new Card(1000 + i, definition)).ToArray();
                _renderer.Render(WithHand(session.Screen, hand), false);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var cards = _renderer.HandOf(_renderer.Viewer).GetComponentsInChildren<CardView>();
                Assert.AreEqual(count, cards.Length);
                foreach (var card in cards)
                {
                    var bounds = Bounds((RectTransform)card.transform);
                    Assert.GreaterOrEqual(bounds.xMin, safe.xMin - 0.5f, $"Left edge with {count} cards.");
                    Assert.LessOrEqual(bounds.xMax, safe.xMax + 0.5f, $"Right edge with {count} cards.");
                }
            }
        }

        [UnityTest]
        public IEnumerator TouchedAndDraggedPortraitCard_RisesAboveItsNeighbours_FullyInsideTheSafeArea()
        {
            yield return Open(true);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;
            var hand = _renderer.HandOf(_renderer.Viewer);
            var cards = hand.GetComponentsInChildren<CardView>();
            var card = (RectTransform)cards[cards.Length / 2].transform;
            var safe = Bounds(_layout.SafeArea);
            var before = Bounds(card);
            var touch = new ExtendedPointerEventData(EventSystem.current)
            {
                pointerType = UIPointerType.Touch,
                pointerId = 42,
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(card.rect.center)),
            };
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(hand.childCount - 1, card.GetSiblingIndex(), "The touched card is above its neighbours.");
            Assert.Greater(Bounds(card).yMax, before.yMax);
            var raised = Bounds(card);
            Assert.IsTrue(safe.Contains(raised.min) && safe.Contains(raised.max));
            touch.dragging = true;
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.beginDragHandler);
            var dragged = Bounds(card);
            Assert.IsTrue(safe.Contains(dragged.min) && safe.Contains(dragged.max), "The card above the finger remains fully visible.");
            Assert.AreEqual(hand.childCount - 1, card.GetSiblingIndex());
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.pointerUpHandler);
        }
    }
}
