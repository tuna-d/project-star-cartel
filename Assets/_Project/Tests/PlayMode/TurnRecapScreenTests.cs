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
    /// <summary>The Turn Recap panel, "SINCE YOUR TURN", under the LOG pill on the Game scene, with a simulated mouse.</summary>
    public class TurnRecapScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private bool _reduceMotion;

        [SetUp]
        public void RememberSettings()
        {
            _reduceMotion = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
        }

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
        }

        private static ScreenRenderer Renderer => Object.FindFirstObjectByType<ScreenRenderer>();

        private static MoveLogView Log => Object.FindFirstObjectByType<MoveLogView>();

        /// <summary>A recap of <paramref name="moves"/> opponent moves, the viewer being player 0.</summary>
        internal static TurnRecap RecapOf(int moves)
        {
            var phrased = Enumerable.Range(0, moves).Select(i =>
            {
                var player = new PlayerId(1 + i % 2);
                return new PhrasedMove(player, new GameEvent[0], "TAG", $"{(i % 2 == 0 ? "Vex" : "Nyra")} · placed Planet {i + 1}");
            });
            return TurnRecap.Of(phrased, new PlayerId(0));
        }

        private static ActionSummary Summary(string text)
        {
            var deck = DeckFactory.CreateDeck();
            return new ActionSummary(new TurnStarted(new PlayerId(1)), new PlayerId(1), text, new[] { new Card(900, deck[0]) }, 0, null);
        }

        private static Rect BoxIn(Transform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var local = corners.Select(space.InverseTransformPoint).ToArray();
            return Rect.MinMaxRect(local.Min(c => c.x), local.Min(c => c.y), local.Max(c => c.x), local.Max(c => c.y));
        }

        private static TMP_Text[] Labels(TurnRecapView panel) => panel.Rect.GetComponentsInChildren<TMP_Text>().Where(t => t.isActiveAndEnabled).ToArray();

        private static Button ButtonLabelled(TurnRecapView panel, string label) =>
            panel.Rect.GetComponentsInChildren<Button>().FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == label);

        [UnityTest]
        public IEnumerator ThePanel_SitsUnderTheLogPill_WithItsTitleAndOneLinePerMove()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;

            panel.Set(RecapOf(3), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();

            var labels = Labels(panel);
            Assert.IsTrue(labels.Any(l => l.text == "SINCE YOUR TURN"));
            CollectionAssert.AreEqual(new[] { "Vex · placed Planet 1", "Nyra · placed Planet 2", "Vex · placed Planet 3" },
                labels.Where(l => l.name == "Line").Select(l => l.text));
            Assert.IsNull(ButtonLabelled(panel, "+0 more · VIEW IN LOG"));
            Assert.AreEqual(1, panel.Rect.GetComponentsInChildren<Button>().Count(b => b.LabelText() == TurnRecapView.CloseLabel));
            var canvas = Renderer.GetComponentInParent<Canvas>().rootCanvas.transform;
            var pill = BoxIn(canvas, (RectTransform)Log.GetComponentInChildren<Button>().transform);
            var box = BoxIn(canvas, panel.Rect);
            Assert.LessOrEqual(box.xMax, pill.xMin, "In landscape the panel stands left of the LOG pill, where the Action Summary sits.");
        }

        [UnityTest]
        public IEnumerator WithMoreThanFiveMoves_ItEndsWithTheFurtherCount_WhichOpensTheMoveLog()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            Log.Show(Enumerable.Range(0, 12).Select(i => $"Entry number {i}.").ToArray());

            panel.Set(RecapOf(7), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();

            Assert.AreEqual(5, Labels(panel).Count(l => l.name == "Line"));
            var more = ButtonLabelled(panel, "+2 more · VIEW IN LOG");
            Assert.IsNotNull(more);
            Assert.IsFalse(Log.IsOpen);

            yield return Click(more);

            Assert.IsTrue(Log.IsOpen, "VIEW IN LOG opens the Move Log.");
            Assert.IsFalse(panel.IsOpen, "...and closes the recap.");
        }

        [UnityTest]
        public IEnumerator ItOpensOnlyAfterTheActionSummaryCardsHavePlayed()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            var card = Renderer.SummaryCard;
            var summary = Summary("Vex stole your Draco Planet.");

            card.Offer(new[] { summary });
            panel.Set(RecapOf(2), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => card.IsOpen, "the Action Summary card to open");
            Assert.IsFalse(panel.IsOpen, "The recap waits while the Action Summary shows.");

            var openTogether = false;
            yield return PlayModeWait.Until(() =>
            {
                openTogether |= card.IsOpen && panel.IsOpen;
                return card.Shown == null && panel.IsOpen;
            }, "the recap to open once the summary has gone", 12f);
            Canvas.ForceUpdateCanvases();

            Assert.IsFalse(openTogether, "The recap never showed while the Action Summary did.");
            Assert.IsFalse(card.IsOpen);
            Assert.IsTrue(Labels(panel).Any(l => l.text == "SINCE YOUR TURN"), "It is the recap that opened.");
            Assert.AreEqual(2, Labels(panel).Count(l => l.name == "Line"), "With every line of the recap.");
        }

        [UnityTest]
        public IEnumerator AClickOnThePanel_ClosesItAndReportsIt()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            var dismissed = 0;
            panel.Dismissed += () => dismissed++;
            panel.Set(RecapOf(2), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();

            var title = Labels(panel).First(l => l.text == "SINCE YOUR TURN");
            yield return ClickAt(RectTransformUtility.WorldToScreenPoint(null, title.rectTransform.TransformPoint(title.rectTransform.rect.center)));

            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual(1, dismissed);
        }

        [UnityTest]
        public IEnumerator TheCloseMark_ClosesItAndReportsIt()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            var dismissed = 0;
            panel.Dismissed += () => dismissed++;
            panel.Set(RecapOf(2), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();

            yield return Click(ButtonLabelled(panel, TurnRecapView.CloseLabel));

            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual(1, dismissed);
        }

        [UnityTest]
        public IEnumerator WithoutARecap_ThePanelCloses()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            panel.Set(RecapOf(2), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");

            panel.Set(null, GameLaunch.Setup.PlayerNames);

            Assert.IsFalse(panel.IsOpen);
        }

        [UnityTest]
        public IEnumerator InLandscape_ThePanelAndTheSummaryCardStandLeftOfTheVaultColumn_TopLevelWithThePill()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            var card = Renderer.SummaryCard;
            panel.Set(RecapOf(5), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();
            var cardBoxOnTheScreen = default(Rect);
            var canvasRoot = Renderer.GetComponentInParent<Canvas>().rootCanvas.transform;
            card.Offer(new[] { Summary("Vex stole your Draco Planet.") });
            panel.Set(null, GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => card.IsOpen, "the Action Summary card to open");
            yield return PlayModeWait.Until(() => BoxIn(canvasRoot, card.Rect).xMax <= BoxIn(canvasRoot, (RectTransform)Log.transform).xMin + 1f,
                "the card to slide in", 6f);
            cardBoxOnTheScreen = BoxIn(canvasRoot, card.Rect);
            panel.Set(RecapOf(5), GameLaunch.Setup.PlayerNames);

            var canvas = Renderer.GetComponentInParent<Canvas>().rootCanvas.transform;
            Assert.Greater(Screen.width, Screen.height, "The test runs in landscape.");
            var pill = BoxIn(canvas, (RectTransform)Log.transform);
            var vault = BoxIn(canvas, (RectTransform)Object.FindFirstObjectByType<ScreenRenderer>().VaultArea);
            var box = BoxIn(canvas, panel.Rect);
            Assert.LessOrEqual(box.xMax, Mathf.Min(pill.xMin, vault.xMin), "The panel stands left of the pill and the Vault column.");
            Assert.AreEqual(pill.yMax, box.yMax, 1f, "Its top is level with the pill.");

            var cardBox = cardBoxOnTheScreen;
            Assert.LessOrEqual(cardBox.xMax, Mathf.Min(pill.xMin, vault.xMin) + 1f, "The Action Summary card shares the place.");
            Assert.AreEqual(pill.yMax, cardBox.yMax, 1f);
        }

        [Test]
        public void InPortrait_ThePanelHangsRightUnderTheLogPill()
        {
            var parent = new GameObject("Screen", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                parent.sizeDelta = new Vector2(720f, 1280f);
                var pill = new GameObject("Pill", typeof(RectTransform)).GetComponent<RectTransform>();
                pill.SetParent(parent, false);
                pill.anchorMin = pill.anchorMax = pill.pivot = Vector2.one;
                pill.sizeDelta = new Vector2(120f, 40f);
                pill.anchoredPosition = new Vector2(-16f, -20f);

                var place = LogPillSide.Position(pill, null, 16f);

                Assert.AreEqual(new Vector2(-16f, -20f - 40f - 8f), place);
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        /// <summary>QA N-09: LOG opened the Move Log under the Turn Recap, which draws itself to the front.</summary>
        [UnityTest]
        public IEnumerator LogWithTheRecapOpen_ShowsTheMoveLogOnTop_AndClosesTheRecap()
        {
            yield return OpenGame();
            Log.Show(Enumerable.Range(0, 12).Select(i => $"Entry number {i}.").ToArray());
            var panel = Renderer.TurnRecapPanel;
            Assert.IsNotNull(Renderer.SummaryCard);
            var dismissed = 0;
            panel.Dismissed += () => dismissed++;
            panel.Set(RecapOf(5), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();
            Assert.Less(Log.transform.GetSiblingIndex(), panel.transform.GetSiblingIndex(), "The recap draws itself to the front when it opens.");

            yield return Click(Log.GetComponentInChildren<Button>());
            yield return null;

            Assert.IsTrue(Log.IsOpen, "LOG opens the Move Log.");
            Assert.IsFalse(panel.IsOpen, "...and closes the Turn Recap.");
            Assert.AreEqual(1, dismissed, "The session is told, so the recap stays closed.");
            // The window would be drawn under the recap, or the Action Summary, if they were still the last to open.
            Assert.Greater(Log.transform.GetSiblingIndex(), panel.transform.GetSiblingIndex());
            Assert.Greater(Log.transform.GetSiblingIndex(), Renderer.SummaryCard.transform.GetSiblingIndex());
        }

        [UnityTest]
        public IEnumerator TheMoveLog_StaysOnTop_OfAnActionSummaryThatOpensWhileItIsOpen()
        {
            yield return OpenGame();
            Log.Show(Enumerable.Range(0, 12).Select(i => $"Entry number {i}.").ToArray());
            yield return Click(Log.GetComponentInChildren<Button>());
            Assert.IsTrue(Log.IsOpen);

            Renderer.SummaryCard.Offer(new[] { Summary("Vex stole your Draco Planet.") });
            yield return PlayModeWait.Until(() => Renderer.SummaryCard.IsOpen, "the Action Summary card to open");
            yield return null;

            Assert.IsTrue(Log.IsOpen);
            Assert.Greater(Log.transform.GetSiblingIndex(), Renderer.SummaryCard.transform.GetSiblingIndex(), "The open Move Log is still on top.");
        }

        [UnityTest]
        public IEnumerator AClosedPanel_StaysClosed_AfterAnotherDrawOfTheSameScreen()
        {
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            var recap = RecapOf(2);
            panel.Set(recap, GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();

            yield return Click(ButtonLabelled(panel, TurnRecapView.CloseLabel));
            panel.Set(recap, GameLaunch.Setup.PlayerNames);
            yield return null;

            Assert.IsFalse(panel.IsOpen, "The same recap offered again does not reopen the panel.");
        }

        private static Vector2 CentreOf(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        private static RectTransform OpenHandCard() => (RectTransform)Renderer.HandOf(Renderer.Viewer).GetComponentsInChildren<CardView>()
            .First(view => view.GetComponent<CardPointer>() != null && view.Definition.Kind == CardKind.Money).transform;

        private static bool ShowsPlayMenu() => Renderer.OverlayArea.Find("PlayMenu") != null && Renderer.OverlayArea.Find("PlayMenu").gameObject.activeInHierarchy;

        [UnityTest]
        public IEnumerator SelectingAHandCard_ClosesThePanel_AndItsMenuIsNotCovered()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            panel.Set(RecapOf(5), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");

            yield return ClickAt(CentreOf(OpenHandCard()));
            yield return PlayModeWait.Until(ShowsPlayMenu, "the play menu");

            Assert.IsFalse(panel.IsOpen, "Selecting a hand card closes the Turn Recap.");
        }

        [UnityTest]
        public IEnumerator StartingToDragAHandCard_ClosesThePanel()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            var panel = Renderer.TurnRecapPanel;
            panel.Set(RecapOf(5), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");

            var start = CentreOf(OpenHandCard());
            Set(_mouse.position, start);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            for (var i = 1; i <= 6; i++)
            {
                Set(_mouse.position, start + new Vector2(0f, 25f * i));
                yield return null;
            }

            yield return PlayModeWait.Until(() => !panel.IsOpen, "the Turn Recap to close when a hand card is picked up");
            Assert.IsFalse(panel.IsOpen, "Picking a hand card up closes the Turn Recap.");
            Release(_mouse.leftButton);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheCloseMark_KeepsTheSelectedCardSelected()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            yield return ClickAt(CentreOf(OpenHandCard()));
            yield return PlayModeWait.Until(ShowsPlayMenu, "the play menu");
            var panel = Renderer.TurnRecapPanel;
            panel.Set(RecapOf(2), GameLaunch.Setup.PlayerNames);
            yield return PlayModeWait.Until(() => panel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();

            yield return Click(ButtonLabelled(panel, TurnRecapView.CloseLabel));

            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(ShowsPlayMenu(), "The × closes only the panel; the card stays selected.");
        }

        private IEnumerator OpenGame()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            _mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return PlayModeWait.Until(() => module.isActiveAndEnabled && InputSystem.devices.Contains(_mouse), "the input module to take up the mouse");
        }

        private IEnumerator Click(Button button)
        {
            var target = (RectTransform)button.transform;
            yield return ClickAt(RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
        }

        private IEnumerator ClickAt(Vector2 point)
        {
            Set(_mouse.position, point);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
