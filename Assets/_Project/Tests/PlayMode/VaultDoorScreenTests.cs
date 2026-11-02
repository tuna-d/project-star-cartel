using System.Collections;
using NUnit.Framework;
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
    public class VaultDoorScreenTests : PlayModeInputFixture
    {
        [TearDown] public void Clean() => GameLaunch.Setup = null;

        private static IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
        }

        [UnityTest]
        public IEnumerator DoorTotal_IsCentredReadableAndUsesOrbitron([Values(false, true)] bool portrait)
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0, 0, width, height));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, height);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var vault = renderer.VaultOf(renderer.Viewer);
            var paintedDoor = vault.Find("Vault crystal/Dial/Door");
            Assert.IsNotNull(paintedDoor, "The Vault shows the painted door inside its turning dial.");
            var door = paintedDoor.GetComponent<Image>();
            Assert.IsNotNull(door, "The Vault shows the painted door inside its turning dial.");
            Assert.IsNotNull(door.sprite);
            Assert.AreEqual("vault-door", door.sprite.name);
            Assert.IsTrue(door.preserveAspect, "The round painted door must not stretch.");
            Assert.IsFalse(door.raycastTarget, "The Vault button handles clicks through the art.");
            Assert.IsNotNull(vault.Find("Vault crystal/Dial"), "The door has its own turning dial.");
            var label = vault.Find("Vault total").GetComponent<TMP_Text>();
            Assert.That(label.font.name, Does.Contain("Orbitron"));
            foreach (var total in new[] { 0, 7, 23, 100, 250 })
            {
                renderer.ShowVaultTotal(renderer.Viewer, total);
                label.ForceMeshUpdate();
                Assert.AreEqual(total.ToString(), label.text);
                Assert.IsFalse(label.isTextTruncated, "Zero, one-, two- and three-digit totals fit in the door.");
                Assert.AreEqual(vault.TransformPoint(vault.rect.center).x,
                    label.rectTransform.TransformPoint(label.rectTransform.rect.center).x, 0.1f);
                Assert.AreEqual(vault.TransformPoint(vault.rect.center).y,
                    label.rectTransform.TransformPoint(label.rectTransform.rect.center).y, 0.1f);
            }
        }

        [UnityTest]
        public IEnumerator ReceiptTurnsOneNotch_WhilePaymentsAndReduceMotionKeepTheDialStill()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = false;
            Transform Dial() => renderer.VaultOf(renderer.Viewer).Find("Vault crystal/Dial");
            Assert.IsNotNull(Dial(), "Receipt feedback needs a dial to turn.");
            var effects = new GameEffects(renderer);
            FeedbackCue Count(int amount) => FeedbackCue.PlayMotion(MotionCueKind.Count, CueTarget.Vault, renderer.Viewer, amount: amount);
            var before = Dial().localEulerAngles.z;
            effects.Play(new[] { Count(5) });
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.AreEqual(15f, Mathf.Abs(Mathf.DeltaAngle(before, Dial().localEulerAngles.z)), 0.1f,
                "One receipt turns the 24-tick dial exactly one notch.");
            Assert.IsNotNull(Dial().Find("Door").GetComponent<Image>().sprite, "The painted art turns with the dial.");
            Assert.AreEqual(0f, renderer.VaultOf(renderer.Viewer).Find("Vault total").localEulerAngles.z, 0.1f,
                "The live total stays upright while the painted door turns.");
            before = Dial().localEulerAngles.z;
            effects.Play(new[] { Count(-2) });
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.AreEqual(before, Dial().localEulerAngles.z, 0.1f, "Paying does not turn the dial.");
            renderer.ReduceMotion = true;
            effects.Play(new[] { Count(3) });
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.AreEqual(before, Dial().localEulerAngles.z, 0.1f, "Reduce Motion suppresses turning.");
            effects.Stop();
        }
    }
}
