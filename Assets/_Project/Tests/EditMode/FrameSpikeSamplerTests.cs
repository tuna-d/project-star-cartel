using NUnit.Framework;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    public sealed class FrameSpikeSamplerTests
    {
        [Test]
        public void AFrameWithinBudget_IsNotASpike()
        {
            var sampler = new FrameSpikeSampler();
            Assert.IsNull(sampler.EndFrame(1, FrameSpikeSampler.BudgetMs));
            Assert.AreEqual(0, sampler.Spikes);
            Assert.AreEqual(1, sampler.Frames);
        }

        [Test]
        public void AFrameOverBudget_IsASpikeNamingItsParts()
        {
            var sampler = new FrameSpikeSampler();
            sampler.Add(FramePart.Render, 20d);
            sampler.Add(FramePart.Cards, 6d);
            sampler.Add(FramePart.Cards, 4d);
            sampler.Add(FramePart.Canvas, 8d);
            sampler.Add(FramePart.AIDecision, 5d);

            var spike = sampler.EndFrame(812, 41.3, gcCollections: 1, gcMilliseconds: 3.2);

            Assert.IsNotNull(spike);
            Assert.AreEqual(812, spike.Frame);
            Assert.AreEqual(20d, spike.RenderMs, 1e-9);
            Assert.AreEqual(10d, spike.CardsMs, 1e-9);
            Assert.AreEqual(2, spike.CardsCreated);
            Assert.AreEqual(8d, spike.CanvasMs, 1e-9);
            Assert.AreEqual(5d, spike.AIMs, 1e-9);
            Assert.AreEqual(1, spike.GcCollections);
            // Cards are inside render, so other is the frame less render, canvas and AI.
            Assert.AreEqual(41.3 - 20d - 8d - 5d, spike.OtherMs, 1e-9);
        }

        [Test]
        public void ThePartsOfOneFrame_DoNotLeakIntoTheNext()
        {
            var sampler = new FrameSpikeSampler();
            sampler.Add(FramePart.Render, 30d);
            sampler.EndFrame(1, 40d);

            var next = sampler.EndFrame(2, 40d);

            Assert.AreEqual(0d, next.RenderMs);
            Assert.AreEqual(0, next.CardsCreated);
        }

        [Test]
        public void ADiscardedFrame_LosesItsParts()
        {
            var sampler = new FrameSpikeSampler();
            sampler.Add(FramePart.AIDecision, 30d);
            sampler.DiscardFrame();
            Assert.AreEqual(0d, sampler.EndFrame(1, 40d).AIMs);
        }

        [Test]
        public void TheSpikeLine_IsOneGreppableLineWithEveryPart()
        {
            var spike = new FrameSpike(812, 41.3, 22d, 14.5, 9.1, 0d, 31, 1, 3.2);
            Assert.AreEqual("[Frame spike] frame=812 ms=41.3 render=22.0 cards=14.5 (n=31) canvas=9.1 gc=1 (3.2) ai=0.0 other=10.2",
                spike.ToString());
        }

        [Test]
        public void TheSummary_ReportsSpikesPerAITurn_TheWorstFrame_AndEachPartsShare()
        {
            var sampler = new FrameSpikeSampler();
            sampler.AITurnStarted();
            sampler.AITurnStarted();
            sampler.Add(FramePart.Render, 20d);
            sampler.Add(FramePart.Cards, 10d);
            sampler.EndFrame(1, 40d); // a spike
            sampler.EndFrame(2, 10d); // within budget
            sampler.Add(FramePart.Canvas, 30d);
            sampler.EndFrame(3, 60d); // a spike, the worst frame

            var summary = sampler.Summary();

            StringAssert.Contains("frames=3 spikes=2 aiTurns=2 spikesPerAITurn=1.00 worstMs=60.0 (frame 3)", summary);
            // 100 ms in spike frames: render 20, cards 10, canvas 30, other 100 - 20 - 30 = 50.
            StringAssert.Contains("render=20% cards=10% (created 1) canvas=30% gc=0% (collections 0) ai=0% other=50%", summary);
        }

        [Test]
        public void TheSummary_WithoutSpikes_SaysSoInsteadOfDividingByZero()
        {
            var sampler = new FrameSpikeSampler();
            sampler.EndFrame(1, 10d);
            var summary = sampler.Summary();
            StringAssert.Contains("spikes=0", summary);
            StringAssert.Contains("render=n/a", summary);
        }

        [Test]
        public void ResettingTheTotals_StartsANewGame()
        {
            var sampler = new FrameSpikeSampler();
            sampler.AITurnStarted();
            sampler.EndFrame(1, 40d);
            sampler.ResetTotals();
            Assert.AreEqual(0, sampler.Spikes);
            Assert.AreEqual(0, sampler.AITurns);
            Assert.AreEqual(0, sampler.Frames);
            Assert.AreEqual(0d, sampler.WorstFrameMs);
        }
    }
}
