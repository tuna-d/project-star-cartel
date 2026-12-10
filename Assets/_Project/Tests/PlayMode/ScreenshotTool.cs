using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// A developer tool, not a test: starts the game in the staged <see cref="Scenarios.ScreenShowcase"/> position and saves
    /// the game screen as images, so a visual change can be shown next to the approved mockups. It is <see cref="ExplicitAttribute"/>,
    /// so no normal run touches it. Run it on purpose (needs graphics, so no <c>-nographics</c>):
    /// <c>Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter StarCartel.Tests.ScreenshotTool -testResults Logs/TestResults-Screenshots.xml</c>
    /// or from the Test Runner (PlayMode, "ScreenshotTool", Run Selected). The images land in <c>Logs/screenshot-landscape.png</c>
    /// (1920x1080), <c>Logs/screenshot-portrait.png</c> (1080x2340) and <c>Logs/screenshot-desktop-portrait.png</c> (552x900).
    /// </summary>
    [Explicit("Developer tool: saves screenshots of the staged game screen under Logs; run it on purpose.")]
    public class ScreenshotTool : PlayModeInputFixture
    {
        private bool _reduceMotionBefore;

        [UnityTest]
        public IEnumerator SavesTheGameScreenOverlapFixes()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToPlace), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var effects = new GameEffects(renderer);
            var owner = new PlayerId(1);
            var complete = CommPodScreenTests.WithLastMoveTags(
                HotSeatSession.Start(CommPodScreenTests.OpponentsAtMatchPoint(5), openHands: true).Screen,
                new[] { "PLACED PHOENIX", "STOLE YOUR DRACO", Crystals.ToTmp("CHARGED YOU 5 Cr"), "PLACED LYRA" });
            void Completion()
            {
                renderer.ReduceMotion = false;
                renderer.Render(complete, false);
                var cue = FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, owner, StarSystemId.Phoenix, 0);
                effects.Play(new[] { cue });
            }

            try
            {
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-598-system-complete.png", Completion,
                    ready: () => effects.Layer.Find("System Complete").GetComponent<CanvasGroup>().alpha >= 0.99f);
            }
            finally
            {
                effects.Stop();
                renderer.ReduceMotion = true;
            }

            var menu = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true);
            menu.ClickCard(menu.Screen.Hand.First(c => c.Definition.Id == "planet.andromeda").InstanceId);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-598-zoomed-card.png",
                () => renderer.Render(menu.Screen, false));

            var discard = HotSeatSession.Start(Scenarios.Find(Scenarios.OverTheHandLimit).CreateGame(), openHands: true);
            discard.ClickCard(discard.Screen.Hand.First().InstanceId);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-598-discard.png",
                () => renderer.Render(discard.Screen, false));

            var swap = DeviceLayoutScreenTests.ConfirmingACrowdedPlanetSwap();
            void Swap()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(swap.Screen, false);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-598-planet-swap.png", Swap);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 552, 900, "screenshot-598-planet-swap-portrait.png", Swap);

            var tables = HotSeatSession.Start(HoloFloorScreenTests.SevenPlanetGroups().CreateGame(), openHands: true);
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            void TrafficBehindTax()
            {
                renderer.OneCommPodAtATime = false;
                renderer.Render(tables.Screen, false);
                traffic.Clear();
                traffic.Show(new SkyPass(1, new[] { new PlannedShip(ShipKind.Cruiser, 0f, 0f) }, 1, SkyLane.Upper, 0.5f, 0.05f), 12f);
                traffic.enabled = false;
                var tax = (RectTransform)renderer.FloorColumns[3].Find("Tax");
                var ship = traffic.Bodies.Single();
                // Freeze the pass at the point where the ship crosses the readout.
                ship.position = tax.TransformPoint(tax.rect.center);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-598-sky-traffic.png", TrafficBehindTax);
        }


        [UnityTest]
        public IEnumerator SavesThePortraitMainMenuAt130Percent()
        {
            const int width = 551;
            const int height = 900;
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var previousTextSize = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return PlayModeWait.Until(() => GameObject.Find("Tagline") != null, "the main menu subtitle");

                var menu = Object.FindFirstObjectByType<MainMenuScreen>();
                var canvas = menu.GetComponent<Canvas>();
                var scaler = menu.GetComponent<CanvasScaler>();
                var reference = scaler.referenceResolution;
                var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
                canvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)canvas.transform;
                rect.sizeDelta = new Vector2(width, height) / scale;
                rect.localScale = Vector3.one;
                rect.position = Vector3.zero;
                menu.Rebuild();
                Canvas.ForceUpdateCanvases();
                SnapCanvas(canvas, width, height, "screenshot-557-main-menu-portrait-130.png");
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator SavesTheOnlinePadlock_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Online lock") != null, "the ONLINE tab");
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvas.transform;
            foreach (var portrait in new[] { false, true })
            {
                var width = portrait ? 1080 : 1920;
                var height = portrait ? 2340 : 1080;
                rect.sizeDelta = new Vector2(width, height);
                rect.localScale = Vector3.one;
                rect.position = Vector3.zero;
                menu.Rebuild();
                Canvas.ForceUpdateCanvases();
                yield return PlayModeWait.Until(() => GameObject.Find("Online lock") != null, "the rebuilt ONLINE tab");
                SnapCanvas(canvas, width, height, "screenshot-online-" + (portrait ? "portrait" : "landscape") + ".png");
            }
        }

        [UnityTest]
        public IEnumerator SavesAdjacentCompleteMiniatures_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var screen = HotSeatSession.Start(CommPodScreenTests.AdjacentCompleteMiniaturesGame(), openHands: true).Screen;
            void Redraw() => renderer.Render(screen, false);
            // The "YOUR TURN" banner fades in over the scene; wait until it is gone so it covers nothing.
            bool BannerGone() => GameObject.Find("Turn banner") == null;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-533-miniatures-landscape.png", Redraw, ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-533-miniatures-portrait.png", Redraw, ready: BannerGone);
        }

        /// <summary>
        /// Saves the Shields Window open with the status line's short form, and a status line that wraps (a long name) with the
        /// Holo Floor's headers moved down under it, as <c>Logs/screenshot-554-*.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheShortAndWrappedStatusLine_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            // Player 1 plays a Spy Satellite on a Planet of Player 2, who is asked in the Shields Window.
            ScreenModel Spy(string[] names)
            {
                var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
                var player = new PlayerId(0);
                var spy = game.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite);
                var target = game.ViewFor(player).Tables[new PlayerId(1)].SelectMany(g => g.Cards).First();
                Assert.IsTrue(game.Execute(new PlaySpySatellite(player, spy.InstanceId, target.InstanceId)).Accepted);
                return HotSeatSession.Start(game, names, openHands: true).Screen;
            }

            var shortForm = Spy(new[] { "Ada", "tuna-d", "Grace" });
            var wrapped = Spy(new[] { "Ada", "Bartholomew Montgomery-Fitzgerald", "Grace" });
            // A status line that wraps outside the Shields Window: a Planet picked from the hand, a long name in front.
            var picked = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(),
                new[] { "Bartholomew Montgomery-Fitzgerald", "Ada" }, openHands: true);
            picked.ClickCard(picked.Screen.Hand.First(c => c.Definition.Kind == CardKind.Planet).InstanceId);
            var pickedScreen = picked.Screen;
            bool BannerGone() => GameObject.Find("Turn banner") == null;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-554-shields-window-landscape.png",
                () => renderer.Render(shortForm, false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-554-shields-window-portrait.png",
                () => renderer.Render(shortForm, false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-554-wrapped-landscape.png",
                () => renderer.Render(wrapped, false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-554-wrapped-portrait.png",
                () => renderer.Render(wrapped, false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-554-wrapped-headers-landscape.png",
                () => renderer.Render(pickedScreen, false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-554-wrapped-headers-portrait.png",
                () => renderer.Render(pickedScreen, false), ready: BannerGone);
        }

        [UnityTest]
        public IEnumerator SavesTheOpponentVaultMiniCards_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var screen = HotSeatSession.Start(CommPodScreenTests.MixedVaultGame(), openHands: true).Screen;
            void Redraw()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(screen, false);
                if (!renderer.IsCommPodOpen(new PlayerId(1))) renderer.ToggleCommPod(new PlayerId(1));
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-528-vault-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-528-vault-portrait.png", Redraw);
        }

        /// <summary>A Galactic Gala between payments, with the paid total and remaining debt.</summary>
        [UnityTest]
        public IEnumerator SavesAGalacticGalaMidPayment_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return PlayModeWait.LoadGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the game to settle");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9601, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var money = new Card(9602, deck.First(d => d.Id == "money.3"));
            var payer = new PlayerId((viewer.Index + 1) % 3);
            var next = new PlayerId((viewer.Index + 2) % 3);
            var breakdown = new PaymentBreakdown();
            breakdown.Record(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new PaymentRequired(payer, viewer, 2),
                new PaymentMade(payer, viewer, new[] { money }),
            }, new PaymentDecision(next, viewer, 2));
            void Redraw()
            {
                renderer.CloseLedger();
                renderer.LedgerFor(breakdown.Open(viewer, null));
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-502-gala-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-502-gala-portrait.png", Redraw);
        }

        [UnityTest]
        public IEnumerator SavesWrappedMoveLogEntries_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TablesInPlay));
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            void Redraw()
            {
                log.Show(new[]
                {
                    "Player 1 drew 2 cards.",
                    "Vex charged Player 1 a Regional Tax Levy for the Draco and Andromeda Star Systems.",
                    "Player 1 paid Vex 3 Crystals."
                });
                if (!log.IsOpen) log.Toggle();
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-543-log-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-543-log-portrait.png", Redraw);
        }

        [UnityTest]
        public IEnumerator SavesChoiceOnlyBanner_IdleAndAI()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var game = Scenarios.Find(Scenarios.TablesInPlay).CreateGame();
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            void Redraw() => renderer.Render(session.Screen, false);
            Assert.IsEmpty(session.Screen.Prompt);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-501-idle.png", Redraw);
            session.EndTurn();
            session.PlaybackFinished();
            Assert.IsNotNull(session.Screen.WaitingOnAI);
            Assert.IsEmpty(session.Screen.Prompt);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-501-ai.png", Redraw);
        }


        /// <summary>Ticket #614: the Human Match Point HUD at 130% and six- and seven-card hands in a narrow landscape window.</summary>
        [UnityTest]
        public IEnumerator SavesHumanMatchPointAndNarrowLandscapeHand()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var previousSize = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.TextSize = TextSize.Percent130;
            GameLaunch.ApplyTextSettings();
            try
            {
                var winning = Scenarios.Find(Scenarios.OneMoveFromWinning);
                GameLaunch.Setup = new GameSetup(winning, openHands: true,
                    seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
                yield return PlayModeWait.OpenGameScene();
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-614-match-point-130.png");

                GameLaunch.Settings.TextSize = TextSize.Percent100;
                GameLaunch.ApplyTextSettings();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var session = HotSeatSession.Start(2, 7UL, openHands: true);
                session.PlaybackFinished();
                yield return CaptureHand(7);
                var bankable = session.Screen.Hand.First(c => session.Screen.DropZones.TryGetValue(c.InstanceId, out var offers)
                    && offers.Any(offer => offer.Zone == DropZone.Vault));
                session.DropCard(bankable.InstanceId, DropZone.Vault);
                session.PlaybackFinished();
                yield return CaptureHand(6);

                IEnumerator CaptureHand(int count)
                {
                    Assert.AreEqual(count, session.Screen.Hand.Count);
                    var draws = renderer.DrawCount;
                    return Capture(layout, DevicePlatform.Desktop, 800f, 900, 1000, $"screenshot-614-narrow-hand-{count}.png",
                        () => renderer.Render(session.Screen, false), ready: () => renderer.DrawCount > draws);
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>Ticket #489: incomplete, Complete and Add-on column headings in both layouts.</summary>
        [UnityTest]
        public IEnumerator SavesTheFloorTaxHeadings_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.OpenGameScene();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-489-landscape.png");
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-489-portrait.png");
        }

        /// <summary>Saves the monitor resolution and disabled arrows in Fullscreen Settings.</summary>
        [UnityTest]
        public IEnumerator SavesFullscreenSettings()
        {
            var settings = GameLaunch.Settings;
            var beforeMode = settings.DisplayMode;
            var beforeCapabilities = GameLaunch.Capabilities;
            _reduceMotionBefore = settings.ReduceMotion;
            settings.ReduceMotion = true;
            settings.DisplayMode = DisplayMode.Fullscreen;
            GameLaunch.Capabilities = PlatformCapabilities.Windows;
            try
            {
                GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
                yield return PlayModeWait.OpenGameScene();
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var pause = Object.FindFirstObjectByType<PauseScreen>();
                yield return Prepare(layout, DevicePlatform.Desktop, 800f, 1920, 1080);
                pause.Open();
                Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                    .Single(b => b.LabelText() == "SETTINGS").onClick.Invoke();
                yield return PlayModeWait.Until(() => GameObject.Find("Resolution") != null, "the Fullscreen Resolution row");
                Canvas.ForceUpdateCanvases();
                Snap(layout, 1920, 1080, "screenshot-559-fullscreen-settings.png");
            }
            finally
            {
                settings.DisplayMode = beforeMode;
                settings.ReduceMotion = _reduceMotionBefore;
                GameLaunch.Capabilities = beforeCapabilities;
                GameLaunch.SaveSettings();
            }
        }

        /// <summary>Saves ticket #466's Settings frame, full How to Play title and Game Over add-on icons.</summary>
        [UnityTest]
        public IEnumerator SavesSmallClarityFixes_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning));
            yield return PlayModeWait.OpenGameScene();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            void Click(string label) => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .Single(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMPro.TMP_Text>().text == label).onClick.Invoke();
            pause.Open();
            Click("SETTINGS");
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-small-fixes-settings-landscape.png");
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-small-fixes-settings-portrait.png");
            pause.Back();
            Click("HOW TO PLAY");
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-small-fixes-how-to-play-landscape.png");
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-small-fixes-how-to-play-portrait.png");
            pause.Back();
            pause.Toggle();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var game = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = game.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(game.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            var screen = HotSeatSession.Start(game, openHands: true).Screen;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            void Redraw() => renderer.Render(screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-small-fixes-winner-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-small-fixes-winner-portrait.png", Redraw);
        }

        /// <summary>Saves the shared modal glass on Pause in both layouts for comparison with Clarity tab 7.</summary>
        [UnityTest]
        public IEnumerator SavesThePauseGlass_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<PauseScreen>() != null, "the Pause screen to load");
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            bool PauseSettled()
            {
                var page = layout.GetComponentsInChildren<RectTransform>().SingleOrDefault(t => t.name == "Pause page");
                return page != null && (!page.TryGetComponent<CanvasGroup>(out var group) || Mathf.Approximately(group.alpha, 1f))
                    && page.Find("Pause").localScale == Vector3.one;
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-pause-glass-landscape.png",
                pause.Open, ready: PauseSettled);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-pause-glass-portrait.png",
                pause.Open, ready: PauseSettled);
        }

        /// <summary>The game screen and the Settings screen at Text Size 130 %, for comparison with Clarity tab 28 (Text Size).</summary>
        [UnityTest]
        public IEnumerator SavesTheTextSize_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var sizeBefore = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.TextSize = TextSize.Percent130;
            GameLaunch.ApplyTextSettings();
            try
            {
                GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
                SceneManager.LoadScene(GameLaunch.GameScene);
                yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<PauseScreen>() != null, "the Pause screen to load");
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var pause = Object.FindFirstObjectByType<PauseScreen>();
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-text-size-game-landscape.png");
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-text-size-game-portrait.png");
                void OpenSettings()
                {
                    if (!pause.IsPaused) pause.Open();
                    var settings = layout.GetComponentsInChildren<Button>()
                        .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == "SETTINGS");
                    if (settings != null) settings.onClick.Invoke();
                }
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-text-size-settings-landscape.png", OpenSettings);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-text-size-settings-portrait.png", OpenSettings);
            }
            finally
            {
                GameLaunch.Settings.TextSize = sizeBefore;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>
        /// The turn header with the longest name allowed choosing how to play a Planet card, at Text Size 115 % and 130 %, as
        /// <c>Logs/screenshot-572-header-{115,130}-{landscape,portrait}.png</c>: SYSTEMS sits under the PLAYS LEFT pips.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheTurnHeaderWithALongName_At115And130Percent()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var sizeBefore = GameLaunch.Settings.TextSize;
            try
            {
                foreach (var size in new[] { TextSize.Percent115, TextSize.Percent130 })
                {
                    GameLaunch.Settings.TextSize = size;
                    GameLaunch.ApplyTextSettings();
                    GameLaunch.Setup = new GameSetup(3, seed: 7UL);
                    yield return PlayModeWait.OpenGameScene();
                    Object.FindFirstObjectByType<GameScreen>().enabled = false;
                    var layout = Object.FindFirstObjectByType<DeviceLayout>();
                    var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                    var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(),
                        new[] { "Admiral Starfall", "Ada" }, openHands: true);
                    session.ClickCard(session.Screen.Hand.First(c => c.Definition.Kind == CardKind.Planet).InstanceId);
                    var screen = session.Screen;
                    bool BannerGone() => GameObject.Find("Turn banner") == null;
                    var tag = (int)size;
                    yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-572-header-{tag}-landscape.png",
                        () => renderer.Render(screen, false), ready: BannerGone);
                    yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, $"screenshot-572-header-{tag}-portrait.png",
                        () => renderer.Render(screen, false), ready: BannerGone);
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = sizeBefore;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>The VAULT captions, Auto-sort tooltip and matching plays left, for comparison with Clarity tab 14.</summary>
        [UnityTest]
        public IEnumerator SavesClarityLabels_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase).CreateGame(), openHands: true);
            session.PlaybackFinished();
            session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.Vault);
            session.PlaybackFinished();
            session.SetAutoSort(true);
            void Redraw()
            {
                renderer.ReduceMotion = true;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
                var toggle = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<HoloButton>().Single(b => b.name == "AutoSort");
                UnityEngine.EventSystems.ExecuteEvents.Execute(toggle.gameObject,
                    new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                    UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                Canvas.ForceUpdateCanvases();
            }
            bool LabelsReady() => renderer.HandOf(renderer.Viewer).GetComponentsInChildren<LockTip>().Any(t => t.IsShown);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-labels-landscape.png", Redraw,
                ready: LabelsReady);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-labels-portrait.png", Redraw,
                ready: LabelsReady);
        }

        /// <summary>#553: the Match Point tab on the Comm Pods, with one and with four opponents, as <c>Logs/screenshot-553-{one,four}-landscape.png</c>.</summary>
        [UnityTest]
        public IEnumerator SavesTheMatchPointTab_WithOneAndFourOpponents()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            foreach (var players in new[] { 2, 5 })
            {
                GameLaunch.Setup = new GameSetup(players, seed: 7UL);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var seats = Enumerable.Range(0, players).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
                var difficulties = Enumerable.Repeat(Difficulty.Normal, players).ToArray();
                var names = new[] { "You", "Vex", "Nyra", "Korr", "Zaelorian Vantab" }.Take(players).ToArray();
                var session = HotSeatSession.Start(CommPodScreenTests.OpponentsAtMatchPoint(players), names, openHands: true, seats: seats, difficulties: difficulties);
                session.PlaybackFinished();
                void Redraw()
                {
                    renderer.ReduceMotion = true;
                    renderer.Render(session.Screen, false);
                }
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-553-{(players == 2 ? "one" : "four")}-landscape.png", Redraw,
                    ready: () => GameObject.Find("Turn banner") == null);
            }
        }

        [UnityTest]
        public IEnumerator SavesGroupHeaders_OnTheHoloFloorAndSevenGroupOpponentTable()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var previousTextSize = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                GameLaunch.Settings.TextSize = TextSize.Percent100;
                GameLaunch.ApplyTextSettings();
                var scenario = HoloFloorScreenTests.MixedGroupHeaders();
                GameLaunch.Setup = new GameSetup(scenario, openHands: true);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var floor = HotSeatSession.Start(scenario.CreateGame(), openHands: true);
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-603-holo-floor.png",
                    () => renderer.Render(floor.Screen, false),
                    ready: () => renderer.FloorColumns.Count(c => c.Find("Group Header") != null) == 3);

                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                var confirmation = HoloFloorScreenTests.SpyConfirmation(HoloFloorScreenTests.SevenPlanetGroups(spyConfirmation: true));
                var opponent = new PlayerId(0);
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-603-opponent-table.png",
                    () => renderer.Render(confirmation.Screen, false),
                    ready: () => renderer.CommPodDrawerOf(opponent) != null);
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>Clarity #458: the enlarged four-group Floor and Group Headers on the Floor and in a drawer.</summary>
        [UnityTest]
        public IEnumerator SavesTheClarityFloorAndCompletePills_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(HoloFloorScreenTests.FourPlanetGroups(), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var floor = HotSeatSession.Start(HoloFloorScreenTests.FourPlanetGroups().CreateGame(), openHands: true);
            floor.PlaybackFinished();
            var drawer = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            drawer.PlaybackFinished();
            void Show(HotSeatSession session, bool openDrawer)
            {
                renderer.ReduceMotion = true;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
                if (openDrawer && !renderer.IsCommPodOpen(new PlayerId(1))) renderer.ToggleCommPod(new PlayerId(1));
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-458-floor-landscape.png", () => Show(floor, false));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-458-floor-portrait.png", () => Show(floor, false));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-458-drawer-landscape.png", () => Show(drawer, true));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-458-drawer-portrait.png", () => Show(drawer, true));
        }

        /// <summary>
        /// Saves the Tutorial Game's portrait coach strip at steps 2 and 12, at Text Size 130%:
        /// <c>Logs/screenshot-611-coach-step{2,12}-{552x900,720x1280}.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesThePortraitTutorialCoachStrip_AtSteps2And12()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                foreach (var step in new[] { 2, 12 })
                {
                    var session = TutorialWalkthrough.PlayToTheEnd(step - 1);
                    void Redraw()
                    {
                        renderer.ReduceMotion = true;
                        renderer.OneCommPodAtATime = true;
                        renderer.Render(session.Screen, false);
                    }
                    yield return Capture(layout, DevicePlatform.Desktop, 552f, 552, 900, $"screenshot-611-coach-step{step}-552x900.png", Redraw);
                    yield return Capture(layout, DevicePlatform.Mobile, 360f, 720, 1280, $"screenshot-611-coach-step{step}-720x1280.png", Redraw);
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator SavesFiveGroupsOnThePortraitHoloFloor()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                var scenario = HoloFloorScreenTests.FiveGroupsWithPlanetSwap();
                GameLaunch.Setup = new GameSetup(scenario, openHands: true);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var session = HotSeatSession.Start(scenario.CreateGame(), openHands: true);
                session.PlaybackFinished();
                void Redraw()
                {
                    renderer.ReduceMotion = true;
                    renderer.Render(session.Screen, false);
                }
                yield return Capture(layout, DevicePlatform.Desktop, 552f, 552, 900, "screenshot-608-floor-552x900.png", Redraw);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 720, 1280, "screenshot-608-floor-720x1280.png", Redraw);
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator SavesLiveTaxChips_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            session.PlaybackFinished();
            void Redraw() { renderer.ReduceMotion = true; renderer.Render(session.Screen, false); }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-tax-chips-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-tax-chips-portrait.png", Redraw);
        }

        /// <summary>#571: the Star System choice of a Universal Tax Levy with a Double Tax added, as <c>Logs/screenshot-571-double-tax-{landscape,portrait}.png</c>.</summary>
        [UnityTest]
        public IEnumerator SavesTheStarSystemChoiceOfAUniversalTaxLevy_WithADoubleTaxAdded()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
            session.PlaybackFinished();
            int InHand(string id) => session.Screen.Hand.First(c => c.Definition.Id == id).InstanceId;
            session.SelectCard(InHand("tax.universal"));
            session.ChoosePlay(0);
            session.ClickCard(InHand("action.double-tax"));
            void Redraw()
            {
                renderer.ReduceMotion = true;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-571-double-tax-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-571-double-tax-portrait.png", Redraw);
        }

        /// <summary>The Complete System rim as a still frame, mid-sheen, and on a Comm Pod miniature.</summary>
        [UnityTest]
        public IEnumerator SavesTheBreathingRim_StillMidSheenAndOnACommPod()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var floor = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            floor.PlaybackFinished();
            var drawer = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            drawer.PlaybackFinished();
            void Show(HotSeatSession session, bool reduceMotion, bool openDrawer)
            {
                renderer.ReduceMotion = reduceMotion;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
                if (openDrawer && !renderer.IsCommPodOpen(new PlayerId(1))) renderer.ToggleCommPod(new PlayerId(1));
            }
            bool MidSheen()
            {
                var sheen = renderer.FloorColumns[0].Find("Complete frame/Sheen");
                if (sheen == null) return false;
                var band = (RectTransform)sheen.GetChild(0);
                var frame = (RectTransform)band.parent;
                var x = frame.InverseTransformPoint(band.TransformPoint(band.rect.center)).x;
                return Mathf.Abs(x - frame.rect.center.x) < frame.rect.width * 0.1f;
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-512-still.png", () => Show(floor, true, false));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-512-sheen.png", () => Show(floor, false, false), ready: MidSheen);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-512-pod-landscape.png", () => Show(drawer, true, true));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-512-pod-portrait.png", () => Show(drawer, true, true));
        }

        /// <summary>The Complete System rim glow at the top and at the bottom of its breath, on the Holo Floor and on a Comm Pod miniature (ticket 522).</summary>
        [UnityTest]
        public IEnumerator SavesTheRimGlow_AtTheTopAndBottomOfItsBreath()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var floor = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            floor.PlaybackFinished();
            var drawer = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            drawer.PlaybackFinished();
            void Show(HotSeatSession session, bool openDrawer)
            {
                renderer.ReduceMotion = false;
                renderer.OneCommPodAtATime = false;
                renderer.Render(session.Screen, false);
                if (openDrawer && !renderer.IsCommPodOpen(new PlayerId(1))) renderer.ToggleCommPod(new PlayerId(1));
            }
            // Breath position 0 is the top of the breath, half a period is the bottom.
            System.Func<bool> At(float phase) => () =>
            {
                var t = (float)(Time.unscaledTimeAsDouble % ScreenRenderer.RimBreathPeriod) / ScreenRenderer.RimBreathPeriod;
                return Mathf.Abs(Mathf.DeltaAngle(t * 360f, phase * 360f)) < 12f;
            };
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-522-floor-high.png", () => Show(floor, false), ready: At(0f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-522-floor-low.png", () => Show(floor, false), ready: At(0.5f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-522-pod-high.png", () => Show(drawer, true), ready: At(0f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-522-pod-low.png", () => Show(drawer, true), ready: At(0.5f));
        }

        /// <summary>
        /// The Complete System rim of ticket 532: a Complete System at the low and at the high point of its breath, and a crowded
        /// Holo Floor (columns at their 8 px minimum gap) with two Complete Systems side by side, in landscape and portrait.
        /// Saved as <c>Logs/screenshot-532-{low,high,crowded}-{landscape,portrait}.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheCompleteRim_AtLowAndHighBreath_AndOnACrowdedFloor()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var single = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            single.PlaybackFinished();
            var crowded = HotSeatSession.Start(HoloFloorScreenTests.TwoCompleteSystemsAmongFive().CreateGame(), openHands: true);
            crowded.PlaybackFinished();
            void Show(HotSeatSession session)
            {
                renderer.ReduceMotion = false;
                renderer.Render(session.Screen, false);
            }
            // Breath position 0 is the top of the breath, half a period is the bottom.
            System.Func<bool> At(float phase) => () =>
            {
                var t = (float)(Time.unscaledTimeAsDouble % ScreenRenderer.RimBreathPeriod) / ScreenRenderer.RimBreathPeriod;
                return Mathf.Abs(Mathf.DeltaAngle(t * 360f, phase * 360f)) < 12f;
            };
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-532-high-landscape.png", () => Show(single), ready: At(0f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-532-low-landscape.png", () => Show(single), ready: At(0.5f));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-532-high-portrait.png", () => Show(single), ready: At(0f));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-532-low-portrait.png", () => Show(single), ready: At(0.5f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1000, 1400, "screenshot-532-crowded-landscape.png", () => Show(crowded), ready: At(0f));
            LogFloorGap("landscape", renderer, layout);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-532-crowded-portrait.png", () => Show(crowded), ready: At(0f));
            LogFloorGap("portrait", renderer, layout);
        }

        /// <summary>
        /// The Holo Floor headers of ticket 569: the TAX line under each name line, with one, three and five Planet Groups, in
        /// landscape and portrait. Saved as <c>Logs/screenshot-569-{1,3,5}-{landscape,portrait}.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheHoloFloorHeaders_WithOneThreeAndFivePlanetGroups()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            deck[0] = definitions.First(d => d.Id == "planet.orion");
            var viewer = new PlayerId(0);
            var one = new Scenario("One group", "A single Planet Group.", 2, deck, new System.Func<Game, Command>[]
            {
                g => new PlacePlanet(viewer, g.ViewFor(viewer).Hand.First(c => c.Definition.Id == "planet.orion").InstanceId, StarSystemId.Orion),
            });
            var sessions = new[]
            {
                (Name: "1", Session: HotSeatSession.Start(one.CreateGame(), openHands: true)),
                (Name: "3", Session: HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true)),
                (Name: "5", Session: HotSeatSession.Start(HoloFloorScreenTests.TwoCompleteSystemsAmongFive().CreateGame(), openHands: true)),
            };
            foreach (var (name, session) in sessions)
            {
                session.PlaybackFinished();
                void Show()
                {
                    renderer.ReduceMotion = true;
                    renderer.Render(session.Screen, false);
                }
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-569-{name}-landscape.png", Show);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, $"screenshot-569-{name}-portrait.png", Show);
            }
        }

        /// <summary>
        /// #612: seven Planet Groups at 130 % with the Turn Recap open, with the Action Summary open and with the Move Log opened over
        /// the Recap (the Recap closes), and the hot-seat victim's Action Summary holding the screen before the Handoff Screen. Saved as
        /// <c>Logs/screenshot-612-{recap,summary,log-on-top,hotseat-summary}-landscape.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheFloorClearOfThePanels_TheMoveLogOnTop_AndTheHotSeatSummary()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var sizeBefore = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Settings.TextSize = TextSize.Percent130;
            GameLaunch.ApplyTextSettings();
            try
            {
                var seven = HoloFloorScreenTests.SevenPlanetGroups();
                GameLaunch.Setup = new GameSetup(seven, openHands: true);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var log = Object.FindFirstObjectByType<MoveLogView>();
                var names = GameLaunch.Setup.PlayerNames;
                var session = HotSeatSession.Start(seven.CreateGame(), openHands: true);
                session.PlaybackFinished();
                log.Show(Enumerable.Range(0, 12).Select(i => $"Entry number {i}.").ToArray());
                var deck = DeckFactory.CreateDeck();
                var summary = new ActionSummary(new TurnStarted(new PlayerId(1)), new PlayerId(1),
                    "Vex swapped your Andromeda Planet for their Draco Planet.", new[] { new Card(900, deck[0]), new Card(901, deck[1]) }, 0,
                    "Your Andromeda 2/3 → 1/3 · Your Draco 0/2 → 1/2");

                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-612-recap-landscape.png", () =>
                {
                    renderer.Render(session.Screen, false);
                    renderer.TurnRecapPanel.Set(TurnRecapScreenTests.RecapOf(7), names);
                }, ready: () => renderer.TurnRecapPanel.IsOpen);
                // LOG opens the Move Log on top and closes the Recap.
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-612-log-on-top-landscape.png",
                    () => log.Toggle(), ready: () => log.IsOpen && !renderer.TurnRecapPanel.IsOpen);
                log.Close();
                renderer.TurnRecapPanel.Set(null, names);
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-612-summary-landscape.png", () =>
                {
                    renderer.SummaryCard.SetNames(names);
                    renderer.SummaryCard.Offer(new[] { summary });
                }, ready: () => renderer.SummaryCard.IsOpen);
                renderer.ClearSummaries();

                // Hot-seat: Ada let Vex's Spy Satellite through and holds the screen until she taps its summary.
                var hotSeat = HotSeatSession.Start(SummaryCardScreenTests.VexActsAgainstAda(ActionType.SpySatellite, played: true).CreateGame(),
                    new[] { "Ada", "Vex" }, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
                hotSeat.ConfirmHandoff();
                hotSeat.PlaybackFinished();
                hotSeat.AcceptAction();
                renderer.OfferSummaries(hotSeat.Screen);
                hotSeat.PlaybackFinished();
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-612-hotseat-summary-landscape.png",
                    () => renderer.Render(hotSeat.Screen, false), ready: () => renderer.SummaryCard.IsOpen);
            }
            finally
            {
                GameLaunch.Settings.TextSize = sizeBefore;
                GameLaunch.ApplyTextSettings();
            }
        }

        private static void LogFloorGap(string name, ScreenRenderer renderer, DeviceLayout layout)
        {
            var columns = renderer.FloorColumns;
            var corners = new Vector3[4];
            float XMin(RectTransform r) { r.GetWorldCorners(corners); return corners.Min(c => c.x); }
            float XMax(RectTransform r) { r.GetWorldCorners(corners); return corners.Max(c => c.x); }
            var unit = layout.transform.lossyScale.x;
            Debug.Log($"[532] {name}: {columns.Count} columns, gap {(XMin(columns[1]) - XMax(columns[0])) / unit} px, complete: " +
                string.Join(",", columns.Select(c => c.Find("Complete frame") != null)));
        }

        /// <summary>Saves How to Play's Basics (Your Turn, with the Hand limit exception) and Reference tabs in both layouts.</summary>
        [UnityTest]
        public IEnumerator SavesHowToPlayTabs_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<PauseScreen>() != null, "the Pause screen to load");
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            var deck = DeckFactory.CreateDeck();
            var planet = deck.First(card => card.Kind == CardKind.Planet);
            var bounty = deck.First(card => card.ActionType == ActionType.Bounty);

            void BasicsYourTurn()
            {
                // The Planet's own page is Basics 3 (Planets & Star Systems); one page back is Your Turn.
                if (pause.IsPaused) pause.Toggle();
                pause.OpenHowToPlay(planet);
                var previous = layout.GetComponentsInChildren<Button>().First(button => button.name == "Previous");
                previous.onClick.Invoke();
            }

            bool Settled() => layout.GetComponentsInChildren<RectTransform>().Any(t => t.name == "Page viewport");
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-howtoplay-basics-landscape.png", BasicsYourTurn, ready: Settled);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-howtoplay-basics-portrait.png", BasicsYourTurn, ready: Settled);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-howtoplay-reference-landscape.png",
                () => { if (pause.IsPaused) pause.Toggle(); pause.OpenHowToPlay(bounty); }, ready: Settled);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-howtoplay-reference-portrait.png",
                () => { if (pause.IsPaused) pause.Toggle(); pause.OpenHowToPlay(bounty); }, ready: Settled);
        }

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
        }

        /// <summary>The END TURN ring at 24 s, 7 s and timeout, plus the timed payment layout.</summary>
        [UnityTest]
        public IEnumerator SavesTheTurnTimer_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<ScreenRenderer>() != null
                && Object.FindFirstObjectByType<ScreenRenderer>().DrawCount > 0);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return new WaitUntil(() => !playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            foreach (var portrait in new[] { false, true })
            {
                var platform = portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop;
                var dp = portrait ? 360f : 800f;
                var width = portrait ? 1080 : 1920;
                var height = portrait ? 2340 : 1080;
                var suffix = portrait ? "portrait" : "landscape";
                var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase).CreateGame(),
                    openHands: true, turnTimerSeconds: 60);
                session.TimePassed(36f);
                yield return CaptureTimer(session.Screen, $"screenshot-timer-24-{suffix}.png");
                session.TimePassed(17f);
                yield return CaptureTimer(session.Screen, $"screenshot-timer-7-{suffix}.png");
                session.TimePassed(7f);
                renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();
                Snap(layout, width, height, $"screenshot-timer-expired-{suffix}.png");
                yield return new WaitUntil(() => !renderer.GetComponentsInChildren<TMPro.TMP_Text>()
                    .Any(t => t.text == "TIME UP"));
                var payment = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(),
                    openHands: true, turnTimerSeconds: 60);
                yield return CaptureTimer(payment.Screen, $"screenshot-timer-payment-{suffix}.png", paying: true);

                IEnumerator CaptureTimer(ScreenModel screen, string fileName, bool paying = false)
                {
                    yield return Prepare(layout, platform, dp, width, height);
                    renderer.Render(screen, false);
                    // Only a payment draws the Payment Sheet; the other timer shots have nothing to wait for.
                    if (paying) yield return new WaitUntil(() => renderer.Sheet != null || renderer.Ledger != null);
                    Canvas.ForceUpdateCanvases();
                    Snap(layout, width, height, fileName);
                }
            }
        }

        /// <summary>
        /// Saves paying from a crowded Vault (15 cards, six Planet Groups) as Value Stacks over the Planet row, with two 1-Crystal
        /// cards picked: <c>Logs/screenshot-578-crowded-vault-landscape.png</c> and <c>Logs/screenshot-578-crowded-vault-portrait.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesPayingFromACrowdedVault_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var cards = ValueStackScreenTests.Crowded().Vault.Where(c => c.Definition.CashValue == 1).Take(2).Select(c => c.InstanceId).ToArray();
            var screen = ValueStackScreenTests.Crowded(cards);
            IEnumerator CaptureTable(DevicePlatform platform, float dp, int width, int height, string fileName)
            {
                yield return Prepare(layout, platform, dp, width, height);
                renderer.Render(screen, false);
                yield return new WaitUntil(() => renderer.Sheet != null || renderer.Ledger != null);
                Canvas.ForceUpdateCanvases();
                Snap(layout, width, height, fileName);
            }
            yield return CaptureTable(DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-578-crowded-vault-landscape.png");
            yield return CaptureTable(DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-578-crowded-vault-portrait.png");
        }

        [UnityTest]
        public IEnumerator SavesCrowdedLandscapePaymentAt130Percent() =>
            SaveCrowdedPaymentAt130Percent(DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-594-crowded-payment-landscape.png");

        [UnityTest]
        public IEnumerator SavesCrowdedPortraitPaymentAt130Percent([Values(false, true)] bool narrowDesktop)
        {
            return narrowDesktop
                ? SaveCrowdedPaymentAt130Percent(DevicePlatform.Desktop, 552f, 552, 900, "screenshot-595-crowded-payment-552x900.png")
                : SaveCrowdedPaymentAt130Percent(DevicePlatform.Mobile, 360f, 720, 1280, "screenshot-595-crowded-payment-720x1280.png");
        }

        private IEnumerator SaveCrowdedPaymentAt130Percent(DevicePlatform platform, float dp, int width, int height, string filename)
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var previousTextSize = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                GameLaunch.Setup = new GameSetup(2, seed: 7UL);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var screen = ValueStackScreenTests.CrowdedLandscape();
                yield return Capture(layout, platform, dp, width, height, filename,
                    () => renderer.Render(screen, false), ready: () => renderer.Sheet != null);
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>A hand of <paramref name="count"/> cards spread over the deck: Planets, Add-ons, actions, taxes and money, so every kind of badge and name plate shows.</summary>
        private static Card[] MixedHand(int count)
        {
            var deck = DeckFactory.CreateDeck();
            return Enumerable.Range(0, count).Select(i => new Card(1000 + i, deck[i * deck.Count / count])).ToArray();
        }

        /// <summary>
        /// Saves the crowded hand in two rows and a small portrait hand's larger arc: a 9-card hand in landscape as
        /// <c>Logs/screenshot-579-hand-9-landscape.png</c>, a 10-card and a 4-card hand in portrait as
        /// <c>Logs/screenshot-579-hand-10-portrait.png</c> and <c>Logs/screenshot-579-hand-4-portrait.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheTwoRowHand_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var showcase = HotSeatSession.Start(CommPodScreenTests.AdjacentCompleteMiniaturesGame(), openHands: true).Screen;
            // Every card playable, as on the viewer's own turn: cards outside the selectable set are drawn dimmed.
            ScreenModel WithCards(int count)
            {
                var hand = MixedHand(count);
                return showcase.With(hand: hand, selectableCards: hand.Select(c => c.InstanceId).ToArray());
            }
            bool BannerGone() => GameObject.Find("Turn banner") == null;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-579-hand-9-landscape.png",
                () => renderer.Render(WithCards(9), false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-579-hand-10-portrait.png",
                () => renderer.Render(WithCards(10), false), ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-579-hand-4-portrait.png",
                () => renderer.Render(WithCards(4), false), ready: BannerGone);
        }

        /// <summary>
        /// Saves a Tip (the Dual Planet one) over the staged game screen as <c>Logs/screenshot-tip-landscape.png</c> and
        /// <c>Logs/screenshot-tip-portrait.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheTip_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var tipsOn = GameLaunch.Settings.Tips.On;
            var seen = GameLaunch.Settings.Tips.Seen.ToArray();
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                GameLaunch.Settings.Tips.Reset();
                GameLaunch.Settings.Tips.On = true;
                GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
                SceneManager.LoadScene(GameLaunch.GameScene);
                yield return new WaitUntil(() => Object.FindFirstObjectByType<ScreenRenderer>() != null
                    && Object.FindFirstObjectByType<ScreenRenderer>().ShowsTip);
                // Time must not close the note while the layouts are set up.
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var screen = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase).CreateGame(), openHands: true);
                screen.Tips = new TipBook();
                // The note is drawn again for each layout, as the game screen does when the window changes.
                void Redraw() => renderer.Render(screen.Screen, false);
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-tip-landscape.png", Redraw);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-tip-portrait.png", Redraw);
            }
            finally
            {
                var tips = GameLaunch.Settings.Tips;
                tips.On = tipsOn;
                tips.Reset();
                foreach (var tip in seen) tips.MarkSeen(tip);
            }
        }

        /// <summary>
        /// Saves the Tutorial Game's coach note at its first step, beside an open play menu and while paying, and the end panel, in both layouts. The
        /// Clarity mockups have no tab for the Tutorial Game, so there is no frame to set beside them.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheTutorialGame_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var first = TutorialGame.Start("Ada");
            first.PlaybackFinished();
            var paying = TutorialWalkthrough.PlayToTheEnd(6);
            var done = TutorialWalkthrough.PlayToTheEnd();
            // Step 2 with the play menu of its Money card open: the coach stands clear of the menu.
            var menu = TutorialWalkthrough.PlayToTheEnd(1);
            menu.SelectCard(menu.Screen.View.Hand.First(c => c.Definition.Id == "money.2").InstanceId);
            // Steps 10 and 11 with the play menu of their card open: the Dual Planet's Star System choice, the Spy Satellite's play.
            var dual = TutorialWalkthrough.PlayToTheEnd(9);
            dual.SelectCard(dual.Screen.View.Hand.First(c => c.Definition.Id == "dual.andromeda-orion").InstanceId);
            var spy = TutorialWalkthrough.PlayToTheEnd(10);
            spy.SelectCard(spy.Screen.View.Hand.First(c => c.Definition.Id == "action.spy-satellite").InstanceId);
            void Show(HotSeatSession session)
            {
                renderer.ReduceMotion = true;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
            }
            foreach (var (name, session) in new[] { ("first-step", first), ("menu", menu), ("paying", paying), ("step10", dual), ("step11", spy), ("complete", done) })
            {
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-tutorial-{name}-landscape.png", () => Show(session));
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, $"screenshot-tutorial-{name}-portrait.png", () => Show(session));
            }
            // A tall desktop window (a computer always uses the landscape layout): the Ledger keeps clear of the Pause button and the LOG pill.
            yield return Capture(layout, DevicePlatform.Desktop, 551f, 551, 900, "screenshot-tutorial-paying-tall-window.png", () => Show(paying));
        }

        /// <summary>Saves the Tutorial Game's coach as the portrait strip during step 11's target choice (720 × 1280 and a 552 × 900 window) and at step 8 in landscape.</summary>
        [UnityTest]
        public IEnumerator SavesTheTutorialCoachStrip_AndStepEightInLandscape()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var spy = TutorialWalkthrough.PlayToTheEnd(10);
            spy.SelectCard(spy.Screen.View.Hand.First(c => c.Definition.Id == "action.spy-satellite").InstanceId);
            spy.ChoosePlay(0);
            var eight = TutorialWalkthrough.PlayToTheEnd(7);
            void Show(HotSeatSession session)
            {
                renderer.ReduceMotion = true;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
            }
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 720, 1280, "screenshot-597-step11-strip-portrait.png", () => Show(spy));
            yield return Capture(layout, DevicePlatform.Desktop, 551f, 552, 900, "screenshot-597-step11-strip-tall-window.png", () => Show(spy));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-597-step8-landscape.png", () => Show(eight));
        }

        [UnityTest]
        public IEnumerator SavesTheTutorialPaymentInATallWindowAt130Percent()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var previousTextSize = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var layout = renderer.GetComponent<DeviceLayout>();
                var paying = TutorialWalkthrough.PlayToTheEnd(6);
                yield return Capture(layout, DevicePlatform.Desktop, 551f, 551, 900, "screenshot-568-tutorial-payment-130.png",
                    () => renderer.Render(paying.Screen, false));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>Saves the plain LOG pill and its centred window in both device layouts.</summary>
        [UnityTest]
        public IEnumerator SavesTheMoveLog_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<MoveLogView>() != null);
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-log-pill-landscape.png");
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-log-pill-portrait.png");
            void OpenLog()
            {
                log.Show(new[] { "Player 1 drew 2 cards.", "Player 1 played a Planet.", "Player 1 banked 3 Cr.",
                    "Player 1 ended their turn.", "Vex drew 2 cards.", "Vex played a Planet." });
                if (!log.IsOpen) log.Toggle();
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-log-window-landscape.png", OpenLog);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-log-window-portrait.png", OpenLog);
        }

        /// <summary>
        /// Saves the What just happened side card under the LOG pill as <c>Logs/screenshot-summary-card-landscape.png</c> and
        /// <c>Logs/screenshot-summary-card-portrait.png</c>: paying Vex's Bounty changes the viewer's Vault and Draco.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheSummaryCard_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var names = new[] { "Vex", "Player 1" };
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), names,
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = GameLaunch.Setup.Start(7UL);
            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            var summary = session.Screen.SummariesToPlay.Single();
            Assert.IsNotEmpty(summary.BeforeAfter);
            session.PlaybackFinished();

            foreach (var (platform, dp, width, height, file) in new[]
            {
                (DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-summary-card-landscape.png"),
                (DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-summary-card-portrait.png"),
            })
            {
                yield return Prepare(layout, platform, dp, width, height);
                renderer.Render(session.Screen, false);
                renderer.SummaryCard.Clear();
                renderer.SummaryCard.Offer(new[] { summary });
                var group = renderer.SummaryCard.GetComponent<CanvasGroup>();
                yield return PlayModeWait.Until(() => renderer.SummaryCard.Shown == summary && group.alpha == 1f,
                    "the Action Summary to appear");
                Canvas.ForceUpdateCanvases();
                Snap(layout, width, height, file);
            }
        }

        /// <summary>
        /// #582: the Turn Recap under the LOG pill with seven opponent moves since the viewer's last turn, so five lines and
        /// "+2 more · VIEW IN LOG", as <c>Logs/screenshot-582-turn-recap-landscape.png</c> and <c>-portrait.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheTurnRecap_WithTheFurtherCount_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var names = new[] { "Tuna", "Vex", "Nyra", "Korr", "Zael" };
            var seats = Enumerable.Range(0, 5).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            GameLaunch.Setup = new GameSetup(5, names, seed: 7UL, seats: seats);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = GameLaunch.Setup.Start(7UL);
            session.PlaybackFinished();
            var lines = new (int Seat, string Line)[]
            {
                (1, $"Vex · Bounty → you · you paid {Crystals.Format(3)}"),
                (1, "Vex · placed Orion"),
                (2, "Nyra · Spy Satellite → Korr · took Lyra"),
                (3, $"Korr · Regional Tax Levy · Draco {Crystals.Format(3)} each"),
                (4, "Zael · System Invasion → Vex · took Cygnus"),
                (4, $"Zael · put {Crystals.Format(3)} in the Vault"),
                (4, "Zael · drew 2 cards"),
            };
            var recap = TurnRecap.Of(lines.Select(l => new PhrasedMove(new PlayerId(l.Seat), new GameEvent[0], "TAG", l.Line)), new PlayerId(0));
            Assert.AreEqual(2, recap.MoreCount);

            foreach (var (platform, dp, width, height, file) in new[]
            {
                (DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-582-turn-recap-landscape.png"),
                (DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-582-turn-recap-portrait.png"),
            })
            {
                yield return Prepare(layout, platform, dp, width, height);
                renderer.Render(session.Screen, false);
                renderer.TurnRecapPanel.Set(recap, names);
                yield return PlayModeWait.Until(() => renderer.TurnRecapPanel.IsOpen, "the Turn Recap to open");
                Canvas.ForceUpdateCanvases();
                Snap(layout, width, height, file);
            }
        }

        /// <summary>
        /// #593: landscape turn start with the Turn Recap beside the LOG pill and the Vault column, then a card's menu after the
        /// recap closed on the selection, as <c>Logs/screenshot-593-recap-landscape.png</c> and <c>-card-menu-landscape.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheTurnRecapBesideTheVault_AndTheCardMenuAfterItClosed()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var names = new[] { "Tuna", "Vex", "Nyra", "Korr", "Zael" };
            var seats = Enumerable.Range(0, 5).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            GameLaunch.Setup = new GameSetup(5, names, seed: 7UL, seats: seats);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = GameLaunch.Setup.Start(7UL);
            session.PlaybackFinished();
            var lines = new (int Seat, string Line)[]
            {
                (1, $"Vex · Bounty → you · you paid {Crystals.Format(3)}"),
                (2, "Nyra · Spy Satellite → Korr · took Lyra"),
                (3, $"Korr · Regional Tax Levy · Draco {Crystals.Format(3)} each"),
                (4, "Zael · System Invasion → Vex · took Cygnus"),
                (4, "Zael · drew 2 cards"),
            };
            var recap = TurnRecap.Of(lines.Select(l => new PhrasedMove(new PlayerId(l.Seat), new GameEvent[0], "TAG", l.Line)), new PlayerId(0));

            yield return Prepare(layout, DevicePlatform.Desktop, 800f, 1920, 1080);
            renderer.Render(session.Screen, false);
            renderer.TurnRecapPanel.Set(recap, names);
            yield return PlayModeWait.Until(() => renderer.TurnRecapPanel.IsOpen, "the Turn Recap to open");
            Canvas.ForceUpdateCanvases();
            Snap(layout, 1920, 1080, "screenshot-593-recap-landscape.png");

            renderer.TurnRecapPanel.Close();
            session.SelectCard(session.Screen.SelectableCards.First());
            var draws = renderer.DrawCount;
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.DrawCount > draws, "the card's play menu to be drawn");
            Canvas.ForceUpdateCanvases();
            Snap(layout, 1920, 1080, "screenshot-593-card-menu-landscape.png");
        }

        /// <summary>Captures the verb-first Last Move Tags once they have entered, alongside a pod without a recent move.</summary>
        [UnityTest]
        public IEnumerator SavesTheLastMoveTags_OnFourCommPods_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var names = new[] { "Tuna", "Vex", "Nyra", "Korr", "Zael" };
            var difficulties = new[] { Difficulty.Normal, Difficulty.Easy, Difficulty.Normal, Difficulty.Hard, Difficulty.Normal };
            GameLaunch.Setup = new GameSetup(5, names, seed: 7UL, difficulties: difficulties);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var seats = Enumerable.Range(0, 5).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            var tags = new[] { "PLACED PEGASUS", Crystals.ToTmp("CHARGED YOU 5 Cr"), "DREW 2 CARDS", "STOLE KORR'S DRACO" };
            var sequence = 0;

            void Redraw()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                var session = HotSeatSession.Start(CommPodScreenTests.OpponentsAtMatchPoint(5), names, openHands: true, seats: seats, difficulties: difficulties);
                renderer.Render(CommPodScreenTests.WithLastMoveTags(session.Screen, tags, active: new PlayerId(3), sequence: ++sequence), false);
            }
            bool TagsAreVisible()
            {
                var tag = renderer.CommPodOf(new PlayerId(1)).Find(ScreenRenderer.LastMoveTagName);
                return tag != null && tag.GetComponent<CanvasGroup>().alpha == 1f && GameObject.Find("Turn banner") == null;
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-610-last-move-tags-landscape.png", Redraw,
                ready: TagsAreVisible);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-610-last-move-tags-portrait.png", Redraw,
                ready: TagsAreVisible);
        }

        [UnityTest]
        public IEnumerator SavesDifficultyTagsAndTheEnlargedCashValuePill()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var names = new[] { "Ava", "Nyra", "Korr", "Vex" };
            var difficulties = new[] { Difficulty.Normal, Difficulty.Easy, Difficulty.Normal, Difficulty.Hard };
            GameLaunch.Setup = new GameSetup(4, names, seed: 7UL, difficulties: difficulties);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var screen = GameLaunch.Setup.Start(7UL).Screen;
            var zoom = Object.FindFirstObjectByType<CardZoom>();
            var planet = DeckFactory.CreateDeck().First(card => card.Id == "planet.orion");

            void Redraw()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(screen, false);
            }

            void Enlarge()
            {
                Redraw();
                zoom.Open(planet, default);
            }

            bool BannerGone() => GameObject.Find("Turn banner") == null;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-545-difficulty-landscape.png", Redraw, ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-545-difficulty-portrait.png", Redraw, ready: BannerGone);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-545-cash-value.png", Enlarge, ready: BannerGone);
        }

        /// <summary>Seven miniature groups at the minimum scale, including a Complete System colour pill.</summary>
        [UnityTest]
        public IEnumerator SavesCrowdedCommPods_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var screen = HotSeatSession.Start(CommPodScreenTests.CrowdedMiniaturesGame(7), openHands: true).Screen;
            void Redraw() => renderer.Render(screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-commpods-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-commpods-portrait.png", Redraw);
        }

        /// <summary>The Choose a player rings around playing and idle opponents, in both layouts.</summary>
        [UnityTest]
        public IEnumerator SavesThePlayerChoiceRings_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            void Redraw()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(TargetChoiceScreenTests.PlayerChoice(), false);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-player-choice-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-player-choice-portrait.png", Redraw);
        }

        [UnityTest]
        public IEnumerator SavesTheBountyPlayerChoice_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.ActionsToPlay);
            GameLaunch.Setup = new GameSetup(scenario, openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(scenario, openHands: true);
            session.SelectCard(session.Screen.Hand.Single(c => c.Definition.Id == "action.bounty").InstanceId);
            session.ChoosePlay(0);

            void Redraw() => renderer.Render(session.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-bounty-choice-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-bounty-choice-portrait.png", Redraw);
        }

        /// <summary>A Spy Satellite choosing its target: the lit and dimmed Comm Pods, then the lit pod zoomed, for comparison with mockup tab 15 C.</summary>
        [UnityTest]
        public IEnumerator SavesTheTargetingZoom_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
            session.SelectCard(session.Screen.Hand.First(c => c.Definition.Id == "action.spy-satellite").InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Steal a Planet"));
            var holder = new PlayerId(1);
            void Redraw(bool zoomed)
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(session.Screen, false);
                if (renderer.IsCommPodOpen(holder) != zoomed) renderer.ToggleCommPod(holder);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-targeting-lit-landscape.png", () => Redraw(false));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-targeting-zoom-landscape.png", () => Redraw(true));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-targeting-lit-portrait.png", () => Redraw(false));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-targeting-zoom-portrait.png", () => Redraw(true));
        }

        /// <summary>The playing AI Player's lifted pod and step underline, for comparison with mockup tab 2 F.</summary>
        [UnityTest]
        public IEnumerator SavesThePlayingAIPod_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var game = Scenarios.Find(Scenarios.TablesInPlay).CreateGame();
            game.Execute(new EndTurn(new PlayerId(0)));
            var screen = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer }).Screen;
            void Redraw()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(screen, false);
                renderer.ShowAIStepProgress(0.42f, 1.2f);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-ai-pod-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-ai-pod-portrait.png", Redraw);
        }

        /// <summary>The "Hold SPACE to speed up" hint during an AI turn (the touch wording in portrait).</summary>
        [UnityTest]
        public IEnumerator SavesTheSpeedUpHint_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var game = Scenarios.Find(Scenarios.TablesInPlay).CreateGame();
            game.Execute(new EndTurn(new PlayerId(0)));
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            var screen = session.Screen;
            var touch = false;
            void Redraw()
            {
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.SpeedUpHintText = SpeedUpHint.Text("Space", touch);
                renderer.Render(screen, false);
                renderer.ShowAIStepProgress(0.42f, 1.2f);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-speedup-hint-landscape.png", Redraw);
            touch = true;
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-speedup-hint-portrait.png", Redraw);
            void RedrawGrown()
            {
                foreach (var juice in renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardJuice>())
                    juice.OnPointerExit(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                Redraw();
                renderer.HandSways = false;
                var cards = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardJuice>();
                cards[cards.Length / 2].Resume(new CardJuice.PointerState(false, 1f, CardJuice.EnlargeDwell, 1f));
            }
            bool Grown() => renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardJuice>().Any(c => c.transform.localScale.x >= CardJuice.EnlargeScale - 0.01f);
            touch = false;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-speedup-hint-grown-landscape.png", RedrawGrown, ready: Grown);
            touch = true;
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-speedup-hint-grown-portrait.png", RedrawGrown, ready: Grown);
        }

        /// <summary>The Match Point alarm sweep and the red pod pulse, for comparison with mockup tab 12 B.</summary>
        [UnityTest]
        public IEnumerator SavesTheMatchPointAlarm_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<ScreenRenderer>() != null);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return new WaitUntil(() => !playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            session.PlaybackFinished();
            session.EndTurn();
            var screen = session.Screen;
            var effects = new GameEffects(renderer);
            try
            {
                foreach (var (platform, dp, width, height, name) in new[]
                    { (DevicePlatform.Desktop, 800f, 1920, 1080, "landscape"), (DevicePlatform.Mobile, 360f, 1080, 2340, "portrait") })
                {
                    yield return Prepare(layout, platform, dp, width, height);
                    renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                    renderer.ReduceMotion = false;
                    renderer.Render(screen, false);
                    Canvas.ForceUpdateCanvases();
                    effects.Play(Feedback.ForMatchPointAlerts(screen.MatchPointAlerts, FeedbackContext.For(screen, false, AISpeed.Normal)));
                    for (var waited = 0f; waited < 1.1f; waited += Time.unscaledDeltaTime) yield return null;
                    Canvas.ForceUpdateCanvases();
                    Snap(layout, width, height, $"screenshot-match-point-{name}.png");
                    effects.Stop();
                    yield return null;
                }
            }
            finally { effects.Stop(); }
        }

        [UnityTest]
        public IEnumerator SavesTheSystemCompleteTitle_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<ScreenRenderer>() != null);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return new WaitUntil(() => !playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase).CreateGame(), openHands: true);
            var effects = new GameEffects(renderer);
            try
            {
                foreach (var (platform, dp, width, height, name) in new[]
                    { (DevicePlatform.Desktop, 800f, 1920, 1080, "landscape"), (DevicePlatform.Mobile, 360f, 1080, 2340, "portrait") })
                {
                    yield return Prepare(layout, platform, dp, width, height);
                    foreach (var opponent in new[] { false, true })
                    {
                        renderer.Render(session.Screen, false);
                        renderer.ReduceMotion = false;
                        Canvas.ForceUpdateCanvases();
                        var owner = opponent ? session.Screen.Opponents[0].Player : session.Screen.Viewer;
                        var system = opponent ? GameCore.StarSystemId.Draco : GameCore.StarSystemId.Lyra;
                        var cues = new[]
                        {
                            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Glow, owner, system, 0),
                            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, owner, system, 0),
                        };
                        effects.Begin(cues);
                        effects.Play(cues);
                        var title = effects.Layer.Find("System Complete").GetComponent<CanvasGroup>();
                        for (var waited = 0f; title != null && title.alpha < 0.99f && waited < 4f; waited += Time.unscaledDeltaTime)
                            yield return null;
                        Assert.IsNotNull(title);
                        Assert.GreaterOrEqual(title.alpha, 0.99f);
                        Canvas.ForceUpdateCanvases();
                        foreach (var text in title.GetComponentsInChildren<TMPro.TMP_Text>())
                            Assert.IsFalse(text.isTextTruncated, $"{name}: {text.text} must fit the title card.");
                        var corners = new Vector3[4];
                        ((RectTransform)title.transform).GetWorldCorners(corners);
                        foreach (var corner in corners)
                            Assert.IsTrue(effects.Layer.rect.Contains(effects.Layer.InverseTransformPoint(corner)), "The title stays inside the viewport.");
                        Snap(layout, width, height, $"screenshot-system-complete-{(opponent ? "opponent-" : "")}{name}.png");
                        effects.Stop();
                        yield return null;
                    }
                }
            }
            finally { effects.Stop(); }
        }

        [UnityTest]
        public IEnumerator SavesTheStagedGameScreen_InLandscapeAndPortrait()
        {
            // Reduce Motion keeps the entrance animations and the star twinkle out of the picture, so two runs match.
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-landscape.png");
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-portrait.png");
            yield return Capture(layout, DevicePlatform.Desktop, 552f, 552, 900, "screenshot-desktop-portrait.png");
        }

        /// <summary>
        /// Saves the Payment Ledger of a Regional Tax Levy as <c>Logs/screenshot-payment-landscape.png</c> and
        /// <c>Logs/screenshot-payment-portrait.png</c>: Player 2 has paid, Player 3 pays with one card chosen.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesAPayment_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
            var levy = session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda");
            session.DropCard(levy.InstanceId, DropZone.PlayedPile);
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(GameCore.StarSystemId.Draco);
            session.Confirm();
            session.PlaybackFinished();
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.5").InstanceId);
            session.Confirm();
            session.PlaybackFinished();
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.2").InstanceId);
            void Redraw() => renderer.Render(session.Screen, false);

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-payment-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-payment-portrait.png", Redraw);
        }

        /// <summary>
        /// Saves "Why can't I" (spec #451, ticket #463): the card detail of an Orbital Colony with no Space Station to go on,
        /// its locked entry hovered, as <c>Logs/screenshot-locked-option-landscape.png</c> and <c>-portrait.png</c>; and END
        /// TURN over the Hand limit, hovered, as <c>Logs/screenshot-locked-endturn-landscape.png</c> and <c>-portrait.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheLockedOptions_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var toTake = Scenarios.Find(Scenarios.PlanetsToTake);
            GameLaunch.Setup = new GameSetup(toTake);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var menu = HotSeatSession.Start(toTake.CreateGame(), openHands: true);
            menu.SelectCard(menu.Screen.Hand.First(c => c.Definition.Id == "action.orbital-colony").InstanceId);
            void RedrawMenu()
            {
                renderer.Render(menu.Screen, false);
                foreach (var tip in Object.FindObjectsByType<LockTip>(FindObjectsSortMode.None)) tip.OnPointerEnter(null);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-locked-option-landscape.png", RedrawMenu);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-locked-option-portrait.png", RedrawMenu);

            var over = Scenarios.Find(Scenarios.OverTheHandLimit);
            var blocked = HotSeatSession.Start(new Scenario("Blocked", "Over the Hand limit with plays left.", over.PlayerCount, over.Deck,
                over.Script.Take(2).ToArray()).CreateGame(), openHands: true);
            void RedrawEndTurn()
            {
                renderer.Render(blocked.Screen, false);
                renderer.GetComponentInChildren<ThrusterKey>(true).OnPointerEnter(null);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-locked-endturn-landscape.png", RedrawEndTurn);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-locked-endturn-portrait.png", RedrawEndTurn);
        }

        /// <summary>
        /// Saves the Table laid out under the Payment Ledger of a Bounty as <c>Logs/screenshot-payment-table-landscape.png</c> and
        /// <c>Logs/screenshot-payment-table-portrait.png</c>: the viewer has picked a Draco Planet and the Ledger shows where it goes.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesAPaymentTable_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue), new[] { "Nyra", "TUNA-D" }, openHands: true);
            session.ClickCard(session.Screen.View.Tables[session.Screen.Viewer].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.draco").InstanceId);
            void Redraw() => renderer.Render(session.Screen, false);
            bool Ready() => renderer.Sheet != null;

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-payment-table-landscape.png", Redraw, ready: Ready);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-payment-table-portrait.png", Redraw, ready: Ready);
        }

        /// <summary>
        /// Saves the viewer's Payment Ledger after Auto-Pick, with the recommended card chosen and Raise Shields
        /// still available, as <c>Logs/screenshot-577-auto-pick-{landscape,portrait}.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesAutoPickInThePaymentLedger_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.ShieldChainReady);
            GameLaunch.Setup = new GameSetup(scenario, openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var game = scenario.CreateGame();
            var bounty = game.ViewFor(new PlayerId(0)).Hand.Single(c => c.Definition.ActionType == ActionType.Bounty);
            Assert.IsTrue(game.Execute(new PlayAction(new PlayerId(0), bounty.InstanceId, new PlayerId(1))).Accepted);
            var session = HotSeatSession.Start(game, new[] { "Vex", "Nyra", "Korr" }, openHands: true);
            Assert.IsTrue(session.Screen.CanAutoPickPayment);
            session.AutoPickPayment();
            Assert.IsTrue(session.Screen.CanConfirm);
            Assert.IsTrue(session.Screen.CanRaiseShields);

            void Redraw() => renderer.Render(session.Screen, false);
            bool Ready() => renderer.Sheet != null;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-577-auto-pick-landscape.png", Redraw, ready: Ready);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-577-auto-pick-portrait.png", Redraw, ready: Ready);
        }

        /// <summary>
        /// #604: the Payment Sheet in landscape (1920 x 1080), as <c>Logs/screenshot-604-*-landscape.png</c>: <c>sheet-empty</c> (nothing picked, Raise Shields
        /// dimmed with "Not in hand"), <c>sheet-picked</c> (the Vault's 3 Cr and a Draco Planet picked: glowing, checked, the meter covered with the
        /// overpay note), <c>sheet-crowded-130</c> (ten Vault cards and seven Planet Groups at 130 % Text Size, two picked), <c>sheet-hand-raised</c> (HAND
        /// pressed with two Raise Shields in hand) and <c>ledger-after-pay</c> (after Pay the sheet is closed and the full-size Ledger shows the
        /// remaining payer).
        /// </summary>
        [UnityTest]
        public IEnumerator SavesThePaymentSheet_InLandscape()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var previousTextSize = GameLaunch.Settings.TextSize;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            bool SheetUp() => renderer.Sheet != null;

            // Nothing picked, no Raise Shields in hand.
            var empty = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), new[] { "Nyra", "TUNA-D" }, openHands: true);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-604-sheet-empty-landscape.png",
                () => renderer.Render(empty.Screen, false), ready: SheetUp);

            // The Vault's 3 Cr and the Draco Planet picked.
            var picked = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), new[] { "Nyra", "TUNA-D" }, openHands: true);
            foreach (var id in new[] { "money.3", "planet.draco" })
                picked.ClickCard(picked.Screen.SelectableCards.Select(c => picked.Screen.Vault.Concat(picked.Screen.View.Tables[picked.Screen.Viewer].SelectMany(g => g.Cards))
                    .First(card => card.InstanceId == c)).First(card => card.Definition.Id == id).InstanceId);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-604-sheet-picked-landscape.png",
                () => renderer.Render(picked.Screen, false), ready: SheetUp);

            // A crowded Vault and seven Planet Groups at the largest Text Size.
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                var cards = ValueStackScreenTests.CrowdedLandscape().Vault.Where(c => c.Definition.CashValue == 1).Take(2).Select(c => c.InstanceId).ToArray();
                var crowded = ValueStackScreenTests.CrowdedLandscape();
                crowded = ScreenModels.WithTable(crowded, crowded.View, crowded.Vault, crowded.Floor, crowded.SelectableCards.ToArray(), cards);
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-604-sheet-crowded-130-landscape.png",
                    () => renderer.Render(crowded, false), ready: SheetUp);
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }

            // The raised hand over the sheet, with Raise Shields playable.
            var shields = HotSeatSession.Start(Scenarios.Find(Scenarios.ShieldChainReady).CreateGame(), openHands: true);
            shields.SelectCard(shields.Screen.Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId);
            shields.ChoosePlay(0);
            if (shields.Screen.SelectablePlayers.Count > 0) shields.SelectPlayer(new PlayerId(1));
            shields.Confirm();
            shields.PlaybackFinished();
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-604-sheet-hand-raised-landscape.png", () =>
            {
                renderer.Render(shields.Screen, false);
                renderer.ToggleHand();
            }, ready: SheetUp);

            // After Pay: the sheet is closed and the Ledger shows who has paid and who is still to.
            var levy = Scenarios.Find(Scenarios.TaxesToLevy);
            var tax = HotSeatSession.Start(levy.CreateGame(), new[] { "Vex", "Nyra", "Korr" }, openHands: true);
            tax.DropCard(tax.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            if (tax.Screen.SelectableSystems.Count > 0) tax.SelectSystem(StarSystemId.Draco);
            tax.Confirm();
            tax.PlaybackFinished();
            tax.ClickCard(tax.Screen.Vault.First(c => c.Definition.Id == "money.5").InstanceId);
            tax.Confirm();
            LedgerView view = null;
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-604-ledger-after-pay-landscape.png", () =>
            {
                renderer.LowerRaisedHand();
                renderer.Render(tax.Screen, false);
                view = renderer.LedgerFor(tax.Screen.LedgersToPlay[0]);
                view.Fill(0);
            });
            renderer.CloseLedger();
        }

        /// <summary>Captures the crowded portrait Payment Sheet at 130% Text Size, at both ends of the Planet grid.</summary>
        [UnityTest]
        public IEnumerator SavesThePaymentSheet_InPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var previousTextSize = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                GameLaunch.Setup = new GameSetup(2, seed: 7UL);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var crowded = ValueStackScreenTests.CrowdedLandscape();
                foreach (var (platform, dp, width, height) in new[]
                {
                    (DevicePlatform.Mobile, 360f, 720, 1280),
                    (DevicePlatform.Desktop, 800f, 552, 900),
                })
                {
                    var filename = $"screenshot-606-payment-sheet-{width}x{height}";
                    yield return Prepare(layout, platform, dp, width, height);
                    renderer.Render(crowded, false);
                    var scroll = renderer.Sheet.PlanetGrid.GetComponentInChildren<ScrollRect>();
                    Assert.IsNotNull(scroll, "The crowded Planet grid scrolls.");
                    yield return PlayModeWait.Until(() => GameObject.Find("Turn banner") == null, "the turn banner to clear the Payment Sheet");
                    scroll.verticalNormalizedPosition = 1f;
                    yield return PlayModeWait.Until(() => Mathf.Approximately(scroll.verticalScrollbar.value, 1f), "the scrollbar to reach the top");
                    Canvas.ForceUpdateCanvases();
                    Snap(layout, width, height, filename + ".png");
                    scroll.verticalNormalizedPosition = 0f;
                    yield return PlayModeWait.Until(() => Mathf.Approximately(scroll.verticalScrollbar.value, 0f), "the scrollbar to reach the bottom");
                    Canvas.ForceUpdateCanvases();
                    Snap(layout, width, height, filename + "-scrolled.png");
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>
        /// #570: a viewer paying a Bounty with two Raise Shields in hand, the hand lowered and raised, as
        /// <c>Logs/screenshot-570-{lowered,raised}-{landscape,portrait}.png</c>: the HAND button glows, the raised hand dims the Payment Sheet.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesThePaymentWithTheHandLoweredAndRaised_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ShieldChainReady).CreateGame(), openHands: true);
            session.SelectCard(session.Screen.Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId);
            session.ChoosePlay(0);
            if (session.Screen.SelectablePlayers.Count > 0) session.SelectPlayer(new PlayerId(1));
            session.Confirm();
            session.PlaybackFinished();
            void Lowered()
            {
                renderer.Render(session.Screen, false);
                renderer.LowerRaisedHand();
            }
            void Raised()
            {
                renderer.Render(session.Screen, false);
                renderer.ToggleHand();
            }

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-570-lowered-landscape.png", Lowered);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-570-raised-landscape.png", Raised);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-570-lowered-portrait.png", Lowered);

            // No Raise Shields in hand: the HAND button keeps a plain border and no glow.
            var plain = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-570-lowered-plain-landscape.png", () =>
            {
                renderer.Render(plain.Screen, false);
                renderer.LowerRaisedHand();
            });
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-570-raised-portrait.png", Raised);
        }

        /// <summary>
        /// Saves the staged game screen while a Planet is held, as <c>Logs/screenshot-landing-ghost-landscape.png</c> and
        /// <c>Logs/screenshot-landing-ghost-portrait.png</c>: the Draco / Andromeda Dual Planet is picked up.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheLandingGhosts_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;

            void Hold()
            {
                // The Draco / Andromeda Dual Planet fits the Andromeda group and would start a Draco group.
                var drag = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardDrag>().First(d => d.name.StartsWith("dual.draco-andromeda#"));
                drag.OnBeginDrag(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 42, dragging = true });
                Assert.AreEqual(2, renderer.HoloFloor.GetComponentsInChildren<RectTransform>(true).Count(r => r.name == "Landing ghost"));
            }

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-landing-ghost-landscape.png", Hold);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-landing-ghost-portrait.png", Hold);
        }

        /// <summary>
        /// Saves an AI Player's Bounty payment (a Draco Planet and 3 Cr) reaching the viewer, as <c>Logs/screenshot-received-held-landscape.png</c>
        /// and <c>-portrait.png</c> while the Payment Ledger holds the cards (the Holo Floor and the Vault show nothing of them), and
        /// <c>screenshot-received-landed-*.png</c> once the Ledger has closed and the cards have landed.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesAReceivedPayment_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            yield return ReceivedPaymentFrames(DevicePlatform.Desktop, 800f, 1920, 1080, "landscape");
            yield return ReceivedPaymentFrames(DevicePlatform.Mobile, 360f, 1080, 2340, "portrait");
        }

        private static IEnumerator ReceivedPaymentFrames(DevicePlatform platform, float shorterSideDp, int width, int height, string suffix)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var game = Object.FindFirstObjectByType<GameScreen>();
            // The AI Player waits while the window is set up.
            game.enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return Prepare(layout, platform, shorterSideDp, width, height);
            game.enabled = true;

            var held = false;
            for (var waited = 0f; waited < 90f && !held; waited += Time.unscaledDeltaTime)
            {
                var ledger = playback.Ledger;
                held = ledger != null && ledger.HoldsCards && ledger.LandedCards(0).Count == ledger.Ledger.Rows[0].Given.Count;
                if (!held) yield return null;
            }
            Assert.IsTrue(held, $"The Ledger held the AI Player cards (ledger {playback.Ledger != null}, holds {playback.Ledger?.HoldsCards}, note [{(playback.Ledger != null ? playback.Ledger.NoteText(0) : "")}], playing {playback.IsPlaying}, game {game.enabled}).");
            Assert.IsFalse(renderer.FloorColumns.Any(c => c != null && c.name == "Column Draco"), "The Floor shows no Draco column yet.");
            for (var i = 0; i < 10; i++) yield return null;
            Snap(layout, width, height, $"screenshot-received-held-{suffix}.png");

            for (var waited = 0f; waited < 90f && (playback.Ledger != null || playback.IsPlaying); waited += Time.unscaledDeltaTime) yield return null;
            for (var i = 0; i < 90; i++) yield return null;
            Assert.IsTrue(renderer.FloorColumns.Any(c => c != null && c.name == "Column Draco"), "The Draco column came with the Planet.");
            Snap(layout, width, height, $"screenshot-received-landed-{suffix}.png");
        }

        /// <summary>
        /// Saves the staged game screen with the Vault drawer opened by a click as <c>Logs/screenshot-vault-open-landscape.png</c>
        /// and <c>Logs/screenshot-vault-open-portrait.png</c>: it lies under the Vault icon and stays on screen.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheOpenVault_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            void Open() => renderer.VaultOf(renderer.Viewer).GetComponent<VaultBubble>().SetOpen(true);

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-vault-open-landscape.png", Open);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-vault-open-portrait.png", Open);
        }

        /// <summary>
        /// Saves the staged game screen with ships in the sky as <c>Logs/screenshot-sky-landscape.png</c>, <c>-sky-portrait.png</c>,
        /// <c>-sky2-landscape.png</c> and <c>-sky2-portrait.png</c>. Ships come and go at random in the game, so the tool puts
        /// them in by hand (a flight of two Fighters and a Cruiser; a Carrier and a Corvette) and freezes them for the picture.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheSkyTraffic_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();

            SkyPass Pass(int id, SkyLane lane, int direction, float height, params PlannedShip[] ships) =>
                new SkyPass(id, ships, direction, lane, height, 0.05f);
            void Show(bool second)
            {
                renderer.ReduceMotion = false;
                traffic.Clear();
                if (!second)
                {
                    traffic.Show(Pass(1, SkyLane.Upper, 1, 0.55f, new PlannedShip(ShipKind.Fighter, 0f, 0f), new PlannedShip(ShipKind.Fighter, 0.03f, 0.05f)), 12f);
                    traffic.Show(Pass(2, SkyLane.Upper, -1, 0.25f, new PlannedShip(ShipKind.Cruiser, 0f, 0f)), 12f);
                }
                else
                {
                    traffic.Show(Pass(3, SkyLane.Upper, 1, 0.3f, new PlannedShip(ShipKind.Carrier, 0f, 0f)), 12f);
                    traffic.Show(Pass(4, SkyLane.Upper, -1, 0.8f, new PlannedShip(ShipKind.Corvette, 0f, 0f)), 12f);
                }
                traffic.enabled = false;
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-sky-landscape.png", () => Show(false));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-sky-portrait.png", () => Show(false));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-sky2-landscape.png", () => Show(true));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-sky2-portrait.png", () => Show(true));
        }

        /// <summary>
        /// Saves the HUD band with a ship passing behind it, the System Invasion confirm bar with the opponent's Table window open
        /// and the Galactic Gala confirm bar, as <c>Logs/screenshot-hud-band-*.png</c>, <c>screenshot-invasion-confirm-*.png</c> and
        /// <c>screenshot-gala-confirm-*.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheHudBandAndTheConfirmBars_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TablesInPlay), openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, 3).ToArray());
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            var showcase = HotSeatSession.Start(Scenarios.Find(Scenarios.ActionsToPlay).CreateGame(), openHands: true);
            showcase.SelectCard(showcase.Screen.View.Hand.First(c => c.Definition.ActionType == ActionType.GalacticGala).InstanceId);
            showcase.ChoosePlay(showcase.Screen.PlayOptions.ToList().FindIndex(o => o.Label.StartsWith("Charge every opponent")));
            Assert.IsNotNull(showcase.Screen.Confirmation);
            var tables = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, 3).ToArray());

            void Band()
            {
                renderer.ReduceMotion = false;
                traffic.Clear();
                traffic.Show(new SkyPass(1, new[] { new PlannedShip(ShipKind.Cruiser, 0f, 0f) }, 1, SkyLane.Upper, 0.2f, 0.05f), 12f);
                traffic.enabled = false;
                renderer.Render(tables.Screen, false);
            }
            void Invasion()
            {
                renderer.ReduceMotion = true;
                renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
                renderer.Render(CommPodScreenTests.ChoosingCompleteSystems(confirming: true), false);
            }
            void Gala()
            {
                renderer.ReduceMotion = true;
                renderer.Render(showcase.Screen, false);
            }
            foreach (var (name, redraw) in new (string, System.Action)[] { ("hud-band", Band), ("invasion-confirm", Invasion), ("gala-confirm", Gala) })
            {
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-{name}-landscape.png", redraw);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, $"screenshot-{name}-portrait.png", redraw);
            }
        }

        /// <summary>
        /// Saves a frame of each dogfight style with bolts flying and another after the burst, and a Carrier launching two
        /// Fighters, as <c>Logs/screenshot-fight-*.png</c> (landscape) and <c>Logs/screenshot-fight-chase-portrait.png</c>. The tool
        /// plans the fights by hand and freezes them at a chosen second.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheDogfightsAndTheCarrierLaunch()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            var spins = new[] { 3.5f, -2.5f, 4f };

            SkyDogfight Fight(DogfightStyle style, ShipKind cartel, ShipKind[] pirates, ShipGroup loser) =>
                new SkyDogfight(1, style, cartel, pirates, loser, direction: 1, cartelLeads: false, baseY: 330f, rightSide: false, centerY: 560f,
                    chaseHit: 3.0f, spins);
            System.Action Frame(SkyDogfight fight, float at) => () =>
            {
                renderer.ReduceMotion = false;
                traffic.Clear();
                traffic.Show(fight, at);
                traffic.enabled = false;
            };
            var chase = Fight(DogfightStyle.Chase, ShipKind.Bomber, new[] { ShipKind.Drone, ShipKind.Drone }, ShipGroup.Pirate);
            var duel = Fight(DogfightStyle.Duel, ShipKind.Corvette, new[] { ShipKind.Gunship }, ShipGroup.Cartel);
            var joust = Fight(DogfightStyle.Joust, ShipKind.Fighter, new[] { ShipKind.Raider }, ShipGroup.Pirate);
            var carrier = new SkyPass(5, new[] { new PlannedShip(ShipKind.Carrier, 0f, 0f) }, 1, SkyLane.Upper, 0.4f, 30f / 1920f,
                SkyPassRole.Carrier, 25f);
            var launch = new SkyPass(6, new[] { new PlannedShip(ShipKind.Fighter, 0f, 0f), new PlannedShip(ShipKind.Fighter, 0f, 0f, 0.35f) }, 1,
                SkyLane.Upper, 0.4f, 255f / 1920f, SkyPassRole.Launch, startAlong: carrier.AlongAt(25f, carrier.Ships[0]));
            void Launching(float at)
            {
                renderer.ReduceMotion = false;
                traffic.Clear();
                traffic.Show(carrier, 25f);
                traffic.Show(launch, at);
                traffic.enabled = false;
            }

            Debug.Log($"[Star Cartel] Dogfight lengths: chase {chase.Duration:F1}s, duel {duel.Duration:F1}s, joust {joust.Duration:F1}s");
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-fight-chase-bolts-landscape.png", Frame(chase, 1.9f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-fight-chase-burst-landscape.png", Frame(chase, 3.35f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-fight-duel-bolts-landscape.png", Frame(duel, 2.5f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-fight-duel-burst-landscape.png", Frame(duel, 3.85f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-fight-joust-bolts-landscape.png", Frame(joust, 2.1f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-fight-joust-burst-landscape.png", Frame(joust, 2.55f));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-fight-chase-portrait.png", Frame(chase, 1.9f));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-fight-joust-portrait.png", Frame(joust, 2.55f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-carrier-launch-landscape.png", () => Launching(0.9f));
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-carrier-launch2-landscape.png", () => Launching(2.2f));
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-carrier-launch-portrait.png", () => Launching(0.9f));
        }

        /// <summary>Staged burst frames for a PR frame strip: flash, ship fade, expanding ring, fading sparks, then empty sky.</summary>
        [UnityTest]
        public IEnumerator SavesTheInPlaceShipBurstFrames()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            var fight = new SkyDogfight(1, DogfightStyle.Joust, ShipKind.Fighter, new[] { ShipKind.Raider }, ShipGroup.Pirate,
                1, true, 330f, false, 560f, 3f, new[] { 3f, -3f });
            var hit = fight.Bursts[0].Time;
            var times = new[] { 0.02f, 0.12f, 0.31f, 0.55f, 0.81f };
            // Isolate the real sky renderer so panels cannot hide the flash or sparks in the frame strip.
            var canvas = layout.transform;
            traffic.transform.SetParent(canvas, false);
            foreach (Transform child in canvas)
                if (child != traffic.transform) child.gameObject.SetActive(false);
            Ui.Stretch((RectTransform)traffic.transform);
            foreach (var portrait in new[] { false, true })
            {
                yield return Prepare(layout, portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop,
                    portrait ? 360f : 800f, portrait ? 1080 : 1920, portrait ? 2340 : 1080);
                for (var frame = 0; frame < times.Length; frame++)
                {
                    renderer.ReduceMotion = false;
                    traffic.Clear();
                    traffic.Show(fight, hit + times[frame]);
                    traffic.enabled = false;
                    Canvas.ForceUpdateCanvases();
                    Snap(layout, portrait ? 1080 : 1920, portrait ? 2340 : 1080,
                        $"screenshot-ship-burst-{(portrait ? "portrait" : "landscape")}-{frame + 1}.png");
                }
            }
        }

        /// <summary>All ten ship kinds enlarged to 300 px, using their actual engine rendering, in both flight directions.</summary>
        [UnityTest]
        public IEnumerator SavesEveryShipEngine_InBothDirections()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            var canvas = layout.transform;
            var font = canvas.GetComponentInChildren<TMPro.TMP_Text>().font;
            // Lift only the real sky renderer onto the canvas and hide the game UI for a labelled art contact sheet.
            traffic.transform.SetParent(canvas, false);
            foreach (Transform child in canvas)
                if (child != traffic.transform) child.gameObject.SetActive(false);
            Ui.Stretch((RectTransform)traffic.transform);
            var labels = Ui.Stretch(Ui.Rect("Engine gallery labels", canvas));
            foreach (ShipKind kind in System.Enum.GetValues(typeof(ShipKind)))
            {
                var index = (int)kind;
                var label = Ui.Text(kind + " label", labels, font, 24f, Color.white, TMPro.TextAlignmentOptions.TopLeft,
                    kind + " / " + ShipSpecs.GroupOf(kind));
                Ui.Place(label.rectTransform, 60f + index / 5 * 960f, 40f + index % 5 * 200f, 840f, 34f);
            }
            void Show(int direction)
            {
                renderer.ReduceMotion = false;
                traffic.Clear();
                foreach (ShipKind kind in System.Enum.GetValues(typeof(ShipKind)))
                    traffic.Show(new SkyPass((int)kind + 1, new[] { new PlannedShip(kind, 0f, 0f) },
                        direction, SkyLane.Upper, 0.5f, 0.12f), 4f);
                var bodies = traffic.Bodies.ToArray();
                for (var i = 0; i < bodies.Length; i++)
                {
                    var body = bodies[i];
                    body.anchoredPosition = new Vector2(580f + i / 5 * 960f, 930f - i % 5 * 200f);
                    var scale = 300f / body.rect.width;
                    body.localScale = new Vector3(direction * scale, scale, 1f);
                    body.localRotation = Quaternion.identity;
                }
                traffic.enabled = false;
            }
            void CheckAttachment(Texture2D image, Camera camera)
            {
                foreach (var body in traffic.Bodies)
                {
                    var kind = (ShipKind)System.Enum.Parse(typeof(ShipKind), body.name.Replace(" flying", ""));
                    var nozzles = ShipSpecs.NozzlesOf(kind);
                    for (var i = 0; i < nozzles.Count; i++)
                    {
                        var core = (RectTransform)body.Find("Engine core " + i);
                        // Probe just aft of the physical aperture, beyond the hull: the plume must connect here.
                        var world = core.TransformPoint(new Vector3(-nozzles[i].Diameter * body.rect.width * 0.65f, 0f));
                        var pixel = camera.WorldToScreenPoint(world);
                        var colour = image.GetPixel(Mathf.RoundToInt(pixel.x), Mathf.RoundToInt(pixel.y));
                        Assert.Greater(Mathf.Max(colour.r, colour.g, colour.b), 0.18f, kind + " engine " + i + " plume attaches to its nozzle.");
                    }
                }
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-engines-right.png", () => Show(1), CheckAttachment);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-engines-left.png", () => Show(-1), CheckAttachment);
        }

        /// <summary>Saves Double Tax before a levy is chosen and while it is offered, in both layouts.</summary>
        [UnityTest]
        public IEnumerator SavesDoubleTaxOffer_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.TaxesToLevy);
            GameLaunch.Setup = new GameSetup(scenario, openHands: true);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(scenario.CreateGame(), openHands: true);
            void Redraw() => renderer.Render(session.Screen, false);

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-double-tax-before-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-double-tax-before-portrait.png", Redraw);
            var levy = session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda");
            session.DropCard(levy.InstanceId, DropZone.PlayedPile);
            session.SelectSystem(GameCore.StarSystemId.Draco);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-double-tax-offered-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-double-tax-offered-portrait.png", Redraw);
        }

        /// <summary>Saves the Star System choice bar of a Regional and of a Universal Tax Levy as <c>Logs/screenshot-tax-choice-regional-landscape.png</c>, <c>-universal-</c> and <c>-portrait.png</c>.</summary>
        [UnityTest]
        public IEnumerator SavesTheTaxLevyStarSystemChoice_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.TaxesToLevy);
            GameLaunch.Setup = new GameSetup(scenario, openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            foreach (var levy in new[] { ("regional", "tax.regional.draco-andromeda"), ("universal", "tax.universal") })
            {
                var session = HotSeatSession.Start(scenario.CreateGame(), openHands: true);
                session.SelectCard(session.Screen.Hand.First(c => c.Definition.Id == levy.Item2).InstanceId);
                session.ChoosePlay(0);
                void Redraw() => renderer.Render(session.Screen, false);
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-tax-choice-{levy.Item1}-landscape.png", Redraw);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, $"screenshot-tax-choice-{levy.Item1}-portrait.png", Redraw);
            }
        }

        [UnityTest]
        public IEnumerator SavesTheWinningMoveOnTheWinnerScreen()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.OneMoveFromWinning);
            GameLaunch.Setup = new GameSetup(scenario, new[] { "Korr", "Nyra" }, openHands: true);
            yield return PlayModeWait.OpenGameScene();

            var session = HotSeatSession.Start(scenario, new[] { "Korr", "Nyra" }, openHands: true);
            var draco = session.Screen.View.Hand.Single(c => c.Definition.Id == "planet.draco");
            session.SelectCard(draco.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Place in Draco"));
            session.PlaybackFinished();
            Assert.AreEqual("You completed Draco", session.Screen.WinnerScreen.WinningMove);

            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            void Redraw() => renderer.Render(session.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-584-winner-line-landscape.png", Redraw);
        }

        [UnityTest]
        public IEnumerator SavesTheVaultTiebreakAndTheLargeTextPortraitWinner()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            var textSizeBefore = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                GameLaunch.Settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                GameLaunch.Setup = new GameSetup(2, seed: 7UL);
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var layout = Object.FindFirstObjectByType<DeviceLayout>();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var exhaustion = GameWonByVault();
                var winner = WinnerCelebrationScreenTests.WinnerScreenModel();
                Assert.AreEqual("Tied on 2 Complete Systems; Vex had the larger Vault", exhaustion.WinnerScreen.Note);
                yield return CaptureWinner(exhaustion, 1920, 1080, "screenshot-615-deck-exhaustion-vault-tiebreak.png");
                yield return CaptureWinner(winner, 552, 900, "screenshot-615-winner-portrait-130.png");

                IEnumerator CaptureWinner(ScreenModel screen, int width, int height, string filename)
                {
                    var previous = renderer.OverlayArea.Find("Winner");
                    return Capture(layout, DevicePlatform.Desktop, 800f, width, height, filename,
                        () => renderer.Render(screen, false),
                        ready: () => previous == null && renderer.OverlayArea.Find("Winner") != null);
                }
            }
            finally
            {
                GameLaunch.Settings.TextSize = textSizeBefore;
                GameLaunch.ApplyTextSettings();
            }
        }

        private static ScreenModel GameWonByVault()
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

        [UnityTest]
        public IEnumerator SavesTheWinnerAndTie_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(5, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<ScreenRenderer>() != null);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return new WaitUntil(() => !playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            foreach (var tie in new[] { false, true })
            {
                var screen = WinnerCelebrationScreenTests.FinishedGame(5, 6, tie);
                void Redraw() => renderer.Render(screen, false);
                var name = tie ? "tie" : "winner";
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, $"screenshot-{name}-landscape.png", Redraw);
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, $"screenshot-{name}-portrait.png", Redraw);
            }
        }

        [UnityTest]
        public IEnumerator SavesOutcomeConfirmations_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToPlace), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            foreach (var dual in new[] { false, true })
            {
                var session = OutcomeConfirmScreenTests.CreateSession(dual);
                void Redraw() => renderer.Render(session.Screen, false);
                var name = dual ? "dual-move" : "bounty-empty";
                yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080,
                    $"screenshot-{name}-landscape.png", Redraw, (_, __) => OutcomeConfirmScreenTests.AssertDialog(dual));
                yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340,
                    $"screenshot-{name}-portrait.png", Redraw, (_, __) => OutcomeConfirmScreenTests.AssertDialog(dual));
            }
        }

        /// <summary>Saves the Planet Swap confirm, with only the picked Planet's owner's drawer open, as <c>Logs/screenshot-planet-swap-confirm-landscape.png</c> and <c>-portrait.png</c>.</summary>
        [UnityTest]
        public IEnumerator SavesThePlanetSwapConfirm_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
            session.PlaybackFinished();
            var viewer = session.Screen.Viewer;
            session.SelectCard(session.Screen.Hand.First(c => c.Definition.Id == "action.planet-swap").InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Swap Planets"));
            session.ClickCard(session.Screen.View.Tables[new PlayerId(1)].SelectMany(g => g.Cards).First().InstanceId);
            session.ClickCard(session.Screen.View.Tables[viewer].SelectMany(g => g.Cards).First().InstanceId);
            Assert.AreEqual(CardChoiceSide.Neither, session.Screen.ChoiceSide);
            void Redraw() => renderer.Render(session.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-planet-swap-confirm-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-planet-swap-confirm-portrait.png", Redraw);
        }

        /// <summary>
        /// Saves the Shields Window, matching clarity mockup tab 19, as <c>Logs/screenshot-shields-window-without-landscape.png</c>
        /// (Player 2 holds no Raise Shields) and <c>-with-</c>, each also in portrait.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheShieldsWindow_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            yield return PlayModeWait.LoadGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the game screen to settle");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var player = new PlayerId(0);
            var spy = game.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite);
            var target = game.ViewFor(player).Tables[new PlayerId(1)].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.andromeda");
            game.Execute(new PlaySpySatellite(player, spy.InstanceId, target.InstanceId));
            var without = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: 60);
            without.TimePassed(3f);
            void RedrawWithout() => renderer.Render(without.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-shields-window-without-landscape.png", RedrawWithout);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-shields-window-without-portrait.png", RedrawWithout);

            // Player 2 raises shields against Player 1's Bounty; Player 1 holds a Raise Shields too and is asked to restore it.
            var chain = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
            var p1 = new PlayerId(1);
            var bounty = chain.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.Bounty);
            chain.Execute(new PlayAction(player, bounty.InstanceId, p1));
            chain.Execute(new PlayRaiseShields(p1, chain.ViewFor(p1).Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields).InstanceId));
            var with = HotSeatSession.Start(chain, openHands: true, turnTimerSeconds: 60);
            with.TimePassed(3f);
            void RedrawWith() => renderer.Render(with.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-shields-window-with-landscape.png", RedrawWith);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-shields-window-with-portrait.png", RedrawWith);
        }

        /// <summary>
        /// Saves the Shields Window drawn on the table (#609): Player 1's Planet Swap of their Orion for Player 2's Andromeda, as
        /// <c>Logs/screenshot-shields-table-swap-landscape.png</c> and <c>-portrait.png</c>, and a System Invasion of Player 3's
        /// Complete Draco (<c>-invasion-</c>, in landscape) for the whole Planet Group marked.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheShieldsWindowOnTheTable_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            yield return PlayModeWait.LoadGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the game screen to settle");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var player = new PlayerId(0);
            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var view = game.ViewFor(player);
            var swap = view.Hand.First(c => c.Definition.ActionType == ActionType.PlanetSwap);
            var given = view.Tables[player].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.orion");
            var taken = view.Tables[new PlayerId(1)].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.andromeda");
            Assert.IsTrue(game.Execute(new PlayPlanetSwap(player, swap.InstanceId, given.InstanceId, taken.InstanceId)).Accepted);
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: 60);
            session.TimePassed(3f);
            void Redraw() => renderer.Render(session.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-shields-table-swap-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-shields-table-swap-portrait.png", Redraw);

            var invasionGame = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var invasion = invasionGame.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.SystemInvasion);
            var draco = invasionGame.ViewFor(player).Tables[new PlayerId(2)].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(invasionGame.Execute(new PlaySystemInvasion(player, invasion.InstanceId, draco.InstanceId)).Accepted);
            var invading = HotSeatSession.Start(invasionGame, openHands: true);
            void RedrawInvasion() => renderer.Render(invading.Screen, false);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-shields-table-invasion-landscape.png", RedrawInvasion);
        }

        /// <summary>Saves the disabled Raise Shields reasons in a Shield Chain and a Payment Ledger.</summary>
        [UnityTest]
        public IEnumerator SavesRaiseShieldsDisabledReasons_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.ShieldChainReady);
            GameLaunch.Setup = new GameSetup(scenario);
            yield return PlayModeWait.LoadGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the game screen to settle");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var chain = scenario.CreateGame();
            var actor = new PlayerId(0);
            var target = new PlayerId(1);
            foreach (var money in chain.ViewFor(actor).Hand.Where(c => c.Definition.Kind == CardKind.Money).Take(2))
                Assert.IsTrue(chain.Execute(new PlayToVault(actor, money.InstanceId)).Accepted);
            var bounty = chain.ViewFor(actor).Hand.First(c => c.Definition.ActionType == ActionType.Bounty);
            Assert.IsTrue(chain.Execute(new PlayAction(actor, bounty.InstanceId, target)).Accepted);
            var shields = chain.ViewFor(target).Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields);
            Assert.IsTrue(chain.Execute(new PlayRaiseShields(target, shields.InstanceId)).Accepted);
            var restoring = HotSeatSession.Start(chain, openHands: true, turnTimerSeconds: 60);
            restoring.TimePassed(3f);

            var payment = Scenarios.Find(Scenarios.PaymentDue);
            var pending = new Scenario(payment.Name, payment.Description, payment.PlayerCount, payment.Deck,
                payment.Script.Take(payment.Script.Count - 1).ToArray());
            var paying = HotSeatSession.Start(pending, new[] { "Nyra", "TUNA-D" }, openHands: true);
            paying.ClickCard(paying.Screen.View.Tables[paying.Screen.Viewer].SelectMany(g => g.Cards)
                .First(c => c.Definition.Id == "planet.draco").InstanceId);
            bool LedgerReady() => renderer.Sheet != null;

            foreach (var (platform, dp, width, height, suffix) in new[]
            {
                (DevicePlatform.Desktop, 800f, 1920, 1080, "landscape"),
                (DevicePlatform.Mobile, 360f, 1080, 2340, "portrait"),
            })
            {
                yield return Capture(layout, platform, dp, width, height, $"screenshot-567-no-plays-left-{suffix}.png",
                    () => renderer.Render(restoring.Screen, false));
                yield return Capture(layout, platform, dp, width, height, $"screenshot-567-not-in-hand-{suffix}.png",
                    () => renderer.Render(paying.Screen, false), ready: LedgerReady);
            }
        }

        /// <summary>Saves the SHIELDED Ledger stamp beside a payer still deciding, matching clarity mockup tab 6.</summary>
        [UnityTest]
        public IEnumerator SavesAShieldedPayer_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return PlayModeWait.LoadGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the game screen to settle");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var payer = new PlayerId((viewer.Index + 1) % 3);
            var next = new PlayerId((viewer.Index + 2) % 3);
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9501, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var shield = new Card(9502, deck.First(d => d.ActionType == ActionType.RaiseShields));
            var action = TargetedAction.Demand(viewer, payer, gala, 2);
            var breakdown = new PaymentBreakdown();
            breakdown.Record(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new ShieldsRaised(payer, shield, action),
                new ActionCancelled(action, new[] { shield }),
            }, new PaymentDecision(next, viewer, 2));
            void Redraw()
            {
                renderer.CloseLedger();
                renderer.LedgerFor(breakdown.Open(viewer, null));
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-shielded-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-shielded-portrait.png", Redraw);
        }

#if UNITY_EDITOR
        /// <summary>All five Regional Tax Levies with the two-tone field from clarity mockup tab 4 A.</summary>
        [UnityTest]
        public IEnumerator SavesRegionalTaxLevies_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the staged game to finish playback");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = (RectTransform)layout.transform;
            var font = canvas.GetComponentInChildren<TMPro.TMP_Text>().font;
            var gallery = Ui.Stretch(Ui.Rect("Regional Tax Levy gallery", canvas));
            var title = Ui.Text("Gallery title", gallery, font, 24f, Tokens.Colors.Text,
                TMPro.TextAlignmentOptions.Center, "REGIONAL TAX LEVIES\nTWO-TONE FIELD");
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<CardView>("Assets/_Project/Prefabs/Cards/Card.prefab");
            var library = UnityEditor.AssetDatabase.LoadAssetAtPath<CardVisualLibrary>("Assets/_Project/Data/CardVisuals/CardVisualLibrary.asset");
            var definitions = CardVisualDefaults.DistinctDefinitions()
                .Where(d => d.Kind == CardKind.RegionalTaxLevy || d.Id == "planet.lyra").ToArray();
            var cards = definitions.Select(definition =>
            {
                var card = Object.Instantiate(prefab, gallery);
                card.Show(definition, library.Find(definition.Id));
                return card;
            }).ToArray();
            void Redraw()
            {
                foreach (Transform child in canvas) child.gameObject.SetActive(child == gallery);
                var columns = canvas.rect.width < canvas.rect.height ? 2 : 3;
                var width = columns * 220f - 20f;
                var left = (canvas.rect.width - width) / 2f;
                Ui.Place(title.rectTransform, left, 40f, width, 72f);
                for (var i = 0; i < cards.Length; i++)
                    Ui.Place((RectTransform)cards[i].transform, left + i % columns * 220f, 140f + i / columns * 300f, 200f, 280f);
            }
            void VerifyFieldColours(Texture2D image, Camera camera)
            {
                foreach (var card in cards.Where(c => c.Definition.Kind == CardKind.RegionalTaxLevy))
                {
                    var field = (RectTransform)card.transform.Find("Face/TaxField");
                    for (var side = 0; side < 2; side++)
                    {
                        // Probe beside the emblem, below the pill, where each circular side light is about 48% opaque.
                        var point = new Vector2(Mathf.Lerp(field.rect.xMin, field.rect.xMax, side == 0 ? 0.08f : 0.92f), field.rect.center.y);
                        var pixel = camera.WorldToScreenPoint(field.TransformPoint(point));
                        var actual = image.GetPixel(Mathf.RoundToInt(pixel.x), Mathf.RoundToInt(pixel.y));
                        var expected = Color.Lerp(new Color(10f / 255f, 15f / 255f, 34f / 255f),
                            CardPalette.SystemColour(card.Definition.Systems[side]), 0.48f);
                        Assert.AreEqual(expected.r, actual.r, 0.08f, card.Definition.Id + " red, side " + side);
                        Assert.AreEqual(expected.g, actual.g, 0.08f, card.Definition.Id + " green, side " + side);
                        Assert.AreEqual(expected.b, actual.b, 0.08f, card.Definition.Id + " blue, side " + side);
                    }
                }
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-regional-tax-landscape.png", Redraw, VerifyFieldColours);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-regional-tax-portrait.png", Redraw, VerifyFieldColours);
        }

        /// <summary>The approved Dual Planet title examples, plus the tallest body and rewritten Tax Levies.</summary>
        [UnityTest]
        public IEnumerator SavesFixedCardLayout_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the staged game to finish playback");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = (RectTransform)layout.transform;
            var font = canvas.GetComponentInChildren<TMPro.TMP_Text>().font;
            var gallery = Ui.Stretch(Ui.Rect("Fixed card layout gallery", canvas));
            var title = Ui.Text("Gallery title", gallery, font, 24f, Tokens.Colors.Text,
                TMPro.TextAlignmentOptions.Center, "FIXED CARD LAYOUT · 95.68 PX ART");
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<CardView>("Assets/_Project/Prefabs/Cards/Card.prefab");
            var library = UnityEditor.AssetDatabase.LoadAssetAtPath<CardVisualLibrary>("Assets/_Project/Data/CardVisuals/CardVisualLibrary.asset");
            var ids = new[] { "dual.cassiopeia-centaurus", "dual.draco-andromeda", "planet.pegasus",
                "planet.orion", "tax.regional.cassiopeia-centaurus", "tax.universal" };
            var deck = GameCore.DeckFactory.CreateDeck();
            var cards = ids.Select(id =>
            {
                var card = Object.Instantiate(prefab, gallery);
                card.Show(deck.First(d => d.Id == id), library.Find(id));
                return card;
            }).ToArray();
            void Redraw()
            {
                foreach (Transform child in canvas) child.gameObject.SetActive(child == gallery);
                var left = (canvas.rect.width - 640f) / 2f;
                Ui.Place(title.rectTransform, left, 40f, 640f, 72f);
                for (var i = 0; i < cards.Length; i++)
                    Ui.Place((RectTransform)cards[i].transform, left + i % 3 * 220f, 140f + i / 3 * 320f, 200f, 280f);
            }
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-card-layout-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-card-layout-portrait.png", Redraw);
        }

        /// <summary>
        /// Saves the hand hover enlarge (spec #451, ticket #457), the middle card of the hand under a resting mouse at 1.7×, as
        /// <c>Logs/screenshot-hand-hover-landscape.png</c> and <c>-portrait.png</c>.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesTheHandHoverEnlarge_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the staged game to finish playback");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.HandSways = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase).CreateGame(), openHands: true);
            session.PlaybackFinished();

            foreach (var (platform, dp, width, height, name) in new[]
            {
                (DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-hand-hover-landscape.png"),
                (DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-hand-hover-portrait.png"),
            })
            {
                yield return Prepare(layout, platform, dp, width, height);
                renderer.Render(session.Screen, false);
                for (var i = 0; i < 10; i++) yield return null;
                var cards = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardJuice>();
                var card = cards[cards.Length / 2];
                var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                card.OnPointerEnter(pointer);
                yield return new WaitForSecondsRealtime(0.8f);
                Snap(layout, width, height, name);
                card.OnPointerExit(pointer);
            }
        }
#endif

        [UnityTest]
        public IEnumerator SavesThePortraitArcAndLandscapeRowsAfterAPlay()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return PlayModeWait.OpenGameScene();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !playback.IsPlaying, "the staged game to finish playback");
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.HandSways = false;

            var portrait = HotSeatSession.Start(2, 7UL, openHands: true);
            portrait.PlaybackFinished();
            BankFirstCard(portrait);
            BankFirstCard(portrait);
            Assert.AreEqual(5, portrait.Screen.HandCount);
            yield return Capture(layout, DevicePlatform.Desktop, 800f, 552, 900, "screenshot-596-portrait-five.png",
                () =>
                {
                    renderer.Render(portrait.Screen, false);
                    Assert.IsTrue(portrait.Screen.Hand.Any(c => renderer.FindCard(c.InstanceId).transform.localEulerAngles.z != 0f));
                });

            var landscape = HotSeatSession.Start(Scenarios.Find(Scenarios.ActionsToPlay).CreateGame(), openHands: true);
            landscape.PlaybackFinished();
            BankFirstCard(landscape);
            Assert.AreEqual(8, landscape.Screen.HandCount);
            yield return Prepare(layout, DevicePlatform.Desktop, 800f, 1920, 1080);
            renderer.Render(landscape.Screen, false);
            BankFirstCard(landscape);
            Assert.AreEqual(7, landscape.Screen.HandCount);
            renderer.Render(landscape.Screen, false);
            Assert.IsTrue(landscape.Screen.Hand.All(c => renderer.FindCard(c.InstanceId).transform.localEulerAngles.z == 0f));
            Canvas.ForceUpdateCanvases();
            Snap(layout, 1920, 1080, "screenshot-596-landscape-after-play.png");

            static void BankFirstCard(HotSeatSession session)
            {
                var card = session.Screen.Hand.First(c => session.Screen.DropZones.TryGetValue(c.InstanceId, out var offers)
                    && offers.Any(o => o.Zone == DropZone.Vault));
                session.DropCard(card.InstanceId, DropZone.Vault);
                session.PlaybackFinished();
            }
        }

        private static IEnumerator Capture(DeviceLayout layout, DevicePlatform platform, float shorterSideDp, int width, int height, string fileName,
            System.Action redraw = null, System.Action<Texture2D, Camera> verify = null, System.Func<bool> ready = null)
        {
            yield return Prepare(layout, platform, shorterSideDp, width, height);
            if (redraw != null)
            {
                redraw();
                if (ready != null) yield return PlayModeWait.Until(ready, "the screenshot panel's animation to finish");
                else for (var i = 0; i < 10; i++) yield return null;
            }
            Snap(layout, width, height, fileName, verify);
        }

        /// <summary>Makes the canvas a world-space canvas for a window of this size and lets the layout settle.</summary>
        private static IEnumerator Prepare(DeviceLayout layout, DevicePlatform platform, float shorterSideDp, int width, int height)
        {
            // The canvas becomes a world-space canvas of the size the canvas scaler would give a window of this size.
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            layout.Simulate(platform, shorterSideDp, new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback != null && playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            // Let the layout and the rail settle.
            for (var i = 0; i < 90; i++) yield return null;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Renders the canvas as it stands now and saves it as <paramref name="fileName"/> under Logs.</summary>
        private static void Snap(DeviceLayout layout, int width, int height, string fileName, System.Action<Texture2D, Camera> verify = null)
        {
            SnapCanvas(layout.GetComponent<Canvas>(), width, height, fileName, verify);
        }

        private static void SnapCanvas(Canvas canvas, int width, int height, string fileName, System.Action<Texture2D, Camera> verify = null)
        {
            var rect = (RectTransform)canvas.transform;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cameraObject = new GameObject("Screenshot camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var path = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs")), fileName);
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = rect.sizeDelta.y / 2f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Tokens.Colors.Background;
                camera.targetTexture = texture;
                camera.Render();

                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                verify?.Invoke(image, camera);

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
                if (fileName.StartsWith("screenshot-online-") || fileName.StartsWith("screenshot-locked-"))
                {
                    var glyph = canvas.GetComponentsInChildren<Image>().First(i => i.name == "Online lock" || i.name == "Lock");
                    var corners = new Vector3[4];
                    glyph.rectTransform.GetWorldCorners(corners);
                    var low = camera.WorldToScreenPoint(corners[0]);
                    var high = camera.WorldToScreenPoint(corners[2]);
                    var x = Mathf.Clamp(Mathf.FloorToInt(low.x) - 8, 0, width - 1);
                    var y = Mathf.Clamp(Mathf.FloorToInt(low.y) - 8, 0, height - 1);
                    var w = Mathf.Clamp(Mathf.CeilToInt(high.x) + 8 - x, 1, width - x);
                    var h = Mathf.Clamp(Mathf.CeilToInt(high.y) + 8 - y, 1, height - y);
                    var crop = new Texture2D(w * 8, h * 8, TextureFormat.RGB24, false);
                    for (var cy = 0; cy < h * 8; cy++)
                    for (var cx = 0; cx < w * 8; cx++) crop.SetPixel(cx, cy, image.GetPixel(x + cx / 8, y + cy / 8));
                    crop.Apply();
                    File.WriteAllBytes(path.Replace(".png", "-crop.png"), crop.EncodeToPNG());
                    Object.Destroy(crop);
                }
                Debug.Log($"[Star Cartel] Saved screenshot {path}");
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.Destroy(cameraObject);
                texture.Release();
                Object.Destroy(texture);
                Object.Destroy(image);
            }
            Assert.IsTrue(File.Exists(path));
        }
    }
}
