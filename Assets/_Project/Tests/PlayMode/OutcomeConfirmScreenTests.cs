using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The outcome confirmations on the real game screen, in both device layouts.</summary>
    public class OutcomeConfirmScreenTests : PlayModeInputFixture
    {
        [TearDown]
        public void Cleanup() => GameLaunch.Setup = null;

        [UnityTest] public IEnumerator EmptyBountyInLandscape() => Check(false, false);
        [UnityTest] public IEnumerator EmptyBountyInPortrait() => Check(false, true);
        [UnityTest] public IEnumerator DualMoveInLandscape() => Check(true, false);
        [UnityTest] public IEnumerator DualMoveInPortrait() => Check(true, true);

        private static IEnumerator Check(bool dual, bool portrait)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToPlace), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var dimensions = portrait ? new Vector2Int(1080, 2340) : new Vector2Int(1920, 1080);
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                dimensions, new Rect(Vector2.zero, dimensions));
            Canvas.ForceUpdateCanvases();
            Object.FindFirstObjectByType<ScreenRenderer>().Render(CreateSession(dual).Screen, false);
            Canvas.ForceUpdateCanvases();
            AssertDialog(dual);
        }

        internal static HotSeatSession CreateSession(bool dual)
        {
            var p0 = new PlayerId(0);
            var p1 = new PlayerId(1);
            HotSeatSession session;
            if (!dual)
            {
                session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true);
                session.SelectCard(session.Screen.Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId);
                session.ChoosePlay(0);
                return session;
            }
            var rest = DeckFactory.CreateDeck().ToList();
            var deck = new CardDefinition[rest.Count];
            var ids = new[] { "dual.phoenix-orion", "planet.orion", "planet.phoenix" };
            for (var i = 0; i < ids.Length; i++)
            {
                var card = rest.First(c => c.Id == ids[i]);
                rest.Remove(card);
                deck[i * 2] = card;
            }
            for (int i = 0, next = 0; i < deck.Length; i++)
                if (deck[i] == null) deck[i] = rest[next++];
            var game = Game.Create(2, deck, new Pcg32(1));
            foreach (var id in ids)
            {
                var card = game.ViewFor(p0).Hand.First(c => c.Definition.Id == id);
                var system = id == "planet.phoenix" ? StarSystemId.Phoenix : StarSystemId.Orion;
                Assert.IsTrue(game.Execute(new PlacePlanet(p0, card.InstanceId, system)).Accepted);
            }
            Assert.IsTrue(game.Execute(new EndTurn(p0, forced: true)).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(p1, forced: true)).Accepted);
            session = HotSeatSession.Start(game, openHands: true);
            session.SelectCard(session.Screen.View.Tables[p0].SelectMany(g => g.Cards)
                .First(c => c.Definition.Kind == CardKind.DualPlanet).InstanceId);
            return session;
        }

        internal static void AssertDialog(bool dual)
        {
            var label = dual ? "MOVE" : "CHARGE ANYWAY";
            Assert.IsTrue(Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Any(b => b.isActiveAndEnabled && b.LabelText() == label && b.interactable));
            var outcome = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Single(t => t.isActiveAndEnabled && t.name == "Confirmation outcome");
            StringAssert.Contains(dual ? "Uses 1 play · 2 plays left after." : "The card and a play are still spent.", outcome.text);
            var dialog = outcome.transform.parent;
            foreach (var text in dialog.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate();
                Assert.IsFalse(text.isTextOverflowing, $"{text.name} fits: {text.text}");
            }
            if (dual)
            {
                CollectionAssert.IsSubsetOf(new[] { "Orion 2/4 → 1/4", "Phoenix 1/2 → 2/2" },
                    dialog.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray());
                var pill = dialog.GetComponentsInChildren<Image>().Single(i => i.name == "Complete pill");
                Assert.AreEqual(CardPalette.SystemColour(StarSystemId.Phoenix), pill.color);
            }
        }
    }
}
