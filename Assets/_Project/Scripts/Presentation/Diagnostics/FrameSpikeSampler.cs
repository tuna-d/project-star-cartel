using System;
using System.Globalization;
using System.Text;

namespace StarCartel.Presentation
{
    /// <summary>The parts of a frame the spike log measures. <see cref="Cards"/> happens inside <see cref="Render"/>.</summary>
    public enum FramePart
    {
        /// <summary>The whole <c>ScreenRenderer.Render</c> call.</summary>
        Render,
        /// <summary>Creating one card view: <c>Instantiate</c> plus filling in the card. Each sample counts one card created.</summary>
        Cards,
        /// <summary><c>Canvas.ForceUpdateCanvases</c>, the synchronous layout and text mesh rebuild.</summary>
        Canvas,
        /// <summary>The AI Player's decision (<c>policy.Decide</c>).</summary>
        AIDecision,
    }

    /// <summary>One frame that went over <see cref="FrameSpikeSampler.BudgetMs"/> and what it was spent on.</summary>
    public sealed class FrameSpike
    {
        public long Frame { get; }
        public double Milliseconds { get; }
        public double RenderMs { get; }
        public double CardsMs { get; }
        public double CanvasMs { get; }
        public double AIMs { get; }
        public int CardsCreated { get; }
        /// <summary>How many garbage collections ran during the frame.</summary>
        public int GcCollections { get; }
        /// <summary>The time the collections took, from the profiler; 0 when it could not be read.</summary>
        public double GcMs { get; }

        /// <summary>What the named parts do not explain: the frame minus render, canvas rebuild and AI decision (cards are inside render).</summary>
        public double OtherMs => Math.Max(0d, Milliseconds - RenderMs - CanvasMs - AIMs);

        public FrameSpike(long frame, double milliseconds, double renderMs, double cardsMs, double canvasMs, double aiMs,
            int cardsCreated, int gcCollections, double gcMs)
        {
            Frame = frame;
            Milliseconds = milliseconds;
            RenderMs = renderMs;
            CardsMs = cardsMs;
            CanvasMs = canvasMs;
            AIMs = aiMs;
            CardsCreated = cardsCreated;
            GcCollections = gcCollections;
            GcMs = gcMs;
        }

        /// <summary>One greppable line: <c>[Frame spike] frame=812 ms=41.3 render=22.0 cards=14.5 (n=31) canvas=9.1 gc=1 (3.2) ai=0.0 other=10.2</c>.</summary>
        public override string ToString() => string.Format(CultureInfo.InvariantCulture,
            "[Frame spike] frame={0} ms={1:0.0} render={2:0.0} cards={3:0.0} (n={4}) canvas={5:0.0} gc={6} ({7:0.0}) ai={8:0.0} other={9:0.0}",
            Frame, Milliseconds, RenderMs, CardsMs, CardsCreated, CanvasMs, GcCollections, GcMs, AIMs, OtherMs);
    }

    /// <summary>
    /// Collects what the parts of each frame cost and flags the frames over budget, for the development-build frame-spike
    /// log (<see cref="FrameSpikeLog"/>). Pure bookkeeping: the caller times the parts and the frame, and gets a
    /// <see cref="FrameSpike"/> back when the frame went over budget. Also totals a game for <see cref="Summary"/>:
    /// the spikes per AI turn, the worst frame and each part's share of the time spent in spike frames.
    /// </summary>
    public sealed class FrameSpikeSampler
    {
        /// <summary>A frame longer than this is a spike: a little over the 16.7 ms of 60 fps, so a vsynced frame is not one.</summary>
        public const double BudgetMs = 20d;

        private readonly double[] _partMs = new double[Enum.GetValues(typeof(FramePart)).Length];
        private int _cardsCreated;

        private long _frames;
        private int _spikes;
        private int _aiTurns;
        private double _worstMs;
        private long _worstFrame;
        private double _spikeMs, _renderMs, _cardsMs, _canvasMs, _aiMs, _gcMs;
        private int _cardsCreatedInSpikes;
        private int _gcCollectionsInSpikes;

        public int Spikes => _spikes;
        public int AITurns => _aiTurns;
        public long Frames => _frames;
        public double WorstFrameMs => _worstMs;

        /// <summary>Adds <paramref name="milliseconds"/> to <paramref name="part"/> for the frame in progress; a <see cref="FramePart.Cards"/> sample is one card created.</summary>
        public void Add(FramePart part, double milliseconds)
        {
            _partMs[(int)part] += milliseconds;
            if (part == FramePart.Cards) _cardsCreated++;
        }

        public void AITurnStarted() => _aiTurns++;

        /// <summary>Starts the totals over, for a new game. The frame in progress keeps what it has.</summary>
        public void ResetTotals()
        {
            _frames = 0;
            _spikes = 0;
            _aiTurns = 0;
            _worstMs = 0d;
            _worstFrame = 0;
            _spikeMs = _renderMs = _cardsMs = _canvasMs = _aiMs = _gcMs = 0d;
            _cardsCreatedInSpikes = 0;
            _gcCollectionsInSpikes = 0;
        }

        /// <summary>Drops what the frame in progress collected, for a frame that is not to count (a scene load).</summary>
        public void DiscardFrame()
        {
            Array.Clear(_partMs, 0, _partMs.Length);
            _cardsCreated = 0;
        }

        /// <summary>Closes the frame in progress; the spike if it went over <see cref="BudgetMs"/>, else null.</summary>
        public FrameSpike EndFrame(long frame, double frameMilliseconds, int gcCollections = 0, double gcMilliseconds = 0d)
        {
            var spike = new FrameSpike(frame, frameMilliseconds, _partMs[(int)FramePart.Render], _partMs[(int)FramePart.Cards],
                _partMs[(int)FramePart.Canvas], _partMs[(int)FramePart.AIDecision], _cardsCreated, gcCollections, gcMilliseconds);
            DiscardFrame();
            _frames++;
            if (frameMilliseconds > _worstMs)
            {
                _worstMs = frameMilliseconds;
                _worstFrame = frame;
            }
            if (frameMilliseconds <= BudgetMs) return null;
            _spikes++;
            _spikeMs += frameMilliseconds;
            _renderMs += spike.RenderMs;
            _cardsMs += spike.CardsMs;
            _canvasMs += spike.CanvasMs;
            _aiMs += spike.AIMs;
            _gcMs += spike.GcMs;
            _cardsCreatedInSpikes += spike.CardsCreated;
            _gcCollectionsInSpikes += spike.GcCollections;
            return spike;
        }

        /// <summary>
        /// The game's totals as lines: frames, spikes, spikes per AI turn, worst frame, and each part's share of the time
        /// spent in spike frames. Cards are inside render and GC can happen inside any part, so the shares do not add up
        /// to 100%; "other" is what render, canvas and AI decision leave of the frame.
        /// </summary>
        public string Summary()
        {
            var perTurn = _aiTurns > 0 ? (double)_spikes / _aiTurns : 0d;
            var other = Math.Max(0d, _spikeMs - _renderMs - _canvasMs - _aiMs);
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture,
                "[Frame spike summary] frames={0} spikes={1} aiTurns={2} spikesPerAITurn={3:0.00} worstMs={4:0.0} (frame {5}) budgetMs={6:0.0}",
                _frames, _spikes, _aiTurns, perTurn, _worstMs, _worstFrame, BudgetMs);
            text.AppendFormat(CultureInfo.InvariantCulture,
                "\n[Frame spike summary] share of spike time ({0:0.0} ms): render={1} cards={2} (created {3}) canvas={4} gc={5} (collections {6}) ai={7} other={8}",
                _spikeMs, Share(_renderMs), Share(_cardsMs), _cardsCreatedInSpikes, Share(_canvasMs), Share(_gcMs), _gcCollectionsInSpikes,
                Share(_aiMs), Share(other));
            return text.ToString();
        }

        private string Share(double part) =>
            _spikeMs > 0d ? string.Format(CultureInfo.InvariantCulture, "{0:0}%", part / _spikeMs * 100d) : "n/a";
    }
}
