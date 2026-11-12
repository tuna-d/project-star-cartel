using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The "Hold SPACE to speed up" hint: a pill at the foot of the screen during AI turns, and nowhere else.</summary>
    public class SpeedUpHintScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;

        [TearDown]
        public void Clean() => GameLaunch.Setup = null;

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        private static HotSeatSession HumanVersusAI()
        {
            var session = HotSeatSession.Start(2, 7UL, new[] { "Ada", "Vex" }, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer },
                difficulties: new[] { Difficulty.Easy, Difficulty.Easy });
            session.PlaybackFinished();
            return session;
        }

        private IEnumerator Show(HotSeatSession session)
        {
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the screen to be drawn");
        }

        private Transform Hint() => _renderer.GetComponentsInChildren<Transform>()
            .FirstOrDefault(t => t.name == ScreenRenderer.SpeedUpHintName);

        [UnityTest]
        public IEnumerator OnTheHumansTurn_NoHintShows()
        {
            yield return Open();

            yield return Show(HumanVersusAI());

            Assert.IsNull(Hint());
        }

        [UnityTest]
        public IEnumerator DuringAnAITurn_ThePillNamesTheKey_AboveTheHand()
        {
            yield return Open();
            var session = HumanVersusAI();
            session.EndTurn();
            session.PlaybackFinished();
            _renderer.SpeedUpHintText = SpeedUpHint.Text("Space", touch: false);

            yield return Show(session);

            var hint = Hint();
            Assert.IsNotNull(hint, "an AI Player is on the move");
            Assert.AreEqual("Hold SPACE to speed up", hint.GetComponentInChildren<TMP_Text>().text);
            var canvas = (RectTransform)hint.GetComponentInParent<Canvas>().transform;
            var corners = new Vector3[4];
            ((RectTransform)hint).GetWorldCorners(corners);
            var bottom = canvas.InverseTransformPoint(corners[0]).y - canvas.rect.yMin;
            var centre = canvas.InverseTransformPoint((corners[0] + corners[2]) / 2f).x - canvas.rect.center.x;
            var handCorners = new Vector3[4];
            _renderer.HandOf(_renderer.Viewer).GetWorldCorners(handCorners);
            var handTop = canvas.InverseTransformPoint(handCorners[1]).y - canvas.rect.yMin;
            Assert.GreaterOrEqual(bottom, handTop, "clear of the hand cards, not over their lower edge");
            Assert.Less(bottom, canvas.rect.height * 0.5f, "in the lower half of the screen");
            Assert.Less(Mathf.Abs(centre), 2f, "centred");
        }

        [UnityTest]
        public IEnumerator AGrownHandCard_DrawsOverTheHint_AlsoAfterAHandRedraw()
        {
            yield return Open();
            var session = HumanVersusAI();
            session.EndTurn();
            session.PlaybackFinished();
            yield return Show(session);
            Canvas.ForceUpdateCanvases();
            var hand = _renderer.HandOf(_renderer.Viewer);
            var card = hand.GetComponentsInChildren<CardJuice>().First();
            var face = card.GetComponent<UnityEngine.UI.Image>();
            var hint = Hint().GetComponent<UnityEngine.UI.Image>();
            Assert.Greater(hint.depth, face.depth, "the hint draws over a resting hand card");

            card.Resume(new CardJuice.PointerState(false, 1f, CardJuice.EnlargeDwell, 1f));
            yield return PlayModeWait.Until(() => face.depth > hint.depth, "the grown card to draw over the hint");
            Assert.Greater(face.depth, hint.depth, "the grown card draws over the hint");

            _renderer.RedrawHand(session.Screen);
            yield return PlayModeWait.Until(() => hand.GetComponentsInChildren<CardJuice>().Any(c => c.Enlarged == 1f), "the grown card to resume");
            Canvas.ForceUpdateCanvases();
            card = hand.GetComponentsInChildren<CardJuice>().Single(c => c.Enlarged == 1f);
            yield return PlayModeWait.Until(() => card.GetComponent<UnityEngine.UI.Image>().depth > Hint().GetComponent<UnityEngine.UI.Image>().depth, "the resumed card to draw over the hint");
            Assert.Greater(card.GetComponent<UnityEngine.UI.Image>().depth, Hint().GetComponent<UnityEngine.UI.Image>().depth,
                "redrawing the hand keeps the grown card over the hint");
            Assert.AreEqual(1, _renderer.GetComponentsInChildren<Transform>().Count(t => t.name == ScreenRenderer.SpeedUpHintName));
        }

        [UnityTest]
        public IEnumerator OnATouchScreen_ThePillNamesNoKey()
        {
            yield return Open();
            var session = HumanVersusAI();
            session.EndTurn();
            _renderer.SpeedUpHintText = SpeedUpHint.Text("Space", touch: true);

            yield return Show(session);

            Assert.AreEqual("Hold to speed up", Hint().GetComponentInChildren<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator WhenTheTurnComesBackToTheHuman_ThePillGoes()
        {
            yield return Open();
            var session = HumanVersusAI();
            session.EndTurn();
            yield return Show(session);
            Assert.IsNotNull(Hint());

            for (var step = 0; step < 80 && session.Screen.WaitingOnAI != null; step++)
            {
                if (session.Screen.AIStepDue) session.StepAI();
                else session.PlaybackFinished();
            }
            yield return Show(session);

            Assert.IsNull(Hint());
        }
    }
}
