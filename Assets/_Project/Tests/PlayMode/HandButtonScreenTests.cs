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
    /// While the viewer pays the hand stays below the screen and a "HAND n" button in the Payment Sheet's footer raises it over the sheet, dimming
    /// the sheet. Raised, every hand card is on screen, and only a Raise Shields that can answer takes a click;
    /// the button glows with such a card in hand. The button again, a click on the dimmed area or playing Raise Shields lowers the hand,
    /// and a new payment starts with it lowered.
    /// </summary>
    public class HandButtonScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;
        private bool _reduceMotionBefore;
        private readonly List<int> _clicked = new List<int>();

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
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Canvas.ForceUpdateCanvases();
            // The disabled game screen's own session would answer a click too and draw its own screen over the one under test.
            typeof(ScreenRenderer).GetField(nameof(ScreenRenderer.CardClicked), BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_renderer, null);
            _clicked.Clear();
            _renderer.CardClicked += _clicked.Add;
        }

        private IEnumerator Draw(HotSeatSession session)
        {
            _renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private RectTransform CanvasRect => (RectTransform)_layout.transform;

        private Rect Bounds(RectTransform rect) => GameAreas.LocalRect(CanvasRect, rect);

        /// <summary>P1 (Player 2) pays a Bounty, holding no Raise Shields.</summary>
        private static HotSeatSession PayingWithoutShields() =>
            HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);

        /// <summary>Player 2 pays a Bounty beside Raise Shields, holding two of them (and the Shield Chain scenario's other cards).</summary>
        private static HotSeatSession PayingWithShields()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ShieldChainReady).CreateGame(), openHands: true);
            session.SelectCard(session.Screen.Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId);
            session.ChoosePlay(0);
            if (session.Screen.SelectablePlayers.Count > 0) session.SelectPlayer(new PlayerId(1));
            session.Confirm();
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.ViewerPays, "Player 2 was expected to pay the Bounty.");
            Assert.IsTrue(session.Screen.CanRaiseShields);
            return session;
        }

        private IEnumerable<CardView> HandCards(HotSeatSession session) =>
            _renderer.HandOf(session.Screen.Viewer).GetComponentsInChildren<CardView>(false);

        private static void Tap(CardView card) =>
            card.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));

        private static bool IsDimmed(CardView card) => card.TryGetComponent<CanvasGroup>(out var group) && group.alpha < 1f;

        private bool OnScreen(Rect rect) =>
            rect.xMin >= CanvasRect.rect.xMin - 1f && rect.xMax <= CanvasRect.rect.xMax + 1f
            && rect.yMin >= CanvasRect.rect.yMin - 1f && rect.yMax <= CanvasRect.rect.yMax + 1f;

        [UnityTest]
        public IEnumerator WhilePaying_AHandNButtonIsOnScreen_AndTheHandStaysBelowTheScreenEdge([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = PayingWithoutShields();
            yield return Draw(session);

            var button = _renderer.HandButton;
            Assert.IsNotNull(button, "A HAND button is on screen while the viewer pays.");
            Assert.AreEqual($"HAND {session.Screen.HandCount}", button.LabelText());
            Assert.IsTrue(OnScreen(Bounds((RectTransform)button.transform)), "It lies on the screen.");
            Assert.Less(Bounds((RectTransform)button.transform).center.y, CanvasRect.rect.yMin + CanvasRect.rect.height * 0.15f, "At the bottom.");
            Assert.IsFalse(_renderer.IsHandRaised);
            Assert.LessOrEqual(Bounds(_renderer.HandOf(session.Screen.Viewer)).yMax, CanvasRect.rect.yMin + 1f, "The hand is below the screen edge.");
            Assert.IsNull(_renderer.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == ScreenRenderer.HandScrimName), "Nothing is dimmed.");
        }

        [UnityTest]
        public IEnumerator WithoutAPayment_NoHandButtonIsShown()
        {
            yield return Open(false);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            yield return Draw(session);

            Assert.IsNull(_renderer.HandButton);
        }

        [UnityTest]
        public IEnumerator TheHandButtonLiesInTheSheetsFooter_AndCoversNoControl([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = PayingWithoutShields();
            yield return Draw(session);

            var sheet = _renderer.Sheet;
            Assert.IsNotNull(sheet, "The viewer pays on the Payment Sheet.");
            var hand = Bounds((RectTransform)_renderer.HandButton.transform);
            var footer = Bounds(sheet.Footer);
            Assert.IsTrue(hand.xMin >= footer.xMin - 0.5f && hand.xMax <= footer.xMax + 0.5f && hand.yMin >= footer.yMin - 0.5f && hand.yMax <= footer.yMax + 0.5f,
                $"The HAND button {hand} lies in the sheet's footer {footer}.");
            foreach (var control in new[] { sheet.Undo, sheet.AutoPick, sheet.RaiseShields, sheet.Pay }.Where(b => b != null))
                Assert.IsFalse(hand.Overlaps(Bounds((RectTransform)control.transform)), $"The HAND button does not cover {control.LabelText()}.");
        }

        [UnityTest]
        public IEnumerator RaisingTheHand_PutsEveryCardOnScreen_AndOnlyTheRaiseShieldsTakesAClick([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = PayingWithShields();
            yield return Draw(session);

            _renderer.HandButton.onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(_renderer.IsHandRaised);
            var cards = HandCards(session).ToArray();
            Assert.AreEqual(session.Screen.Hand.Count, cards.Length);
            foreach (var card in cards) Assert.IsTrue(OnScreen(Bounds((RectTransform)card.transform)), card.name + " is on screen.");
            var shields = session.Screen.UsableSpecialCards.ToArray();
            Assert.IsNotEmpty(shields);
            foreach (var card in cards)
            {
                var id = int.Parse(card.name.Substring(card.name.IndexOf('#') + 1));
                if (shields.Contains(id)) Assert.IsFalse(IsDimmed(card), "A playable Raise Shields is lit.");
                else Assert.IsTrue(IsDimmed(card), card.name + " is dimmed.");
            }
            _clicked.Clear();
            foreach (var card in cards) Tap(card);
            CollectionAssert.AreEquivalent(shields, _clicked, "Only a Raise Shields takes a click.");
            Assert.IsNotNull(_renderer.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == ScreenRenderer.HandScrimName),
                "The sheet is dimmed behind the hand.");
        }

        /// <summary>Where <paramref name="target"/> is drawn among everything under <paramref name="root"/>: its place in a depth-first walk, which is the drawing order of one canvas.</summary>
        private static int DrawOrder(Transform root, Transform target)
        {
            var order = 0;
            int Walk(Transform node)
            {
                if (node == target) return order;
                order++;
                foreach (Transform child in node)
                {
                    if (!child.gameObject.activeInHierarchy) continue;
                    var found = Walk(child);
                    if (found >= 0) return found;
                }
                return -1;
            }
            return Walk(root);
        }

        [UnityTest]
        public IEnumerator TheRaisedHandsScrim_IsDrawnOverThePaymentSheet_AndCoversIt([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = PayingWithShields();
            yield return Draw(session);
            _renderer.ToggleHand();
            yield return null;
            Canvas.ForceUpdateCanvases();

            var root = CanvasRect;
            var scrim = _renderer.GetComponentsInChildren<Image>().Single(i => i.name == ScreenRenderer.HandScrimName).rectTransform;
            var sheet = _renderer.Sheet.Root;
            Assert.Greater(DrawOrder(root, scrim), DrawOrder(root, sheet), "The scrim is drawn over the Payment Sheet.");
            var inside = Bounds(sheet);
            var over = Bounds(scrim);
            Assert.IsTrue(over.xMin <= inside.xMin + 0.5f && over.xMax >= inside.xMax - 0.5f && over.yMin <= inside.yMin + 0.5f && over.yMax >= inside.yMax - 0.5f,
                "The sheet lies wholly under the scrim.");
            Assert.GreaterOrEqual(scrim.GetComponent<Image>().color.a, 0.5f, "The scrim dims clearly.");
        }

        [UnityTest]
        public IEnumerator WithNoRaiseShields_EveryCardOfTheRaisedHandIsDimmedAndTakesNoClick()
        {
            yield return Open(false);
            var session = PayingWithoutShields();
            yield return Draw(session);

            _renderer.ToggleHand();
            yield return null;

            var cards = HandCards(session).ToArray();
            Assert.IsNotEmpty(cards);
            _clicked.Clear();
            foreach (var card in cards)
            {
                Assert.IsTrue(IsDimmed(card), card.name + " is dimmed.");
                Tap(card);
            }
            Assert.IsEmpty(_clicked);
        }

        [UnityTest]
        public IEnumerator TheButtonAgain_AndAClickOnTheDimmedArea_LowerTheHand()
        {
            yield return Open(false);
            var session = PayingWithoutShields();
            yield return Draw(session);

            _renderer.HandButton.onClick.Invoke();
            Assert.IsTrue(_renderer.IsHandRaised);
            _renderer.HandButton.onClick.Invoke();
            Assert.IsFalse(_renderer.IsHandRaised, "The button again lowers it.");
            Assert.LessOrEqual(Bounds(_renderer.HandOf(session.Screen.Viewer)).yMax, CanvasRect.rect.yMin + 1f);

            _renderer.ToggleHand();
            var scrim = _renderer.GetComponentsInChildren<Button>().Single(b => b.name == ScreenRenderer.HandScrimName);
            scrim.onClick.Invoke();
            Assert.IsFalse(_renderer.IsHandRaised, "A click on the dimmed area lowers it.");
            Assert.IsFalse(_renderer.LowerRaisedHand(), "Nothing is left to lower.");
        }

        [UnityTest]
        public IEnumerator PlayingTheRaiseShieldsFromTheRaisedHand_PlaysItAsTheLedgersButtonDoes_AndLowersTheHand()
        {
            yield return Open(false);
            var session = PayingWithShields();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);
            _renderer.ToggleHand();
            yield return null;
            var shield = HandCards(session).First(c => c.Definition.ActionType == ActionType.RaiseShields && !IsDimmed(c));

            Tap(shield);

            Assert.IsFalse(_renderer.IsHandRaised, "Playing it lowers the hand.");
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ShieldsRaised>(), "The shields were raised, as the Ledger's button does.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator TheButtonGlows_OnlyWithAPlayableRaiseShieldsInHand()
        {
            yield return Open(false);
            var without = PayingWithoutShields();
            yield return Draw(without);
            Assert.IsFalse(Glows(), "No Raise Shields in hand: no glow.");

            var plainFrame = FrameColour();
            var plainLabel = LabelColour();

            var with = PayingWithShields();
            yield return Draw(with);
            Assert.IsTrue(Glows(), "A Raise Shields that can answer is in hand: the button glows.");
            Assert.AreEqual(Tokens.Colors.Accent, FrameColour(), "Lit, its border is the accent colour.");
            Assert.AreEqual(Tokens.Colors.Accent, LabelColour(), "Lit, so is its label.");
            Assert.AreNotEqual(plainFrame, FrameColour(), "A plain border without a playable card, an accent one with it.");
            Assert.AreNotEqual(plainLabel, LabelColour());
        }

        [UnityTest]
        public IEnumerator TheHandButtonHasASolidSurfaceBehindItsLabel([Values(false, true)] bool lit)
        {
            yield return Open(false);
            var session = lit ? PayingWithShields() : PayingWithoutShields();
            yield return Draw(session);

            var plate = _renderer.HandButton.GetComponent<Image>();
            Assert.IsNotNull(plate, "The button has a backplate.");
            Assert.AreEqual(Tokens.Colors.Surface, plate.color, "Filled with the surface colour, like the HUD's pills.");
            Assert.IsTrue(plate.raycastTarget);
            Assert.AreEqual(1f, plate.color.a, "Opaque, so the planet's lines do not run through the label.");
        }

        private Color FrameColour() => _renderer.HandButton.transform.Find("Frame").GetComponent<Image>().color;

        private Color LabelColour() => _renderer.HandButton.GetComponentInChildren<TMPro.TMP_Text>().color;

        private bool Glows() => _renderer.GetComponentsInChildren<Image>(false).Any(i => i.name == ScreenRenderer.HandButtonGlowName);

        [UnityTest]
        public IEnumerator ANewPaymentStartsWithTheHandLowered()
        {
            yield return Open(false);
            var first = PayingWithShields();
            yield return Draw(first);
            _renderer.ToggleHand();
            Assert.IsTrue(_renderer.IsHandRaised);

            yield return Draw(HotSeatSession.Start(2, 7UL, openHands: true));
            Assert.IsFalse(_renderer.IsHandRaised, "Not paying: the hand is down.");

            var second = PayingWithShields();
            yield return Draw(second);
            Assert.IsFalse(_renderer.IsHandRaised, "The new payment starts lowered.");
            Assert.LessOrEqual(Bounds(_renderer.HandOf(second.Screen.Viewer)).yMax, CanvasRect.rect.yMin + 1f);
        }
    }
}
