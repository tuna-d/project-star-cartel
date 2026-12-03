using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The trails and bursts of the payment playback: small glowing dots left along the path of the cards flying to their
    /// receiver and thrown out where they land. Pure decoration; the <see cref="EventPlayer"/> only asks for them when
    /// Reduce Motion is off, and every card moves the same without them. <see cref="Stop"/> ends them all.
    /// </summary>
    internal sealed class PaymentSparks
    {
        private const float TrailSpacing = 24f;
        private const float TrailLife = 0.45f;
        private const float SparkSize = 26f;
        private const int BurstCount = 10;
        private const float BurstSpread = 120f;
        private const float BurstLife = 0.55f;

        private readonly ScreenRenderer _renderer;
        private readonly RectTransform _layer;
        private readonly List<Sequence> _running = new List<Sequence>();

        public PaymentSparks(ScreenRenderer renderer, RectTransform layer)
        {
            _renderer = renderer;
            _layer = layer;
        }

        /// <summary>A trail for one flying card: call the returned action with the card's position each frame, and it drops dots along the way.</summary>
        public Action<Vector3> NewTrail()
        {
            Vector3? last = null;
            return position =>
            {
                var spacing = TrailSpacing * _layer.lossyScale.x;
                if (last.HasValue && Vector3.Distance(last.Value, position) < spacing) return;
                last = position;
                Spark(position, Vector3.zero, TrailLife, 1f);
            };
        }

        /// <summary>Throws dots out from <paramref name="position"/> in all directions: a card landing.</summary>
        public void Burst(Vector3 position)
        {
            for (var i = 0; i < BurstCount; i++)
            {
                var angle = i * Mathf.PI * 2f / BurstCount;
                var drift = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (BurstSpread * _layer.lossyScale.x);
                Spark(position, drift, BurstLife, 1.2f);
            }
        }

        public void Stop()
        {
            foreach (var sequence in _running) sequence.Stop();
            _running.Clear();
        }

        private void Spark(Vector3 position, Vector3 drift, float life, float size)
        {
            var image = Ui.Panel("Spark", _layer, Tokens.Colors.Accent);
            image.sprite = _renderer.PaymentSpark;
            image.type = Image.Type.Simple;
            var rect = image.rectTransform;
            rect.sizeDelta = new Vector2(SparkSize, SparkSize);
            rect.position = position;
            var group = image.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            _running.RemoveAll(s => !s.isAlive);
            var sequence = Sequence.Create()
                .Group(Tween.Alpha(group, 0.9f, 0f, life, Ease.OutQuad))
                .Group(Tween.Scale(rect, Vector3.one * size, Vector3.one * 0.2f, life, Ease.OutQuad))
                .Group(Tween.Position(rect, position, position + drift, life, Ease.OutCubic))
                .ChainCallback(() => UnityEngine.Object.Destroy(rect.gameObject));
            _running.Add(sequence);
        }
    }
}
