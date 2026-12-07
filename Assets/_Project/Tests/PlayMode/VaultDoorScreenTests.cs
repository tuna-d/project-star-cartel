using System.Collections;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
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
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return PlayModeWait.Until(() => renderer.VaultOf(renderer.Viewer).Find("Vault crystal").gameObject.activeInHierarchy,
                "the rebuilt Vault door to replace the previous draw");
        }

        /// <summary>
        /// While the viewer pays in portrait the Table tray takes the whole screen under the Ledger and shows the Vault as its row of Value
        /// Stacks with the total, so the Vault door itself is not drawn (nor the Comm Pods and the piles).
        /// </summary>
        private static IEnumerator PortraitPayingHidesTheVaultDoor(ScreenRenderer renderer, RectTransform vault)
        {
            yield return PlayModeWait.Until(() => renderer.PaymentVaultColumn != null, "the payment tray with the Vault as Value Stacks");
            Assert.IsFalse(vault.gameObject.activeInHierarchy, "The Vault door gives way to the Value Stacks while the viewer pays in portrait.");
        }

        [UnityTest]
        public IEnumerator Vault_ShowsLabelWithoutCaption([Values(false, true)] bool portrait, [Values(false, true)] bool paying)
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var size = portrait ? new Vector2Int(1080, 2340) : new Vector2Int(1920, 1080);
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                size, new Rect(0, 0, size.x, size.y));
            var session = paying ? HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true)
                : HotSeatSession.Start(2, 7UL, openHands: true);
            renderer.Render(session.Screen, false);
            var vault = renderer.VaultOf(renderer.Viewer);
            if (portrait && paying)
            {
                yield return PortraitPayingHidesTheVaultDoor(renderer, vault);
                yield break;
            }
            yield return PlayModeWait.Until(() => vault.Find("Vault crystal").gameObject.activeInHierarchy, "the Vault draw");
            Assert.AreEqual("VAULT", vault.Find("Vault label").GetComponent<TMP_Text>().text);
            Assert.IsNull(vault.Find("Vault summary"), "The total is already shown in the Vault ring.");
        }

        [UnityTest]
        public IEnumerator TheVaultLabel_KeepsThePlaceItHadWhenACaptionLayUnderIt([Values(false, true)] bool portrait, [Values(false, true)] bool paying)
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var size = portrait ? new Vector2Int(1080, 2340) : new Vector2Int(1920, 1080);
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                size, new Rect(0, 0, size.x, size.y));
            // The canvas takes the simulated screen's size: a portrait hand area's height follows the screen's (75 % less 572 px).
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var canvasScale = Mathf.Exp(Mathf.Lerp(Mathf.Log(size.x / reference.x), Mathf.Log(size.y / reference.y), scaler.matchWidthOrHeight));
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = (Vector2)size / canvasScale;
            canvasRect.localScale = Vector3.one;
            canvasRect.position = Vector3.zero;
            layout.Refresh();
            Canvas.ForceUpdateCanvases();
            var session = paying ? HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true)
                : HotSeatSession.Start(2, 7UL, openHands: true);
            renderer.Render(session.Screen, false);
            var vault = renderer.VaultOf(renderer.Viewer);
            if (portrait && paying)
            {
                yield return PortraitPayingHidesTheVaultDoor(renderer, vault);
                yield break;
            }
            yield return PlayModeWait.Until(() => vault.Find("Vault crystal").gameObject.activeInHierarchy, "the Vault draw");
            Canvas.ForceUpdateCanvases();

            // The removed line ("x · n cards" in the body font) once lay under the label; the Vault still leaves that room free
            // where it pushed the ring up: above the foot of the safe area and, in portrait, clear of the HAND strip.
            var probe = Ui.Text("Probe", vault, renderer.BodyFont, Tokens.Type.Label, Color.white, TextAlignmentOptions.Center,
                Crystals.Format(0) + " · 0 cards");
            var room = Mathf.Ceil(probe.GetPreferredValues(probe.text).y) + 4f;
            Object.Destroy(probe.gameObject);
            var label = GameAreas.LocalRect(layout.SafeArea, (RectTransform)vault.Find("Vault label"));
            var oldCaption = Rect.MinMaxRect(label.xMin, label.yMin - room, label.xMax, label.yMin);
            if (portrait || paying)
                Assert.GreaterOrEqual(oldCaption.yMin, layout.SafeArea.rect.yMin + Tokens.Space.M - 0.5f,
                    "The room of the removed caption stays above the foot of the safe area, as the caption did.");
            if (portrait && !paying)
            {
                var strip = (RectTransform)renderer.HandOf(renderer.Viewer).Find("Hand pip strip");
                Assert.IsFalse(oldCaption.Overlaps(GameAreas.LocalRect(layout.SafeArea, strip)),
                    "The HAND strip stays clear of the room the caption had.");
            }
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
            var paintedDoor = vault.Find("Vault crystal/Door");
            Assert.IsNotNull(paintedDoor, "The Vault shows a stationary painted door.");
            var door = paintedDoor.GetComponent<Image>();
            Assert.IsNotNull(door, "The Vault shows a stationary painted door.");
            Assert.IsNotNull(door.sprite);
            Assert.AreEqual("vault-door", door.sprite.name);
            Assert.IsTrue(door.preserveAspect, "The round painted door must not stretch.");
            Assert.IsFalse(door.raycastTarget, "The Vault button handles clicks through the art.");
            Assert.IsNotNull(vault.Find("Vault crystal/Dial"), "A separate tick ring turns around the door.");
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
            var door = renderer.VaultOf(renderer.Viewer).Find("Vault crystal/Door");
            Assert.IsNotNull(door, "The painted door is a sibling of the turning ring.");
            Assert.AreEqual(24, Dial().childCount, "The ring has 24 visible ticks.");
            var before = Dial().localEulerAngles.z;
            effects.Play(new[] { Count(5) });
            Assert.AreEqual(Tokens.Colors.Accent, door.GetComponent<Image>().color, "A receipt briefly lights the stationary door.");
            yield return PlayModeWait.Until(() => renderer.VaultOf(renderer.Viewer).Find("Vault total").GetComponent<TMP_Text>().text == "5"
                && Mathf.Abs(Mathf.DeltaAngle(before, Dial().localEulerAngles.z)) >= 14.99f, "the receipt count and ring turn");
            Assert.AreEqual(15f, Mathf.Abs(Mathf.DeltaAngle(before, Dial().localEulerAngles.z)), 0.1f,
                "One receipt turns the 24-tick dial exactly one notch.");
            Assert.AreEqual(Color.white, door.GetComponent<Image>().color, "The brief flash settles.");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, door.localEulerAngles.z), 0.1f, "The painted door remains upright.");
            Assert.AreEqual(0f, renderer.VaultOf(renderer.Viewer).Find("Vault total").localEulerAngles.z, 0.1f,
                "The live total stays upright while the painted door turns.");
            before = Dial().localEulerAngles.z;
            effects.Play(new[] { Count(-2) });
            yield return PlayModeWait.Until(() => renderer.VaultOf(renderer.Viewer).Find("Vault total").GetComponent<TMP_Text>().text == "3", "the payment count");
            Assert.AreEqual(before, Dial().localEulerAngles.z, 0.1f, "Paying does not turn the dial.");
            renderer.ReduceMotion = true;
            effects.Play(new[] { Count(3) });
            yield return PlayModeWait.Until(() => renderer.VaultOf(renderer.Viewer).Find("Vault total").GetComponent<TMP_Text>().text == "6", "the reduced-motion receipt count");
            Assert.AreEqual(before, Dial().localEulerAngles.z, 0.1f, "Reduce Motion suppresses turning.");
            effects.Stop();
        }
    }
}
