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
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The winner screen: the Game Summary table, the celebration over it, and the buttons that stay where they are.</summary>
    public class WinnerCelebrationScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private ScreenRenderer _renderer;
        private GameEffects _effects;

        [TearDown]
        public void Clean()
        {
            _effects?.Stop();
            GameLaunch.Setup = null;
        }

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.LoadGameScene();
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return PlayModeWait.ForPlaybackToEnd();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _effects = new GameEffects(_renderer);
        }

        internal static ScreenModel WinnerScreenModel()
        {
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            return HotSeatSession.Start(won, new[] { "Tuna-D", "Nyra" }, openHands: true).Screen;
        }

        private IEnumerator Click(RectTransform target)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static void UseWindow(int width, int height, DevicePlatform platform = DevicePlatform.Desktop)
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            layout.Simulate(platform, platform == DevicePlatform.Mobile ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0, 0, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = new Vector2(width, height) / scale;
            canvasRect.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
        }

        private static void AssertTextFits(TMP_Text text)
        {
            text.ForceMeshUpdate();
            Assert.IsFalse(text.isTextTruncated, text.text);
            var bounds = text.textBounds;
            var box = text.rectTransform.rect;
            Assert.GreaterOrEqual(bounds.min.x, box.xMin - 0.5f, text.text);
            Assert.LessOrEqual(bounds.max.x, box.xMax + 0.5f, text.text);
            Assert.GreaterOrEqual(bounds.min.y, box.yMin - 0.5f, text.text);
            Assert.LessOrEqual(bounds.max.y, box.yMax + 0.5f, text.text);
        }

        private static void AssertTitleAndNoteFit(Transform panel, string titleName)
        {
            var title = panel.Find(titleName).GetComponent<TMP_Text>();
            var note = panel.Find("Note").GetComponent<TMP_Text>();
            AssertTextFits(title);
            AssertTextFits(note);
            Assert.Greater(WorldRect(title.rectTransform).yMin, WorldRect(note.rectTransform).yMax);
        }

        /// <summary>
        /// A game over by Deck Exhaustion in which Nyra and Vex tie on 2 Complete Systems and Vex's larger Vault breaks the tie; its winner
        /// screen's note is "Tied on 2 Complete Systems; Vex had the larger Vault".
        /// </summary>
        internal static ScreenModel TieBrokenByTheVault()
        {
            var ids = new[]
            {
                "planet.draco", "planet.phoenix", "planet.draco", "planet.phoenix", "planet.lyra", "planet.aquila",
                "planet.lyra", "planet.aquila", "money.1", "planet.aquila", "money.1", "money.1", "money.5",
            };
            var deck = DeckFactory.CreateDeck();
            var game = Game.Create(2, ids.Select(id => deck.First(card => card.Id == id)).ToArray(), new Pcg32(1));
            while (game.Outcome == null)
            {
                var player = game.ActivePlayer;
                var view = game.ViewFor(player);
                var card = view.Hand.FirstOrDefault();
                Command move = card == null || view.PlaysLeft == 0 ? new EndTurn(player)
                    : card.Definition.IsPlanet ? new PlacePlanet(player, card.InstanceId, card.Definition.Systems[0])
                    : new PlayToVault(player, card.InstanceId);
                Assert.IsTrue(game.Execute(move).Accepted);
            }
            return HotSeatSession.Start(game, new[] { "Nyra", "Vex" }, openHands: true).Screen;
        }

        // Stage the public renderer input, including the spec's six-card stress case.
        internal static ScreenModel FinishedGame(int players, int columnCards, bool tie)
        {
            var game = Game.Create(players, 7UL);
            var screen = HotSeatSession.Start(game, openHands: true).Screen;
            var definitions = DeckFactory.CreateDeck();
            var nextId = 1000;
            Card Card(string id) => new Card(nextId++, definitions.First(c => c.Id == id));
            var tallest = columnCards == 6 ? StarSystemId.Orion : columnCards == 5 ? StarSystemId.Cassiopeia : StarSystemId.Lyra;
            var systems = new[] { tallest, StarSystemId.Pegasus, StarSystemId.Aquila };
            var winners = Enumerable.Range(0, tie ? players : 1).Select(p => new PlayerId(p)).ToArray();
            var groups = winners.ToDictionary(p => p, p => (System.Collections.Generic.IReadOnlyList<PlanetGroup>)systems.Select(system =>
            {
                var planets = Enumerable.Range(0, StarSystems.Get(system).Size)
                    .Select(i => Card("planet." + system.ToString().ToLowerInvariant())).ToArray();
                // Orion with add-ons is a renderer stress fixture, not a change to its GameCore placement rules.
                return new PlanetGroup(system, planets, Card("action.space-station"),
                    system == tallest && columnCards >= 4 ? Card("action.orbital-colony") : null);
            }).ToArray());
            var winner = new WinnerScreen(winners, tie ? GameEnding.DeckExhaustion : GameEnding.ThreeCompleteSystems,
                tie ? "Players tie!" : "Player 1 wins!", tie ? "The cards ran out" : "with 3 Complete Systems", groups,
                game.Summary.Select(row => new WinnerSummaryRow(row, winners.Contains(row.Player))).ToArray());
            return new ScreenModel(screen.Viewer, screen.View, screen.PlayerNames, screen.Difficulties, screen.Opponents,
                screen.Vault, screen.Hand, false, screen.SelectableCards, null, screen.PlayOptions, screen.SelectableSystems,
                false, screen.SelectablePlayers, null, screen.ChosenCards, screen.HighlightedCards, screen.TargetedCards,
                null, screen.PlayedPile, screen.MoveLog, false, false, false, false, null, false, null, DecisionPanel.None,
                null, null, null, screen.EventsToPlay, screen.Playback, false, false, null, winner, null, false, false, screen.Hands);
        }

        [UnityTest]
        public IEnumerator CompleteSystemsAndSummaryAndButtons_NeverOverlap_InLandscapeAndPortrait()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            foreach (var portrait in new[] { false, true })
            {
                var width = portrait ? 1080 : 1920;
                var height = portrait ? 2340 : 1080;
                UseWindow(width, height, portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop);
                for (var players = 2; players <= 5; players++)
                for (var cards = 3; cards <= 6; cards++)
                foreach (var tie in new[] { false, true })
                {
                    var screen = FinishedGame(players, cards, tie);
                    var previous = _renderer.OverlayArea.Find("Winner");
                    _renderer.Render(screen, false);
                    yield return PlayModeWait.Until(() => previous == null && _renderer.OverlayArea.Find("Winner") != null,
                        "the previous winner screen to be replaced");
                    Canvas.ForceUpdateCanvases();
                    var winner = (RectTransform)_renderer.OverlayArea.Find("Winner");
                    var table = (RectTransform)winner.Find("Game Summary");
                    var tableBounds = WorldRect(table);
                    var note = WorldRect((RectTransform)winner.Find("Note"));
                    var context = $"{players} players, {cards} cards, portrait={portrait}, tie={tie}";
                    Assert.AreEqual(players + 1, table.childCount, context);
                    foreach (RectTransform row in table)
                        Assert.GreaterOrEqual(row.rect.height, 28f, context);
                    var columns = winner.GetComponentsInChildren<RectTransform>().Where(r => r.name == "Column area").ToArray();
                    if (!tie) Assert.AreEqual(3, columns.Length, context);
                    if (!tie) Assert.AreEqual(cards + 8, winner.GetComponentsInChildren<CardView>().Length, context + " every card is visible");
                    var content = columns.Concat(winner.GetComponentsInChildren<CardView>().Select(c => (RectTransform)c.transform))
                        .Concat(winner.Cast<RectTransform>().Where(r => r.GetComponent<Button>() == null && r.name != "Frame"
                            && r.name != "Heading" && r.name != "Title" && r.name != "Note" && r.name != "Game Summary"));
                    foreach (var rect in content)
                    {
                        var bounds = WorldRect(rect);
                        Assert.GreaterOrEqual(bounds.yMin, tableBounds.yMax - 0.5f, context + " systems above table");
                        Assert.LessOrEqual(bounds.yMax, note.yMin + 0.5f, context + " systems below note");
                        Assert.GreaterOrEqual(bounds.xMin, WorldRect(winner).xMin - 0.5f, context + " systems inside left edge");
                        Assert.LessOrEqual(bounds.xMax, WorldRect(winner).xMax + 0.5f, context + " systems inside right edge");
                    }
                    foreach (var name in new[] { "PlayAgain", "MainMenu" })
                    {
                        var bounds = WorldRect((RectTransform)winner.Find(name));
                        Assert.LessOrEqual(bounds.yMax, tableBounds.yMin + 0.5f, context + " buttons below table");
                        Assert.GreaterOrEqual(bounds.yMin, WorldRect(winner).yMin, context + " buttons on screen");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator WinnerTitleAndAllSummaryHeadingsFitAtBothTextSizesAndInDesktopPortrait()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var before = GameLaunch.Settings.TextSize;
            try
            {
                foreach (var (size, width, height) in new[]
                {
                    (TextSize.Percent100, 1920, 1080), (TextSize.Percent130, 1920, 1080), (TextSize.Percent130, 552, 900),
                })
                {
                    GameLaunch.Settings.TextSize = size;
                    GameLaunch.ApplyTextSettings();
                    UseWindow(width, height);
                    var previous = _renderer.OverlayArea.Find("Winner");
                    _renderer.Render(WinnerScreenModel(), false);
                    yield return PlayModeWait.Until(() => previous == null && _renderer.OverlayArea.Find("Winner") != null,
                        "the winner screen to render at the requested size");
                    Canvas.ForceUpdateCanvases();
                    var winner = _renderer.OverlayArea.Find("Winner");
                    AssertTitleAndNoteFit(winner, "Title");
                    var headings = winner.Find("Game Summary/Header").GetComponentsInChildren<TMP_Text>();
                    CollectionAssert.AreEqual(new[] { "PLAYER", "TURNS", "COLLECTED", "PLANETS TAKEN", "BLOCKED", "SYSTEMS", "VAULT" },
                        headings.Select(h => h.text));
                    foreach (var heading in headings)
                    {
                        AssertTextFits(heading);
                        Assert.LessOrEqual(heading.textInfo.lineCount, heading.text.Split(' ').Length, heading.text);
                    }
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = before;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator TheVaultTieBreakSubtitle_DoesNotTouchTheTitleAt130Percent_InLandscapeAndPortrait(
            [Values(false, true)] bool portrait)
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var before = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                UseWindow(portrait ? 552 : 1920, portrait ? 900 : 1080);
                var screen = TieBrokenByTheVault();
                Assert.AreEqual("Tied on 2 Complete Systems; Vex had the larger Vault", screen.WinnerScreen.Note);
                var previous = _renderer.OverlayArea.Find("Winner");
                _renderer.Render(screen, false);
                yield return PlayModeWait.Until(() => previous == null && _renderer.OverlayArea.Find("Winner") != null,
                    "the winner screen to render at 130% Text Size");
                Canvas.ForceUpdateCanvases();
                var winner = _renderer.OverlayArea.Find("Winner");

                AssertTitleAndNoteFit(winner, "Title");
                var title = WorldRect((RectTransform)winner.Find("Title"));
                var note = WorldRect((RectTransform)winner.Find("Note"));
                Assert.Greater(title.yMin - note.yMax, 0f, "The subtitle sits clear below the title, with a gap.");
                Assert.AreEqual("Tied on 2 Complete Systems; Vex had the larger Vault", winner.Find("Note").GetComponent<TMP_Text>().text);
            }
            finally
            {
                GameLaunch.Settings.TextSize = before;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator HandoffTitleAndNoteFitWithAGapAt130Percent()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var before = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                UseWindow(1920, 1080);
                var session = HotSeatSession.Start(Game.Create(2, 7UL), new[] { "Tuna-D", "Nyra" });
                Assert.IsTrue(session.Screen.ShowsHandoffScreen);
                _renderer.Render(session.Screen, false);
                var panel = _renderer.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Handoff"
                    && t.Find("Name") != null && t.Find("Name").GetComponent<TMP_Text>().text == "TUNA-D");
                AssertTitleAndNoteFit(panel, "Name");
            }
            finally
            {
                GameLaunch.Settings.TextSize = before;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator TheGameSummary_HasARowPerPlayer_WithTheWinnerRowHighlighted_AboveTheButtons()
        {
            yield return Open();
            var screen = WinnerScreenModel();

            _renderer.Render(screen, false);
            yield return null;

            var table = _renderer.GetComponentsInChildren<RectTransform>().Single(r => r.name == "Game Summary");
            var rows = table.Cast<Transform>().Where(t => t.name != "Header").ToList();
            Assert.AreEqual(screen.WinnerScreen.Summary.Count, rows.Count, "One row per player.");
            Assert.AreEqual(screen.WinnerScreen.Winners.Count, rows.Count(r => r.name == "Winner row"), "Every winner's row is highlighted.");
            var headings = table.Find("Header").GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToList();
            CollectionAssert.AreEqual(new[] { "PLAYER", "TURNS", "COLLECTED", "PLANETS TAKEN", "BLOCKED", "SYSTEMS", "VAULT" }, headings);
            var winnerCells = rows.Single(r => r.name == "Winner row").GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToList();
            Assert.AreEqual(screen.NameOf(screen.WinnerScreen.Winners[0]).ToUpperInvariant(), winnerCells[0]);
            Assert.AreEqual(screen.WinnerScreen.Summary.First(r => r.IsWinner).TurnsPlayed.ToString(), winnerCells[1]);
            Assert.AreEqual("3", winnerCells[5]);
            Assert.AreEqual(Crystals.Format(0), winnerCells[6]);

            var buttons = _renderer.GetComponentsInChildren<Button>().Where(b => b.name == "PlayAgain" || b.name == "MainMenu").ToList();
            Assert.AreEqual(2, buttons.Count);
            foreach (var button in buttons)
                Assert.GreaterOrEqual(WorldRect(table).yMin, WorldRect((RectTransform)button.transform).yMax - 0.5f, "The table does not cover the buttons.");
        }

        [UnityTest]
        public IEnumerator TheCelebration_IsDrawnOverTheWinnerScreen_CatchesNoClicks_AndLeavesPlayAgainClickable()
        {
            yield return Open();
            var screen = WinnerScreenModel();
            _renderer.Render(screen, false);
            yield return null;
            var playAgainClicks = 0;
            _renderer.PlayAgainChosen += () => playAgainClicks++;

            _effects.Celebrate(Feedback.ForWinnerScreen(screen.WinnerScreen, new FeedbackContext(new PlayerId(0), false, AISpeed.Normal, new PlayerId[0])));
            yield return null;
            yield return null;

            var celebration = _renderer.OverlayArea.parent.Cast<Transform>().Single(t => t.name == "Celebration");
            Assert.Greater(celebration.childCount, 0, "Confetti, sparks and glow are on screen.");
            Assert.Greater(celebration.GetSiblingIndex(), _renderer.OverlayArea.GetSiblingIndex(), "The celebration is drawn over the winner screen.");
            Assert.IsEmpty(celebration.GetComponentsInChildren<Graphic>().Where(g => g.raycastTarget), "No effect catches a click.");
            Assert.IsEmpty(celebration.GetComponentsInChildren<CanvasGroup>().Where(g => g.blocksRaycasts));
            Assert.IsNotNull(celebration.Find("Confetti"));

            var playAgain = _renderer.GetComponentsInChildren<Button>().Single(b => b.name == "PlayAgain");
            yield return Click((RectTransform)playAgain.transform);
            Assert.AreEqual(1, playAgainClicks);
        }

        [UnityTest]
        public IEnumerator WithReduceMotion_TheCelebrationHasNoConfettiAndNoSparks()
        {
            yield return Open();
            var screen = WinnerScreenModel();
            _renderer.Render(screen, false);
            yield return null;

            _effects.Celebrate(Feedback.ForWinnerScreen(screen.WinnerScreen, new FeedbackContext(new PlayerId(0), true, AISpeed.Normal, new PlayerId[0])));
            yield return null;

            var celebration = _renderer.OverlayArea.parent.Cast<Transform>().Single(t => t.name == "Celebration");
            Assert.IsNull(celebration.Find("Confetti"));
            Assert.IsEmpty(celebration.Cast<Transform>().Where(t => t.name == "Burst"));
            Assert.IsNotEmpty(celebration.Cast<Transform>().Where(t => t.name == "Frame"), "The glow stays.");
        }

        [UnityTest]
        public IEnumerator TheCelebration_RemovesItselfWhenItEnds()
        {
            yield return Open();
            var screen = WinnerScreenModel();
            _renderer.Render(screen, false);
            yield return null;

            _effects.Celebrate(Feedback.ForWinnerScreen(screen.WinnerScreen, new FeedbackContext(new PlayerId(0), false, AISpeed.Normal, new PlayerId[0])));
            var celebration = _renderer.OverlayArea.parent.Cast<Transform>().Single(t => t.name == "Celebration");
            for (var waited = 0f; waited < 8f && celebration.childCount > 0; waited += Time.unscaledDeltaTime) yield return null;

            Assert.AreEqual(0, celebration.childCount);
        }
    }
}
