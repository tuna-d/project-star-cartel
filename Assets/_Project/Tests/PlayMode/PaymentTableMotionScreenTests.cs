using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The switch to the Table laid out under the Payment Ledger never pops: the Ledger glides in, the hand sinks and each
    /// card flies to its place (and the reverse when the payment ends). Seen from outside: what is on screen while it plays,
    /// that every card ends where a plain redraw puts it, that Reduce Motion crossfades with no flight, and that a tap
    /// cannot land on a card in the air.
    /// </summary>
    public class PaymentTableMotionScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberMotion() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyMotionSettings();
            if (_layout != null) _layout.StopSimulating();
        }

        private IEnumerator Open(bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            _layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<UnityEngine.UI.CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            var camera = new GameObject("Motion test camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = rect.sizeDelta.y / 2f;
            camera.transform.position = new Vector3(0f, 0f, -100f);
            canvas.worldCamera = camera;
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>The viewer's payment as the screen states it before they pay, and as it stands once they have paid.</summary>
        private static (ScreenModel Paying, ScreenModel Paid) Payment()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true,
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            var paying = session.Screen;
            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            session.PlaybackFinished();
            return (paying, session.Screen);
        }

        private IEnumerator Draw(ScreenModel screen, bool reduceMotion)
        {
            _renderer.ReduceMotion = reduceMotion;
            _renderer.Render(screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator Settle()
        {
            for (var waited = 0f; _renderer.PaymentMotionPlaying && waited < 6f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(_renderer.PaymentMotionPlaying, "The motion ended.");
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private RectTransform CanvasRect => (RectTransform)_layout.transform;

        private Rect Bounds(RectTransform rect) => GameAreas.LocalRect(CanvasRect, rect);

        /// <summary>Every card on the Table or Holo Floor, with where it lies on the screen.</summary>
        private (string Name, Rect Bounds)[] Resting() =>
            (_renderer.PaymentVaultColumn != null ? _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>() : new CardView[0])
            .Concat(_renderer.FloorColumns.SelectMany(c => c.GetComponentsInChildren<CardView>()))
            .Select(c => (c.name, Bounds((RectTransform)c.transform))).ToArray();

        private static void AssertSame((string Name, Rect Bounds)[] expected, (string Name, Rect Bounds)[] actual, string what)
        {
            Assert.AreEqual(expected.Length, actual.Length, what + ": the same cards are shown.");
            foreach (var card in expected)
            {
                var found = actual.Single(a => a.Name == card.Name);
                Assert.AreEqual(card.Bounds.x, found.Bounds.x, 0.5f, what + ": " + card.Name + " x");
                Assert.AreEqual(card.Bounds.y, found.Bounds.y, 0.5f, what + ": " + card.Name + " y");
                Assert.AreEqual(card.Bounds.width, found.Bounds.width, 0.5f, what + ": " + card.Name + " width");
            }
        }

        [UnityTest]
        public IEnumerator Opening_TheLedgerGlidesDown_TheHandSinks_TheCardsFly_AndEveryCardEndsWhereAPlainRedrawPutsIt([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var (paying, paid) = Payment();
            yield return Draw(paid, false);
            Assert.IsFalse(_renderer.PaymentMotionPlaying, "Nothing moves while the viewer is not paying.");
            var hand = _renderer.HandOf(paid.Viewer);
            var handHome = Bounds(hand);

            yield return Draw(paying, false);
            Assert.IsTrue(_renderer.PaymentMotionPlaying, "The Table does not pop in: it moves.");
            Assert.Greater(_renderer.PaymentCardsInFlight, 0, "A card flies to its place.");
            Assert.Greater(Bounds(hand).yMax, CanvasRect.rect.yMin + 100f, "The hand has not sunk yet at the start.");
            var ledgerStart = Bounds(_renderer.Ledger.Root).y;

            yield return Settle();
            Assert.Greater(ledgerStart, Bounds(_renderer.Ledger.Root).y + 50f, "The Ledger started higher up and glided down.");
            Assert.AreEqual(0, _renderer.PaymentCardsInFlight, "Every card landed.");
            Assert.LessOrEqual(Bounds(hand).yMax, CanvasRect.rect.yMin + 1f, "The hand sank below the screen edge.");
            Assert.LessOrEqual(Bounds(_renderer.Ledger.Root).yMax, CanvasRect.rect.yMax + 1f, "The Ledger came down onto the screen.");
            var landed = Resting();
            var ledger = Bounds(_renderer.Ledger.Root);

            yield return Draw(paying, false);
            AssertSame(Resting(), landed, "After the motion");
            Assert.AreEqual(ledger.y, Bounds(_renderer.Ledger.Root).y, 0.5f, "The Ledger ends where a plain redraw puts it.");
            Assert.AreEqual(Bounds(hand).y, Bounds(_renderer.HandOf(paying.Viewer)).y, 0.5f, "So does the hand.");
            Assert.AreNotEqual(handHome.y, Bounds(hand).y, "The hand is not where it lies outside a payment.");
        }

        [UnityTest]
        public IEnumerator Closing_TheCardsFlyBackToTheHoloFloor_TheHandRises_AndTheHoloFloorReturnsAsAPlainRedrawHasIt([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var (paying, paid) = Payment();
            yield return Draw(paying, false);
            yield return Settle();
            Assert.IsNotNull(_renderer.PaymentVaultColumn, "The Table lies under the Ledger while paying.");
            var hand = _renderer.HandOf(paying.Viewer);

            yield return Draw(paid, false);
            Assert.IsTrue(_renderer.PaymentMotionPlaying, "The Table does not pop back: it moves.");
            Assert.Greater(_renderer.PaymentCardsInFlight, 0, "A card flies back to its place on the Holo Floor.");
            Assert.LessOrEqual(Bounds(hand).yMax, CanvasRect.rect.yMin + 1f, "The hand is still below the edge when the cards set off.");

            yield return Settle();
            Assert.AreEqual(0, _renderer.PaymentCardsInFlight);
            Assert.IsNull(_renderer.PaymentVaultColumn, "The Holo Floor is back.");
            Assert.Greater(Bounds(hand).yMax, CanvasRect.rect.yMin + 100f, "The hand rose back onto the screen.");
            var landed = Resting();
            var handLanded = Bounds(hand);

            yield return Draw(paid, false);
            AssertSame(Resting(), landed, "After the motion");
            Assert.AreEqual(Bounds(hand).y, handLanded.y, 0.5f, "The hand ends where a plain redraw puts it.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_CrossfadesWithNoFlight_TheCardsAreInPlaceAtOnce([Values(false, true)] bool opening)
        {
            yield return Open(false);
            var (paying, paid) = Payment();
            yield return Draw(opening ? paid : paying, true);
            var to = opening ? paying : paid;
            yield return Draw(to, true);
            Assert.AreEqual(0, _renderer.PaymentCardsInFlight, "No card flies.");
            var inPlace = Resting();
            var hand = _renderer.HandOf(to.Viewer);
            var handY = Bounds(hand).y;
            if (opening) Assert.LessOrEqual(Bounds(hand).yMax, CanvasRect.rect.yMin + 1f, "The hand is already below the edge.");
            else Assert.Greater(Bounds(hand).yMax, CanvasRect.rect.yMin + 100f, "The hand is already back.");
            // The hand's own place is the layout's, but it does not snap: a copy fades out where it lay, or the hand fades back in.
            if (opening)
            {
                var ghost = GameObject.Find("Hand ghost");
                Assert.IsNotNull(ghost, "A copy of the hand is left where it lay, fading out.");
                Assert.Greater(Bounds((RectTransform)ghost.transform).yMax, CanvasRect.rect.yMin + 100f);
            }
            else Assert.Less(hand.GetComponent<CanvasGroup>().alpha, 1f, "The hand fades back in.");

            yield return Settle();
            AssertSame(inPlace, Resting(), "The crossfade moves nothing");
            Assert.AreEqual(handY, Bounds(hand).y, 0.5f);
            yield return Draw(to, true);
            AssertSame(Resting(), inPlace, "A plain redraw");
        }

        [UnityTest]
        public IEnumerator ATapCannotLandOnACardInTheAir_ButWorksOnceItHasLanded()
        {
            yield return Open(false);
            var (paying, paid) = Payment();
            yield return Draw(paid, false);
            yield return Draw(paying, false);
            Assert.IsTrue(_renderer.PaymentMotionPlaying);
            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            Assert.IsFalse(HitsCard(vaultCard), "A card in the air takes no tap.");

            yield return Settle();
            vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            Assert.IsTrue(HitsCard(vaultCard), "A card that landed takes the tap.");
        }

        private static void Hover(CardView card, bool on)
        {
            var data = new PointerEventData(EventSystem.current) { position = new Vector2(-99999f, -99999f) };
            if (on) ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.pointerExitHandler);
        }

        /// <summary>
        /// Hovers the first card of a stacked column and follows how far the second has dropped, against the time since the hover
        /// began: (seconds, share of its way).
        /// </summary>
        private IEnumerator SampleTheDrop(List<(float Seconds, float Share)> samples)
        {
            var column = new[] { _renderer.PaymentVaultColumn }.Concat(_renderer.FloorColumns)
                .First(c => c != null && c.GetComponentsInChildren<CardView>().Length > 1);
            var cards = column.GetComponentsInChildren<CardView>();
            var rest = Bounds((RectTransform)cards[1].transform).y;
            var drop = 0.75f * Bounds((RectTransform)cards[1].transform).height;
            Hover(cards[0], true);
            var began = Time.unscaledTime;
            while (Time.unscaledTime - began < CardReveal.Seconds * 1.5f)
            {
                yield return null;
                samples.Add((Time.unscaledTime - began, (rest - Bounds((RectTransform)cards[1].transform).y) / drop));
            }
            Hover(cards[0], false);
        }

        [UnityTest]
        public IEnumerator ReduceMotion_TheAccordionStillMoves_EvenlyAndWithoutEasing()
        {
            yield return Open(false);
            var (paying, paid) = Payment();
            yield return Draw(paid, true);
            yield return Draw(paying, true);
            var samples = new List<(float Seconds, float Share)>();
            yield return SampleTheDrop(samples);

            var middle = samples.Where(s => s.Seconds > 0.04f && s.Seconds < CardReveal.Seconds - 0.04f).ToArray();
            Assume.That(middle.Length, Is.GreaterThanOrEqualTo(2), "The frame rate is high enough to sample the slide.");
            foreach (var (seconds, share) in middle)
                Assert.AreEqual(seconds / CardReveal.Seconds, share, 0.15f, $"At {seconds:0.000} s the card has gone evenly.");
            Assert.AreEqual(1f, samples.Last().Share, 0.01f, "And it got all the way.");
        }

        [UnityTest]
        public IEnumerator WithMotion_TheAccordionStartsFastAndLandsSoftly()
        {
            yield return Open(false);
            var (paying, paid) = Payment();
            yield return Draw(paid, false);
            yield return Draw(paying, false);
            yield return Settle();
            var samples = new List<(float Seconds, float Share)>();
            yield return SampleTheDrop(samples);

            var early = samples.Where(s => s.Seconds > 0.04f && s.Seconds < 0.1f).ToArray();
            Assume.That(early.Length, Is.GreaterThanOrEqualTo(1), "The frame rate is high enough to sample the slide.");
            foreach (var (seconds, share) in early)
                Assert.Greater(share, seconds / CardReveal.Seconds + 0.15f, $"At {seconds:0.000} s the card is well ahead of an even slide.");
            Assert.AreEqual(1f, samples.Last().Share, 0.01f, "And it got all the way.");
        }

        private bool HitsCard(CardView card)
        {
            var rect = (RectTransform)card.transform;
            var camera = _layout.GetComponent<Canvas>().worldCamera;
            var centre = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = centre }, hits);
            return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<CardView>() == card;
        }
    }
}
