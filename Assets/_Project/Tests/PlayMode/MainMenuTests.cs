using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace StarCartel.Tests
{
    /// <summary>The MainMenu scene as a player uses it, with a simulated mouse.</summary>
    public class MainMenuTests : PlayModeInputFixture
    {
        private GameSetup _lastSetup;
        private string _playerName;

        [UnityTest]
        public IEnumerator NewMissionLabelsHaveRoomAtEveryTextSize([Values] TextSize size, [Values(false, true)] bool portrait)
        {
            var settings = GameLaunch.Settings;
            var previousSize = settings.TextSize;
            var previousMotion = settings.ReduceMotion;
            try
            {
                settings.ReduceMotion = true;
                settings.TextSize = size;
                GameLaunch.ApplyTextSettings();
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return PlayModeWait.Until(() => GameObject.Find("Seat 1") != null, "New Mission to draw");

                var menu = Object.FindFirstObjectByType<MainMenuScreen>();
                menu.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var root = (RectTransform)menu.transform;
                root.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
                root.localScale = Vector3.one;
                menu.Rebuild();
                GameObject.Find("Crew seat 5").GetComponent<Button>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();

                AssertGap("Mission tab", "CREW SIZE");
                AssertGap("CREW SIZE", "Player count");
                AssertGap("Crew size 2", "CREW");
                if (portrait) AssertGap("You label", "CREW");
                AssertGap("CREW", "Seat 1");
                AssertGap("Seat 5", "TURN CLOCK");
                Assert.Greater(Bottom(GameObject.Find("TURN CLOCK").transform), Top(ButtonLabelled("OFF").transform));
                Assert.Greater(Bottom(ButtonLabelled("OFF").transform), Top(ButtonLabelled("LAUNCH").transform));
                foreach (var name in new[] { "CREW SIZE", "CREW", "TURN CLOCK", "Player count" })
                {
                    var label = GameObject.Find(name).GetComponent<TMP_Text>();
                    label.ForceMeshUpdate();
                    Assert.IsFalse(label.isTextTruncated, name);
                    var normalSize = name == "Player count" ? 63.8f : Tokens.Type.Label;
                    Assert.AreEqual(Tokens.Type.Scaled(normalSize), label.fontSize, 0.01f, name + " keeps its selected Text Size.");
                }
            }
            finally
            {
                settings.ReduceMotion = previousMotion;
                settings.TextSize = previousSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        private static void AssertGap(string above, string below) =>
            Assert.Greater(Bottom(GameObject.Find(above).transform), Top(GameObject.Find(below).transform), $"{above} clears {below}.");

        private static float Bottom(Transform item) => item.TransformPoint(((RectTransform)item).rect.min).y;
        private static float Top(Transform item) => item.TransformPoint(((RectTransform)item).rect.max).y;

        [UnityTest]
        public IEnumerator SettingsSliderFillsStartAtTheTrackEdge([Values(0, 47)] int percent)
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Version") != null, "the main menu to draw");
            ButtonLabelled("SETTINGS").onClick.Invoke();
            var sliders = Object.FindObjectsByType<Slider>(FindObjectsSortMode.None);
            Assert.AreEqual(2, sliders.Length, "Music and Sound volume.");
            foreach (var slider in sliders)
            {
                slider.SetValueWithoutNotify(percent);
                Canvas.ForceUpdateCanvases();
                var track = (RectTransform)slider.transform.Find("Track");
                var fill = slider.fillRect;
                var left = track.InverseTransformPoint(fill.TransformPoint(fill.rect.min)).x;
                Assert.AreEqual(track.rect.xMin, left, 0.01f);
                Assert.AreEqual(track.rect.width * percent / 100f, fill.rect.width, 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator AReturningCrewKeepsDistinctNamesWhenSeatsChangeKindAndCrewSizeChanges()
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Vex" });
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Seat 2") != null, "the returning crew");

            var kind = GameObject.Find("Seat 2").transform.Find("Kind").GetComponent<Button>();
            kind.onClick.Invoke();
            GameObject.Find("Crew seat 5").GetComponent<Button>().onClick.Invoke();
            yield return PlayModeWait.Until(() => GameObject.Find("Seat 5") != null, "the five-seat crew");
            AssertDistinctCrewNames();

            kind.onClick.Invoke();
            AssertDistinctCrewNames();
        }

        private static void AssertDistinctCrewNames()
        {
            var names = Enumerable.Range(1, 5)
                .Select(seat => GameObject.Find($"Seat {seat}").GetComponentInChildren<TMP_InputField>())
                .Select(field => string.IsNullOrWhiteSpace(field.text) ? ((TMP_Text)field.placeholder).text : field.text)
                .ToArray();
            Assert.That(names[1], Is.EqualTo("Vex"));
            Assert.That(names, Is.Unique);
        }

        [UnityTest]
        public IEnumerator WindowedResolutionShowsTheActualSizeWhenTheSavedSizeDiffers()
        {
            var settings = GameLaunch.Settings;
            var previousMode = settings.DisplayMode;
            var previousResolution = settings.Resolution;
            var previousPlatform = GameLaunch.Capabilities;
            try
            {
                GameLaunch.Capabilities = PlatformCapabilities.Windows;
                settings.DisplayMode = DisplayMode.Windowed;
                settings.Resolution = new DisplayResolution(Screen.width / 2, Screen.height / 2);
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return PlayModeWait.Until(() => GameObject.Find("Version") != null, "the main menu to draw");
                Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.LabelText() == "SETTINGS").onClick.Invoke();
                var resolution = GameObject.Find("Resolution").GetComponent<TMP_Text>();

                Assert.AreNotEqual(settings.Resolution.ToString(), resolution.text);
                Assert.AreEqual(new DisplayResolution(Screen.width, Screen.height).ToString(), resolution.text);
            }
            finally
            {
                settings.DisplayMode = previousMode;
                settings.Resolution = previousResolution;
                GameLaunch.Capabilities = previousPlatform;
            }
        }

        [UnityTest]
        public IEnumerator VersionAndSubtitleFitAtEveryTextSize([Values] TextSize size, [Values(false, true)] bool portrait)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = size;
                GameLaunch.ApplyTextSettings();
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return PlayModeWait.Until(() => GameObject.Find("Version") != null, "the main menu to draw");
                var menu = Object.FindFirstObjectByType<MainMenuScreen>();
                menu.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var root = (RectTransform)menu.transform;
                root.sizeDelta = portrait ? new Vector2(551f, 900f) : new Vector2(1920f, 1080f);
                root.localScale = Vector3.one;
                menu.Rebuild();
                Canvas.ForceUpdateCanvases();

                foreach (var name in new[] { "Version", "Tagline" })
                {
                    var label = GameObject.Find(name).GetComponent<TMP_Text>();
                    label.ForceMeshUpdate();
                    Assert.IsFalse(label.isTextTruncated, $"{name} at {size} (portrait {portrait}).");
                    Assert.AreEqual(label.text.Length, label.textInfo.characterCount, $"{name} is drawn in full.");
                    Assert.AreEqual(label.text[label.text.Length - 1],
                        label.textInfo.characterInfo[label.textInfo.characterCount - 1].character, $"{name} ends with its last character.");
                }
                var subtitle = GameObject.Find("Tagline").GetComponent<TMP_Text>();
                var expectedLines = portrait && size == TextSize.Percent130 ? 2 : 1;
                Assert.AreEqual(expectedLines, subtitle.textInfo.lineCount, $"The subtitle at {size} (portrait {portrait}).");
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator SeatKind_KeepsItsRectangleWhenSwitching([Values(false, true)] bool portrait,
            [Values(2, 3, 5)] int players)
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Seat 2") != null, "the crew cards");
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            menu.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)menu.transform;
            root.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
            root.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            GameObject.Find("Crew seat " + players).GetComponent<Button>().onClick.Invoke();
            yield return PlayModeWait.Until(() => GameObject.Find("Seat " + players).GetComponent<CanvasGroup>().alpha >= 1f,
                "the crew cards to finish entering");
            var seat = (RectTransform)GameObject.Find("Seat 2").transform;
            var kind = (RectTransform)seat.Find("Kind");
            var before = new Vector3[4];
            kind.GetWorldCorners(before);
            foreach (var label in new[] { "HUMAN", "AI" })
            {
                var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                UnityEngine.EventSystems.ExecuteEvents.Execute(kind.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                UnityEngine.EventSystems.ExecuteEvents.Execute(kind.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                var pressed = Time.unscaledTime + Tokens.Motion.PressDuration;
                yield return PlayModeWait.Until(() => Time.unscaledTime >= pressed, "the press to finish");
                UnityEngine.EventSystems.ExecuteEvents.Execute(kind.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                UnityEngine.EventSystems.ExecuteEvents.Execute(kind.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                UnityEngine.EventSystems.ExecuteEvents.Execute(kind.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
                var end = Time.unscaledTime + Tokens.Motion.ReleaseDuration + 0.1f;
                yield return PlayModeWait.Until(() => Time.unscaledTime >= end, "the button release to finish");
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(label, kind.GetComponentInChildren<TMP_Text>().text);
                Assert.AreEqual(label == "AI", seat.Find("Difficulty").gameObject.activeSelf);
                var after = new Vector3[4];
                kind.GetWorldCorners(after);
                for (var i = 0; i < 4; i++)
                {
                    Assert.Less(Vector3.Distance(before[i], after[i]), 0.1f, "Switching preserves every toggle corner.");
                    Assert.IsTrue(seat.rect.Contains(seat.InverseTransformPoint(after[i])), "The toggle stays inside its crew card.");
                }
            }
        }

        [UnityTest]
        public IEnumerator Header_ClearsMissionTab_AndShowsReleaseVersion([Values(false, true)] bool portrait)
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
            root.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
            root.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return PlayModeWait.Until(() => GameObject.Find("Tagline") != null && GameObject.Find("Mission tab") != null
                && GameObject.Find("Version") != null, "the rebuilt menu to show its tagline, mission tab and version");
            Canvas.ForceUpdateCanvases();
            var tagline = new Vector3[4];
            var tab = new Vector3[4];
            ((RectTransform)GameObject.Find("Tagline").transform).GetWorldCorners(tagline);
            ((RectTransform)GameObject.Find("Mission tab").transform).GetWorldCorners(tab);
            Assert.GreaterOrEqual(tagline[0].y - tab[1].y, 16f, "The tagline clears the mission tab.");
            var online = new Vector3[4];
            var panel = new Vector3[4];
            ((RectTransform)GameObject.Find("Online tab").transform).GetWorldCorners(online);
            ((RectTransform)GameObject.Find("Players").transform).GetWorldCorners(panel);
            // The tab rectangles overlap by the shared slant, rather than leaving a gap.
            Assert.AreEqual(tab[2].x - 26f, online[0].x, 0.1f);
            foreach (var top in new[] { false, true })
            {
                var missionGraphic = GameObject.Find("Mission tab").GetComponent<Graphic>();
                var onlineGraphic = GameObject.Find("Online tab").GetComponent<Graphic>();
                var missionEdge = Edge(missionGraphic, top, Tokens.Colors.Accent, false);
                var seamStart = Edge(onlineGraphic, top, Tokens.Colors.Background, true);
                var seamEnd = Edge(onlineGraphic, top, Tokens.Colors.Background, false);
                var onlineStart = Edge(onlineGraphic, top, Tokens.Colors.Slate, true);
                Assert.AreEqual(missionEdge, seamStart, 0.1f, "The shared slant has no gap.");
                Assert.AreEqual(4f, seamEnd - seamStart, 0.1f, "A background-coloured seam separates the tabs.");
                Assert.AreEqual(seamEnd, onlineStart, 0.1f);
            }
            Assert.LessOrEqual(online[2].x, panel[2].x);
            Assert.AreEqual(tab[1].y, online[1].y, 0.1f);

            Assert.AreEqual("v0.7.9.2", GameObject.Find("Version").GetComponent<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator TabLabelsClearTheirEdgesAtEveryTextSize([Values] TextSize size, [Values(false, true)] bool portrait)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = size;
                GameLaunch.ApplyTextSettings();
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return PlayModeWait.Until(() => GameObject.Find("Mission tab") != null, "the main menu tabs");
                var menu = Object.FindFirstObjectByType<MainMenuScreen>();
                menu.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var root = (RectTransform)menu.transform;
                root.sizeDelta = portrait ? new Vector2(551f, 900f) : new Vector2(1920f, 1080f);
                root.localScale = Vector3.one;
                menu.Rebuild();
                Canvas.ForceUpdateCanvases();

                AssertTabLabelPadding("NEW MISSION", "Mission tab", Tokens.Colors.Accent);
                AssertTabLabelPadding("ONLINE", "Online tab", Tokens.Colors.Slate);
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        private static void AssertTabLabelPadding(string text, string tabName, Color32 colour)
        {
            var tab = GameObject.Find(tabName).GetComponent<Graphic>();
            var corners = new Vector3[4];
            tab.rectTransform.GetWorldCorners(corners);
            var bottomLeft = Edge(tab, false, colour, true);
            var topLeft = Edge(tab, true, colour, true);
            var bottomRight = Edge(tab, false, colour, false);
            var topRight = Edge(tab, true, colour, false);
            var label = GameObject.Find(text).GetComponent<TMP_Text>();
            label.ForceMeshUpdate();
            Assert.AreEqual(text, label.GetParsedText());
            Assert.AreEqual(1, label.textInfo.lineCount, text);
            Assert.IsFalse(label.isTextTruncated, text);
            foreach (var glyph in label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(g => g.isVisible))
            {
                foreach (var vertex in new[] { glyph.bottomLeft, glyph.topLeft, glyph.topRight, glyph.bottomRight })
                {
                    var point = label.transform.TransformPoint(vertex);
                    var height = Mathf.InverseLerp(corners[0].y, corners[1].y, point.y);
                    var left = Mathf.Lerp(bottomLeft, topLeft, height);
                    var right = Mathf.Lerp(bottomRight, topRight, height);
                    Assert.GreaterOrEqual(point.x - left, 24f, $"{text} clears its left edge.");
                    Assert.GreaterOrEqual(right - point.x, 24f, $"{text} clears its right edge.");
                }
            }
        }

        private static float Edge(Graphic graphic, bool top, Color32 colour, bool left)
        {
            var mesh = graphic.canvasRenderer.GetMesh();
            try
            {
                var vertices = mesh.vertices;
                var colours = mesh.colors32;
                var y = top ? graphic.rectTransform.rect.yMax : graphic.rectTransform.rect.yMin;
                var xs = vertices.Select((v, i) => new { v, i })
                    .Where(p => Mathf.Abs(p.v.y - y) < 0.01f && colours[p.i].Equals(colour))
                    .Select(p => graphic.transform.TransformPoint(p.v).x).ToArray();
                Assert.IsNotEmpty(xs, "The tab draws the expected colour at both ends of its slant.");
                return left ? xs.Min() : xs.Max();
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [UnityTest]
        public IEnumerator OnlineTab_AnswersWithoutChangingCrew([Values(false, true)] bool reduced)
        {
            var original = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = reduced;
            try
            {
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return PlayModeWait.Until(() => GameObject.Find("Mission tab") != null, "the menu");
                var online = GameObject.Find("Online tab");
                var lockObject = GameObject.Find("Online lock");
                Assert.IsNotNull(lockObject, "ONLINE uses the smooth padlock image.");
                var padlock = lockObject.GetComponent<Image>();
                Assert.AreEqual(Tokens.Colors.TextMuted, padlock.color);
                Assert.AreEqual(new Vector2(18f, 18f), padlock.rectTransform.sizeDelta, "The square padlock is drawn undistorted.");
                Assert.AreEqual(0f, padlock.sprite.texture.GetPixelBilinear(0.5f, 0.35f).a, 0.01f,
                    "The keyhole shows the surface behind it.");
                Assert.IsNotNull(online, "ONLINE sits beside NEW MISSION.");
                var count = GameObject.Find("Player count").GetComponent<TMP_Text>().text;
                Assert.IsTrue(online.GetComponent<Button>().IsInteractable());
                var mouse = InputSystem.AddDevice<Mouse>();
                yield return Click(mouse, (RectTransform)online.transform);
                Assert.AreEqual("Online play is coming soon.", GameObject.Find("Online note").GetComponent<TMP_Text>().text);
                var home = ((RectTransform)GameObject.Find("Online lock").transform).anchoredPosition;
                var moved = false;
                var until = Time.unscaledTime + 0.4f;
                while (Time.unscaledTime < until)
                {
                    moved |= ((RectTransform)GameObject.Find("Online lock").transform).anchoredPosition != home;
                    yield return null;
                }
                Assert.AreEqual(!reduced, moved, "Only normal motion shakes the lock.");
                yield return PlayModeWait.Until(() => GameObject.Find("Online note") == null, "the note to dismiss", 3f);
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(online);
                UnityEngine.EventSystems.ExecuteEvents.Execute(online,
                    new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current),
                    UnityEngine.EventSystems.ExecuteEvents.submitHandler);
                Assert.IsNotNull(GameObject.Find("Online note"), "Navigation submit answers too.");
                Assert.AreEqual(count, GameObject.Find("Player count").GetComponent<TMP_Text>().text);
                Assert.IsNotNull(GameObject.Find("NEW MISSION"));
            }
            finally { GameLaunch.Settings.ReduceMotion = original; }
        }

        public override void Setup()
        {
            base.Setup();
            _lastSetup = GameLaunch.Setup;
            _playerName = GameLaunch.Settings.PlayerName;
            GameLaunch.Setup = null;
        }

        public override void TearDown()
        {
            GameLaunch.Setup = _lastSetup;
            if (GameLaunch.Settings.PlayerName != _playerName)
            {
                GameLaunch.Settings.PlayerName = _playerName;
                GameLaunch.SaveSettings();
            }
            var fade = Object.FindFirstObjectByType<ScreenFade>();
            if (fade != null) Object.DestroyImmediate(fade.gameObject);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator CrewDial_SegmentClicksSelectTheCrewAndSurviveRebuild()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Player count") != null,
                "the crew size dial to appear");
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            foreach (var count in new[] { 5, 2, 4, 3 })
            {
                var segment = GameObject.Find("Crew size " + count);
                Assert.IsNotNull(segment, "Every crew size has a selectable dial segment.");
                yield return Click(mouse, (RectTransform)segment.transform);
                yield return PlayModeWait.Until(() => Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                    .Count(field => field.transform.parent.name == "Name") == count, "the selected crew rows to settle");
                Assert.AreEqual(count.ToString(), GameObject.Find("Player count").GetComponent<TMP_Text>().text);
            }
            Object.FindFirstObjectByType<MainMenuScreen>().Rebuild();
            yield return PlayModeWait.Until(() => GameObject.Find("Crew size 3") != null, "the dial to rebuild");
            Assert.AreEqual("3", GameObject.Find("Player count").GetComponent<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator CrewStepper_LargerNumeralIsVisibleAtEverySize()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            foreach (var count in new[] { 2, 3, 4, 5 })
            {
                GameObject.Find("Crew seat " + count).GetComponent<Button>().onClick.Invoke();
                var number = GameObject.Find("Player count").GetComponent<TMP_Text>();
                number.ForceMeshUpdate();
                Assert.AreEqual(63.8f, number.fontSize, 0.01f, "The numeral follows the larger interface type scale.");
                Assert.IsFalse(number.isTextTruncated, "The crew size numeral fits its text area.");
                Assert.IsTrue(number.textInfo.characterInfo[0].isVisible, "The selected crew size is drawn.");
            }
        }

        [UnityTest]
        public IEnumerator CrewStepper_CardsSlideAndRapidChangesSettleAtTheChosenSize()
        {
            var reduceMotion = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = false;
            try
            {
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return null;
                yield return null;
                GameObject.Find("Crew seat 5").GetComponent<Button>().onClick.Invoke();
                var card = (RectTransform)GameObject.Find("Seat 5").transform;
                var enteringX = card.anchoredPosition.x;
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.Less(card.anchoredPosition.x, enteringX, "The new crew card slides into place.");
                GameObject.Find("Crew seat 2").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(card.gameObject.activeSelf, "A removed card remains visible while sliding out.");
                Assert.IsFalse(card.GetComponent<CanvasGroup>().blocksRaycasts);
                GameObject.Find("Crew seat 5").GetComponent<Button>().onClick.Invoke();
                GameObject.Find("Crew seat 3").GetComponent<Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.AreEqual("3", GameObject.Find("Player count").GetComponent<TMP_Text>().text);
                Assert.IsFalse(card.gameObject.activeSelf);
                Assert.AreEqual(3, Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                    .Count(field => field.transform.parent.name == "Name"));
            }
            finally
            {
                GameLaunch.Settings.ReduceMotion = reduceMotion;
            }
        }

        [UnityTest]
        public IEnumerator CrewStepper_SeatsClampAtTwoAndKeepInitialsInSync()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            Assert.AreEqual("+", GameObject.Find("Crew seat 5").GetComponentInChildren<TMP_Text>().text);
            foreach (var seat in new[] { 5, 3, 1 })
            {
                yield return Click(mouse, (RectTransform)GameObject.Find("Crew seat " + seat).transform);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.AreEqual(Mathf.Max(2, seat).ToString(), GameObject.Find("Player count").GetComponent<TMP_Text>().text);
            }
            Assert.AreEqual(2, Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                .Count(field => field.transform.parent.name == "Name"));
            GameObject.Find("Seat 1").GetComponentInChildren<TMP_InputField>().text = "Ada";
            Assert.AreEqual("A", GameObject.Find("Crew seat 1").GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual("YOU", GameObject.Find("You label").GetComponent<TMP_Text>().text);
            Assert.AreEqual("+", GameObject.Find("Crew seat 3").GetComponentInChildren<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator CrewAvatars_AreDials_InTheStripAndOnTheCards_AndAnEmptySeatKeepsItsDashedRing([Values(false, true)] bool portrait)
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
            root.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
            root.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return PlayModeWait.Until(() => GameObject.Find("Crew seat 5") != null, "the rebuilt crew strip");
            Canvas.ForceUpdateCanvases();

            // Two seats in play: a Dial in the strip and on each card, an empty seat is a dashed ring with a "+" and no Dial.
            var colours = new[] { new Color32(113, 216, 227, 255), new Color32(164, 139, 250, 255), new Color32(245, 190, 102, 255) };
            GameObject.Find("Seat 1").GetComponentInChildren<TMP_InputField>().text = "ada";
            for (var seat = 1; seat <= 2; seat++)
            {
                var dial = GameObject.Find("Crew seat " + seat).GetComponentInChildren<PlayerAvatar>();
                var card = GameObject.Find("Seat " + seat).transform.Find("Avatar").GetComponent<PlayerAvatar>();
                Assert.IsNotNull(dial, $"Crew seat {seat} is a Dial.");
                Assert.IsNotNull(card, $"Seat {seat}'s card has a Dial.");
                Assert.AreEqual((Color)colours[seat - 1], dial.Colour);
                Assert.AreEqual((Color)colours[seat - 1], card.Colour);
                Assert.AreEqual(dial.Initial, card.Initial, "The strip and the card show the same initial.");
                Assert.IsTrue(Enumerable.Range(0, PlayerAvatar.SegmentCount).All(dial.IsSegmentFull), "All three segments are full on New Mission.");
                Assert.GreaterOrEqual(dial.GetComponentInChildren<TMP_Text>().fontSize, 16f, "The initial is readable in the strip.");
            }
            Assert.AreEqual("A", GameObject.Find("Crew seat 1").GetComponentInChildren<TMP_Text>().text);
            var empty = GameObject.Find("Crew seat 3");
            Assert.IsNull(empty.GetComponentInChildren<PlayerAvatar>(), "An empty seat is not a Dial.");
            Assert.AreEqual("+", empty.GetComponentInChildren<TMP_Text>().text);
            Assert.IsNotNull(empty.GetComponentInChildren<CommandDeckGraphic>());

            // Five seats: the cards shrink to their smallest size, and the initial is still readable.
            GameObject.Find("Crew seat 5").GetComponent<Button>().onClick.Invoke();
            yield return PlayModeWait.Until(() =>
            {
                var fifth = GameObject.Find("Seat 5");
                return fifth != null && fifth.GetComponent<CanvasGroup>().alpha >= 1f;
            }, "the fifth crew card to finish sliding in");
            Canvas.ForceUpdateCanvases();
            Assert.IsNull(GameObject.Find("Crew seat 5").GetComponentInChildren<CommandDeckGraphic>(), "A filled seat no longer draws the dashed ring.");
            var compact = GameObject.Find("Seat 5").transform.Find("Avatar").GetComponent<PlayerAvatar>();
            Assert.AreEqual(48f, compact.rectTransform.rect.width, 0.01f);
            Assert.GreaterOrEqual(compact.GetComponentInChildren<TMP_Text>().fontSize, 16f, "The initial is readable on the smallest card.");
        }

        [UnityTest]
        public IEnumerator CrewStepper_ArrowsRespectLimitsAndUpdateTheCrew()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            Assert.IsFalse(GameObject.Find("Fewer players").GetComponent<Button>().interactable);
            for (var count = 3; count <= 5; count++)
            {
                yield return Click(mouse, (RectTransform)GameObject.Find("More players").transform);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.AreEqual(count.ToString(), GameObject.Find("Player count").GetComponent<TMP_Text>().text);
                Assert.AreEqual(count, Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                    .Count(field => field.transform.parent.name == "Name"));
            }
            Assert.IsFalse(GameObject.Find("More players").GetComponent<Button>().interactable);
            yield return Click(mouse, (RectTransform)GameObject.Find("More players").transform);
            Assert.AreEqual("5", GameObject.Find("Player count").GetComponent<TMP_Text>().text);
            for (var count = 4; count >= 2; count--)
            {
                yield return Click(mouse, (RectTransform)GameObject.Find("Fewer players").transform);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.AreEqual(count.ToString(), GameObject.Find("Player count").GetComponent<TMP_Text>().text);
                Assert.AreEqual(count, Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                    .Count(field => field.transform.parent.name == "Name"));
            }
            Assert.IsFalse(GameObject.Find("Fewer players").GetComponent<Button>().interactable);
        }

        [UnityTest]
        public IEnumerator EverySeatsNameField_CanBeClickedAndTypedInto()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;

            var fivePlayers = GameObject.Find("Crew seat 5").GetComponent<Button>();
            yield return Click(mouse, (RectTransform)fivePlayers.transform);
            yield return new WaitForSecondsRealtime(0.3f);

            var nameFields = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                .Where(field => field.transform.parent.name == "Name").ToArray();
            Assert.AreEqual(5, nameFields.Length, "Every seat of a five-player game, the Human Player's and the AI Players', has a name field.");
            foreach (var field in nameFields)
            {
                yield return Click(mouse, (RectTransform)field.transform);

                var seat = field.transform.parent.parent.name;
                Assert.IsTrue(field.isFocused, $"Clicking {seat}'s name field focuses it.");
                Assert.IsNotNull(field.GetComponentInChildren<TMP_SelectionCaret>(), $"{seat}'s name field shows a caret.");

                field.text = "";
                foreach (var character in "Ada") field.ProcessEvent(new Event { type = EventType.KeyDown, character = character });
                yield return null;
                Assert.AreEqual("Ada", field.text, $"Typing goes into {seat}'s name field.");
            }
        }

        [UnityTest]
        public IEnumerator MenuSubtitle_UsesTitilliumWebWithItsOriginalText()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var subtitle = GameObject.Find("Tagline").GetComponent<TMP_Text>();
            Assert.AreEqual("Collect three Complete Systems to rule the galaxy.", subtitle.text);
            Assert.AreEqual("TitilliumWeb-Regular SDF", subtitle.font.name);
        }

        [UnityTest]
        public IEnumerator TopButtons_StandClearOfTheTitle()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var titleCorners = new Vector3[4];
            ((RectTransform)GameObject.Find("Title").transform).GetWorldCorners(titleCorners);
            var titleTop = titleCorners[1].y;
            var scale = GameObject.Find("Title").GetComponentInParent<Canvas>().rootCanvas.transform.lossyScale.y;
            foreach (var label in new[] { "CREDITS", "HOW TO PLAY", "SETTINGS" })
            {
                var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                    .First(b => b.LabelText() == label);
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Assert.Greater((corners[0].y - titleTop) / scale, 20f, $"{label} stands clear of the title's top edge.");
            }
        }

        [UnityTest]
        public IEnumerator StartGame_IsFullyOnScreen()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var start = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.LabelText() == "LAUNCH");
            var corners = new Vector3[4];
            ((RectTransform)start.transform).GetWorldCorners(corners);
            var canvas = start.GetComponentInParent<Canvas>().rootCanvas;
            var bounds = ((RectTransform)canvas.transform).rect;
            var scale = canvas.transform.lossyScale.y;
            Assert.GreaterOrEqual(corners[0].y, 0f, "START GAME's bottom edge is on screen.");
            Assert.LessOrEqual(corners[1].y, bounds.height * scale + 0.5f, "START GAME's top edge is on screen.");
        }

        [UnityTest]
        public IEnumerator CommandDeck_CrewChoicesAndClockSurviveRebuilding()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            Assert.IsNotNull(GameObject.Find("NEW MISSION"), "The setup is the Command deck.");
            foreach (var count in new[] { 5, 2, 4, 3, 5 })
            {
                yield return Click(mouse, (RectTransform)GameObject.Find("Crew seat " + count).transform);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.AreEqual(count, Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                    .Count(field => field.transform.parent.name == "Name"));
                Assert.AreEqual(count.ToString(), GameObject.Find("Player count").GetComponent<TMP_Text>().text);
            }
            var seat = GameObject.Find("Seat 1");
            var kind = seat.GetComponentsInChildren<Button>().First(b => b.name == "Kind");
            yield return Click(mouse, (RectTransform)kind.transform);
            Assert.AreEqual("AI", kind.GetComponentInChildren<TMP_Text>().text);
            var difficulty = seat.GetComponentsInChildren<Button>().First(b => b.name == "Difficulty");
            var before = difficulty.GetComponentInChildren<TMP_Text>().text;
            yield return Click(mouse, (RectTransform)difficulty.transform);
            var after = difficulty.GetComponentInChildren<TMP_Text>().text;
            Assert.AreNotEqual(before, after);
            yield return Click(mouse, (RectTransform)ButtonLabelled("90s").transform);
            Object.FindFirstObjectByType<MainMenuScreen>().Rebuild();
            yield return null;
            Assert.IsTrue(ButtonLabelled("90s").GetComponent<HoloButton>().Chosen);
            Assert.AreEqual(after, GameObject.Find("Seat 1").GetComponentsInChildren<Button>()
                .First(b => b.name == "Difficulty").GetComponentInChildren<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator Launch_UsesTheCrewNamesSeatKindsDifficultyAndClock()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return Click(mouse, (RectTransform)GameObject.Find("Crew seat 3").transform);
            yield return new WaitForSecondsRealtime(0.3f);
            var firstName = GameObject.Find("Seat 1").GetComponentInChildren<TMP_InputField>();
            firstName.text = "Ada";
            var thirdKind = GameObject.Find("Seat 3").GetComponentsInChildren<Button>().First(b => b.name == "Kind");
            yield return Click(mouse, (RectTransform)thirdKind.transform);
            var difficulty = GameObject.Find("Seat 2").GetComponentsInChildren<Button>().First(b => b.name == "Difficulty");
            yield return Click(mouse, (RectTransform)difficulty.transform);
            var chosenDifficulty = difficulty.GetComponentInChildren<TMP_Text>().text;
            yield return Click(mouse, (RectTransform)ButtonLabelled("90s").transform);
            yield return Click(mouse, (RectTransform)ButtonLabelled("LAUNCH").transform);
            var until = Time.realtimeSinceStartup + 5f;
            while ((SceneManager.GetActiveScene().name != GameLaunch.GameScene || ScreenFade.IsFading)
                && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(GameLaunch.GameScene, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameLaunch.Setup);
            Assert.AreEqual(3, GameLaunch.Setup.PlayerCount);
            Assert.AreEqual("Ada", GameLaunch.Setup.PlayerNames[0]);
            Assert.AreEqual(SeatKind.HumanPlayer, GameLaunch.Setup.Seats[2]);
            Assert.AreEqual(chosenDifficulty, GameLaunch.Setup.Difficulties[1].ToString().ToUpperInvariant());
            Assert.AreEqual(90, GameLaunch.Setup.TurnTimer);
        }

        [UnityTest]
        public IEnumerator DeveloperSettings_ShowTheirWholeToggleLabels_InLandscapeAndPortrait([Values(false, true)] bool portrait)
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var developer = GameObject.Find("Developer settings");
            if (developer == null) Assert.Ignore("A release build has no developer settings.");
            if (portrait)
            {
                var canvas = Object.FindFirstObjectByType<MainMenuScreen>().GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var root = (RectTransform)canvas.transform;
                root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = new Vector2(720f, 1280f);
                root.localScale = Vector3.one;
                root.position = Vector3.zero;
                Canvas.ForceUpdateCanvases();
                Object.FindFirstObjectByType<MainMenuScreen>().Rebuild();
                yield return null;
                developer = GameObject.Find("Developer settings");
            }

            foreach (var label in new[] { "Fixed seed", "Auto-play (A in game)", "Open hands (no Handoff Screen)", "AI reasoning (Console)",
                "AI Players only (Spectator View, every hand open)" })
            {
                var text = developer.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Label" && t.text == label);
                text.ForceMeshUpdate();
                Assert.IsFalse(text.isTextTruncated, $"'{label}' is complete (portrait {portrait}).");
                Assert.LessOrEqual(text.GetPreferredValues(label).x, text.rectTransform.rect.width + 0.5f, $"'{label}' has room (portrait {portrait}).");
            }
        }

        [UnityTest]
        public IEnumerator CommandDeck_FiveCrewCardsAndControlsFitPortrait()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var canvas = Object.FindFirstObjectByType<MainMenuScreen>().GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)canvas.transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(720f, 1280f);
            root.localScale = Vector3.one;
            root.position = Vector3.zero;
            Canvas.ForceUpdateCanvases();
            Object.FindFirstObjectByType<MainMenuScreen>().Rebuild();
            yield return null;
            GameObject.Find("Crew seat 5").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.3f);
            Canvas.ForceUpdateCanvases();
            var panel = (RectTransform)GameObject.Find("Players").transform;
            var developer = GameObject.Find("Developer settings");
            if (developer != null)
                Assert.GreaterOrEqual(-((RectTransform)developer.transform).anchoredPosition.y,
                    -panel.anchoredPosition.y + panel.rect.height, "Developer settings stay below the taller portrait Command deck.");
            Assert.AreEqual(60f, ((RectTransform)GameObject.Find("More players").transform).rect.width);
            var number = (RectTransform)GameObject.Find("Player count").transform;
            var seats = (RectTransform)GameObject.Find("Crew seats").transform;
            Assert.Less(seats.position.y, number.position.y, "Phone seats sit under the numeral.");
            foreach (var control in panel.GetComponentsInChildren<Selectable>())
            {
                var corners = new Vector3[4];
                ((RectTransform)control.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    Assert.IsTrue(root.rect.Contains(root.InverseTransformPoint(corner)), control.name + " stays on screen.");
                    var local = panel.InverseTransformPoint(corner);
                    Assert.That(local.x, Is.InRange(panel.rect.xMin - 0.01f, panel.rect.xMax + 0.01f), control.name);
                    Assert.That(local.y, Is.InRange(panel.rect.yMin - 0.01f, panel.rect.yMax + 0.01f),
                        control.name + " stays in the Command deck, including its header edge.");
                }
            }
            var lastCard = (RectTransform)GameObject.Find("Seat 5").transform;
            var clock = (RectTransform)GameObject.Find("Turn Clock").transform;
            var launch = (RectTransform)ButtonLabelled("LAUNCH").transform;
            Assert.Greater(-clock.anchoredPosition.y, -lastCard.anchoredPosition.y + lastCard.rect.height);
            Assert.Greater(-launch.anchoredPosition.y, -clock.anchoredPosition.y + clock.rect.height);
        }

        [UnityTest]
        public IEnumerator CrewNames_AreReadableForEveryCrewSize()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            foreach (var count in new[] { 2, 3, 4, 5 })
            {
                GameObject.Find("Crew seat " + count).GetComponent<Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);
                foreach (var field in Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                    .Where(f => f.transform.parent.name == "Name"))
                {
                    var hint = (TMP_Text)field.placeholder;
                    hint.ForceMeshUpdate();
                    Assert.IsFalse(hint.isTextTruncated, $"{count} crew: {hint.text} is readable before typing.");
                    field.text = "Ada";
                    yield return null;
                    field.textComponent.ForceMeshUpdate();
                    Assert.IsFalse(field.textComponent.isTextTruncated, $"{count} crew: the typed name is readable.");
                    field.text = "";
                }
            }
        }

        private static Button ButtonLabelled(string label) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b => b.LabelText() == label);

        private IEnumerator Click(Mouse mouse, RectTransform target)
        {
            Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
