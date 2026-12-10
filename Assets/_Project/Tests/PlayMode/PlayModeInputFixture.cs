using System;
using System.Reflection;
using StarCartel.Interaction;
using StarCartel.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarCartel.Tests
{
    /// <summary>
    /// An <see cref="InputTestFixture"/> whose simulated input clock starts at the real input clock's time.
    /// <para>
    /// In the Editor the Input System discards every state event timestamped between leaving Edit Mode and entering Play
    /// Mode, a window it records on the real input clock (seconds since the Editor started). The fixture's own clock
    /// starts at zero and moves 1/60 s every frame, so after some hundreds of frames it runs into that window, and the
    /// mouse moves and clicks a test makes there are silently dropped. How many frames that takes depends on how long
    /// the Editor took to start and how fast batchmode runs frames, which made UI tests fail on some runs only.
    /// Starting the clock at the real clock's time, which is past Play Mode entry, keeps it out of the window.
    /// </para>
    /// </summary>
    public abstract class PlayModeInputFixture : InputTestFixture
    {
        /// <summary>
        /// A screen point on <paramref name="card"/> where the card itself is the first thing the pointer hits: the middle of a card in
        /// the back row of a two-row hand lies under the front row, so a click there would reach the wrong card.
        /// </summary>
        protected static Vector2 GrabPoint(RectTransform card)
        {
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            var events = UnityEngine.EventSystems.EventSystem.current;
            foreach (var x in new[] { 0.5f, 0.2f, 0.1f, 0.8f })
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.xMin + card.rect.width * x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            return RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(card.rect.center));
        }

        protected static void AssertPillTextCentred(RectTransform pill, float screenHeight, params TMP_Text[] labels)
        {
            var bottom = float.PositiveInfinity;
            var top = float.NegativeInfinity;
            var canvas = (RectTransform)pill.GetComponentInParent<Canvas>().rootCanvas.transform;
            foreach (var label in labels)
            {
                label.ForceMeshUpdate();
                var info = label.textInfo;
                var visible = false;
                for (var i = 0; i < info.characterCount; i++)
                {
                    var glyph = info.characterInfo[i];
                    if (!glyph.isVisible) continue;
                    visible = true;
                    var vertices = info.meshInfo[glyph.materialReferenceIndex].vertices;
                    var low = label.transform.TransformPoint(vertices[glyph.vertexIndex]);
                    var high = label.transform.TransformPoint(vertices[glyph.vertexIndex + 1]);
                    bottom = Mathf.Min(bottom, canvas.InverseTransformPoint(low).y);
                    top = Mathf.Max(top, canvas.InverseTransformPoint(high).y);
                }
                Assert.IsTrue(visible, $"'{label.text}' has visible glyphs.");
            }
            var centre = canvas.InverseTransformPoint(pill.TransformPoint(pill.rect.center)).y;
            var offsetInPixels = ((bottom + top) / 2f - centre) * screenHeight / canvas.rect.height;
            Assert.That(offsetInPixels, Is.EqualTo(0f).Within(1f), $"{pill.name} glyph centre offset in screen pixels");
        }

        public override void Setup()
        {
            var realInputTime = RealInputTime();
            base.Setup();
            currentTime = realInputTime;
        }

        /// <summary>
        /// Puts the game's own <see cref="AudioService"/> back (the one the game creates before the first scene loads), replacing
        /// whatever service exists. A test that makes or destroys a service calls this when it ends, or every later test in the
        /// run finds no service and hears no sound.
        /// </summary>
        public static void RestoreGameAudioService()
        {
            var service = AudioService.Create(Resources.Load<AudioCueTable>("AudioCueTable"), GameLaunch.Settings, unlocked: true);
            UnityEngine.Object.DontDestroyOnLoad(service.gameObject);
        }

        /// <summary>The real input clock, which Unity keeps internal: <c>UnityEngineInternal.Input.NativeInputSystem.currentTime</c>.</summary>
        private static double RealInputTime()
        {
            var clock = Type.GetType("UnityEngineInternal.Input.NativeInputSystem, UnityEngine.InputModule")
                ?.GetProperty("currentTime", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (clock == null)
                throw new InvalidOperationException("NativeInputSystem.currentTime was not found; this Unity version moved the real input clock.");
            return (double)clock.GetValue(null);
        }
    }
}
