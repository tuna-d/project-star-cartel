using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Performs the motion cues <see cref="Feedback"/> plans (shake, flash, burst, count, pop-up, glow, shield, turn banner)
    /// with PrimeTween. Decides nothing: which cues play, how strongly and how long (<see cref="FeedbackCue.DurationScale"/>)
    /// is all in the cue, and Reduce Motion has already left out the shakes, flashes and bursts. Effects are drawn on a layer
    /// of their own under the overlay, which holds prompts, payment choices and the Shields Window, and none of them catches
    /// clicks, so none covers or blocks what waits for input. Every effect is a handful of plain images or one text, driven by
    /// one tween, so it stays cheap on WebGL and mobile; <see cref="Stop"/> ends all of them and puts everything back.
    /// </summary>
    public sealed class GameEffects
    {
        private const float ShakeDuration = 0.35f;
        private const float ShakeSize = 12f;
        private const float BurstDuration = 0.55f;
        private const int BurstParticles = 12;
        private const float BurstSpread = 150f;
        private const float ParticleSize = 12f;
        private const float FlashDuration = 0.4f;
        private const float FlashOpacity = 0.3f;
        private const float GlowDuration = 1.1f;
        private const float ShieldDuration = 1f;
        private const float CountDuration = 0.6f;
        private const float PopUpDuration = 1.2f;
        private const float PopUpRise = 70f;
        private const float PopUpSize = 34f * Tokens.Type.InterfaceScale;
        private const float BannerDuration = 1.1f;
        private const float BannerHeight = 96f;
        private const float BannerOpacity = 0.85f;
        private const float BannerEdge = 3f;
        private const float BannerTextSize = 52f * Tokens.Type.InterfaceScale;
        private const float BannerLetterSpacing = 12f;
        private const float AlarmDuration = 3.2f;
        private const float AlarmFadeIn = 0.1f;
        private const float AlarmHoldEnd = 0.7f;
        private const float AlarmSweepEnd = 0.3f;
        private const float AlarmSweepFadeEnd = 0.6f;
        private const float AlarmWriteEnd = 0.25f;
        private const float AlarmLine = 4f;
        private const float AlarmHalo = 18f;
        private const float AlarmHaloOpacity = 0.25f;
        private const float AlarmTitleSize = 40f * Tokens.Type.InterfaceScale;
        private const float AlarmLetterSpacing = 8f;
        private const float AlarmTextGap = 8f;
        private const float AlarmMargin = 16f;

        /// <summary>The room the warning sign takes at each side of the title, in title heights.</summary>
        private const float AlarmSignRoom = 2f;
        private const int ConfettiPieces = 48;
        private const float ConfettiDuration = 3.6f;
        private const float ConfettiStagger = 0.35f;
        private const float ConfettiSway = 36f;
        private const float ConfettiPieceWidth = 12f;
        private const float ConfettiPieceHeight = 20f;

        /// <summary>How fast a piece sways (radians per fall), and the golden-ratio steps that spread the pieces' start delays and their places across the width.</summary>
        private const float ConfettiSwayFrequency = 9f;
        private const float ConfettiDelayStep = 0.618034f;
        private const float ConfettiSpreadStep = 0.381966f;

        /// <summary>The slowest piece falls this share of the way in the time the fastest one reaches the bottom.</summary>
        private const float ConfettiSlowestFall = 0.8f;

        /// <summary>A piece turns this many degrees on its way down, plus this many more for each of <see cref="ConfettiSpinVariants"/> kinds of piece.</summary>
        private const float ConfettiSpin = 180f;
        private const float ConfettiSpinExtra = 40f;
        private const int ConfettiSpinVariants = 5;
        private const int RingCount = 2;
        private const float RingSize = 110f;
        private const float RingsGrow = 2.2f;
        private const float RingsStagger = 0.25f;
        private const float RingsStartScale = 0.4f;
        private const float RingsDuration = 0.9f;
        private const float StarSize = 36f;
        private const float StarArc = 70f;
        private const float StarDuration = 0.7f;
        private const float CompletionDuration = 1.8f;
        private const float CompletionPopEnd = 0.15f;
        private const float CompletionHoldEnd = 0.65f;
        private const float LitFadeDuration = 0.8f;
        private const float LandPunch = 1.25f;
        private const float LandDuration = 0.3f;
        private const float PopUpWidth = 220f;
        private const float PopUpHeight = 50f;

        // The glow of a Complete System, and the shield of Raise Shields: a frame of this thickness (and a fill of this opacity), starting at this scale.
        private const float GlowThickness = 5f;
        private const float GlowFill = 0f;
        private const float GlowStartScale = 1.04f;
        private const float ShieldThickness = 8f;
        private const float ShieldFill = 0.22f;
        private const float ShieldStartScale = 1f;

        private readonly ScreenRenderer _renderer;
        private readonly List<Sequence> _running = new List<Sequence>();
        private readonly List<Sequence> _completing = new List<Sequence>();
        private readonly List<Sequence> _counting = new List<Sequence>();
        private readonly Dictionary<PlayerId, int> _shown = new Dictionary<PlayerId, int>();
        private readonly List<(RectTransform Area, Vector2 Home)> _shaken = new List<(RectTransform, Vector2)>();
        private RectTransform _layer;
        private RectTransform _topLayer;
        private bool _overOverlay;
        private Tween _shake;
        private float _speed = 1f;

        public GameEffects(ScreenRenderer renderer)
        {
            _renderer = renderer;
        }

        /// <summary>The layer the effects are drawn on, or null before the first one.</summary>
        public RectTransform Layer => _layer;

        /// <summary>A completion title still holds a counter back; playback must let it land before redrawing the screen.</summary>
        public bool CompletionPlaying => _completing.Any(s => s.isAlive);

        /// <summary>
        /// Starts a playback of <paramref name="cues"/>: Vault totals show what they were before the moves that change them
        /// (the screen was drawn in their outcome), so <see cref="MotionCueKind.Count"/> can count them to what they are.
        /// </summary>
        public void Begin(IEnumerable<FeedbackCue> cues)
        {
            Stop();
            var list = cues.ToList();
            foreach (var group in list.Where(c => c.Motion == MotionCueKind.Count && c.Player.HasValue).GroupBy(c => c.Player.Value))
            {
                var before = _renderer.DrawnVaultTotal(group.Key) - group.Sum(c => c.Amount);
                _shown[group.Key] = before;
                _renderer.ShowVaultTotal(group.Key, before);
            }
            _renderer.HoldPlayback(list);
        }

        /// <summary>Performs the motion cues among <paramref name="cues"/>; sounds are not its business.</summary>
        public void Play(IEnumerable<FeedbackCue> cues)
        {
            var batch = cues.ToList();
            foreach (var cue in batch)
                if (cue.IsMotion) Play(cue, batch);
        }

        /// <summary>
        /// Performs the motion cues of the winner screen: unlike the cues of a move they are drawn over the overlay, which
        /// holds the winner screen, and still catch no clicks, so Play again and Main menu stay clickable throughout.
        /// </summary>
        public void Celebrate(IEnumerable<FeedbackCue> cues)
        {
            _overOverlay = true;
            try { Play(cues); }
            finally { _overOverlay = false; }
        }

        /// <summary>Plays the rest of the effects faster by <paramref name="speed"/> times.</summary>
        public void SetSpeed(float speed)
        {
            _speed = speed;
            _running.RemoveAll(s => !s.isAlive);
            foreach (var sequence in _running) sequence.timeScale = speed;
            if (_shake.isAlive) _shake.timeScale = speed;
        }

        /// <summary>
        /// Playback has ended and the screen is drawn again: Vault totals show what they are, and the effects still playing
        /// (they never hold the game back) finish on their own.
        /// </summary>
        public void Settle()
        {
            foreach (var sequence in _counting) sequence.Stop();
            _counting.Clear();
            foreach (var player in _shown.Keys) _renderer.ShowVaultTotal(player, _renderer.DrawnVaultTotal(player));
            _shown.Clear();
        }

        /// <summary>Ends every effect at once: the screen holds still, the layer is empty and Vault totals show what they are.</summary>
        public void Stop()
        {
            foreach (var sequence in _running) sequence.Stop();
            _running.Clear();
            _completing.Clear();
            StopShake();
            if (_layer != null) Ui.Clear(_layer);
            if (_topLayer != null) Ui.Clear(_topLayer);
            _renderer.ReleasePlayback();
            Settle();
        }

        private void Play(FeedbackCue cue, IReadOnlyCollection<FeedbackCue> batch)
        {
            var strength = Mathf.Clamp01(cue.Strength);
            var scale = Mathf.Max(cue.DurationScale, 0.1f);
            var player = cue.Player ?? _renderer.Viewer;
            // The title and counter light carry the completion cue when the Planet Group is inside a Comm Pod.
            if (player != _renderer.Viewer && cue.Target == CueTarget.PlanetGroup
                && (cue.Motion == MotionCueKind.Flash || cue.Motion == MotionCueKind.Glow
                    || cue.Motion == MotionCueKind.Rings || cue.Motion == MotionCueKind.Burst)
                && batch.Any(other => other.Motion == MotionCueKind.StarFlight && other.Player == cue.Player
                    && other.System == cue.System && other.GroupIndex == cue.GroupIndex)
                && Area(cue, player) is RectTransform area && area != null && area.IsChildOf(_renderer.CommPodRow))
                return;
            switch (cue.Motion)
            {
                case MotionCueKind.Shake:
                    Shake(strength, scale, cue.Target == CueTarget.Screen ? null : Area(cue, player));
                    break;
                case MotionCueKind.Flash:
                    Flash(Area(cue, player), scale);
                    break;
                case MotionCueKind.Burst:
                    Burst(Area(cue, player), strength, scale);
                    break;
                case MotionCueKind.Glow:
                    Frame(Area(cue, player), cue.System.HasValue ? CardPalette.SystemColour(cue.System.Value) : Tokens.Colors.Accent,
                        GlowThickness, GlowFill, GlowDuration * scale, _renderer.ReduceMotion ? 1f : GlowStartScale, Ease.OutCubic);
                    break;
                case MotionCueKind.Shield:
                    Frame(_renderer.TableOf(player), Tokens.Colors.Accent, ShieldThickness, ShieldFill, ShieldDuration * scale, ShieldStartScale, Ease.OutBack);
                    break;
                case MotionCueKind.Count:
                    Count(player, cue.Amount, scale);
                    break;
                case MotionCueKind.PopUp:
                    PopUp(_renderer.VaultOf(player), cue.Amount, scale);
                    break;
                case MotionCueKind.TurnBanner:
                    TurnBanner(scale);
                    break;
                case MotionCueKind.Confetti:
                    Confetti(scale);
                    break;
                case MotionCueKind.Rings:
                    Rings(Area(cue, player), scale);
                    break;
                case MotionCueKind.StarFlight:
                    StarFlight(cue, scale);
                    break;
                case MotionCueKind.TaxUpdate:
                    TaxUpdate(cue, scale, batch.Any(c => c.Motion == MotionCueKind.StarFlight && c.Player == cue.Player));
                    break;
                case MotionCueKind.PlanetGain:
                    PlanetGain(Area(cue, player), cue.Amount, scale);
                    break;
                case MotionCueKind.StarLoss:
                    StarLoss(cue, Area(cue, player), scale);
                    break;
                case MotionCueKind.MatchPointAlarm:
                    // Several arrivals warn one after another, not on top of each other.
                    MatchPointAlarm(player, scale, batch.Where(c => c.Motion == MotionCueKind.MatchPointAlarm).ToList().IndexOf(cue) * AlarmDuration * scale);
                    break;
            }
        }

        /// <summary>The area a cue is aimed at.</summary>
        private RectTransform Area(FeedbackCue cue, PlayerId player)
        {
            switch (cue.Target)
            {
                case CueTarget.Vault: return _renderer.VaultOf(player);
                case CueTarget.Table:
                    // A cue about one Star System marks that Planet Group, not the whole Table.
                    return cue.System.HasValue ? _renderer.GroupAreaOf(player, cue.System.Value) : _renderer.TableOf(player);
                case CueTarget.PlanetGroup:
                    return _renderer.PlanetGroupOf(player, cue.System, cue.GroupIndex);
                case CueTarget.Player: return _renderer.TableOf(player);
                default: return EnsureLayer();
            }
        }

        private RectTransform EnsureLayer()
        {
            if (_overOverlay)
            {
                if (_topLayer != null) return _topLayer;
                var winnerOverlay = _renderer.OverlayArea;
                _topLayer = Ui.Stretch(Ui.Rect("Celebration", winnerOverlay.parent));
                _topLayer.SetSiblingIndex(winnerOverlay.GetSiblingIndex() + 1);
                return _topLayer;
            }
            if (_layer != null) return _layer;
            var overlay = _renderer.OverlayArea;
            _layer = Ui.Stretch(Ui.Rect("Effects", overlay.parent));
            // Under the overlay: what waits for input is always drawn over every effect.
            _layer.SetSiblingIndex(overlay.GetSiblingIndex());
            return _layer;
        }

        private void Run(Sequence sequence)
        {
            _running.RemoveAll(s => !s.isAlive);
            sequence.timeScale = _speed;
            _running.Add(sequence);
        }

        /// <summary>A transparent root for one effect, fading with its <see cref="CanvasGroup"/>, centred on <paramref name="area"/> and as large.</summary>
        private RectTransform Root(string name, RectTransform area, out CanvasGroup group)
        {
            var layer = EnsureLayer();
            var root = Ui.Rect(name, layer, typeof(CanvasGroup));
            group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            root.position = Centre(area);
            var size = new Vector2(area.rect.width * area.lossyScale.x / layer.lossyScale.x,
                area.rect.height * area.lossyScale.y / layer.lossyScale.y);
            root.sizeDelta = size;
            return root;
        }

        private static Vector3 Centre(RectTransform rect) => rect.TransformPoint(rect.rect.center);

        // The screen shakes: everything but the backdrop and what lies over it moves together, then comes back to rest.
        private void Shake(float strength, float scale, RectTransform target = null)
        {
            StopShake();
            if (target != null) _shaken.Add((target, target.anchoredPosition));
            else foreach (var area in _renderer.ShakeTargets) _shaken.Add((area, area.anchoredPosition));
            var size = ShakeSize * Mathf.Max(strength, 0.2f);
            _shake = Tween.Custom(0f, 1f, ShakeDuration * scale, t =>
            {
                var falloff = 1f - t;
                var offset = new Vector2(Mathf.Sin(t * 70f), Mathf.Cos(t * 53f)) * (size * falloff);
                foreach (var (area, rest) in _shaken)
                    if (area != null) area.anchoredPosition = rest + offset;
            }, Ease.Linear);
            _shake.timeScale = _speed;
            _shake.OnComplete(RestShake);
        }

        private void StopShake()
        {
            if (_shake.isAlive) _shake.Stop();
            RestShake();
        }

        private void RestShake()
        {
            foreach (var (area, rest) in _shaken)
                if (area != null) area.anchoredPosition = rest;
            _shaken.Clear();
        }

        // A flash of light over the area, once and not bright.
        private void Flash(RectTransform area, float scale)
        {
            var root = Root("Flash", area, out var group);
            var fill = Ui.Panel("Fill", root, Color.white);
            Ui.Stretch(fill.rectTransform);
            Run(Sequence.Create(Tween.Alpha(group, FlashOpacity, 0f, FlashDuration * scale, Ease.OutCubic))
                .ChainCallback(() => Destroy(root)));
        }

        // Sparks flying out from the middle of the area.
        private void Burst(RectTransform area, float strength, float scale)
        {
            var root = Root("Burst", area, out var group);
            root.sizeDelta = Vector2.zero;
            var count = Mathf.Max(4, Mathf.RoundToInt(BurstParticles * Mathf.Max(strength, 0.3f)));
            var spread = BurstSpread * Mathf.Max(strength, 0.3f);
            var particles = new RectTransform[count];
            var directions = new Vector2[count];
            // Crystal gold is the Tax Levy's own colour (the Crystals taken), so it stays among the sparks.
            var colours = new[] { Tokens.Colors.Danger, Tokens.Colors.Accent, CardPalette.Crystal, Color.white };
            for (var i = 0; i < count; i++)
            {
                var angle = (i + 0.5f * (i % 2)) / count * Mathf.PI * 2f;
                directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (spread * (0.6f + 0.4f * ((i * 7) % 5) / 4f));
                var spark = Ui.Panel("Spark", root, colours[i % colours.Length]);
                spark.rectTransform.sizeDelta = new Vector2(ParticleSize, ParticleSize);
                spark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                particles[i] = spark.rectTransform;
            }
            var burst = Tween.Custom(0f, 1f, BurstDuration * scale, t =>
            {
                var eased = 1f - (1f - t) * (1f - t);
                var size = Mathf.Lerp(1f, 0.2f, t);
                for (var i = 0; i < particles.Length; i++)
                {
                    if (particles[i] == null) return;
                    particles[i].anchoredPosition = directions[i] * eased;
                    particles[i].localScale = new Vector3(size, size, 1f);
                }
                group.alpha = 1f - t * t;
            }, Ease.Linear);
            Run(Sequence.Create(burst).ChainCallback(() => Destroy(root)));
        }

        // A frame around the area, with a faint fill, that settles to the area's size and fades: the glow of a Complete System and the shield of Raise Shields.
        private void Frame(RectTransform area, Color colour, float thickness, float fill, float duration, float startScale, Ease ease)
        {
            var root = Root("Frame", area, out var group);
            if (fill > 0f)
            {
                var back = Ui.Panel("Fill", root, CardPalette.WithAlpha(colour, fill));
                Ui.Stretch(back.rectTransform);
            }
            AddBar(root, colour, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, thickness));
            AddBar(root, colour, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, thickness));
            AddBar(root, colour, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(thickness, 0f));
            AddBar(root, colour, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(thickness, 0f));
            root.localScale = new Vector3(startScale, startScale, 1f);
            Run(Sequence.Create(Tween.Scale(root, new Vector3(startScale, startScale, 1f), Vector3.one, duration * 0.4f, ease))
                .Insert(duration * 0.3f, Tween.Alpha(group, 1f, 0f, duration * 0.7f, Ease.InQuad))
                .ChainCallback(() => Destroy(root)));
        }

        private static void AddBar(RectTransform root, Color colour, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
        {
            var bar = Ui.Panel("Edge", root, colour);
            var rect = bar.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(Mathf.Approximately(anchorMin.x, 1f) ? 1f : 0f, Mathf.Approximately(anchorMin.y, 1f) ? 1f : 0f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        // A Vault total counting from what it shows to what the move makes it.
        private void Count(PlayerId player, int amount, float scale)
        {
            if (amount == 0) return;
            if (amount > 0) _renderer.TurnVaultDial(player);
            if (!_shown.TryGetValue(player, out var from)) from = _renderer.DrawnVaultTotal(player);
            var to = from + amount;
            _shown[player] = to;
            var counting = Sequence.Create(Tween.Custom(from, to, CountDuration * scale,
                value => _renderer.ShowVaultTotal(player, Mathf.RoundToInt(value)), Ease.OutCubic))
                .ChainCallback(() => _renderer.ShowVaultTotal(player, to));
            _counting.RemoveAll(s => !s.isAlive);
            _counting.Add(counting);
            Run(counting);
        }

        // The amount paid or received, rising over the Vault and fading.
        private void PopUp(RectTransform area, int amount, float scale)
        {
            if (amount == 0) return;
            var root = Root("Pop-up", area, out var group);
            root.sizeDelta = new Vector2(PopUpWidth, PopUpHeight);
            var paid = amount < 0;
            var text = Ui.Text("Amount", root, _renderer.HeadingFont, PopUpSize, paid ? Tokens.Colors.Danger : CardPalette.Crystal, // received Crystals show in Crystal gold
                TextAlignmentOptions.Center, (paid ? "-" : "+") + Crystals.Format(Mathf.Abs(amount)));
            text.overflowMode = TextOverflowModes.Overflow;
            Ui.Stretch(text.rectTransform);
            var start = root.position;
            Run(Sequence.Create(Tween.Custom(0f, 1f, PopUpDuration * scale, t =>
                {
                    if (root == null) return;
                    root.position = start + Vector3.up * (PopUpRise * t * root.lossyScale.y);
                    group.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                }, Ease.OutCubic))
                .ChainCallback(() => Destroy(root)));
        }

        // The viewer's turn starting: a strip across the middle of the screen that fades in, holds and out.
        private void TurnBanner(float scale)
        {
            var layer = EnsureLayer();
            var root = Ui.Rect("Turn banner", layer, typeof(CanvasGroup));
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            root.anchorMin = new Vector2(0f, 0.5f);
            root.anchorMax = new Vector2(1f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, BannerHeight);
            var strip = Ui.Panel("Strip", root, CardPalette.WithAlpha(Tokens.Colors.Background, BannerOpacity));
            Ui.Stretch(strip.rectTransform);
            AddBar(root, Tokens.Colors.Accent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, BannerEdge));
            AddBar(root, Tokens.Colors.Accent, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, BannerEdge));
            var text = Ui.Text("Title", root, _renderer.HeadingFont, BannerTextSize, Tokens.Colors.Accent, TextAlignmentOptions.Center, "YOUR TURN");
            text.characterSpacing = BannerLetterSpacing;
            Ui.Stretch(text.rectTransform);
            var duration = BannerDuration * scale;
            Run(Sequence.Create(Tween.Alpha(group, 0f, 1f, duration * 0.2f, Ease.OutCubic))
                .ChainDelay(duration * 0.5f)
                .Chain(Tween.Alpha(group, 1f, 0f, duration * 0.3f, Ease.InQuad))
                .ChainCallback(() => Destroy(root)));
        }

        // An opponent arriving at Match Point: thin red lines sweep the screen's edges once while the ribbon writes itself across the
        // middle, then both fade. Reduce Motion leaves out the sweep and the writing: the text only fades.
        private void MatchPointAlarm(PlayerId player, float scale, float delay)
        {
            if (delay > 0f) Run(Sequence.Create().ChainDelay(delay).ChainCallback(() => MatchPointAlarm(player, scale, 0f)));
            else DrawMatchPointAlarm(player, scale);
        }

        private void DrawMatchPointAlarm(PlayerId player, float scale)
        {
            var layer = EnsureLayer();
            var root = Ui.Stretch(Ui.Rect("Match Point alarm", layer, typeof(CanvasGroup)));
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0f;
            var reduced = _renderer.ReduceMotion;

            var ribbon = Ui.Rect("Ribbon", root);
            ribbon.anchorMin = new Vector2(0f, 0.5f);
            ribbon.anchorMax = new Vector2(1f, 0.5f);
            ribbon.pivot = new Vector2(0.5f, 0.5f);
            ribbon.anchoredPosition = Vector2.zero;
            var title = Ui.Text("Title", ribbon, _renderer.HeadingFont, AlarmTitleSize, CardPalette.Attack, TextAlignmentOptions.Center,
                $"{_renderer.NameOf(player).ToUpperInvariant()} · MATCH POINT");
            title.enableAutoSizing = false;
            title.characterSpacing = AlarmLetterSpacing;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Overflow;
            var subtitle = Ui.Text("Subtitle", ribbon, _renderer.BodyFont, Tokens.Type.Lead, Tokens.Colors.Text, TextAlignmentOptions.Center,
                "One more Complete System wins the game.");
            subtitle.enableAutoSizing = false;
            subtitle.textWrappingMode = TextWrappingModes.NoWrap;
            subtitle.overflowMode = TextOverflowModes.Overflow;
            // On a narrow screen the title shrinks so it and the warning sign beside it fit the width.
            var room = layer.rect.width - 2f * AlarmMargin - 2f * AlarmSignRoom * AlarmTitleSize;
            if (title.preferredWidth > room) title.fontSize = Mathf.Max(title.fontSize * room / title.preferredWidth, Tokens.Type.Caption);
            subtitle.fontSize = Mathf.Min(subtitle.fontSize, title.fontSize * 0.7f);
            var titleHeight = title.preferredHeight;
            var subtitleHeight = subtitle.preferredHeight;
            ribbon.sizeDelta = new Vector2(0f, titleHeight + AlarmTextGap + subtitleHeight);
            PlaceInRibbon(title.rectTransform, 1f, titleHeight);
            PlaceInRibbon(subtitle.rectTransform, 0f, subtitleHeight);
            AddWarningSign(ribbon, title.preferredWidth, titleHeight);

            var lines = new List<(RectTransform Line, bool Horizontal)>();
            CanvasGroup sweepGroup = null;
            if (!reduced)
            {
                var sweep = Ui.Stretch(Ui.Rect("Sweep", root, typeof(CanvasGroup)));
                sweepGroup = sweep.GetComponent<CanvasGroup>();
                sweepGroup.blocksRaycasts = false;
                sweepGroup.interactable = false;
                lines.Add((SweepLine(sweep, new Vector2(0f, 1f), Vector2.down), true));
                lines.Add((SweepLine(sweep, new Vector2(1f, 1f), Vector2.left), false));
                lines.Add((SweepLine(sweep, new Vector2(1f, 0f), Vector2.up), true));
                lines.Add((SweepLine(sweep, new Vector2(0f, 0f), Vector2.right), false));
            }

            Run(Sequence.Create(Tween.Custom(0f, 1f, AlarmDuration * scale, t =>
                {
                    if (root == null) return;
                    group.alpha = Mathf.Min(t / AlarmFadeIn, (1f - t) / (1f - AlarmHoldEnd), 1f);
                    if (reduced) return;
                    var progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / AlarmSweepEnd));
                    var size = layer.rect.size;
                    foreach (var (line, horizontal) in lines)
                        if (line != null) line.sizeDelta = horizontal ? new Vector2(size.x * progress, AlarmLine) : new Vector2(AlarmLine, size.y * progress);
                    sweepGroup.alpha = Mathf.Clamp01((AlarmSweepFadeEnd - t) / (AlarmSweepFadeEnd - AlarmSweepEnd));
                    title.maxVisibleCharacters = Mathf.CeilToInt(title.text.Length * Mathf.Clamp01(t / AlarmWriteEnd));
                }, Ease.Linear))
                .ChainCallback(() => Destroy(root)));
        }

        private static void PlaceInRibbon(RectTransform text, float edge, float height)
        {
            text.anchorMin = new Vector2(0f, edge);
            text.anchorMax = new Vector2(1f, edge);
            text.pivot = new Vector2(0.5f, edge);
            text.anchoredPosition = Vector2.zero;
            text.sizeDelta = new Vector2(0f, height);
        }

        // A warning sign beside the title: the fonts have no warning glyph, so it is a red diamond with a mark in it.
        private void AddWarningSign(RectTransform ribbon, float titleWidth, float titleHeight)
        {
            var sign = Ui.Rect("Warning", ribbon);
            sign.anchorMin = sign.anchorMax = new Vector2(0.5f, 1f);
            sign.pivot = new Vector2(0.5f, 0.5f);
            sign.sizeDelta = new Vector2(titleHeight, titleHeight);
            sign.anchoredPosition = new Vector2(-(titleWidth / 2f + titleHeight), -titleHeight / 2f);
            var diamond = Ui.Panel("Diamond", sign, CardPalette.Attack);
            Ui.Stretch(diamond.rectTransform, titleHeight * 0.15f, titleHeight * 0.15f, titleHeight * 0.15f, titleHeight * 0.15f);
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var mark = Ui.Text("Mark", sign, _renderer.HeadingFont, AlarmTitleSize * 0.7f, Tokens.Colors.Background, TextAlignmentOptions.Center, "!",
                scaled: false);
            mark.overflowMode = TextOverflowModes.Overflow;
            Ui.Stretch(mark.rectTransform);
        }

        // One edge line of the sweep with its soft halo, growing from the corner it starts at along the edge; inward points into the screen.
        private static RectTransform SweepLine(RectTransform parent, Vector2 corner, Vector2 inward)
        {
            var line = Ui.Panel("Line", parent, CardPalette.Attack);
            var rect = line.rectTransform;
            rect.anchorMin = rect.anchorMax = corner;
            rect.pivot = corner;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, AlarmLine);
            var halo = Ui.Panel("Halo", rect, CardPalette.WithAlpha(CardPalette.Attack, AlarmHaloOpacity));
            Ui.Stretch(halo.rectTransform);
            // The halo reaches into the screen from the line: along the edge's width for a top or bottom line, its height for a side line.
            if (inward.y != 0f)
            {
                halo.rectTransform.offsetMin = new Vector2(0f, inward.y < 0f ? -AlarmHalo : 0f);
                halo.rectTransform.offsetMax = new Vector2(0f, inward.y > 0f ? AlarmHalo : 0f);
            }
            else
            {
                halo.rectTransform.offsetMin = new Vector2(inward.x < 0f ? -AlarmHalo : 0f, 0f);
                halo.rectTransform.offsetMax = new Vector2(inward.x > 0f ? AlarmHalo : 0f, 0f);
            }
            return rect;
        }

        // Confetti falling over the whole screen from above its top edge, each piece with its own start, speed, sway and spin.
        // One tween moves them all; the pieces are plain images, so it stays cheap on WebGL and mobile.
        private void Confetti(float scale)
        {
            var layer = EnsureLayer();
            var root = Ui.Stretch(Ui.Rect("Confetti", layer));
            var pieces = new RectTransform[ConfettiPieces];
            var colours = new[] { Tokens.Colors.Accent, CardPalette.Crystal, Tokens.Colors.Danger, Color.white };
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = Ui.Panel("Piece", root, colours[i % colours.Length]);
                var rect = piece.rectTransform;
                rect.sizeDelta = new Vector2(ConfettiPieceWidth, ConfettiPieceHeight);
                rect.anchoredPosition = new Vector2(0f, 100000f); // out of sight until its turn
                pieces[i] = rect;
            }

            var duration = ConfettiDuration * scale;
            Run(Sequence.Create(Tween.Custom(0f, 1f, duration, t =>
                {
                    if (root == null) return;
                    var size = root.rect.size;
                    for (var i = 0; i < pieces.Length; i++)
                    {
                        if (pieces[i] == null) return;
                        // A fixed spread over the width; the golden-ratio steps keep neighbouring pieces apart.
                        var share = i / (float)pieces.Length;
                        var delay = (i * ConfettiDelayStep % 1f) * ConfettiStagger;
                        var fall = 1f - ConfettiStagger;
                        var progress = Mathf.Clamp01((t - delay) / fall);
                        var x = ((i * ConfettiSpreadStep) % 1f - 0.5f) * size.x + Mathf.Sin(progress * ConfettiSwayFrequency + i) * ConfettiSway;
                        var y = Mathf.Lerp(size.y / 2f + ConfettiPieceHeight, -size.y / 2f - ConfettiPieceHeight, progress * (ConfettiSlowestFall + (1f - ConfettiSlowestFall) * share));
                        pieces[i].anchoredPosition = new Vector2(x, y);
                        pieces[i].localRotation = Quaternion.Euler(0f, 0f, progress * (ConfettiSpin + ConfettiSpinExtra * (i % ConfettiSpinVariants)) * (i % 2 == 0 ? 1f : -1f));
                    }
                }, Ease.Linear))
                .ChainCallback(() => Destroy(root)));
        }

        // Two rings expanding from the middle of the area and fading, the second a beat behind: a Planet Group igniting.
        private void Rings(RectTransform area, float scale)
        {
            var root = Root("Rings", area, out var group);
            var rings = new RectTransform[RingCount];
            for (var i = 0; i < rings.Length; i++)
            {
                var ring = Ui.Panel("Ring", root, Tokens.Colors.Accent, _renderer.RingSprite);
                ring.type = Image.Type.Simple;
                ring.raycastTarget = false;
                rings[i] = ring.rectTransform;
                rings[i].anchorMin = rings[i].anchorMax = new Vector2(0.5f, 0.5f);
                rings[i].sizeDelta = new Vector2(RingSize, RingSize);
                rings[i].localScale = Vector3.zero;
            }
            var duration = RingsDuration * scale;
            Run(Sequence.Create(Tween.Custom(0f, 1f, duration, t =>
                {
                    if (root == null) return;
                    for (var i = 0; i < rings.Length; i++)
                    {
                        var p = Mathf.Clamp01((t - i * RingsStagger) / (1f - RingsStagger * (rings.Length - 1)));
                        var size = Mathf.Lerp(RingsStartScale, RingsGrow, 1f - (1f - p) * (1f - p));
                        rings[i].localScale = p <= 0f ? Vector3.zero : new Vector3(size, size, 1f);
                        var image = rings[i].GetComponent<Image>();
                        image.color = CardPalette.WithAlpha(Tokens.Colors.Accent, p <= 0f ? 0f : 1f - p);
                    }
                }, Ease.Linear))
                .ChainCallback(() => Destroy(root)));
        }

        // The completion title pops in, holds, then shrinks into its owner's counter. Reduce Motion only fades it.
        private void StarFlight(FeedbackCue cue, float scale)
        {
            var owner = cue.Player ?? _renderer.Viewer;
            var layer = EnsureLayer();
            var root = Ui.Rect("System Complete", layer, typeof(CanvasGroup));
            var canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            var colour = cue.System.HasValue ? CardPalette.SystemColour(cue.System.Value) : Tokens.Colors.Accent;
            var title = Ui.Text("Title", root, _renderer.HeadingFont, Tokens.Type.Caption, colour,
                TextAlignmentOptions.Center, "SYSTEM COMPLETE");
            title.characterSpacing = 6f;
            var name = Ui.Text("System", root, _renderer.HeadingFont, Tokens.Type.Heading, Tokens.Colors.Text,
                TextAlignmentOptions.Center, cue.System.HasValue ? StarSystems.Get(cue.System.Value).Name.ToUpperInvariant() : "");
            var width = Mathf.Max(620f, title.preferredWidth + 48f, name.preferredWidth + 48f);
            var titleHeight = title.preferredHeight;
            var nameHeight = name.preferredHeight;
            root.sizeDelta = new Vector2(width, titleHeight + nameHeight + 36f);
            var strip = Ui.Panel("Strip", root, CardPalette.WithAlpha(Tokens.Colors.Background, 0.9f));
            Ui.Stretch(strip.rectTransform);
            strip.transform.SetAsFirstSibling();
            var glass = Ui.Panel("Glass", root, CardPalette.WithAlpha(colour, 0.18f), Surfaces.Glass);
            Ui.Stretch(glass.rectTransform);
            glass.transform.SetSiblingIndex(1);
            AddBar(root, colour, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, BannerEdge));
            AddBar(root, colour, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, BannerEdge));
            Ui.Place(title.rectTransform, 24f, 12f, width - 48f, titleHeight);
            Ui.Place(name.rectTransform, 24f, titleHeight + 18f, width - 48f, nameHeight);
            var reduced = _renderer.ReduceMotion;
            var size = Mathf.Min(1f, (layer.rect.width - 48f) / width) * (owner == _renderer.Viewer ? 1f : 0.5f);
            var pod = _renderer.CommPodOf(owner);
            var start = owner == _renderer.Viewer || pod == null ? Centre(layer) : Centre(pod);
            // Keep the strip clear of the Comm Pods, including their Last Move Tags and tabs.
            var belowPods = GameAreas.LocalRect(layer, _renderer.CommPodRow).yMin - Tokens.Space.S;
            var local = layer.InverseTransformPoint(start);
            var halfWidth = width * size / 2f;
            local.x = Mathf.Clamp(local.x, layer.rect.xMin + halfWidth, layer.rect.xMax - halfWidth);
            local.y = Mathf.Min(local.y, belowPods - root.rect.height * size / 2f);
            start = layer.TransformPoint(local);
            root.position = start;
            root.localScale = Vector3.one * size * (reduced ? 1f : 0.85f);
            canvasGroup.alpha = 0f;
            var duration = CompletionDuration * scale;
            var completion = Sequence.Create(Tween.Custom(0f, 1f, duration, t =>
                {
                    if (root == null) return;
                    canvasGroup.alpha = Mathf.Min(t / CompletionPopEnd, (1f - t) / (1f - CompletionHoldEnd), 1f);
                    if (reduced) return;
                    var flight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CompletionHoldEnd, 1f, t));
                    var target = _renderer.CounterOf(owner);
                    var pop = Mathf.SmoothStep(0.85f, 1f, t / CompletionPopEnd);
                    var currentSize = size * Mathf.Lerp(pop, 0.08f, flight);
                    root.localScale = Vector3.one * currentSize;
                    if (target != null)
                    {
                        var position = layer.InverseTransformPoint(Vector3.Lerp(start, Centre(target), flight));
                        position.y = Mathf.Min(position.y, belowPods - root.rect.height * currentSize / 2f);
                        root.position = layer.TransformPoint(position);
                    }
                }, Ease.Linear))
                .ChainCallback(() =>
                {
                    Land(owner, _renderer.CounterOf(owner), scale);
                    Destroy(root);
                });
            _completing.RemoveAll(s => !s.isAlive);
            _completing.Add(completion);
            Run(completion);
        }

        // "+N Planet" rising from the Planet Group that gained the Planets.
        private void PlanetGain(RectTransform area, int amount, float scale)
        {
            if (amount <= 0) return;
            var root = Root("Planet gain", area, out var group);
            root.sizeDelta = new Vector2(PopUpWidth, PopUpHeight);
            var text = Ui.Text("Amount", root, _renderer.HeadingFont, PopUpSize, Tokens.Colors.Accent,
                TextAlignmentOptions.Center, $"+{amount} Planet");
            text.overflowMode = TextOverflowModes.Overflow;
            Ui.Stretch(text.rectTransform);
            var start = root.position;
            Run(Sequence.Create(Tween.Custom(0f, 1f, PopUpDuration * scale, t =>
                {
                    if (root == null) return;
                    root.position = start + Vector3.up * (PopUpRise * t * root.lossyScale.y);
                    group.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                }, Ease.OutCubic))
                .ChainCallback(() => Destroy(root)));
        }

        // A star leaving the counter of a Complete System that was broken: it flies from the counter to the group and fades
        // there, and the counter shows one less. Reduce Motion keeps the flight.
        private void StarLoss(FeedbackCue cue, RectTransform to, float scale)
        {
            var owner = cue.Player ?? _renderer.Viewer;
            var layer = EnsureLayer();
            var root = Ui.Rect("Star", layer, typeof(CanvasGroup));
            var canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            root.sizeDelta = new Vector2(StarSize, StarSize);
            var image = Ui.Panel("Star", root, Tokens.Colors.Accent, _renderer.StarSprite);
            image.raycastTarget = false;
            Ui.Stretch(image.rectTransform);
            var start = Centre(_renderer.LeavingCounterOf(owner));
            root.position = start;
            _renderer.DarkenLeavingStar(owner);
            var end = Centre(to);
            var arc = Vector3.up * (StarArc * layer.lossyScale.y);
            Run(Sequence.Create(Tween.Custom(0f, 1f, StarDuration * scale, t =>
                {
                    if (root == null) return;
                    var eased = t * t * (3f - 2f * t);
                    root.position = Vector3.Lerp(start, end, eased) + arc * Mathf.Sin(t * Mathf.PI);
                    canvasGroup.alpha = 1f - t * t;
                }, Ease.Linear))
                .ChainCallback(() => Destroy(root)));
        }

        // The star lands: the viewer's next HUD star lights, or an opponent's Comm Pod does and its glow fades; Reduce Motion keeps
        // the light and leaves out the punch.
        private void Land(PlayerId owner, RectTransform counter, float scale)
        {
            if (owner == _renderer.Viewer)
            {
                _renderer.LightNextStar();
            }
            else
            {
                var glow = _renderer.LightCommPod(owner);
                if (glow != null)
                {
                    var lit = glow.color.a;
                    Run(Sequence.Create(Tween.Custom(1f, 0f, LitFadeDuration * scale, t =>
                    {
                        if (glow != null) glow.color = CardPalette.WithAlpha(Tokens.Colors.Accent, lit * t);
                    }, Ease.InQuad)));
                }
            }
            Punch(counter, scale);
        }

        private void Punch(RectTransform target, float scale)
        {
            if (target != null && !_renderer.ReduceMotion)
                Run(Sequence.Create(Tween.Scale(target, Vector3.one * LandPunch, Vector3.one, LandDuration * scale, Ease.OutBack)));
        }

        // The Tax pill keeps what it showed until the star lands, then shows the Tax now with a small pop.
        private void TaxUpdate(FeedbackCue cue, float scale, bool waitsForStar)
        {
            if (!cue.Player.HasValue || !cue.System.HasValue) return;
            var player = cue.Player.Value;
            var system = cue.System.Value;
            var zone = cue.GroupIndex;
            void ShowTax()
            {
                _renderer.ShowTaxNow(cue);
                Punch(_renderer.PlanetGroupOf(player, system, zone), scale);
            }

            if (waitsForStar)
                Run(Sequence.Create().ChainDelay(CompletionDuration * scale).ChainCallback(ShowTax));
            else
                ShowTax();
        }

        private static void Destroy(RectTransform root)
        {
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
