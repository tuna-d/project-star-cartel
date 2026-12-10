using System.Collections;
using System.Collections.Generic;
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
    /// The Text Size setting (spec #451, ticket #478) at its largest, 130 %: every interface text keeps its room on the game
    /// screen (turn banner, Payment Ledger, Shields Window, Tooltips, the What just happened card, the Handoff Screen), on Pause,
    /// on Settings and on the main menu, in landscape and portrait. Card faces keep their size and are not checked here.
    /// </summary>
    public class TextSizeScreenTests : PlayModeInputFixture
    {
        private readonly List<string> _overflows = new List<string>();
        private TextSize _sizeBefore;
        private bool _reduceMotionBefore;
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;

        [SetUp]
        public void UseTheLargestTextSize()
        {
            _sizeBefore = GameLaunch.Settings.TextSize;
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Settings.TextSize = TextSize.Percent130;
            GameLaunch.ApplyTextSettings();
            _overflows.Clear();
        }

        [TearDown]
        public void RestoreTheTextSize()
        {
            GameLaunch.Settings.TextSize = _sizeBefore;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyTextSettings();
            GameLaunch.Setup = null;
        }

        [Test]
        public void TheLargestTextSize_DrawsInterfaceTextAtThirteenTenthsOfItsSize()
        {
            var normal = Ui.Text("Normal", new GameObject("Holder", typeof(RectTransform)).transform, null, 20f, Color.white,
                TextAlignmentOptions.Left, "x");
            Assert.AreEqual(26f, normal.fontSize, 0.001f);
            var card = Ui.Text("Card", normal.transform.parent, null, 20f, Color.white, TextAlignmentOptions.Left, "x", scaled: false);
            Assert.AreEqual(20f, card.fontSize, 0.001f, "Text that belongs to a card face keeps its size.");
            Object.DestroyImmediate(normal.transform.parent.gameObject);
        }

        [UnityTest]
        public IEnumerator TheGameScreen_KeepsEveryTextInItsRoom([Values(false, true)] bool portrait)
        {
            yield return OpenGame();
            yield return Layout(portrait);
            Check(_renderer.transform, "game screen");

            // A locked entry of the play menu with its tooltip showing.
            var menu = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
            menu.ClickCard(menu.Screen.Hand.First(c => c.Definition.Id == "action.orbital-colony").InstanceId);
            _renderer.Render(menu.Screen, false);
            yield return null;
            var tips = _renderer.OverlayArea.GetComponentsInChildren<LockTip>(true);
            Assert.IsNotEmpty(tips, "The play menu locks an entry with a reason.");
            foreach (var tip in tips) tip.Tip.gameObject.SetActive(true);
            Check(_renderer.OverlayArea, "play menu with tooltips");
            foreach (var tip in tips) AssertInside(tip.Tip, "tooltip");

            // The Payment Sheet (the viewer pays) and the full-size Payment Ledger (the viewer watches).
            var payment = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);
            _renderer.Render(payment.Screen, false);
            yield return PlayModeWait.Until(() => _renderer.Sheet != null, "the Payment Sheet to be drawn");
            Canvas.ForceUpdateCanvases();
            Assert.IsNotNull(_renderer.Sheet, "The Payment Sheet is open.");
            Check(_renderer.transform, "payment sheet");
            AssertInside(_renderer.Sheet.Root, "Payment Sheet");

            // The Shields Window.
            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var player = new PlayerId(0);
            var spy = game.ViewFor(player).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite);
            var target = game.ViewFor(player).Tables[new PlayerId(1)].SelectMany(g => g.Cards).First();
            Assert.IsTrue(game.Execute(new PlaySpySatellite(player, spy.InstanceId, target.InstanceId)).Accepted);
            var shields = HotSeatSession.Start(game, openHands: true);
            Assert.AreEqual(DecisionPanel.Shields, shields.Screen.Panel);
            _renderer.Render(shields.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var window = (RectTransform)_renderer.OverlayArea.Find("Shields Window/Decision bar");
            Assert.IsNotNull(window, "The Shields Window is open.");
            Check(window, "Shields Window");
            AssertInside(window, "Shields Window");

            // Over the Hand limit.
            var discard = HotSeatSession.Start(Scenarios.Find(Scenarios.OverTheHandLimit).CreateGame(), openHands: true);
            _renderer.Render(discard.Screen, false);
            yield return null;
            Check(_renderer.OverlayArea, "discard prompt");

            // The Handoff Screen between two Human Players.
            var handoff = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(),
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            _renderer.Render(handoff.Screen, false);
            yield return null;
            Check(_renderer.transform, "Handoff Screen");

            // The What just happened card.
            var deck = DeckFactory.CreateDeck();
            var planets = new[] { "planet.cygnus", "planet.lyra" }.Select((id, i) => new Card(900 + i, deck.First(d => d.Id == id))).ToArray();
            var summary = new ActionSummary(new TurnStarted(new PlayerId(1)), new PlayerId(1),
                $"Vex charged you {Crystals.Format(5)} (Bounty) · Vault empty, you gave Cygnus and Lyra.", planets, 0);
            _renderer.SummaryCard.SetNames(new[] { "Player 1", "Vex", "Nyra", "Korr" });
            _renderer.SummaryCard.Clear();
            _renderer.SummaryCard.Offer(new[] { summary });
            yield return new WaitForSecondsRealtime(0.6f);
            Check(_renderer.SummaryCard.transform, "What just happened card");

            Assert.IsEmpty(string.Join("\n", _overflows.Distinct()), "Texts that do not fit at 130 %.");
        }

        [UnityTest]
        public IEnumerator ATip_KeepsItsTextInItsNote([Values(false, true)] bool portrait)
        {
            var tipsOn = GameLaunch.Settings.Tips.On;
            GameLaunch.Settings.Tips.Reset();
            GameLaunch.Settings.Tips.On = true;
            try
            {
                GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
                yield return PlayModeWait.OpenGameScene();
                _layout = Object.FindFirstObjectByType<DeviceLayout>();
                _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                yield return Layout(portrait);
                Assert.IsTrue(_renderer.ShowsTip, "The Dual Planet in hand shows its Tip.");
                var note = (RectTransform)_renderer.OverlayArea.Find("Tip");
                Check(note, "Tip");
                AssertInside(note, "Tip note");
                Assert.IsEmpty(string.Join("\n", _overflows.Distinct()), "Texts that do not fit at 130 %.");
            }
            finally
            {
                GameLaunch.Settings.Tips.Reset();
                GameLaunch.Settings.Tips.On = tipsOn;
            }
        }

        [UnityTest]
        public IEnumerator PauseAndSettings_KeepEveryTextInItsRoom([Values(false, true)] bool portrait)
        {
            yield return OpenGame();
            yield return Layout(portrait);
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            pause.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            RectTransform Page() => _layout.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Pause page");
            Check(Page(), "Pause");
            AssertInside((RectTransform)Page().Find("Pause"), "Pause panel");

            ClickButton(Page(), "SETTINGS");
            yield return new WaitForSecondsRealtime(0.4f);
            Check(Page(), "Settings");
            AssertInside((RectTransform)Page().Find("Settings"), "Settings panel");
            AssertActionSummaryRow((RectTransform)Page().Find("Settings"));
            Assert.IsTrue(Page().GetComponentsInChildren<TMP_Text>().Any(t => t.text == "TEXT SIZE"), "Settings offers Text Size.");
            Assert.IsTrue(Choice(Page(), "130%").Chosen, "The chosen size is marked.");

            // Changing the size draws the screens again at the new size.
            Choice(Page(), "100%").onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(TextSize.Percent100, GameLaunch.Settings.TextSize);
            Assert.AreEqual(1f, Tokens.Type.UserScale, 0.0001f);
            var label = Page().GetComponentsInChildren<TMP_Text>().First(t => t.text == "TEXT SIZE");
            Assert.AreEqual(Tokens.Type.Label, label.fontSize, 0.01f, "Settings is drawn again at 100 %.");
            Choice(Page(), "115%").onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            label = Page().GetComponentsInChildren<TMP_Text>().First(t => t.text == "TEXT SIZE");
            Assert.AreEqual(Tokens.Type.Label * 1.15f, label.fontSize, 0.01f, "Settings is drawn again at 115 %.");

            Assert.IsEmpty(string.Join("\n", _overflows.Distinct()), "Texts that do not fit at 130 %.");
        }

        [UnityTest]
        public IEnumerator TheMainMenuAndItsSettings_KeepEveryTextInItsRoom([Values(false, true)] bool portrait)
        {
            var previous = Object.FindFirstObjectByType<MainMenuScreen>();
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() =>
            {
                var shown = Object.FindFirstObjectByType<MainMenuScreen>();
                return shown != null && shown != previous && GameObject.Find("Mission tab") != null;
            }, "the main menu to be drawn");
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)canvas.transform;
            // The canvas of a 1080 x 2340 phone or a 1920 x 1080 window, as its scaler sizes it.
            root.sizeDelta = portrait ? new Vector2(978f, 2120f) : new Vector2(1920f, 1080f);
            root.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return PlayModeWait.Until(() => GameObject.Find("Tagline") != null && GameObject.Find("Mission tab") != null,
                "the rebuilt menu to show its tagline");
            Canvas.ForceUpdateCanvases();
            Check(menu.transform, "main menu");

            ClickButton(menu.transform, "SETTINGS");
            yield return new WaitForSecondsRealtime(0.4f);
            Canvas.ForceUpdateCanvases();
            var settings = menu.GetComponentsInChildren<Image>().Single(i => i.name == "Settings").rectTransform;
            Check(settings, "main menu Settings");
            AssertInside(settings, "Settings panel", root);
            AssertActionSummaryRow(settings);

            Assert.IsEmpty(string.Join("\n", _overflows.Distinct()), "Texts that do not fit at 130 %.");
        }

        [UnityTest]
        public IEnumerator AZoomedCardsRuleText_GrowsWithTheTextSize_AndStaysInsideTheCard()
        {
            yield return OpenGame();
            yield return Layout(false);
            var zoom = Object.FindFirstObjectByType<CardZoom>();
            foreach (var definition in DeckFactory.CreateDeck().GroupBy(d => d.Id).Select(g => g.First()))
            {
                zoom.Open(definition, default);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var card = zoom.GetComponentInChildren<CardView>();
                var rule = card.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Rule");
                if (!rule.gameObject.activeInHierarchy) { zoom.CloseImmediately(); continue; }
                Assert.GreaterOrEqual(rule.fontSize, 31.2f - 0.001f, $"{definition.Id}: never smaller than at 100 %.");
                Assert.LessOrEqual(rule.fontSize, 31.2f * 1.3f + 0.001f, $"{definition.Id}: at most 130 % of its size.");
                var body = (RectTransform)rule.transform.parent;
                var bodyBounds = Bounds(body, (RectTransform)card.transform);
                var ruleBounds = Bounds(rule.rectTransform, (RectTransform)card.transform);
                // A rule text that grew has to fit the body; one that shrank back to its 100 % size is as the card was before.
                if (rule.fontSize > 31.2f + 0.01f)
                    Assert.GreaterOrEqual(ruleBounds.yMin, bodyBounds.yMin - 1f, $"{definition.Id}: the rule text ends inside the card's body. font {rule.fontSize}, body {bodyBounds}, rule {ruleBounds}, children {string.Join("; ", body.Cast<RectTransform>().Where(c => c.gameObject.activeSelf).Select(c => c.name + " " + Bounds(c, (RectTransform)card.transform)))}, preferred {LayoutUtility.GetPreferredHeight(body)}");
                zoom.CloseImmediately();
            }
        }

        private static Rect Bounds(RectTransform rect, RectTransform within)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var local = corners.Select(c => (Vector2)within.InverseTransformPoint(c)).ToArray();
            return Rect.MinMaxRect(local.Min(c => c.x), local.Min(c => c.y), local.Max(c => c.x), local.Max(c => c.y));
        }

        private IEnumerator OpenGame()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        /// <summary>Simulates a phone (portrait) or a computer (landscape), as the other layout tests do.</summary>
        private IEnumerator Layout(bool portrait)
        {
            var platform = portrait ? DevicePlatform.Web : DevicePlatform.Desktop;
            var dp = portrait ? 360f : 800f;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            var safe = portrait ? new Rect(24f, 40f, 672f, 1200f) : new Rect(24f, 20f, 1872f, 1040f);
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            _layout.Simulate(platform, dp, new Vector2Int(width, height), safe);
            var scaler = _layout.GetComponent<CanvasScaler>();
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
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
        }

        /// <summary>Notes every text under <paramref name="root"/> that does not fit its rect; the texts of card faces are left out.</summary>
        private void Check(Transform root, string where)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var text in root.GetComponentsInChildren<TMP_Text>())
            {
                if (!text.isActiveAndEnabled || text.GetComponentInParent<TMP_InputField>() != null
                    || text.GetComponentInParent<CardView>() != null) continue;
                text.ForceMeshUpdate();
                if (text.isTextOverflowing || text.isTextTruncated)
                    _overflows.Add($"[{where}] {text.transform.parent.name}/{text.name}: \"{text.text}\" (font {text.fontSize}, rect {text.rectTransform.rect.size}, preferred {text.GetPreferredValues()})");
            }
        }

        private void AssertInside(RectTransform rect, string what, RectTransform within = null)
        {
            within = within != null ? within : _layout.SafeArea;
            var bounds = within.rect;
            var r = Bounds(rect, within);
            if (r.xMin < bounds.xMin - 1f || r.xMax > bounds.xMax + 1f || r.yMin < bounds.yMin - 1f || r.yMax > bounds.yMax + 1f)
                _overflows.Add($"[{what}] lies outside its area: {r} within {bounds}");
        }

        private static void AssertActionSummaryRow(RectTransform panel)
        {
            var labels = panel.GetComponentsInChildren<TMP_Text>();
            Rect Row(string label)
            {
                var text = labels.SingleOrDefault(t => t.text == label);
                Assert.IsNotNull(text, $"Settings shows {label}.");
                return Bounds(text.rectTransform, panel);
            }

            var reset = Row("RESET TIPS");
            var summary = Row("ACTION SUMMARY");
            var display = Row("DISPLAY");
            var resolution = Row("RESOLUTION");
            Assert.Less(summary.center.y, reset.center.y, "Action Summary is below Reset Tips.");
            Assert.Greater(summary.center.y, display.center.y, "Action Summary is above Display.");
            Assert.Greater(display.center.y, resolution.center.y, "Display is above Resolution.");
            var buttons = panel.GetComponentsInChildren<HoloButton>().Where(button =>
            {
                var y = Bounds((RectTransform)button.transform, panel).center.y;
                return y > summary.yMin && y < summary.yMax;
            }).ToArray();
            CollectionAssert.AreEquivalent(new[] { "ON", "OFF" }, buttons.Select(button => button.LabelText()));
            Assert.AreEqual(GameLaunch.Settings.ActionSummaryOn ? "ON" : "OFF", buttons.Single(b => b.Chosen).LabelText());
        }

        private static void ClickButton(Transform root, string label)
        {
            var button = root.GetComponentsInChildren<Button>().First(b => b.isActiveAndEnabled && b.LabelText() == label);
            button.onClick.Invoke();
        }

        private static HoloButton Choice(Transform root, string label) =>
            root.GetComponentsInChildren<HoloButton>().First(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>().text == label);
    }
}
