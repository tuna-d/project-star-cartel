using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The status line under the turn heading when it wraps to a second line: the Holo Floor's headers (the labels of its
    /// columns) make room for it and the HUD band covers both lines, in landscape and portrait, at 100 % and 130 % Text Size.
    /// </summary>
    public class StatusLineScreenTests : PlayModeInputFixture
    {
        private static readonly string[] LongNames = { "Bartholomew Montgomery-Fitzgerald", "Ada", "Grace" };
        private static readonly string[] ShortNames = { "Ada", "Grace", "Linus" };

        private ScreenRenderer _renderer;
        private TextSize _sizeBefore;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.TextSize = _sizeBefore;
            GameLaunch.ApplyTextSettings();
        }

        private IEnumerator Open(bool portrait, bool largestText) =>
            Open(portrait, largestText ? TextSize.Percent130 : TextSize.Percent100);

        private IEnumerator Open(bool portrait, TextSize size)
        {
            _sizeBefore = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.TextSize = size;
            GameLaunch.ApplyTextSettings();
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<ScreenRenderer>() != null
                && Object.FindFirstObjectByType<ScreenRenderer>().DrawCount > 0);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, height);
            _renderer.OneCommPodAtATime = portrait;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Player 1 played a Bounty on Player 2, who raised shields: Player 1 is asked to restore it or let it go.</summary>
        private static HotSeatSession ShieldChain(string[] names)
        {
            var game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
            var p0 = new PlayerId(0);
            var p1 = new PlayerId(1);
            var bounty = game.ViewFor(p0).Hand.First(c => c.Definition.ActionType == ActionType.Bounty);
            Assert.IsTrue(game.Execute(new PlayAction(p0, bounty.InstanceId, p1)).Accepted);
            var shield = game.ViewFor(p1).Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields);
            Assert.IsTrue(game.Execute(new PlayRaiseShields(p1, shield.InstanceId)).Accepted);
            var session = HotSeatSession.Start(game, names, openHands: true);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            return session;
        }

        /// <summary>Player 1's own turn with nothing asked: no status line.</summary>
        private static HotSeatSession Idle(string[] names) =>
            HotSeatSession.Start(Scenarios.Find(Scenarios.ShieldChainReady).CreateGame(), names, openHands: true);

        private IEnumerator Draw(HotSeatSession session)
        {
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the screen to be drawn");
            Canvas.ForceUpdateCanvases();
        }

        private static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>How many lines the status line's text takes in its rect.</summary>
        private int Lines()
        {
            var prompt = _renderer.PromptText;
            var one = prompt.GetPreferredValues("Ag", float.PositiveInfinity, float.PositiveInfinity).y;
            return Mathf.RoundToInt(prompt.GetPreferredValues(prompt.text, prompt.rectTransform.rect.width, float.PositiveInfinity).y / one);
        }

        private float FloorTop() => WorldRect(_renderer.HoloFloor).yMax;

        [UnityTest]
        public IEnumerator HumanMatchPoint_ChipSitsBesideSystems_WithWinningHintBelow([Values(false, true)] bool portrait)
        {
            yield return Open(portrait, TextSize.Percent130);
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            yield return Draw(session);

            var hud = _renderer.TurnText.parent;
            var chip = hud.Find("Match Point") as RectTransform;
            var hint = hud.Find("Win hint") as RectTransform;
            Assert.IsNotNull(chip, "The Human Player gets a Match Point chip.");
            Assert.IsNotNull(hint, "A playable winning Planet gets a hint in the status line.");
            Assert.AreEqual("MATCH POINT", chip.GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual("1 Planet to win", hint.GetComponent<TMP_Text>().text);
            var systems = WorldRect(_renderer.SystemsCount.rectTransform);
            var chipBounds = WorldRect(chip);
            var hintBounds = WorldRect(hint);
            Assert.Greater(chipBounds.xMin, systems.xMax);
            Assert.AreEqual(systems.center.y, chipBounds.center.y, 0.5f);
            Assert.Less(hintBounds.yMax, Mathf.Min(systems.yMin, chipBounds.yMin));
            Assert.AreEqual(chipBounds.center.x, hintBounds.center.x, 0.5f);
            Assert.LessOrEqual(FloorTop(), hintBounds.yMin + 0.5f);
        }

        [UnityTest]
        public IEnumerator AWrappedStatusLine_SitsAboveTheHoloFloorHeaders_AndTheHudBandCoversBothLines(
            [Values(false, true)] bool portrait, [Values(false, true)] bool largestText)
        {
            yield return Open(portrait, largestText);

            yield return Draw(ShieldChain(LongNames));

            var prompt = _renderer.PromptText;
            Assert.Greater(Lines(), 1, $"The long name makes the status line wrap (\"{prompt.text}\").");
            var line = WorldRect(prompt.rectTransform);
            Assert.IsNotEmpty(_renderer.FloorColumns, "The viewer's Table has a column to head.");
            foreach (var column in _renderer.FloorColumns)
            {
                var header = WorldRect((RectTransform)column.Find("Group Header"));
                Assert.LessOrEqual(header.yMax, line.yMin + 0.5f, $"The status line stands clear of the header of {column.name}.");
            }

            var band = WorldRect((RectTransform)_renderer.TurnText.parent.Find(HudBand.Name));
            Assert.LessOrEqual(band.yMin, line.yMin + 0.5f, "The HUD band reaches below the second line.");
            Assert.GreaterOrEqual(band.yMax, line.yMax - 0.5f);
            Assert.LessOrEqual(band.xMin, line.xMin + 0.5f);
            Assert.GreaterOrEqual(band.xMax, line.xMax - 0.5f);
        }

        [UnityTest]
        public IEnumerator InLandscapeAtTheLargestText_AWrappedStatusLine_LeavesTheFloorsReflectionsClearOfTheHandStrip()
        {
            yield return Open(portrait: false, largestText: true);

            yield return Draw(ShieldChain(LongNames));

            Assert.Greater(Lines(), 1, "The long name makes the status line wrap.");
            var strip = WorldRect((RectTransform)_renderer.HandOf(_renderer.Viewer).Find("Hand pip strip"));
            Assert.IsNotEmpty(_renderer.FloorColumns);
            foreach (var column in _renderer.FloorColumns)
            {
                var reflection = WorldRect((RectTransform)column.Find("Reflection"));
                Assert.GreaterOrEqual(reflection.yMin, strip.yMax - 0.5f, $"The reflection of {column.name} stays above the HAND strip.");
            }
            Assert.GreaterOrEqual(FloorBottom(), strip.yMax - 0.5f, "The Holo Floor ends above the HAND strip.");
        }

        private float FloorBottom() => WorldRect(_renderer.HoloFloor).yMin;

        [UnityTest]
        public IEnumerator AOneLineStatusLine_LeavesTheHoloFloorWhereItIs([Values(false, true)] bool portrait)
        {
            yield return Open(portrait, largestText: false);

            yield return Draw(Idle(ShortNames));
            var resting = FloorTop();

            yield return Draw(ShieldChain(ShortNames));
            Assert.AreEqual(1, Lines(), $"A short name keeps the status line on one line (\"{_renderer.PromptText.text}\").");
            Assert.AreEqual(resting, FloorTop(), 0.01f, "A one-line status line leaves the Holo Floor in place.");

            yield return Draw(ShieldChain(LongNames));
            Assert.Greater(Lines(), 1);
            yield return Draw(ShieldChain(ShortNames));
            Assert.AreEqual(resting, FloorTop(), 0.01f, "The Holo Floor goes back once the status line is one line again.");
        }

        /// <summary>A Planet picked from the hand: the viewer is asked how to play it, so the status line shows.</summary>
        private static HotSeatSession PickedPlanet(params string[] names)
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), names, openHands: true);
            session.ClickCard(session.Screen.Hand.First(c => c.Definition.Kind == CardKind.Planet).InstanceId);
            return session;
        }

        [UnityTest]
        public IEnumerator Systems_SitsUnderThePlaysLeftPips_ClearOfTheStatusLine_WhateverTheNameAndTextSize(
            [Values(false, true)] bool portrait, [Values(TextSize.Percent100, TextSize.Percent115, TextSize.Percent130)] TextSize size,
            [Values("Admiral Starfall", "tuna-d")] string name)
        {
            yield return Open(portrait, size);

            yield return Draw(PickedPlanet(name, "Ada"));

            var systems = WorldRect(_renderer.SystemsCount.rectTransform);
            var status = WorldRect(_renderer.PromptText.rectTransform);
            var pips = WorldRect((RectTransform)_renderer.TurnText.parent.Find("Plays"));
            var caption = WorldRect((RectTransform)_renderer.TurnText.parent.Find("Plays left label"));
            Assert.IsNotEmpty(_renderer.PromptText.text, "Choosing how to play the card shows a status line.");
            Assert.LessOrEqual(systems.yMax, pips.yMin + 0.5f, "SYSTEMS is under the PLAYS LEFT pips.");
            Assert.IsFalse(systems.Overlaps(pips), "SYSTEMS does not cover the pips.");
            Assert.IsFalse(systems.Overlaps(caption), "SYSTEMS does not cover the PLAYS LEFT caption.");
            Assert.IsFalse(systems.Overlaps(status), "SYSTEMS and the status line never touch.");
            var beside = status.xMax <= Mathf.Min(systems.xMin, pips.xMin) + 0.5f;
            var below = status.yMax <= systems.yMin + 0.5f;
            Assert.IsTrue(beside || below, "The status line ends before the right-hand block, or sits under it when there is no room beside it.");
            Assert.LessOrEqual(status.yMax, WorldRect(_renderer.TurnText).yMin + 0.5f, "The status line is under the turn title.");
            var band = WorldRect((RectTransform)_renderer.TurnText.parent.Find(HudBand.Name));
            Assert.LessOrEqual(band.yMin, Mathf.Min(systems.yMin, status.yMin) + 0.5f, "The HUD band reaches under SYSTEMS and the status line.");
        }
    }
}
