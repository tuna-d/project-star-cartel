using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The motion cues are performed on the game screen, under what waits for input, and leave nothing behind.</summary>
    public class GameEffectsTests : PlayModeInputFixture
    {
        private static readonly PlayerId Viewer = new PlayerId(0);
        private static readonly PlayerId Opponent = new PlayerId(1);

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
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _effects = new GameEffects(_renderer);
        }

        private static FeedbackCue Motion(MotionCueKind kind, CueTarget target, PlayerId player, int amount = 0, float strength = 1f) =>
            FeedbackCue.PlayMotion(kind, target, player, amount: amount, strength: strength);

        [UnityTest]
        public IEnumerator Effects_AreDrawnUnderTheOverlay_AndCatchNoClicks()
        {
            yield return Open();

            _effects.Play(new[]
            {
                Motion(MotionCueKind.Burst, CueTarget.Table, Viewer),
                Motion(MotionCueKind.Flash, CueTarget.Table, Viewer),
                Motion(MotionCueKind.Glow, CueTarget.Table, Viewer),
                Motion(MotionCueKind.Shield, CueTarget.Player, Opponent),
                Motion(MotionCueKind.PopUp, CueTarget.Vault, Viewer, -5),
                Motion(MotionCueKind.TurnBanner, CueTarget.Screen, Viewer),
            });
            yield return null;

            var layer = _effects.Layer;
            Assert.IsNotNull(layer);
            Assert.Greater(layer.childCount, 0, "Every effect is on screen.");
            Assert.Less(layer.GetSiblingIndex(), _renderer.OverlayArea.GetSiblingIndex(),
                "Prompts, payment choices and the Shields Window are drawn over every effect.");
            Assert.IsEmpty(layer.GetComponentsInChildren<Graphic>().Where(g => g.raycastTarget), "No effect catches a click.");
            Assert.IsEmpty(layer.GetComponentsInChildren<CanvasGroup>().Where(g => g.blocksRaycasts));
        }

        [UnityTest]
        public IEnumerator Stopping_LeavesNoEffectBehind_AndTheScreenAtRest()
        {
            yield return Open();
            var rests = _renderer.ShakeTargets.Select(a => a.anchoredPosition).ToList();

            _effects.Play(new[]
            {
                Motion(MotionCueKind.Shake, CueTarget.Screen, Viewer),
                Motion(MotionCueKind.Burst, CueTarget.Table, Viewer),
                Motion(MotionCueKind.TurnBanner, CueTarget.Screen, Viewer),
            });
            for (var frame = 0; frame < 6; frame++) yield return null;
            Assert.AreNotEqual(rests, _renderer.ShakeTargets.Select(a => a.anchoredPosition).ToList(), "The screen shakes.");

            _effects.Stop();
            yield return null;

            Assert.AreEqual(0, _effects.Layer.childCount);
            CollectionAssert.AreEqual(rests, _renderer.ShakeTargets.Select(a => a.anchoredPosition).ToList(), "Everything is back where it was.");
        }

        [UnityTest]
        public IEnumerator EffectsRemoveThemselves_WhenTheyEnd()
        {
            yield return Open();

            _effects.Play(new[]
            {
                Motion(MotionCueKind.Flash, CueTarget.Table, Viewer),
                Motion(MotionCueKind.PopUp, CueTarget.Vault, Viewer, 3),
            });
            for (var waited = 0f; waited < 3f && _effects.Layer.childCount > 0; waited += Time.unscaledDeltaTime) yield return null;

            Assert.AreEqual(0, _effects.Layer.childCount);
        }

        [UnityTest]
        public IEnumerator ACueShortenedForFastAISpeed_EndsSoonerThanTheSameCueAtNormalSpeed()
        {
            yield return Open();
            var payment = new PaymentMade(Opponent, Viewer, new[] { new Card(9000, Money()) });
            FeedbackCue PopUpAt(AISpeed speed) => Feedback.Plan(new GameEvent[] { payment }, null,
                new FeedbackContext(Viewer, false, speed, new[] { Opponent }))[0].First(c => c.Motion == MotionCueKind.PopUp);

            _effects.Play(new[] { PopUpAt(AISpeed.Normal) });
            var normal = 0f;
            while (_effects.Layer.childCount > 0 && normal < 5f) { normal += Time.unscaledDeltaTime; yield return null; }

            _effects.Play(new[] { PopUpAt(AISpeed.Fast) });
            var fast = 0f;
            while (_effects.Layer.childCount > 0 && fast < 5f) { fast += Time.unscaledDeltaTime; yield return null; }

            Assert.Less(fast, normal);
        }

        [UnityTest]
        public IEnumerator Counting_ShowsTheVaultBeforeTheMove_ThenCountsToTheTotal()
        {
            yield return Open();
            var drawn = _renderer.DrawnVaultTotal(Viewer);
            var label = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).First(t => t.text.StartsWith("VAULT"));
            var cue = Motion(MotionCueKind.Count, CueTarget.Vault, Viewer, 4);

            _effects.Begin(new[] { cue });
            Assert.That(label.text, Does.Contain(Crystals.Format(drawn - 4)), "The total starts from what it was before the move.");

            _effects.Play(new[] { cue });
            for (var waited = 0f; waited < 3f && !label.text.Contains(Crystals.Format(drawn)); waited += Time.unscaledDeltaTime) yield return null;

            Assert.That(label.text, Does.Contain(Crystals.Format(drawn)), "It counts up to the total.");
        }

        private static CardDefinition Money() => DeckFactory.CreateDeck().First(d => d.CashValue > 0 && !d.IsPlanet);
    }
}
