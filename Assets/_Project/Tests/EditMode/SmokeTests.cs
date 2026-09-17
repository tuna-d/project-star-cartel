using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class SmokeTests
    {
        [Test]
        public void GameCoreAssembly_IsReachableFromTests()
        {
            Assert.AreEqual(110, CoreInfo.TotalCardCount);
        }

        [Test]
        public void TurnRules_MatchRulesDocument()
        {
            Assert.AreEqual(2, CoreInfo.CardsDrawnPerTurn);
            Assert.AreEqual(3, CoreInfo.MaxPlaysPerTurn);
            Assert.AreEqual(7, CoreInfo.MaxHandSizeAtTurnEnd);
            Assert.AreEqual(3, CoreInfo.CompleteSystemsToWin);
        }
    }
}
