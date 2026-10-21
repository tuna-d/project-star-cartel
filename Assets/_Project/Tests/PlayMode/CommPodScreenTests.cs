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
    /// The Comm Pods of the Game scene, with a simulated mouse: one Comm Pod per opponent in turn order, what a closed Comm Pod shows,
    /// opening and closing (independent Comm Pods, or one at a time), the pulse of the active player's Comm Pod, and that nothing but what
    /// the Player View allows is drawn.
    /// </summary>
    public class CommPodScreenTests : PlayModeInputFixture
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
                _renderer.OneCommPodAtATime = false;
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

        private IEnumerator ClickCommPod(PlayerId player)
        {
            var commPod = _renderer.CommPodOf(player);
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, commPod.TransformPoint(new Vector3(commPod.rect.center.x, commPod.rect.yMax - 36f))));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private IEnumerator WaitUntilClosed(PlayerId player)
        {
            for (var waited = 0f; _renderer.CommPodDrawerOf(player) != null && waited < 2f; waited += Time.unscaledDeltaTime) yield return null;
            // A closing drawer is destroyed at the end of its fade.
            yield return null;
        }

        private static string[] Texts(Component root) => root.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();

        [UnityTest]
        public IEnumerator LandscapeHandBacks_CountCards_AndCollapseThoseBeyondSeven()
        {
            yield return Open(2);
            yield return UseLayout(false);
            var warp = DeckFactory.CreateDeck().First(c => c.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 40).ToArray(), new Pcg32(7UL), startingPlayer: 1);
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer };
            yield return Show(game, seats, new[] { Difficulty.Normal, Difficulty.Hard });
            var pod = _renderer.CommPodOf(P1);
            Assert.AreEqual(7, pod.GetComponentsInChildren<Image>().Count(i => i.name == "Card back"));
            Assert.IsFalse(Texts(pod).Any(t => t.Contains("Hand ") || t.Contains("Hard")));
            Assert.IsFalse(Texts(pod).Any(t => t.StartsWith("+")));

            for (var i = 0; i < 3; i++)
                Assert.IsTrue(game.Execute(new PlayAction(P1, game.ViewFor(P1).Hand.First().InstanceId)).Accepted);
            yield return Show(game, seats);
            pod = _renderer.CommPodOf(P1);
            Assert.AreEqual(7, pod.GetComponentsInChildren<Image>().Count(i => i.name == "Card back"));
            CollectionAssert.Contains(Texts(pod), "+3", "Ten cards show seven backs and three more.");
        }

        [UnityTest]
        public IEnumerator ArenaPods_ShowAvatarArcs_AndSystemCardsOrChipsWithTax([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            var pod = _renderer.CommPodOf(P1);
            var avatar = pod.Find("Avatar");
            Assert.IsNotNull(avatar, "A letter avatar replaces the sphere.");
            Assert.AreEqual("P", avatar.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Initial").text);
            Assert.AreEqual(3, avatar.GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("Complete System ")));
            Assert.IsNull(pod.Find("Sphere"));
            if (!portrait) CollectionAssert.Contains(Texts(pod), "SYSTEMS");
            else
            {
                Assert.IsNotNull(pod.Find("Hand icon"));
                CollectionAssert.Contains(Texts(pod), game.ViewFor(P0).OpponentHandSizes[P1].ToString());
                Assert.AreEqual(0, pod.GetComponentsInChildren<Image>().Count(i => i.name == "Card back"));
            }
            var group = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.IsNotNull(group);
            Assert.AreEqual(Crystals.Format(game.ViewFor(P0).Tax(P1, StarSystemId.Lyra)),
                group.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Amount").text);
            Assert.IsNotNull(group.Find("Star"), "A Complete System carries a star.");
            if (!portrait)
                Assert.AreEqual(2, group.GetComponentsInChildren<Image>().Count(i => i.name == "Planet"));
        }

        [UnityTest]
        public IEnumerator OneCommPodPerOpponent_FollowsTurnOrderLeftToRight_ForTwoThroughFivePlayers()
        {
            for (var count = 2; count <= 5; count++)
            {
                var names = Enumerable.Range(1, count).Select(i => $"Seat {i}").ToArray();
                yield return Open(count, names);

                Assert.IsNull(_renderer.CommPodOf(P0), "The viewer has no commPod.");
                var commPods = Enumerable.Range(1, count - 1).Select(i => _renderer.CommPodOf(new PlayerId(i))).ToArray();
                Assert.IsTrue(commPods.All(o => o != null), $"An commPod for each of the {count - 1} opponents.");
                Assert.IsTrue(commPods[0].GetComponentsInChildren<TMP_Text>().Any(t => t.text == "NEXT"), "The player after the viewer is next.");
                for (var i = 1; i < commPods.Length; i++)
                    Assert.Less(commPods[i - 1].position.x, commPods[i].position.x, $"Turn order in a {count}-player game.");
                Assert.IsTrue(commPods.All(o => o.rect.width > 0f && o.rect.height > 0f));
            }
        }

        [UnityTest]
        public IEnumerator AClosedCommPod_ShowsNameDifficultyHandSizeAndVaultValue()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));

            yield return Show(game, OneHuman,
                new[] { Difficulty.Normal, Difficulty.Hard, Difficulty.Easy });

            var view = game.ViewFor(P0);
            var first = Texts(_renderer.CommPodOf(P1));
            StringAssert.Contains("PLAYER 2", first.Single(t => t.ToUpperInvariant().Contains("PLAYER 2")).ToUpperInvariant());
            StringAssert.Contains("Hard", string.Join("|", first));
            StringAssert.Contains($"Hand {view.OpponentHandSizes[P1]}", string.Join("|", first));
            StringAssert.Contains(Crystals.Format(view.VaultValue(P1)), string.Join("|", first));
            var second = string.Join("|", Texts(_renderer.CommPodOf(P2)));
            StringAssert.Contains("Easy", second);
            StringAssert.Contains($"Hand {view.OpponentHandSizes[P2]}", second);
            StringAssert.Contains(Crystals.Format(10), second, "Player 3 holds 10 in the Vault.");
        }

        [UnityTest]
        public IEnumerator AClosedCommPod_ShowsAnOrbitPerPlanetGroup_WithPlanetsHeldOfSizeAndTaxWithAddOns()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));

            yield return Show(game, OneHuman);

            var lyra = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.AreEqual("Lyra", lyra.name);
            Assert.IsTrue(_renderer.CommPodOf(P1).GetComponentsInChildren<Transform>().Contains(lyra), "The orbit lies on the commPod.");
            var held = lyra.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held");
            Assert.AreEqual("2/2", held.text);
            Assert.AreEqual(Crystals.Format(game.ViewFor(P0).Tax(P1, StarSystemId.Lyra)), lyra.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Amount").text);
            Assert.AreEqual(2, lyra.GetComponentsInChildren<Image>().Count(i => i.name == "Planet"), "A dot for each Planet held.");
            Assert.AreEqual(0, lyra.GetComponentsInChildren<Image>().Count(i => i.name == "Empty"));
            Assert.IsNotNull(lyra.Find("Star"), "A Complete System glows.");
            Assert.AreEqual("1/3", _renderer.CommPodOf(P1).GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Systems").text);
        }

        [UnityTest]
        public IEnumerator AnIncompleteOrbit_ShowsEmptyDots_AndTheUnassignedRoguePlanetsHaveAnOrbitWithTheirCount()
        {
            yield return Open(2);
            var game = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            Assert.IsTrue(game.Execute(new EndTurn(P0)).Accepted);

            yield return Show(game);

            var commPod = _renderer.CommPodOf(P0);
            var orbits = commPod.GetComponentsInChildren<Image>().Where(i => i.name == "Orbit").Select(i => i.transform.parent.parent).ToArray();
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

            var commPod = _renderer.CommPodOf(P1);
            var sphere = _renderer.AvatarOf(P1);
            var initial = sphere.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Initial");
            Assert.AreEqual("P", initial.text);
            initial.ForceMeshUpdate();
            Assert.IsTrue(initial.textInfo.characterInfo[0].isVisible, "The initial must actually render, not just exist in a clipped label.");
            Assert.IsNotNull(commPod.Find("Glow"), "Every sphere has a soft glow, even off turn.");
            var ring = (RectTransform)commPod.Find("Ring");
            Assert.IsNotNull(ring);
            Assert.Greater(ring.rect.width, ring.rect.height, "The ring wraps the sphere as an ellipse.");
            Assert.AreNotEqual(0f, ring.localEulerAngles.z, "The ring is tilted.");
            Assert.IsNotNull(_renderer.CommPodOf(P2).Find("Glow"));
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
            var commPod = _renderer.CommPodOf(P1);
            var scroll = commPod.GetComponentsInChildren<ScrollRect>().Single();
            Assert.AreEqual(portrait, scroll.horizontal);
            var hint = commPod.Find("More systems");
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
            Assert.IsTrue(commPod.Find("Previous systems").gameObject.activeSelf);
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
        public IEnumerator TheCommPodShowsItsReplaceableSpriteWithTheStandardUiMaterial()
        {
            yield return Open(2);
            var sphere = _renderer.AvatarOf(P1).GetComponent<Image>();
            Assert.IsNotNull(sphere.sprite);
            Assert.AreSame(Graphic.defaultGraphicMaterial, sphere.material,
                "Replacing the PNG must show its own shading and silhouette without a runtime relighting/cropping shader.");
        }

        [UnityTest]
        public IEnumerator OpeningAnCommPod_ShowsTheirTableCardByCard_AndTheirVault_AndClosingHidesThem()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            Assert.IsNull(_renderer.CommPodDrawerOf(P1), "Closed commPods show no cards.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P1));

            yield return ClickCommPod(P1);

            Assert.IsTrue(_renderer.IsCommPodOpen(P1));
            var drawer = _renderer.CommPodDrawerOf(P1);
            Assert.IsNotNull(drawer);
            var cards = drawer.GetComponentsInChildren<CardPointer>().Select(p => p.name).ToArray();
            var lyraCards = game.ViewFor(P0).Tables[P1].Single().Cards.Concat(game.ViewFor(P0).Tables[P1].Single().AddOns).Select(c => c.ToString()).ToArray();
            foreach (var card in lyraCards) CollectionAssert.Contains(cards, card, "Every Planet and add-on of the group is shown.");
            Assert.AreEqual(4, lyraCards.Length);
            StringAssert.Contains(Crystals.Format(0), string.Join("|", Texts(drawer)), "The Vault is listed.");

            yield return ClickCommPod(P1);
            yield return WaitUntilClosed(P1);

            Assert.IsFalse(_renderer.IsCommPodOpen(P1));
            Assert.IsNull(_renderer.CommPodDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator AnOpenedCommPod_ListsTheCardsOfTheirVault()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            yield return ClickCommPod(P2);

            var vault = game.ViewFor(P0).Vaults[P2].Select(c => c.ToString()).ToArray();
            Assert.IsNotEmpty(vault);
            var shown = _renderer.CommPodDrawerOf(P2).Find("Vault cards").GetComponentsInChildren<CardPointer>().Select(p => p.name).ToArray();
            CollectionAssert.AreEqual(vault, shown);
        }

        [UnityTest]
        public IEnumerator OnAComputerOrTablet_CommPodsOpenIndependently()
        {
            yield return Open();
            _renderer.OneCommPodAtATime = false;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            yield return ClickCommPod(P1);
            yield return ClickCommPod(P2);

            Assert.IsTrue(_renderer.IsCommPodOpen(P1));
            Assert.IsTrue(_renderer.IsCommPodOpen(P2));
            Assert.IsNotNull(_renderer.CommPodDrawerOf(P1));
            Assert.IsNotNull(_renderer.CommPodDrawerOf(P2));
        }

        [UnityTest]
        public IEnumerator OnAPhone_OpeningAnCommPodClosesTheOthers_AndItOpensAsADrawerBelowTheRowOfCommPods()
        {
            yield return Open();
            _renderer.OneCommPodAtATime = true;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);

            yield return ClickCommPod(P1);
            yield return ClickCommPod(P2);
            yield return WaitUntilClosed(P1);

            Assert.IsFalse(_renderer.IsCommPodOpen(P1));
            Assert.IsTrue(_renderer.IsCommPodOpen(P2));
            Assert.IsNull(_renderer.CommPodDrawerOf(P1));
            var drawer = _renderer.CommPodDrawerOf(P2);
            Assert.IsNotNull(drawer);
            var commPod = _renderer.CommPodOf(P2);
            Assert.Less(drawer.position.y + 1f, commPod.position.y - commPod.rect.height * commPod.lossyScale.y + 1f, "The drawer lies below the commPods.");
        }

        [UnityTest]
        public IEnumerator TheCommPodOfThePlayerWhoseTurnItIs_Pulses_AndOnlyThatOne()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            _renderer.ReduceMotion = false;

            yield return Show(game, OneHuman);

            Assert.IsTrue(_renderer.CommPodIsActive(P1));
            Assert.IsTrue(_renderer.CommPodPulses(P1));
            Assert.IsFalse(_renderer.CommPodIsActive(P2));
            Assert.IsFalse(_renderer.CommPodPulses(P2));
            Assert.IsNotNull(_renderer.CommPodOf(P1).Find("Pulse"));
            Assert.IsNull(_renderer.CommPodOf(P2).Find("Pulse"));
        }

        [UnityTest]
        public IEnumerator UnderReduceMotion_TheActiveCommPodGlowsSteadilyInsteadOfPulsing_AndOpensAtOnce()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            _renderer.ReduceMotion = true;

            yield return Show(game, OneHuman);

            Assert.IsTrue(_renderer.CommPodIsActive(P1));
            Assert.IsFalse(_renderer.CommPodPulses(P1), "Nothing moves under Reduce Motion.");
            Assert.IsNotNull(_renderer.CommPodOf(P1).Find("Pulse"), "The glow stays.");

            _renderer.ToggleCommPod(P1);
            Assert.IsNotNull(_renderer.CommPodDrawerOf(P1));
            Assert.AreEqual(1f, _renderer.CommPodDrawerOf(P1).localScale.y);
            _renderer.ToggleCommPod(P1);
            yield return null;
            Assert.IsNull(_renderer.CommPodDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator OnTheViewersTurn_NoCommPodPulses()
        {
            yield return Open();

            yield return Show(TablesInPlay());

            Assert.IsFalse(_renderer.CommPodIsActive(P1));
            Assert.IsFalse(_renderer.CommPodIsActive(P2));
        }

        [UnityTest]
        public IEnumerator AnOpenedCommPod_NeverShowsTheOpponentsHandCards()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            yield return ClickCommPod(P1);
            yield return ClickCommPod(P2);

            var hands = game.ViewFor(P1).Hand.Concat(game.ViewFor(P2).Hand).Select(c => c.ToString()).ToArray();
            Assert.IsNotEmpty(hands);
            var drawn = _renderer.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            foreach (var card in hands) CollectionAssert.DoesNotContain(drawn, card);
        }

        [UnityTest]
        public IEnumerator InTheSpectatorView_AnOpenedCommPodShowsTheOpenHand()
        {
            yield return Open();
            var game = TablesInPlay();
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            Assert.IsTrue(session.Screen.IsSpectatorView);
            _renderer.Render(session.Screen, false);
            yield return null;
            var others = session.Screen.Opponents.Select(o => o.Player).ToArray();

            yield return ClickCommPod(others[0]);

            var hand = session.Screen.Hands[others[0]];
            Assert.IsNotEmpty(hand);
            var shown = _renderer.CommPodDrawerOf(others[0]).GetComponentsInChildren<CardView>().Select(c => c.name).ToArray();
            foreach (var card in hand) CollectionAssert.Contains(shown, card.ToString());
        }

        [UnityTest]
        public IEnumerator WhileTheHandoffScreenHidesTheGame_NoCommPodIsShown()
        {
            yield return Open();

            _renderer.Render(HotSeatSession.Start(3, 7UL).Screen, false);
            yield return null;

            Assert.IsNull(_renderer.CommPodOf(P1));
            Assert.IsNull(_renderer.CommPodOf(P2));
            Assert.IsNull(_renderer.CommPodDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator AnCommPodHoldingTheCardsToChoose_OpensByItself_WhileAPlayChoosesThem()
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
            Assert.IsTrue(_renderer.IsCommPodOpen(holder.Player));
            Assert.IsNotNull(_renderer.CommPodDrawerOf(holder.Player));
        }
    }
}
