using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Player Orbs of the Game scene, with a simulated mouse: one orb per opponent in turn order, what a closed orb shows,
    /// opening and closing (independent orbs, or one at a time), the pulse of the active player's orb, and that nothing but what
    /// the Player View allows is drawn.
    /// </summary>
    public class PlayerOrbScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);

        private Mouse _mouse;
        private ScreenRenderer _renderer;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            if (_renderer != null)
            {
                _renderer.OneOrbAtATime = false;
                _renderer.ReduceMotion = false;
            }
        }

        private IEnumerator Open(int players = 3, string[] names = null)
        {
            GameLaunch.Setup = new GameSetup(players, names, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        private IEnumerator Show(Game game, SeatKind[] seats = null, Difficulty[] difficulties = null)
        {
            _renderer.Render(HotSeatSession.Start(game, openHands: true, seats: seats, difficulties: difficulties).Screen, false);
            yield return null;
        }

        /// <summary>The three-player game with tables: Player 2 has a Complete Lyra with both add-ons, Player 3 a Complete Phoenix and 10 in the Vault.</summary>
        /// <summary>One Human Player, who is the viewer, and AI Players: after Player 1's turn it is an opponent's.</summary>
        private static readonly SeatKind[] OneHuman = { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer };

        private static Game TablesInPlay() => Scenarios.Find(Scenarios.TablesInPlay).CreateGame();

        private IEnumerator ClickOrb(PlayerId player)
        {
            var orb = _renderer.OrbOf(player);
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, orb.TransformPoint(new Vector3(orb.rect.center.x, orb.rect.yMax - 36f))));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private IEnumerator WaitUntilClosed(PlayerId player)
        {
            for (var waited = 0f; _renderer.OrbDrawerOf(player) != null && waited < 2f; waited += Time.unscaledDeltaTime) yield return null;
            // A closing drawer is destroyed at the end of its fade.
            yield return null;
        }

        private static string[] Texts(Component root) => root.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();

        [UnityTest]
        public IEnumerator OneOrbPerOpponent_FollowsTurnOrderLeftToRight_ForTwoThroughFivePlayers()
        {
            for (var count = 2; count <= 5; count++)
            {
                var names = Enumerable.Range(1, count).Select(i => $"Seat {i}").ToArray();
                yield return Open(count, names);

                Assert.IsNull(_renderer.OrbOf(P0), "The viewer has no orb.");
                var orbs = Enumerable.Range(1, count - 1).Select(i => _renderer.OrbOf(new PlayerId(i))).ToArray();
                Assert.IsTrue(orbs.All(o => o != null), $"An orb for each of the {count - 1} opponents.");
                Assert.IsTrue(orbs[0].GetComponentsInChildren<TMP_Text>().Any(t => t.text == "NEXT"), "The player after the viewer is next.");
                for (var i = 1; i < orbs.Length; i++)
                    Assert.Less(orbs[i - 1].position.x, orbs[i].position.x, $"Turn order in a {count}-player game.");
                Assert.IsTrue(orbs.All(o => o.rect.width > 0f && o.rect.height > 0f));
            }
        }

        [UnityTest]
        public IEnumerator AClosedOrb_ShowsNameDifficultyHandSizeAndVaultValue()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));

            yield return Show(game, OneHuman,
                new[] { Difficulty.Normal, Difficulty.Hard, Difficulty.Easy });

            var view = game.ViewFor(P0);
            var first = Texts(_renderer.OrbOf(P1));
            StringAssert.Contains("PLAYER 2", first.Single(t => t.ToUpperInvariant().Contains("PLAYER 2")).ToUpperInvariant());
            StringAssert.Contains("Hard", string.Join("|", first));
            StringAssert.Contains($"Hand {view.OpponentHandSizes[P1]}", string.Join("|", first));
            StringAssert.Contains(Crystals.Format(view.VaultValue(P1)), string.Join("|", first));
            var second = string.Join("|", Texts(_renderer.OrbOf(P2)));
            StringAssert.Contains("Easy", second);
            StringAssert.Contains($"Hand {view.OpponentHandSizes[P2]}", second);
            StringAssert.Contains(Crystals.Format(10), second, "Player 3 holds 10 in the Vault.");
        }

        [UnityTest]
        public IEnumerator AClosedOrb_ShowsAnOrbitPerPlanetGroup_WithPlanetsHeldOfSizeAndTaxWithAddOns()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));

            yield return Show(game, OneHuman);

            var lyra = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.AreEqual("Lyra", lyra.name);
            Assert.IsTrue(_renderer.OrbOf(P1).GetComponentsInChildren<Transform>().Contains(lyra), "The orbit lies on the orb.");
            var held = lyra.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held");
            Assert.AreEqual("2/2", held.text);
            Assert.AreEqual(Crystals.Format(game.ViewFor(P0).Tax(P1, StarSystemId.Lyra)), lyra.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Amount").text);
            Assert.AreEqual(2, lyra.GetComponentsInChildren<Image>().Count(i => i.name == "Planet"), "A dot for each Planet held.");
            Assert.AreEqual(0, lyra.GetComponentsInChildren<Image>().Count(i => i.name == "Empty"));
            Assert.IsNotNull(lyra.Find("Star"), "A Complete System glows.");
            Assert.AreEqual("1/3", _renderer.OrbOf(P1).GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Systems").text);
        }

        [UnityTest]
        public IEnumerator AnIncompleteOrbit_ShowsEmptyDots_AndTheUnassignedRoguePlanetsHaveAnOrbitWithTheirCount()
        {
            yield return Open(2);
            var game = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            Assert.IsTrue(game.Execute(new EndTurn(P0)).Accepted);

            yield return Show(game);

            var orb = _renderer.OrbOf(P0);
            var orbits = orb.GetComponentsInChildren<Image>().Where(i => i.name == "Orbit").Select(i => i.transform.parent.parent).ToArray();
            var unassigned = orbits.Single(o => o.name == "Unassigned");
            Assert.AreEqual("1", unassigned.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held").text);
            var system = orbits.First(o => o != unassigned);
            Assert.AreEqual(system.GetComponentsInChildren<Image>().Count(i => i.name == "Planet") + system.GetComponentsInChildren<Image>().Count(i => i.name == "Empty"),
                int.Parse(system.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held").text.Split('/')[1].Split(' ')[0]),
                "One dot for each Planet the Star System needs.");
            Assert.IsNull(system.Find("Star"));
        }

        private IEnumerator UseLayout(bool portrait)
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0, 0, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator SmallOrbitsKeepTheSharedNodeUnderTheRingedSphere_InBothLayouts([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            var orb = _renderer.OrbOf(P1);
            var sphere = _renderer.SphereOf(P1);
            var initial = sphere.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Initial");
            Assert.AreEqual("P", initial.text);
            initial.ForceMeshUpdate();
            Assert.IsTrue(initial.textInfo.characterInfo[0].isVisible, "The initial must actually render, not just exist in a clipped label.");
            Assert.IsNotNull(orb.Find("Glow"), "Every sphere has a soft glow, even off turn.");
            var ring = (RectTransform)orb.Find("Ring");
            Assert.IsNotNull(ring);
            Assert.Greater(ring.rect.width, ring.rect.height, "The ring wraps the sphere as an ellipse.");
            Assert.AreNotEqual(0f, ring.localEulerAngles.z, "The ring is tilted.");
            Assert.IsNotNull(_renderer.OrbOf(P2).Find("Glow"));
            var node = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.AreEqual(OrbitNode.SizeOf(OrbitNodeSize.Small), node.rect.size);
            var systemName = node.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "System");
            Assert.AreEqual("Lyra", systemName.text);
            systemName.ForceMeshUpdate();
            Assert.IsTrue(systemName.textInfo.characterInfo.Take(4).All(c => c.isVisible), "The small node name must be legible, not clipped away.");
            Assert.AreEqual("2/2", node.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held").text);
            Assert.AreEqual(Crystals.Format(game.ViewFor(P0).Tax(P1, StarSystemId.Lyra)), OrbitNode.TaxLabel(node).text);
            Assert.IsNotNull(node.Find("Add-ons"));
            Assert.IsNotNull(node.Find("Star"));
            var orbit = node.GetComponentsInChildren<Image>().Single(i => i.name == "Orbit").rectTransform;
            Assert.Greater(orbit.rect.width, orbit.rect.height * 1.5f);
            Assert.Less(node.position.y, sphere.position.y, "Small nodes sit below the sphere.");
            Assert.IsFalse(OrbitNode.TaxLabel(node).text.Contains("Kr"));
        }

        [UnityTest]
        public IEnumerator SmallOrbitsOfferAScrollHintOnlyWhileMoreSystemsAreOffscreen([Values(false, true)] bool portrait)
        {
            yield return Open(4);
            yield return UseLayout(portrait);
            yield return Show(Scenarios.Find(Scenarios.ScreenShowcase).CreateGame());
            var orb = _renderer.OrbOf(P1);
            var scroll = orb.GetComponentsInChildren<ScrollRect>().Single();
            Assert.AreEqual(portrait, scroll.horizontal);
            var hint = orb.Find("More systems");
            if (!portrait)
            {
                Assert.IsNull(hint, "No scroll hint when all small nodes fit.");
                yield break;
            }
            Assert.IsNotNull(hint);
            Assert.IsTrue(hint.gameObject.activeSelf);
            scroll.horizontalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
            Assert.IsFalse(hint.gameObject.activeSelf, "No right hint after the last system is reached.");
            Assert.IsTrue(orb.Find("Previous systems").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator SmallCompleteNodeDecorationFitsInsideItsScrollViewport([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            Canvas.ForceUpdateCanvases();
            var node = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            var viewport = node.GetComponentInParent<ScrollRect>().viewport;
            Assert.IsNotNull(node.Find("Star"));
            Assert.IsNotNull(node.Find("Orbit area/Glow"));
            var visibleParts = 0;
            foreach (var graphic in node.GetComponentsInChildren<Graphic>().Where(g => g.enabled && g.color.a > 0f))
            {
                var mesh = graphic.canvasRenderer.GetMesh();
                if (mesh == null || mesh.vertexCount == 0) continue;
                visibleParts++;
                foreach (var vertex in mesh.vertices)
                {
                    var point = viewport.InverseTransformPoint(graphic.transform.TransformPoint(vertex));
                    Assert.LessOrEqual(point.y, viewport.rect.yMax + 0.1f, $"{graphic.name} must not be clipped above the small node.");
                    Assert.GreaterOrEqual(point.y, viewport.rect.yMin - 0.1f, $"{graphic.name} must not be clipped below the small node.");
                }
            }
            Assert.Greater(visibleParts, 4, "Check the rendered orbit, glow, star, Planets and labels, including outline vertices.");
        }

        [UnityTest]
        public IEnumerator TheOrbShowsItsReplaceableSpriteWithTheStandardUiMaterial()
        {
            yield return Open(2);
            var sphere = _renderer.SphereOf(P1).GetComponent<Image>();
            Assert.IsNotNull(sphere.sprite);
            Assert.AreSame(Graphic.defaultGraphicMaterial, sphere.material,
                "Replacing the PNG must show its own shading and silhouette without a runtime relighting/cropping shader.");
        }

        [UnityTest]
        public IEnumerator OpeningAnOrb_ShowsTheirTableCardByCard_AndTheirVault_AndClosingHidesThem()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            Assert.IsNull(_renderer.OrbDrawerOf(P1), "Closed orbs show no cards.");
            Assert.IsFalse(_renderer.IsOrbOpen(P1));

            yield return ClickOrb(P1);

            Assert.IsTrue(_renderer.IsOrbOpen(P1));
            var drawer = _renderer.OrbDrawerOf(P1);
            Assert.IsNotNull(drawer);
            var cards = drawer.GetComponentsInChildren<CardPointer>().Select(p => p.name).ToArray();
            var lyraCards = game.ViewFor(P0).Tables[P1].Single().Cards.Concat(game.ViewFor(P0).Tables[P1].Single().AddOns).Select(c => c.ToString()).ToArray();
            foreach (var card in lyraCards) CollectionAssert.Contains(cards, card, "Every Planet and add-on of the group is shown.");
            Assert.AreEqual(4, lyraCards.Length);
            StringAssert.Contains(Crystals.Format(0), string.Join("|", Texts(drawer)), "The Vault is listed.");

            yield return ClickOrb(P1);
            yield return WaitUntilClosed(P1);

            Assert.IsFalse(_renderer.IsOrbOpen(P1));
            Assert.IsNull(_renderer.OrbDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator AnOpenedOrb_ListsTheCardsOfTheirVault()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            yield return ClickOrb(P2);

            var vault = game.ViewFor(P0).Vaults[P2].Select(c => c.ToString()).ToArray();
            Assert.IsNotEmpty(vault);
            var shown = _renderer.OrbDrawerOf(P2).Find("Vault cards").GetComponentsInChildren<CardPointer>().Select(p => p.name).ToArray();
            CollectionAssert.AreEqual(vault, shown);
        }

        [UnityTest]
        public IEnumerator OnAComputerOrTablet_OrbsOpenIndependently()
        {
            yield return Open();
            _renderer.OneOrbAtATime = false;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            yield return ClickOrb(P1);
            yield return ClickOrb(P2);

            Assert.IsTrue(_renderer.IsOrbOpen(P1));
            Assert.IsTrue(_renderer.IsOrbOpen(P2));
            Assert.IsNotNull(_renderer.OrbDrawerOf(P1));
            Assert.IsNotNull(_renderer.OrbDrawerOf(P2));
        }

        [UnityTest]
        public IEnumerator OnAPhone_OpeningAnOrbClosesTheOthers_AndItOpensAsADrawerBelowTheRowOfOrbs()
        {
            yield return Open();
            _renderer.OneOrbAtATime = true;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            yield return ClickOrb(P1);
            yield return ClickOrb(P2);
            yield return WaitUntilClosed(P1);

            Assert.IsFalse(_renderer.IsOrbOpen(P1));
            Assert.IsTrue(_renderer.IsOrbOpen(P2));
            Assert.IsNull(_renderer.OrbDrawerOf(P1));
            var drawer = _renderer.OrbDrawerOf(P2);
            Assert.IsNotNull(drawer);
            var orb = _renderer.OrbOf(P2);
            Assert.Less(drawer.position.y + 1f, orb.position.y - orb.rect.height * orb.lossyScale.y + 1f, "The drawer lies below the orbs.");
        }

        [UnityTest]
        public IEnumerator TheOrbOfThePlayerWhoseTurnItIs_Pulses_AndOnlyThatOne()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            _renderer.ReduceMotion = false;

            yield return Show(game, OneHuman);

            Assert.IsTrue(_renderer.OrbIsActive(P1));
            Assert.IsTrue(_renderer.OrbPulses(P1));
            Assert.IsFalse(_renderer.OrbIsActive(P2));
            Assert.IsFalse(_renderer.OrbPulses(P2));
            Assert.IsNotNull(_renderer.OrbOf(P1).Find("Pulse"));
            Assert.IsNull(_renderer.OrbOf(P2).Find("Pulse"));
        }

        [UnityTest]
        public IEnumerator UnderReduceMotion_TheActiveOrbGlowsSteadilyInsteadOfPulsing_AndOpensAtOnce()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            _renderer.ReduceMotion = true;

            yield return Show(game, OneHuman);

            Assert.IsTrue(_renderer.OrbIsActive(P1));
            Assert.IsFalse(_renderer.OrbPulses(P1), "Nothing moves under Reduce Motion.");
            Assert.IsNotNull(_renderer.OrbOf(P1).Find("Pulse"), "The glow stays.");

            _renderer.ToggleOrb(P1);
            Assert.IsNotNull(_renderer.OrbDrawerOf(P1));
            Assert.AreEqual(1f, _renderer.OrbDrawerOf(P1).localScale.y);
            _renderer.ToggleOrb(P1);
            yield return null;
            Assert.IsNull(_renderer.OrbDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator OnTheViewersTurn_NoOrbPulses()
        {
            yield return Open();

            yield return Show(TablesInPlay());

            Assert.IsFalse(_renderer.OrbIsActive(P1));
            Assert.IsFalse(_renderer.OrbIsActive(P2));
        }

        [UnityTest]
        public IEnumerator AnOpenedOrb_NeverShowsTheOpponentsHandCards()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            yield return ClickOrb(P1);
            yield return ClickOrb(P2);

            var hands = game.ViewFor(P1).Hand.Concat(game.ViewFor(P2).Hand).Select(c => c.ToString()).ToArray();
            Assert.IsNotEmpty(hands);
            var drawn = _renderer.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            foreach (var card in hands) CollectionAssert.DoesNotContain(drawn, card);
        }

        [UnityTest]
        public IEnumerator InTheSpectatorView_AnOpenedOrbShowsTheOpenHand()
        {
            yield return Open();
            var game = TablesInPlay();
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            Assert.IsTrue(session.Screen.IsSpectatorView);
            _renderer.Render(session.Screen, false);
            yield return null;
            var others = session.Screen.Opponents.Select(o => o.Player).ToArray();

            yield return ClickOrb(others[0]);

            var hand = session.Screen.Hands[others[0]];
            Assert.IsNotEmpty(hand);
            var shown = _renderer.OrbDrawerOf(others[0]).GetComponentsInChildren<CardView>().Select(c => c.name).ToArray();
            foreach (var card in hand) CollectionAssert.Contains(shown, card.ToString());
        }

        [UnityTest]
        public IEnumerator WhileTheHandoffScreenHidesTheGame_NoOrbIsShown()
        {
            yield return Open();

            _renderer.Render(HotSeatSession.Start(3, 7UL).Screen, false);
            yield return null;

            Assert.IsNull(_renderer.OrbOf(P1));
            Assert.IsNull(_renderer.OrbOf(P2));
            Assert.IsNull(_renderer.OrbDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator AnOrbHoldingTheCardsToChoose_OpensByItself_WhileAPlayChoosesThem()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;

            var game = Scenarios.Find(Scenarios.PlanetsToTake).CreateGame();
            var session = HotSeatSession.Start(game, openHands: true);
            var spy = session.Screen.Hand.First(c => c.Definition.Id == "action.spy-satellite");
            session.SelectCard(spy.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Steal a Planet"));
            Assert.IsNotEmpty(session.Screen.HighlightedCards);

            _renderer.Render(session.Screen, false);
            yield return null;

            var holder = session.Screen.Opponents.Single(o => o.Groups.SelectMany(g => g.Group.Cards).Any(c => session.Screen.HighlightedCards.Contains(c.InstanceId)));
            Assert.IsTrue(_renderer.IsOrbOpen(holder.Player));
            Assert.IsNotNull(_renderer.OrbDrawerOf(holder.Player));
        }
    }
}
