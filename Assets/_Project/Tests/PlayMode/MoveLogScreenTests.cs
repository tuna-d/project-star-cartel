using System.Collections;
using System.Linq;
using NUnit.Framework;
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
    /// <summary>The Move Log beside the piles on the Game scene, with a simulated mouse and keyboard.</summary>
    public class MoveLogScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private bool _reduceMotion;

        [SetUp]
        public void RememberSettings() => _reduceMotion = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
        }

        [UnityTest]
        public IEnumerator ClosedPill_ShowsOnlyLog_AndOpensTheEntryList()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            log.Add("Player 1 played a Planet.");
            Assert.IsFalse(log.IsOpen);
            Assert.IsFalse(Shows("Player 1 played a Planet."), "Entries stay inside the closed window.");
            var pill = log.GetComponentInChildren<Button>();
            CollectionAssert.AreEqual(new[] { "LOG" }, pill.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray(),
                "The pill shows neither an entry nor a counter.");
            Assert.LessOrEqual(((RectTransform)pill.transform).rect.width, 100f, "LOG remains a small pill.");
            yield return Click("LOG");
            Assert.IsTrue(log.IsOpen);
            Assert.IsTrue(Shows("Player 1 played a Planet."));
            Canvas.ForceUpdateCanvases();
            var title = log.GetComponentsInChildren<TMP_Text>().Single(t => t.text == "MOVE LOG");
            title.ForceMeshUpdate();
            Assert.IsFalse(title.isTextOverflowing, "The window title fits at the design-system font size.");
            Assert.AreEqual(Vector3.one, log.GetComponentInChildren<ScrollRect>().transform.parent.localScale,
                "Reduce Motion opens the window immediately.");
        }

        [UnityTest]
        public IEnumerator LongEntries_WrapAndStopAfterTwoLines()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            const string wrapped = "Vex charged Player 1 a Regional Tax Levy for the Draco and Andromeda Star Systems.";
            var clipped = string.Join(" ", Enumerable.Repeat("Vex received a Planet from Player 1.", 12));
            log.Show(new[] { wrapped, clipped });
            yield return Click("LOG");
            var scroll = log.GetComponentInChildren<ScrollRect>();
            var entries = scroll.content.GetComponentsInChildren<TMP_Text>();
            foreach (var entry in entries)
            {
                entry.ForceMeshUpdate();
                var visible = entry.textInfo.characterInfo.Take(entry.textInfo.characterCount).Where(IsDrawn).ToArray();
                Assert.AreEqual(1, visible.Max(c => c.lineNumber), "The visible entry ends on its second line.");
                Assert.IsFalse(visible.Any(c => c.character == '\u2026'), "The entry has no ellipsis.");
            }
            Assert.That(IsDrawn(entries[0].textInfo.characterInfo[wrapped.Length - 1]), "The complete two-line entry is visible.");
            Assert.That(IsDrawn(entries[1].textInfo.characterInfo[clipped.Length - 1]), Is.False, "Text after the second line is clipped.");

            bool IsDrawn(TMP_CharacterInfo character) =>
                character.isVisible && character.vertex_BL.position != character.vertex_TR.position;
        }

        [UnityTest]
        public IEnumerator TheOpenWindow_HasAnOpaqueBackground()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            yield return Click("LOG");
            var scroll = Object.FindFirstObjectByType<MoveLogView>().GetComponentInChildren<ScrollRect>();
            var background = scroll.transform.parent.GetComponent<Image>();
            var texture = background.sprite.texture;
            Assert.AreEqual(1f, background.canvasRenderer.GetInheritedAlpha() * background.color.a);
            Assert.AreEqual(1f, texture.GetPixel(texture.width / 2, texture.height / 2).a);
        }

        [UnityTest]
        public IEnumerator TouchingElsewhere_ClosesTheOpenLog()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            yield return Click("LOG");
            var log = Object.FindFirstObjectByType<MoveLogView>();
            Assert.IsTrue(log.IsOpen);
            Set(_mouse.position, new Vector2(8f, 8f));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsFalse(log.IsOpen);
        }

        [UnityTest]
        public IEnumerator ADragReleasedElsewhere_KeepsTheLogOpen()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            yield return Click("LOG");
            var log = Object.FindFirstObjectByType<MoveLogView>();
            Assert.IsTrue(log.IsOpen);
            var viewport = log.GetComponentInChildren<ScrollRect>().viewport;
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, viewport.TransformPoint(viewport.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Set(_mouse.position, new Vector2(8f, 8f));
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsTrue(log.IsOpen, "Dropping a dragged card is not a touch elsewhere.");
        }

        [UnityTest]
        public IEnumerator ARebuiltHistory_StaysInsideTheWindow()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            log.Show(new[] { "Another viewer's first entry.", "Another viewer's last entry." });
            Assert.IsFalse(Shows("Another viewer's last entry."));
            yield return Click("LOG");
            Assert.IsTrue(Shows("Another viewer's last entry."));
            log.Show(new[] { "Another viewer's first entry.", "Another viewer's last entry.", "A new entry." });
            Assert.IsTrue(Shows("A new entry."));
        }

        [UnityTest]
        public IEnumerator Escape_ClosesTheWindow_WithoutPausingTheGame()
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            yield return Click("LOG");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Press(keyboard.escapeKey);
            yield return null;
            Release(keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(Object.FindFirstObjectByType<MoveLogView>().IsOpen);
            Assert.IsFalse(Shows("RESUME"), "Esc dismisses the log before opening Pause.");
        }

        [UnityTest]
        public IEnumerator OpenLog_IsCentredInTheSafeArea_AndBelowDecisionOverlaysAfterResize()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            yield return Click("LOG");
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            AssertWindowCentred();
            layout.Simulate(DevicePlatform.Web, 500f, new Vector2Int(720, 1280), new Rect(24, 60, 672, 1160));
            var log = Object.FindFirstObjectByType<MoveLogView>();
            var window = (RectTransform)log.GetComponentInChildren<ScrollRect>().transform.parent;
            for (var waited = 0f; waited < 2f &&
                Vector2.Distance(BoxIn(layout.SafeArea, window).center, layout.SafeArea.rect.center) > 1f;
                waited += Time.unscaledDeltaTime) yield return null;
            AssertWindowCentred();
            var corners = new Vector3[4];
            window.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var local = layout.SafeArea.InverseTransformPoint(corner);
                Assert.That(local.x, Is.InRange(layout.SafeArea.rect.xMin - 0.1f, layout.SafeArea.rect.xMax + 0.1f));
                Assert.That(local.y, Is.InRange(layout.SafeArea.rect.yMin - 0.1f, layout.SafeArea.rect.yMax + 0.1f));
            }
            Assert.Greater(Object.FindFirstObjectByType<ScreenRenderer>().OverlayArea.GetSiblingIndex(), log.transform.GetSiblingIndex(),
                "A decision remains above the expanded Move Log.");
        }

        [UnityTest]
        public IEnumerator LandscapePill_SitsAboveTheVaultIcon_WithAtLeastTwelvePixelsBetween()
        {
            yield return PillClearsVaultIcon(portrait: false);
        }

        [UnityTest]
        public IEnumerator PortraitPill_SitsAboveTheVaultIcon_WithAtLeastTwelvePixelsBetween()
        {
            yield return PillClearsVaultIcon(portrait: true);
        }

        private IEnumerator PillClearsVaultIcon(bool portrait)
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, height);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();

            var pill = (RectTransform)Object.FindFirstObjectByType<MoveLogView>().GetComponentInChildren<Button>().transform;
            var crystal = (RectTransform)Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.name == VaultBubble.CrystalName).transform;
            var pillBox = BoxIn(canvas.transform, pill);
            var crystalBox = BoxIn(canvas.transform, crystal);
            Assert.GreaterOrEqual(pillBox.yMin - crystalBox.yMax, 12f,
                "The Move Log pill sits above the Vault crystal with a clear gap.");
        }

        private static void AssertWindowCentred()
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            var window = (RectTransform)log.GetComponentInChildren<ScrollRect>().transform.parent;
            var box = BoxIn(layout.SafeArea, window);
            Assert.AreEqual(layout.SafeArea.rect.center.x, box.center.x, 1f, "The window is horizontally centred.");
            Assert.AreEqual(layout.SafeArea.rect.center.y, box.center.y, 1f, "The window is vertically centred.");
        }

        private static Rect BoxIn(Transform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var low = space.InverseTransformPoint(corners[0]);
            var high = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        [UnityTest]
        public IEnumerator WhileEventsPlay_TheHeaderNamesTheSpeedUpKey_ThenClears()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);

            Assert.IsTrue(Object.FindFirstObjectByType<EventPlayer>().IsPlaying, "The deal plays as the game opens.");
            StringAssert.EndsWith(": FASTER", Hint().text);

            yield return WaitForEventsToPlay();
            Assert.AreEqual("", Hint().text);
        }

        [UnityTest]
        public IEnumerator TheBubble_StartsClosed_OpensTheFullLog_AndClosesOnAnotherTouch()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();

            var log = Object.FindFirstObjectByType<MoveLogView>();
            Assert.IsFalse(log.IsOpen);
            yield return Click("LOG");
            Assert.IsTrue(log.IsOpen);
            Assert.IsFalse(Shows("SEE ALL"));
            var scroll = log.GetComponentInChildren<ScrollRect>();
            Assert.IsNotNull(scroll, "The table Move Log scrolls through its full history.");
            for (var i = 0; i < 20; i++) log.Add($"Later move {i}");
            scroll.verticalNormalizedPosition = 1f;
            yield return null;
            Assert.AreEqual("Player 1 was dealt 5 cards.", scroll.content.GetComponentsInChildren<TMP_Text>().First().text);
            Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
            yield return Click("LOG");
            Assert.IsFalse(log.IsOpen);
        }

        [UnityTest]
        public IEnumerator NewEntries_FollowAtTheBottom_AndPreserveTheViewWhenScrolledBack()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            yield return Click("LOG");
            var scroll = log.GetComponentInChildren<ScrollRect>();
            var entries = Enumerable.Range(1, 20).Select(i => i % 2 == 0
                ? $"Move {i}: Vex charged Player 1 a Regional Tax Levy for the Draco and Andromeda Star Systems."
                : $"Move {i}").ToList();
            log.Show(entries);
            yield return null;
            Assert.AreEqual(0f, scroll.verticalNormalizedPosition, 0.001f);

            log.Add("Move 21");
            yield return null;
            Assert.AreEqual(0f, scroll.verticalNormalizedPosition, 0.001f);
            scroll.verticalNormalizedPosition = 0.6f;
            yield return null;
            var position = scroll.content.anchoredPosition.y;
            log.Add("Move 22");
            yield return null;
            Assert.AreEqual(position, scroll.content.anchoredPosition.y, 0.1f);

            entries.AddRange(new[] { "Move 21", "Move 22", "Move 23" });
            log.Show(entries);
            yield return null;
            Assert.AreEqual(position, scroll.content.anchoredPosition.y, 0.1f, "A screen refresh preserves the entry being read.");
            scroll.verticalNormalizedPosition = 0f;
            yield return null;
            entries.Add("Move 24");
            log.Show(entries);
            yield return null;
            Assert.AreEqual(0f, scroll.verticalNormalizedPosition, 0.001f, "Returning to the bottom restores following.");
        }

        [UnityTest]
        public IEnumerator MouseWheelAndPointerDrag_ScrollTheTableMoveLog()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            var log = Object.FindFirstObjectByType<MoveLogView>();
            yield return Click("LOG");
            var scroll = log.GetComponentInChildren<ScrollRect>();
            log.Show(Enumerable.Range(1, 20).Select(i => $"Move {i}").ToArray());
            yield return null;
            var centre = RectTransformUtility.WorldToScreenPoint(null, scroll.viewport.TransformPoint(scroll.viewport.rect.center));
            Set(_mouse.position, centre);
            yield return null;
            Set(_mouse.scroll, new Vector2(0f, 120f));
            yield return null;
            Set(_mouse.scroll, Vector2.zero);
            yield return null;
            Assert.Greater(scroll.verticalNormalizedPosition, 0f, "The mouse wheel scrolls back.");

            scroll.verticalNormalizedPosition = 0f;
            Press(_mouse.leftButton);
            yield return null;
            Set(_mouse.position, centre - new Vector2(0f, 20f));
            yield return null;
            Set(_mouse.position, centre - new Vector2(0f, 40f));
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.Greater(scroll.verticalNormalizedPosition, 0f, "Pointer dragging uses the same ScrollRect path as touch.");
        }

        [UnityTest]
        public IEnumerator HotSeat_ClearsThePreviousViewersLog_UntilHandoffIsConfirmed()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return Open(GameLaunch.GameScene);
            yield return Click("I'M PLAYER 1");
            yield return WaitForEventsToPlay();
            yield return Click("END TURN");
            var log = Object.FindFirstObjectByType<MoveLogView>();
            Assert.IsEmpty(log.GetComponentInChildren<ScrollRect>(true).content.GetComponentsInChildren<TMP_Text>(true));
            yield return Click("I'M PLAYER 2");
            yield return WaitForEventsToPlay();
            var lines = log.GetComponentInChildren<ScrollRect>(true).content.GetComponentsInChildren<TMP_Text>(true);
            Assert.AreEqual("Player 1 was dealt 5 cards.", lines.First().text);
            Assert.AreEqual("Player 2 drew 2 cards.", lines.Last().text);
        }

        private IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
        }

        private static IEnumerator WaitForEventsToPlay()
        {
            var player = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; player.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(player.IsPlaying, "The opening events finish playing.");
            yield return null;
        }

        /// <summary>The Move Log header's playback hint.</summary>
        private static TMP_Text Hint() =>
            Object.FindFirstObjectByType<MoveLogView>().GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Hint");

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private IEnumerator Click(string label)
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.LabelText() == label);
            yield return Click((RectTransform)button.transform);
        }

        private IEnumerator Click(RectTransform target) => Click(target, target.rect.center);

        private IEnumerator Click(RectTransform target, Vector2 local)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(local)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
