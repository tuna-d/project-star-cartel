using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>What just happened: the summary side card under the LOG pill on the Game scene, with a simulated mouse.</summary>
    public class SummaryCardScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private bool _reduceMotion;
        private bool _tipsOn;

        /// <summary>Every PlayMode test runs with Tips off, which also withholds the Action Summary; these tests need it.</summary>
        [SetUp]
        public void RememberSettings()
        {
            _reduceMotion = GameLaunch.Settings.ReduceMotion;
            _tipsOn = GameLaunch.Settings.Tips.On;
            GameLaunch.Settings.Tips.On = true;
        }

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
            GameLaunch.Settings.Tips.On = _tipsOn;
        }

        private static ActionSummary Summary(string text, int logIndex, int cards = 2)
        {
            var deck = DeckFactory.CreateDeck();
            var changed = Enumerable.Range(0, cards).Select(i => new Card(900 + i, deck[i])).ToArray();
            return new ActionSummary(new TurnStarted(new PlayerId(1)), new PlayerId(1), text, changed, logIndex);
        }

        private static ScreenRenderer Renderer => Object.FindFirstObjectByType<ScreenRenderer>();

        private static MoveLogView Log => Object.FindFirstObjectByType<MoveLogView>();

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private static Rect BoxIn(Transform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var local = corners.Select(space.InverseTransformPoint).ToArray();
            return Rect.MinMaxRect(local.Min(c => c.x), local.Min(c => c.y), local.Max(c => c.x), local.Max(c => c.y));
        }

        [UnityTest]
        public IEnumerator ASummary_SlidesInUnderTheLogPill_HoldsForAboutFiveSeconds_ThenSlidesOut()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return OpenGame();
            var card = Renderer.SummaryCard;
            var summary = Summary("Vex charged you 5 Cr (Bounty) · you paid 3 Cr and 2 Cr.", 0);

            card.SetNames(GameLaunch.Setup.PlayerNames);
            card.Offer(new[] { summary });
            yield return null;
            yield return null;

            Assert.AreSame(summary, card.Shown);
            Assert.Greater(card.Rect.anchoredPosition.x, 100f, "The card starts off the right edge and slides in.");
            yield return new WaitForSecondsRealtime(0.6f);
            Canvas.ForceUpdateCanvases();
            Assert.IsTrue(Shows(summary.Text), "The summary line is on the card.");
            var avatar = card.Rect.GetComponentInChildren<PlayerAvatar>();
            Assert.IsNotNull(avatar, "The acting player is shown as the shared Dial.");
            Assert.AreEqual(PlayerAvatar.InitialOf(GameLaunch.Setup.PlayerNames[summary.Actor.Index]), avatar.Initial);
            Assert.AreEqual(Color.HSVToRGB(0.69f, 0.5f, 0.85f), avatar.Colour);
            Assert.IsTrue(Enumerable.Range(0, PlayerAvatar.SegmentCount).All(avatar.IsSegmentFull));
            var canvas = Renderer.GetComponentInParent<Canvas>().rootCanvas.transform;
            var pill = BoxIn(canvas, (RectTransform)Log.GetComponentInChildren<Button>().transform);
            var box = BoxIn(canvas, card.Rect);
            Assert.LessOrEqual(box.yMax, pill.yMin, "The card lies under the LOG pill.");
            Assert.GreaterOrEqual(box.xMin, pill.xMin - SummaryCardView.Width, "...beside the right edge, not across the screen.");
            Assert.AreEqual(2, card.Rect.Cast<Transform>().Count(t => t.name.StartsWith("Ghost")), "A thumbnail for each card that changed hands.");
            Assert.IsTrue(card.Rect.GetComponentsInChildren<Button>().Any(b => b.LabelText() == SummaryCardView.ViewInLogLabel));

            var start = Time.realtimeSinceStartup;
            yield return WaitUntilGone(card, 9f);
            var held = Time.realtimeSinceStartup - start + 0.6f;
            Assert.IsNull(card.Shown);
            Assert.IsFalse(card.IsOpen);
            Assert.GreaterOrEqual(held, 4.5f, "It holds for about five seconds.");
            Assert.LessOrEqual(held, 6.5f);
        }

        [UnityTest]
        public IEnumerator SeveralSummaries_ShowOneAfterAnother_NeverStacked()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            var card = Renderer.SummaryCard;
            var first = Summary("First summary.", 0);
            var second = Summary("Second summary.", 1);

            card.Offer(new[] { first, second });
            yield return null;
            yield return null;

            Assert.AreSame(first, card.Shown);
            Assert.AreEqual(1, card.Waiting);
            Assert.AreEqual(1, Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Count(t => t.name == "Summary" && t.isActiveAndEnabled));
            Assert.AreEqual(0f, card.Rect.anchoredPosition.x + 16f, 0.5f, "Reduce Motion fades the card in place instead of sliding it.");

            yield return Click(ViewInLogButton());
            for (var waited = 0f; card.Shown != second && waited < 3f; waited += Time.unscaledDeltaTime) yield return null;

            Assert.AreSame(second, card.Shown, "The next summary takes the card's place once the first has left.");
            Assert.AreEqual(1, Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Count(t => t.name == "Summary" && t.isActiveAndEnabled));
        }

        [UnityTest]
        public IEnumerator ViewInLog_OpensTheMoveLogAtTheEntry()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            var log = Log;
            var entries = Enumerable.Range(0, 30).Select(i => $"Entry number {i}.").ToArray();
            log.Show(entries);
            var card = Renderer.SummaryCard;
            card.Offer(new[] { Summary("Vex stole your Draco Planet.", 4) });
            yield return null;
            yield return null;
            Assert.IsFalse(log.IsOpen);

            yield return Click(ViewInLogButton());

            Assert.IsTrue(log.IsOpen);
            Assert.AreEqual("Entry number 4.", log.MarkedEntry);
            var scroll = log.GetComponentInChildren<ScrollRect>();
            var line = scroll.content.GetComponentsInChildren<TMP_Text>().First(t => t.text == "Entry number 4.");
            Canvas.ForceUpdateCanvases();
            var viewport = BoxIn(scroll.viewport, (RectTransform)scroll.viewport);
            var entry = BoxIn(scroll.viewport, line.rectTransform);
            Assert.GreaterOrEqual(entry.yMin, viewport.yMin - 0.5f, "The entry is inside the window...");
            Assert.LessOrEqual(entry.yMax, viewport.yMax + 0.5f);
        }

        [UnityTest]
        public IEnumerator ASummary_ClearedWithTheHandoffOrTheGame_LeavesNothingOnScreen()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            var card = Renderer.SummaryCard;
            card.Offer(new[] { Summary("Vex stole your Draco Planet.", 0), Summary("Vex stole your Lyra Planet.", 1) });
            yield return null;
            yield return null;
            Assert.IsNotNull(card.Shown);

            card.Clear();

            Assert.IsNull(card.Shown);
            Assert.AreEqual(0, card.Waiting);
            Assert.IsFalse(card.IsOpen);
        }

        [UnityTest]
        public IEnumerator WithTipsOff_NoCardIsOnScreenAfterAnActionAgainstTheViewer_AndWithTipsOn_ItIs([Values(false, true)] bool tipsOn)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Settings.Tips.On = tipsOn;
            yield return OpenGame();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            // Player 2, the only Human Player, was charged 5 Cr by the AI Player's Bounty and pays it.
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), new[] { "Vex", "Ada" },
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            session.Tips = GameLaunch.Settings.Tips;
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.ViewerPays);
            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            Assert.IsNotEmpty(session.Screen.EventsToPlay, "The payment's events are waiting to play.");
            Assert.AreEqual(tipsOn, session.Screen.SummariesToPlay.Count > 0, "The session offers the summary only with Tips on.");

            Renderer.OfferSummaries(session.Screen);
            // With Tips on the card opens on a later frame; with Tips off nothing was offered, so there is nothing to wait for.
            if (tipsOn) yield return PlayModeWait.Until(() => Renderer.SummaryCard.IsOpen, "the Action Summary to slide in");

            Assert.AreEqual(tipsOn, Renderer.SummaryCard.IsOpen, tipsOn ? "With Tips on the Action Summary slides in." : "With Tips off no card is on screen.");
            Assert.AreEqual(tipsOn, Renderer.SummaryCard.Shown != null);
        }

        private static Button ViewInLogButton() => Renderer.SummaryCard.Rect.GetComponentsInChildren<Button>()
            .First(b => b.isActiveAndEnabled && b.LabelText() == SummaryCardView.ViewInLogLabel);

        private static IEnumerator WaitUntilGone(SummaryCardView card, float seconds)
        {
            for (var waited = 0f; card.Shown != null && waited < seconds; waited += Time.unscaledDeltaTime) yield return null;
        }

        private IEnumerator OpenGame()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
            var player = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; player.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(player.IsPlaying, "The opening events finish playing.");
            yield return null;
        }

        private IEnumerator Click(Button button)
        {
            var target = (RectTransform)button.transform;
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
