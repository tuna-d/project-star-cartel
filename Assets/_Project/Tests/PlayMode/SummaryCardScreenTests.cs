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
        private bool _actionSummaryOn;

        [SetUp]
        public void RememberSettings()
        {
            _reduceMotion = GameLaunch.Settings.ReduceMotion;
            _actionSummaryOn = GameLaunch.Settings.ActionSummaryOn;
        }

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
            GameLaunch.Settings.ActionSummaryOn = _actionSummaryOn;
        }

        private static ActionSummary Summary(string text, int logIndex, int cards = 2, string beforeAfter = null)
        {
            var deck = DeckFactory.CreateDeck();
            var changed = Enumerable.Range(0, cards).Select(i => new Card(900 + i, deck[i])).ToArray();
            return new ActionSummary(new TurnStarted(new PlayerId(1)), new PlayerId(1), text, changed, logIndex, beforeAfter);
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
        public IEnumerator TheBeforeAfterLine_FitsBetweenTheSummaryAndThumbnails([Values(false, true)] bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var size = portrait ? new Vector2Int(1080, 2340) : new Vector2Int(1920, 1080);
            var layoutVersion = layout.Version;
            var draws = Renderer.DrawCount;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                size, new Rect(0f, 0f, size.x, size.y));
            yield return PlayModeWait.ForRedrawAfterSimulating(layoutVersion, draws);
            Assert.AreEqual(portrait ? ScreenLayout.Portrait : ScreenLayout.Landscape, layout.Layout);

            var card = Renderer.SummaryCard;
            var summary = Summary("Vex swapped your Andromeda Planet for their Draco Planet.", 0,
                beforeAfter: "Your Andromeda 2/3 → 1/3 · Your Draco 0/2 → 1/2");
            card.Offer(new[] { summary });
            var group = card.GetComponent<CanvasGroup>();
            yield return PlayModeWait.Until(() => card.Shown == summary && group.alpha == 1f, "the Action Summary to appear");

            var labels = card.Rect.GetComponentsInChildren<TMP_Text>();
            var headline = labels.Single(label => label.text == summary.Text);
            // The card glues each arrow to its figures with no-break spaces, so compare with plain spaces.
            var detail = labels.Single(label => label.text.Replace('\u00A0', ' ') == summary.BeforeAfter);
            detail.ForceMeshUpdate();
            Assert.IsFalse(detail.isTextTruncated, "The full change is visible.");
            var detailBox = BoxIn(card.Rect, detail.rectTransform);
            Assert.Less(detailBox.yMax, BoxIn(card.Rect, headline.rectTransform).yMin);
            var thumbnails = card.Rect.Cast<RectTransform>().Where(rect => rect.name.StartsWith("Ghost")).ToArray();
            Assert.AreEqual(2, thumbnails.Length);
            foreach (var thumb in thumbnails)
            {
                var thumbBox = BoxIn(card.Rect, thumb);
                Assert.Less(thumbBox.yMax, detailBox.yMin);
                Assert.GreaterOrEqual(thumbBox.yMin, card.Rect.rect.yMin);
            }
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
            Assert.LessOrEqual(box.xMax, pill.xMin + 1f, "In landscape the card stands left of the LOG pill and the Vault column.");
            Assert.AreEqual(pill.yMax, box.yMax, 1f, "...its top level with the pill.");
            Assert.GreaterOrEqual(box.xMin, pill.xMin - SummaryCardView.Width - 600f, "...not across the screen.");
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
            Assert.AreEqual(LogPillSide.Position((RectTransform)Log.transform, Renderer.VaultArea, 16f).x, card.Rect.anchoredPosition.x, 0.5f, "Reduce Motion fades the card in place instead of sliding it.");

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
        public IEnumerator WithTipsOff_TheCardFollowsTheActionSummarySetting([Values(false, true)] bool actionSummaryOn)
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            // Player 2, the only Human Player, was charged 5 Cr by the AI Player's Bounty and pays it.
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), new[] { "Vex", "Ada" },
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            session.Tips = GameLaunch.Settings.Tips;
            session.ActionSummaryOn = actionSummaryOn;
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.ViewerPays);
            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            Assert.IsNotEmpty(session.Screen.EventsToPlay, "The payment's events are waiting to play.");
            Assert.AreEqual(actionSummaryOn, session.Screen.SummariesToPlay.Count > 0);

            Renderer.OfferSummaries(session.Screen);
            if (actionSummaryOn) yield return PlayModeWait.Until(() => Renderer.SummaryCard.IsOpen, "the Action Summary to slide in");

            Assert.AreEqual(actionSummaryOn, Renderer.SummaryCard.IsOpen);
            Assert.AreEqual(actionSummaryOn, Renderer.SummaryCard.Shown != null);
        }

        /// <summary>Ada (P0, the Human Player) holds two Andromeda Planets she places before ending her turn; Vex (P1, an AI Player) holds the <paramref name="action"/> and a Draco Planet.</summary>
        internal static Scenario VexActsAgainstAda(ActionType action, bool played = false)
        {
            var deck = DeckFactory.CreateDeck().ToList();
            var andromedas = deck.Where(c => c.Id == "planet.andromeda").Take(2).ToArray();
            var actionCard = deck.First(c => c.ActionType == action);
            var draco = deck.First(c => c.Id == "planet.draco");
            foreach (var card in andromedas.Append(actionCard).Append(draco)) deck.Remove(card);
            deck.Insert(0, andromedas[0]);
            deck.Insert(1, actionCard);
            deck.Insert(2, andromedas[1]);
            deck.Insert(3, draco);
            var script = new System.Collections.Generic.List<System.Func<Game, Command>>
            {
                game => new PlacePlanet(new PlayerId(0), game.ViewFor(new PlayerId(0)).Hand.First(c => c.Definition.Id == "planet.andromeda").InstanceId, StarSystemId.Andromeda),
                game => new PlacePlanet(new PlayerId(0), game.ViewFor(new PlayerId(0)).Hand.First(c => c.Definition.Id == "planet.andromeda").InstanceId, StarSystemId.Andromeda),
                game => new EndTurn(new PlayerId(0)),
            };
            // Vex has played the Spy Satellite against Ada's first Planet, and Ada is to answer it.
            if (played)
                script.Add(game => new PlaySpySatellite(new PlayerId(1),
                    game.ViewFor(new PlayerId(1)).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite).InstanceId,
                    game.ViewFor(new PlayerId(0)).Tables[new PlayerId(0)].SelectMany(g => g.Cards).First().InstanceId));
            return new Scenario("Vex acts against Ada", "Vex plays an action against Ada.", 2, deck, script.ToArray());
        }

        [UnityTest]
        public IEnumerator ASteal_LetThroughByTheViewer_ShowsItsSummaryCard([Values(false, true)] bool tips, [Values(false, true)] bool reduceMotion)
        {
            GameLaunch.Settings.ReduceMotion = reduceMotion;
            GameLaunch.Settings.ActionSummaryOn = true;
            var tipsWereOn = GameLaunch.Settings.Tips.On;
            GameLaunch.Settings.Tips.On = tips;
            GameLaunch.Setup = new GameSetup(VexActsAgainstAda(ActionType.SpySatellite), new[] { "Ada", "Vex" },
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            yield return PlayModeWait.OpenGameScene();
            yield return PlayModeWait.Until(() => LetItThroughButton() != null, "the Shields Window to ask Ada");
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the playback to end");

            LetItThroughButton().onClick.Invoke();

            yield return PlayModeWait.Until(() => Renderer.SummaryCard.IsOpen, "the Action Summary of the steal to slide in");
            var shown = Renderer.SummaryCard.Shown;
            StringAssert.Contains("stole your", shown.Text);
            yield return new WaitForSecondsRealtime(3f);
            Assert.AreSame(shown, Renderer.SummaryCard.Shown, "The summary holds its five seconds.");
            Assert.IsTrue(Renderer.SummaryCard.IsOpen);
            GameLaunch.Settings.Tips.On = tipsWereOn;
        }

        /// <summary>QA N-04: in hot-seat the victim's Action Summary stays up, over the Handoff Screen's wait, until it is tapped.</summary>
        [UnityTest]
        public IEnumerator InHotSeat_TheVictimsSummaryHoldsTheHandoffScreen_UntilItIsTapped([Values(false, true)] bool reduceMotion)
        {
            GameLaunch.Settings.ReduceMotion = reduceMotion;
            GameLaunch.Settings.ActionSummaryOn = true;
            var tipsWereOn = GameLaunch.Settings.Tips.On;
            GameLaunch.Settings.Tips.On = false;
            GameLaunch.Setup = new GameSetup(VexActsAgainstAda(ActionType.SpySatellite, played: true), new[] { "Ada", "Vex" },
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return PlayModeWait.Until(() => ConfirmHandoffButton("ADA") != null, "the Handoff Screen for Ada");
            AddMouse();
            yield return null;
            ConfirmHandoffButton("ADA").onClick.Invoke();
            yield return PlayModeWait.Until(() => LetItThroughButton() != null, "the Shields Window to ask Ada");
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the playback to end");

            LetItThroughButton().onClick.Invoke();

            yield return PlayModeWait.Until(() => Renderer.SummaryCard.IsOpen, "the Action Summary of the steal to slide in");
            var card = Renderer.SummaryCard;
            var shown = card.Shown;
            StringAssert.Contains("stole your", shown.Text);
            // It holds longer than a summary does, and the Handoff Screen does not come.
            yield return new WaitForSecondsRealtime(SummaryQueue.HoldSeconds + 1.5f);
            Assert.AreSame(shown, card.Shown, "The summary waits for a tap.");
            Assert.IsTrue(card.IsOpen);
            Assert.IsNull(ConfirmHandoffButton("VEX"), "The Handoff Screen waits for the summary.");

            yield return ClickCard(card);

            yield return PlayModeWait.Until(() => ConfirmHandoffButton("VEX") != null, "the Handoff Screen for Vex once the summary is closed");
            Assert.IsFalse(card.IsOpen, "The summary is gone.");
            GameLaunch.Settings.Tips.On = tipsWereOn;
        }

        /// <summary>QA N-07: a payment or a choice opening takes the Action Summary off the screen at once.</summary>
        [UnityTest]
        public IEnumerator AnActionSummary_ClosesWhenAPaymentOpens()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var card = Renderer.SummaryCard;
            card.Offer(new[] { Summary("Vex stole your Draco Planet.", 0) });
            yield return PlayModeWait.Until(() => card.IsOpen, "the Action Summary to open");
            // Player 2, the only Human Player, was charged 5 Cr by the AI Player's Bounty.
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), new[] { "Vex", "Ada" },
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.ViewerPays);

            Renderer.Render(session.Screen, false);

            Assert.IsFalse(card.IsOpen, "The payment closes the Action Summary.");
            Assert.IsNull(card.Shown);
            Assert.AreEqual(0, card.Waiting);
        }

        private static Button ConfirmHandoffButton(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == $"I'M {name}");

        private void AddMouse()
        {
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
        }

        /// <summary>Taps the card's middle, away from VIEW IN LOG.</summary>
        private IEnumerator ClickCard(SummaryCardView card)
        {
            Canvas.ForceUpdateCanvases();
            var rect = card.Rect;
            var middle = rect.TransformPoint(new Vector3(rect.rect.center.x, rect.rect.center.y + rect.rect.height * 0.2f, 0f));
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, middle));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static Button LetItThroughButton() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.isActiveAndEnabled && b.interactable && b.LabelText() == "LET IT THROUGH");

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
