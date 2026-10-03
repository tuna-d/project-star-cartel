using NUnit.Framework;
using StarCartel.EditorTools;

namespace StarCartel.Tests
{
    /// <summary>
    /// <see cref="CardIconCheck"/> on the scenes as they are saved: a scene that shows cards reaches every card's icon,
    /// which the v0.4 build's Game scene did not.
    /// </summary>
    public class CardIconCheckTests
    {
        [Test]
        public void GameScene_ReachesEveryCardIcon()
        {
            CollectionAssert.IsEmpty(CardIconCheck.Problems(GameSceneBuilder.ScenePath));
        }

        [Test]
        public void CardPreviewScene_ReachesEveryCardIcon()
        {
            CollectionAssert.IsEmpty(CardIconCheck.Problems(CardPreviewSceneBuilder.ScenePath));
        }

        [Test]
        public void SceneWithoutCards_HasNoProblems()
        {
            CollectionAssert.IsEmpty(CardIconCheck.Problems(MainMenuSceneBuilder.ScenePath));
        }
    }
}
