using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The viewer's Table on the Game scene as the Orbit Rail: its nodes, their popovers and the hint of an empty rail.</summary>
    public class OrbitRailScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private IEnumerator OpenGame(string scenario, int playerCount = 2)
        {
            var seats = Enumerable.Repeat(SeatKind.HumanPlayer, playerCount).ToArray();
            GameLaunch.Setup = new GameSetup(Scenarios.Find(scenario), openHands: true, seats: seats);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            yield return null;
        }

        private static ScreenRenderer Renderer() => Object.FindFirstObjectByType<ScreenRenderer>();

        private static Vector2 ScreenCentre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        private IEnumerator Click(Vector2 at)
        {
            Set(_mouse.position, at);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static string[] TextsIn(Transform root) => root.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();

        private static TMP_Text TextNamed(Transform root, string name) => root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name);

        [UnityTest]
        public IEnumerator TheRail_ShowsOneNodePerPlanetGroup_WithItsNamePlanetsAndTaxAsAmountWithTheCutGem()
        {
            yield return OpenGame(Scenarios.TablesInPlay, 3);

            var node = Renderer().RailNodes.Single();

            var name = TextNamed(node, "System");
            Assert.AreEqual("Orion", name.text);
            Assert.AreEqual(CardPalette.SystemColour(StarSystemId.Orion), name.color, "The name is in the Star System's colour.");
            Assert.AreEqual("3/4", TextNamed(node, "Held").text);
            Assert.AreEqual(Crystals.Format(3), TextNamed(node, "Amount").text);
            Assert.AreEqual(3, node.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i => i.name == "Planet"), "Three Planets are filled.");
            Assert.AreEqual(1, node.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i => i.name == "Empty"), "One Planet is missing.");
            Assert.IsFalse(TextsIn(node).Any(t => t.Contains("Kr") || t.Contains(" Cr")), "Money is an amount with the Cut Gem.");
        }

        [UnityTest]
        public IEnumerator ACompleteSystem_CarriesAStar_AndANodeWithAddOns_IsMarked_ByTheirTaxIncludingTheAddOns()
        {
            yield return OpenGame(Scenarios.OneMoveFromWinning);

            var nodes = Renderer().RailNodes;

            Assert.AreEqual(3, nodes.Count);
            CollectionAssert.AreEqual(new[] { "Lyra", "Phoenix", "Draco" }, nodes.Select(n => TextNamed(n, "System").text));
            CollectionAssert.AreEqual(new[] { true, true, false }, nodes.Select(n => n.Find("Star") != null));
            CollectionAssert.AreEqual(new[] { true, false, false }, nodes.Select(n => n.Find("Add-ons") != null));
            Assert.AreEqual(Crystals.Format(2 + CoreInfo.SpaceStationTax), TextNamed(nodes[0], "Amount").text);
            Assert.AreEqual(Crystals.Format(2), TextNamed(nodes[1], "Amount").text);
        }

        [UnityTest]
        public IEnumerator TheUnassignedRoguePlanets_ShareOneNode_WithTheirCount_AndNoTax()
        {
            yield return OpenGame(Scenarios.PlanetsToPlace);

            var nodes = Renderer().RailNodes;

            Assert.AreEqual(2, nodes.Count);
            Assert.AreEqual("Node Unassigned", nodes[1].name);
            Assert.AreEqual("1 Rogue Planet", TextNamed(nodes[1], "Detail").text);
            Assert.IsNull(nodes[1].Find("Tax"), "Unassigned Rogue Planets demand no Tax.");
            Assert.IsNotNull(Renderer().DropAreaOf(DropZone.OfUnassignedRoguePlanet(0)));
        }

        [UnityTest]
        public IEnumerator AnEmptyRail_ShowsThreeSystemPlaces_AndTheFirstGroupUsesOne()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            var renderer = Renderer();

            Assert.IsEmpty(renderer.RailNodes);
            Assert.IsNotNull(renderer.RailMap.Find("System place 1"));
            Assert.IsNotNull(renderer.RailMap.Find("System place 2"));
            Assert.IsNotNull(renderer.RailMap.Find("System place 3"));

            renderer.Render(HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true).Screen, false);
            yield return null;

            Assert.IsNull(renderer.RailMap.Find("System place 1"));
            Assert.IsNotNull(renderer.RailMap.Find("System place 2"));
            Assert.IsNotNull(renderer.RailMap.Find("System place 3"));
            Assert.IsNotEmpty(renderer.RailNodes);
        }

        [UnityTest]
        public IEnumerator TouchingANode_OpensItsPopoverWithCardsAndTaxLadder_TouchingItAgainOrElsewhereClosesIt()
        {
            yield return OpenGame(Scenarios.TablesInPlay, 3);
            var renderer = Renderer();
            Assert.IsNull(renderer.RailPopover);

            yield return Click(ScreenCentre(renderer.RailNodes[0]));

            var popover = renderer.RailPopover;
            Assert.IsNotNull(popover);
            Assert.AreEqual(3, popover.GetComponentsInChildren<CardView>().Count(), "Its Planets are shown.");
            Assert.AreEqual("3 Planets  " + Crystals.Format(3), TextNamed(popover.Find("Current"), "Amount").text);
            var steps = popover.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Amount").Select(t => t.text).ToArray();
            Assert.AreEqual(4, steps.Length);
            for (var step = 0; step < 4; step++) StringAssert.EndsWith(Crystals.Format(step + 1), steps[step]);
            Assert.AreEqual($"Tax now  {Crystals.Format(3)}", TextNamed(popover, "Now").text);
            var nodeTop = renderer.RailNodes[0].TransformPoint(new Vector3(0f, renderer.RailNodes[0].rect.yMax, 0f)).y;
            Assert.GreaterOrEqual(popover.TransformPoint(new Vector3(0f, popover.rect.yMin, 0f)).y, nodeTop - 0.5f, "The popover lies above the node.");

            yield return Click(ScreenCentre(renderer.RailNodes[0]));
            Assert.IsNull(renderer.RailPopover, "Touching the node again closes it.");

            yield return Click(ScreenCentre(renderer.RailNodes[0]));
            Assert.IsNotNull(renderer.RailPopover);
            var background = (RectTransform)renderer.GetComponent<Canvas>().transform;
            var elsewhere = RectTransformUtility.WorldToScreenPoint(null, background.TransformPoint(
                new Vector2(background.rect.xMin + 8f, background.rect.yMin + 8f)));
            Assert.IsFalse(RectTransformUtility.RectangleContainsScreenPoint(renderer.RailPopover, elsewhere),
                $"The outside-click point {elsewhere} must be outside the popover.");
            Assert.IsFalse(renderer.RailNodes.Any(node => RectTransformUtility.RectangleContainsScreenPoint(node, elsewhere)),
                "The background point must also be outside every node.");
            yield return Click(elsewhere);
            Assert.IsNull(renderer.RailPopover, "Touching elsewhere closes it.");
        }

        [UnityTest]
        public IEnumerator ThePopoverOfANodeWithAddOns_ListsThemInTheTaxLadder()
        {
            yield return OpenGame(Scenarios.OneMoveFromWinning);
            var renderer = Renderer();

            yield return Click(ScreenCentre(renderer.RailNodes[0]));

            var popover = renderer.RailPopover;
            Assert.AreEqual(3, popover.GetComponentsInChildren<CardView>().Count(), "Two Planets and the Space Station.");
            StringAssert.Contains("Space Station", TextNamed(popover, "Add-on").text);
            Assert.AreEqual($"Tax now  {Crystals.Format(2 + CoreInfo.SpaceStationTax)}", TextNamed(popover, "Now").text);
        }
    }
}
