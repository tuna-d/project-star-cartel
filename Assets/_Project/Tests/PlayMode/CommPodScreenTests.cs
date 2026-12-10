using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
    /// opening and closing (independent Comm Pods, or one at a time), the playing AI Player's underline, and that nothing but what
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

        private IEnumerator Open(int players = 3, string[] names = null, Scenario scenario = null)
        {
            GameLaunch.Setup = scenario == null ? new GameSetup(players, names, seed: 7UL)
                : new GameSetup(scenario, openHands: true, seats: Enumerable.Repeat(SeatKind.HumanPlayer, scenario.PlayerCount).ToArray());
            yield return PlayModeWait.OpenGameScene();
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        private IEnumerator Show(Game game, SeatKind[] seats = null, Difficulty[] difficulties = null, string[] names = null)
        {
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(HotSeatSession.Start(game, names, openHands: true, seats: seats, difficulties: difficulties).Screen, false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the shown game to be drawn");
            Canvas.ForceUpdateCanvases();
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

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        /// <summary>The strongest alpha drawn on the Dial's outer ring within segment <paramref name="segment"/>'s angles (0 when nothing is drawn there).</summary>
        private static int SegmentAlpha(PlayerAvatar dial, int segment)
        {
            Canvas.ForceUpdateCanvases();
            var mesh = dial.canvasRenderer.GetMesh();
            try
            {
                var radius = Mathf.Min(dial.rectTransform.rect.width, dial.rectTransform.rect.height) / 2f;
                var centre = dial.rectTransform.rect.center;
                var vertices = mesh.vertices;
                var colours = mesh.colors32;
                var alpha = 0;
                for (var i = 0; i < vertices.Length; i++)
                {
                    var offset = (Vector2)vertices[i] - centre;
                    var share = offset.magnitude / radius;
                    var degrees = (Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg + 360f) % 360f;
                    if (share < 0.88f || share > 0.98f || degrees < 12f + 120f * segment || degrees > 108f + 120f * segment) continue;
                    alpha = Mathf.Max(alpha, colours[i].a);
                }
                return alpha;
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>What a Comm Pod's Dial shows: its initial, colour and which of its segments are full.</summary>
        private string DialOf(PlayerId player)
        {
            var dial = _renderer.AvatarOf(player).GetComponent<PlayerAvatar>();
            Assert.IsNotNull(dial, "The Comm Pod's avatar is the shared Dial.");
            return $"{dial.Initial} {dial.Colour} {string.Concat(Enumerable.Range(0, PlayerAvatar.SegmentCount).Select(i => dial.IsSegmentFull(i) ? 'F' : '-'))}";
        }

        [UnityTest]
        public IEnumerator AvatarHasEightPixelsOfSpaceInsideThePill_InBothLayouts([Values(false, true)] bool portrait)
        {
            yield return Open(5);
            yield return UseLayout(portrait);
            yield return Show(TablesInPlay());
            var pod = _renderer.CommPodOf(P1);
            var avatar = (RectTransform)pod.Find("Avatar");
            var pill = pod.Find("Pill") as RectTransform;
            Assert.IsNotNull(pill, "Both layouts give the avatar a pill frame.");
            var corners = new Vector3[4];
            avatar.GetWorldCorners(corners);
            var local = corners.Select(c => pill.InverseTransformPoint(c)).ToArray();
            Assert.That(local.Min(c => c.x) - pill.rect.xMin, Is.EqualTo(8f).Within(0.1f));
            Assert.That(pill.rect.yMax - local.Max(c => c.y), Is.EqualTo(8f).Within(0.1f));
            Assert.That(local.Min(c => c.y) - pill.rect.yMin, Is.EqualTo(8f).Within(0.1f));
            var right = pill.rect.xMax - local.Max(c => c.x);
            if (portrait) Assert.That(right, Is.EqualTo(8f).Within(0.1f));
            else Assert.GreaterOrEqual(right, 7.9f, "Landscape leaves room for the text to the right of the avatar.");
            AssertWithin(Bounds(pill), Bounds(pod), "The expanded pill fits its pod.");
            AssertWithin(Bounds((RectTransform)pod.Find("Name")), Bounds(pod), "The name still fits its pod.");
        }

        [UnityTest]
        public IEnumerator EmptySpaceClosesEveryDrawer_ButCardsAndDrawerContentsDoNot([Values(false, true)] bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.TablesInPlay));
            _renderer.OneCommPodAtATime = portrait;
            _renderer.ToggleCommPod(P1);
            _renderer.ToggleCommPod(P2);
            yield return new WaitForSecondsRealtime(0.35f);
            Canvas.ForceUpdateCanvases();
            var drawer = _renderer.CommPodDrawerOf(P2);
            yield return Click(ReachablePoint(new[] { drawer }));
            Assert.IsTrue(_renderer.IsCommPodOpen(P2), "A real click inside the drawer keeps it open.");
            yield return Click(ReachablePoint(_renderer.HandOf(P0).GetComponentsInChildren<CardPointer>()
                .Select(card => (RectTransform)card.transform)));
            Assert.IsTrue(_renderer.IsCommPodOpen(P2), "A real click on a visible hand card keeps the drawer open.");
            // Outside the canvas is empty screen space, with no card, control or drawer under the pointer.
            Set(_mouse.position, new Vector2(-100f, -100f));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsFalse(_renderer.IsCommPodOpen(P1));
            Assert.IsFalse(_renderer.IsCommPodOpen(P2));
        }

        private IEnumerator Click(Vector2 point)
        {
            Set(_mouse.position, point);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static Vector2 ReachablePoint(IEnumerable<RectTransform> areas)
        {
            var hits = new List<RaycastResult>();
            foreach (var area in areas)
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            foreach (var x in new[] { 0.5f, 0.25f, 0.75f })
            {
                var local = area.rect.min + Vector2.Scale(area.rect.size, new Vector2(x, y));
                var point = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local));
                if (point.x < 0f || point.y < 0f || point.x >= Screen.width || point.y >= Screen.height) continue;
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(area)) return point;
            }
            Assert.Fail("No visible part of the requested surface can be reached by the pointer.");
            return default;
        }

        [UnityTest]
        public IEnumerator EscapeClosesNewestDrawerBeforeOpeningPause()
        {
            yield return Open();
            _renderer.OneCommPodAtATime = false;
            _renderer.ToggleCommPod(P1);
            _renderer.ToggleCommPod(P2);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            for (var i = 0; i < 3; i++)
            {
                Press(keyboard.escapeKey);
                yield return null;
                Release(keyboard.escapeKey);
                yield return null;
                Assert.AreEqual(i == 2, Object.FindFirstObjectByType<PauseScreen>().IsPaused);
                Assert.IsFalse(_renderer.IsCommPodOpen(P2));
                Assert.AreEqual(i == 0, _renderer.IsCommPodOpen(P1));
            }
        }

        private static HotSeatSession SceneSession() => (HotSeatSession)typeof(GameScreen)
            .GetField("_session", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(Object.FindFirstObjectByType<GameScreen>());

        private static void Redraw() => typeof(GameScreen).GetMethod("Redraw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(Object.FindFirstObjectByType<GameScreen>(), null);

        /// <summary>Spy Satellite in the scene's own session: Player 2 holds the Planets to steal, Player 3 holds none.</summary>
        private IEnumerator ChooseSpySatelliteTarget(bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.PlanetsToTake));
            _renderer.OneCommPodAtATime = portrait;
            var session = SceneSession();
            var spy = session.Screen.Hand.First(c => c.Definition.Id == "action.spy-satellite");
            session.SelectCard(spy.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Steal a Planet"));
            Assert.AreEqual(CardChoiceSide.Opponent, session.Screen.ChoiceSide);
            Redraw();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ATargetChoice_FoldsTheViewersOpenDrawers_AndZoomsOnlyOnePodAtATime([Values(false, true)] bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.PlanetsToTake));
            _renderer.OneCommPodAtATime = portrait;
            _renderer.ToggleCommPod(P1);
            var inTheOpenedDrawer = DialOf(P1);
            _renderer.ToggleCommPod(P2);
            Assert.IsTrue(_renderer.IsCommPodOpen(P2));
            var session = SceneSession();
            var spy = session.Screen.Hand.First(c => c.Definition.Id == "action.spy-satellite");
            session.SelectCard(spy.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Steal a Planet"));
            Redraw();
            yield return null;
            Assert.IsFalse(_renderer.IsCommPodOpen(P1), "No drawer opens by itself for the choice.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P2), "A drawer the viewer had opened folds away while the choice is made.");
            var litBefore = _renderer.CommPodOf(P1).GetComponent<CanvasGroup>();
            Assert.IsTrue(litBefore == null || litBefore.alpha == 1f, "The Comm Pod holding the Planets to steal is lit.");
            Assert.Less(_renderer.CommPodOf(P2).GetComponent<CanvasGroup>().alpha, 1f, "The Comm Pod with none is dimmed.");
            var highlight = _renderer.AvatarOf(P1).Find("Avatar highlight");
            Assert.IsNotNull(highlight, "The lit Comm Pod's avatar is wrapped in the teal highlight.");
            Assert.AreEqual(Tokens.Colors.Accent, highlight.GetComponent<Image>().color);
            Assert.Greater(Bounds((RectTransform)highlight).width, Bounds(_renderer.AvatarOf(P1)).width, "The highlight sits outside the Dial.");
            Assert.IsNull(_renderer.AvatarOf(P2).Find("Avatar highlight"), "A Comm Pod with nothing to choose has none.");
            Assert.IsNull(_renderer.AvatarOf(P1).GetComponent<Outline>(), "The Dial carries no outline of its own.");
            Assert.Less(_renderer.GroupAreaOf(P0, StarSystemId.Lyra).GetComponentInParent<CanvasGroup>().alpha, 1f, "The viewer's floor dims.");

            _renderer.ToggleCommPod(P2);
            Assert.IsFalse(_renderer.IsCommPodOpen(P2), "A Comm Pod with no target cannot be zoomed.");
            _renderer.ToggleCommPod(P1);
            Assert.IsTrue(_renderer.IsCommPodOpen(P1), "Zooming a lit Comm Pod shows its Planets.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P2));
            Assert.AreEqual(inTheOpenedDrawer, DialOf(P1), "The zoomed Comm Pod shows the same Dial as the opened drawer did.");
            Redraw();
            yield return null;
            Assert.IsTrue(_renderer.IsCommPodOpen(P1), "The zoom stays on the next redraw.");
            Assert.AreEqual(inTheOpenedDrawer, DialOf(P1), "The zoom keeps the same Dial through a redraw.");
            _renderer.ToggleCommPod(P1);
            Assert.IsFalse(_renderer.IsCommPodOpen(P1), "Zooming the same Comm Pod again shrinks it.");
        }

        /// <summary>The screen of Player 1 in the Tables in play scenario, choosing the Complete Systems of both opponents as a System Invasion does.</summary>
        public static ScreenModel ChoosingCompleteSystems(bool confirming = false, bool pickedOwnOnly = false)
        {
            var seats = Enumerable.Repeat(SeatKind.HumanPlayer, 3).ToArray();
            var screen = HotSeatSession.Start(TablesInPlay(), openHands: true, seats: seats).Screen;
            var targets = screen.View.Tables[P1].Concat(screen.View.Tables[P2]).Where(g => g.IsComplete)
                .SelectMany(g => g.Cards.Concat(g.AddOns)).Select(c => c.InstanceId).ToArray();
            Assert.IsNotEmpty(targets);
            // Confirming: the System of Player 2 is picked, yet every Complete System still lights up as pickable.
            var picked = pickedOwnOnly ? screen.View.Tables[P0].SelectMany(g => g.Cards).Take(1).Select(c => c.InstanceId).ToArray()
                : confirming ? screen.View.Tables[P1].Where(g => g.IsComplete).SelectMany(g => g.Cards.Concat(g.AddOns)).Select(c => c.InstanceId).ToArray() : screen.TargetedCards;
            return new ScreenModel(
                viewer: screen.Viewer, view: screen.View, playerNames: screen.PlayerNames, difficulties: screen.Difficulties,
                opponents: screen.Opponents, vault: screen.Vault, hand: screen.Hand, autoSort: screen.AutoSort,
                selectableCards: screen.SelectableCards, selectedCard: screen.SelectedCard, playOptions: screen.PlayOptions,
                selectableSystems: screen.SelectableSystems, canSelectUnassigned: screen.CanSelectUnassigned,
                selectablePlayers: screen.SelectablePlayers, confirmation: confirming ? "Invade Player 2's Lyra" : screen.Confirmation,
                confirmationHint: confirming ? "Pick another Complete System to change." : null, chosenCards: screen.ChosenCards,
                highlightedCards: targets, targetedCards: picked, targetText: screen.TargetText,
                playedPile: screen.PlayedPile, moveLog: screen.MoveLog, canEndTurn: screen.CanEndTurn, canConfirm: screen.CanConfirm,
                canAcceptAction: screen.CanAcceptAction, canRaiseShields: screen.CanRaiseShields, shieldPrompt: screen.ShieldPrompt,
                canCancel: true, prompt: confirming ? null : "Choose a Complete System to invade", panel: screen.Panel, panelText: screen.PanelText,
                shieldsWindowTimeLeft: screen.ShieldsWindowTimeLeft, turnTimeLeft: screen.TurnTimeLeft,
                eventsToPlay: new GameEvent[0], playback: PlaybackSpeed.Normal, showsHandoffScreen: false, inputLocked: false,
                rejection: screen.Rejection, winnerScreen: screen.WinnerScreen, waitingOnAI: screen.WaitingOnAI,
                aiStepDue: screen.AIStepDue, aiThinking: screen.AIThinking, hands: screen.Hands, dropZones: screen.DropZones,
                floor: screen.Floor, ledgersToPlay: screen.LedgersToPlay, ledger: screen.Ledger, choiceSide: confirming || pickedOwnOnly ? CardChoiceSide.Neither : CardChoiceSide.Opponent);
        }

        [UnityTest]
        public IEnumerator ASystemInvasionChoice_LightsEveryPodWithACompleteSystem_AndZoomsOneAtATime([Values(false, true)] bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.TablesInPlay));
            _renderer.OneCommPodAtATime = portrait;
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(ChoosingCompleteSystems(), false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the choice to be drawn");

            foreach (var pod in new[] { P1, P2 })
            {
                Assert.IsFalse(_renderer.IsCommPodOpen(pod), "No drawer opens by itself.");
                var group = _renderer.CommPodOf(pod).GetComponent<CanvasGroup>();
                Assert.IsTrue(group == null || group.alpha == 1f, "A Comm Pod holding a Complete System is lit.");
            }
            _renderer.ToggleCommPod(P1);
            Assert.IsTrue(_renderer.IsCommPodOpen(P1));
            Assert.Less(_renderer.CommPodOf(P2).GetComponent<CanvasGroup>().alpha, 1f, "While one pod is zoomed, the others dim.");
            _renderer.ToggleCommPod(P2);
            Assert.IsTrue(_renderer.IsCommPodOpen(P2), "Choosing another lit pod zooms it.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P1), "Only one pod is zoomed at a time.");
            Assert.IsTrue(_renderer.CloseNewestCommPodDrawer(), "Escape shrinks the zoomed pod.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P2));
            Assert.IsFalse(_renderer.CloseNewestCommPodDrawer(), "With nothing zoomed Escape goes on to cancel the play.");
        }

        [UnityTest]
        public IEnumerator ASystemInvasionConfirm_OpensOnlyThePickedSystemsDrawer([Values(false, true)] bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.TablesInPlay));
            _renderer.OneCommPodAtATime = portrait;
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(ChoosingCompleteSystems(confirming: true), false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the confirm to be drawn");

            Assert.IsTrue(_renderer.IsCommPodOpen(P1), "The drawer of the opponent whose Complete System was picked is open.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P2), "The other opponent's drawer is closed, though their System is still pickable.");
        }

        [UnityTest]
        public IEnumerator ASystemInvasionConfirmBar_NamesThePlayerAndSystem_AndItsHintStaysReadableOverTheOpenTable([Values(false, true)] bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.TablesInPlay));
            _renderer.OneCommPodAtATime = portrait;
            var drawsBefore = _renderer.DrawCount;
            _renderer.Render(ChoosingCompleteSystems(confirming: true), false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the confirm bar to be drawn");
            Canvas.ForceUpdateCanvases();
            Assert.IsTrue(_renderer.IsCommPodOpen(P1), "The opponent's Table window is open.");

            var bar = _renderer.OverlayArea.Find("Bar");
            var texts = bar.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
            Assert.That(texts.Any(t => t == "Invade Player 2's Lyra?"), string.Join(" | ", texts));
            var hint = bar.Find("Hint");
            Assert.AreEqual("Pick another Complete System to change.", hint.GetComponent<TMP_Text>().text);
            var hits = new List<RaycastResult>();
            var rect = (RectTransform)hint;
            var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            Assert.IsTrue(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(bar), "The bar lies over the Table window, so the hint can be read.");
        }

        [UnityTest]
        public IEnumerator WithNoPickOnAnOpponentsTable_TheOpponentsHoldingChoosableCardsKeepTheirDrawers([Values(false, true)] bool portrait)
        {
            yield return Open(scenario: Scenarios.Find(Scenarios.TablesInPlay));
            _renderer.OneCommPodAtATime = portrait;
            var drawsBefore = _renderer.DrawCount;
            // Every pick lies on the viewer's own Table, so no opponent's drawer is the picked one to keep alone.
            _renderer.Render(ChoosingCompleteSystems(pickedOwnOnly: true), false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the choice to be drawn");

            var open = new[] { P1, P2 }.Count(_renderer.IsCommPodOpen);
            Assert.AreEqual(portrait ? 1 : 2, open, "The drawers of the opponents holding cards to choose stay open (one at a time in portrait).");
        }

        [UnityTest]
        public IEnumerator EscapeDuringATargetChoice_ShrinksTheZoomedPodFirst_ThenCancelsThePlay([Values(false, true)] bool portrait)
        {
            yield return ChooseSpySatelliteTarget(portrait);
            _renderer.ToggleCommPod(P1);
            Assert.IsTrue(_renderer.IsCommPodOpen(P1));
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            Press(keyboard.escapeKey);
            yield return null;
            Release(keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(_renderer.IsCommPodOpen(P1), "Escape shrinks the zoomed Comm Pod back.");
            Assert.AreEqual(CardChoiceSide.Opponent, SceneSession().Screen.ChoiceSide, "The play is not cancelled yet.");
            Press(keyboard.escapeKey);
            yield return null;
            Release(keyboard.escapeKey);
            yield return null;
            Assert.AreNotEqual(CardChoiceSide.Opponent, SceneSession().Screen.ChoiceSide, "With nothing zoomed, Escape cancels.");
            Assert.IsFalse(pause.IsPaused);
        }

        [UnityTest]
        public IEnumerator AFoldedPodGlowsOnce_AndNotUnderReduceMotion([Values(false, true)] bool reduceMotion)
        {
            yield return Open();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;
            _renderer.ReduceMotion = reduceMotion;
            _renderer.ToggleCommPod(P2);
            var swap = session.Screen.Hand.First(c => c.Definition.Id == "action.planet-swap");
            session.SelectCard(swap.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Swap Planets"));
            session.ClickCard(session.Screen.View.Tables[P1].SelectMany(g => g.Cards).First().InstanceId);
            Assert.AreEqual(CardChoiceSide.Own, session.Screen.ChoiceSide);
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.AreEqual(!reduceMotion, _renderer.CommPodOf(P2).Find("Fold glow") != null, "The pod glows as its drawer folds, unless motion is reduced.");
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsNull(_renderer.CommPodOf(P2).Find("Fold glow"), "A redraw during the same choice does not glow again.");
        }

        [UnityTest]
        public IEnumerator PlanetSwapFoldsDrawersForOwnChoice_AndRestoresThemAfterward([Values(false, true)] bool portrait)
        {
            yield return Open();
            _renderer.OneCommPodAtATime = portrait;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;
            _renderer.ToggleCommPod(P1);
            if (!portrait) _renderer.ToggleCommPod(P2);
            var swap = session.Screen.Hand.First(c => c.Definition.Id == "action.planet-swap");
            session.SelectCard(swap.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Label == "Swap Planets"));
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsFalse(_renderer.IsCommPodOpen(P1), "The opponent choice folds the opened drawers until a pod is zoomed.");
            _renderer.ToggleCommPod(P1);
            Assert.IsTrue(_renderer.IsCommPodOpen(P1));
            Assert.AreEqual(CardChoiceSide.Opponent, session.Screen.ChoiceSide);
            Assert.Less(_renderer.GroupAreaOf(P0, StarSystemId.Lyra).GetComponentInParent<CanvasGroup>().alpha, 1f);
            session.ClickCard(session.Screen.View.Tables[P1].SelectMany(g => g.Cards).First().InstanceId);
            Assert.AreEqual(CardChoiceSide.Own, session.Screen.ChoiceSide);
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsFalse(_renderer.IsCommPodOpen(P1));
            Assert.IsFalse(_renderer.IsCommPodOpen(P2));
            session.ClickCard(session.Screen.View.Tables[P0].SelectMany(g => g.Cards).First().InstanceId);
            Assert.AreEqual(CardChoiceSide.Neither, session.Screen.ChoiceSide);
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsTrue(_renderer.IsCommPodOpen(P1), "At confirm the drawer of the opponent whose Planet was picked is open.");
            Assert.IsFalse(_renderer.IsCommPodOpen(P2), "At confirm no other drawer is open, in landscape and portrait alike.");
        }

        [UnityTest]
        public IEnumerator ARogueOnlyOpponent_ShowsTheirCardsAndCount_WithinThePod(
            [Values(false, true)] bool portrait, [Values(1, 2)] int rogueCount)
        {
            yield return Open(5);
            yield return UseLayout(portrait);
            yield return Show(Game.Create(5, 7UL));
            var normalHeight = Bounds(_renderer.CommPodOf(P1)).height;
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            deck[1] = deck[6] = definitions.First(d => d.Id == "rogue.planet");
            var game = Game.Create(5, deck, new Pcg32(7UL));
            Assert.IsTrue(game.Execute(new EndTurn(P0)).Accepted);
            for (var i = 0; i < rogueCount; i++)
            {
                var rogue = game.ViewFor(P1).Hand.First(c => c.Definition.Kind == CardKind.RoguePlanet);
                Assert.IsTrue(game.Execute(new PlacePlanet(P1, rogue.InstanceId, null)).Accepted);
            }
            Assert.IsTrue(game.Execute(new EndTurn(P1)).Accepted);
            yield return Show(game);

            var pod = _renderer.CommPodOf(P1);
            Assert.IsFalse(pod.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "No systems"));
            var rogues = pod.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Unassigned");
            CollectionAssert.Contains(Texts(rogues), $"{rogueCount}");
            Assert.AreEqual(rogueCount, rogues.GetComponentsInChildren<CardView>().Length);
            Assert.AreEqual(normalHeight, Bounds(pod).height, 0.1f, "A Rogue-only pod keeps the normal row height.");
            var within = Bounds(pod);
            var rogueBounds = Bounds(rogues);
            Assert.GreaterOrEqual(rogueBounds.yMin, within.yMin - 0.1f);
            Assert.LessOrEqual(rogueBounds.yMax, within.yMax + 0.1f);
            foreach (var other in new[] { P0, new PlayerId(3), new PlayerId(4) })
                Assert.IsFalse(within.Overlaps(Bounds(_renderer.CommPodOf(other))), "The opponent pods keep their own space.");
        }

        [UnityTest]
        public IEnumerator HandSizeReadsAsCards_WithoutCardBacks_EvenAboveSeven([Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var warp = DeckFactory.CreateDeck().First(c => c.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 40).ToArray(), new Pcg32(7UL), startingPlayer: 1);
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer };
            yield return Show(game, seats, new[] { Difficulty.Normal, Difficulty.Hard });
            var pod = _renderer.CommPodOf(P1);
            Assert.AreEqual(0, pod.GetComponentsInChildren<Image>().Count(i => i.name == "Card back"));
            Assert.AreEqual("7 cards", pod.Find("Hand size").GetComponent<TMP_Text>().text);
            Assert.IsFalse(Texts(pod).Any(t => t.Contains("Hand ") || t.Contains("Hard")));
            Assert.IsFalse(Texts(pod).Any(t => t.StartsWith("+")));

            for (var i = 0; i < 3; i++)
                Assert.IsTrue(game.Execute(new PlayAction(P1, game.ViewFor(P1).Hand.First().InstanceId)).Accepted);
            yield return Show(game, seats);
            pod = _renderer.CommPodOf(P1);
            Assert.AreEqual(0, pod.GetComponentsInChildren<Image>().Count(i => i.name == "Card back"));
            Assert.AreEqual("10 cards", pod.Find("Hand size").GetComponent<TMP_Text>().text);
        }

        [UnityTest]
        public IEnumerator HandSizeUsesSingularOnlyForOne_AndFitsBothLayouts([Values(0, 1, 4)] int count, [Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var money = DeckFactory.CreateDeck().First(c => c.Id == "money.1");
            var game = Game.Create(2, Enumerable.Repeat(money, 100).ToArray(), new Pcg32(7UL), startingPlayer: 1);
            while (game.ViewFor(P1).Hand.Count > count)
            {
                foreach (var card in game.ViewFor(P1).Hand.Take(Mathf.Min(3, game.ViewFor(P1).Hand.Count - count)).ToArray())
                    Assert.IsTrue(game.Execute(new PlayToVault(P1, card.InstanceId)).Accepted);
                if (game.ViewFor(P1).Hand.Count == count) break;
                Assert.IsTrue(game.Execute(new EndTurn(P1, forced: true)).Accepted);
                var excess = game.ViewFor(P0).Hand.Skip(CoreInfo.MaxHandSizeAtTurnEnd).Select(c => c.InstanceId).ToArray();
                Assert.IsTrue(game.Execute(new EndTurn(P0, forced: true)).Accepted);
                if (excess.Length > 0) Assert.IsTrue(game.Execute(new DiscardCards(P0, excess)).Accepted);
            }
            yield return Show(game, new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            var pod = _renderer.CommPodOf(P1);
            var hand = pod.Find("Hand size").GetComponent<TMP_Text>();
            Assert.AreEqual(count == 1 ? "1 card" : $"{count} cards", hand.text);
            Assert.IsNull(pod.Find("Hand icon"));
            hand.ForceMeshUpdate();
            Assert.IsFalse(hand.isTextTruncated, "The hand size remains readable.");
            AssertWithin(Bounds(hand.rectTransform), Bounds(pod), "The hand size fits inside its pod.");
            Assert.IsFalse(Bounds(hand.rectTransform).Overlaps(Bounds(pod.Find("Vault").GetComponent<RectTransform>())),
                "The hand size and Vault readout have separate space.");
        }

        [UnityTest]
        public IEnumerator CrowdedMiniatures_ShrinkBeforeOverlapping([Values(7, 8)] int count, [Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var game = CrowdedMiniaturesGame(count);
            yield return Show(game);
            var pod = _renderer.CommPodOf(P1);
            var floor = pod.Find("Miniature Holo Floor");
            var cards = floor.Cast<Transform>().OrderBy(c => ((RectTransform)c).anchoredPosition.x).Select(c => c.GetComponentInChildren<CardView>()).ToArray();
            Assert.AreEqual(count, cards.Length);
            foreach (var card in cards)
            {
                Assert.That(card.transform.localScale.x, Is.InRange(0.22f - 0.0001f, 0.28f));
                AssertWithin(Bounds((RectTransform)card.transform), Bounds(pod), "Every miniature fits its pod.");
            }
            for (var i = 1; i < count; i++)
            {
                var previous = Bounds((RectTransform)cards[i - 1].transform);
                var current = Bounds((RectTransform)cards[i].transform);
                if (count == 7) Assert.GreaterOrEqual(current.xMin, previous.xMax - 0.1f, "Seven groups fit without overlap.");
                else
                {
                    Assert.AreEqual(0.22f, cards[i].transform.localScale.x, 0.0001f);
                    Assert.Less(current.xMin, previous.xMax, "Eight groups overlap only at the minimum scale.");
                }
            }
        }

        /// <summary>
        /// Between a fitting row and an overlapping one the columns do not fit with their full gaps but still have room apart:
        /// the ordinary gaps give way, the gaps beside a Complete System keep their 8 px, and only overlapping cards may let glows touch.
        /// </summary>
        [UnityTest]
        public IEnumerator CrowdedMiniatures_SqueezeOrdinaryGapsFirst_AndKeepCompleteGapsWhileCardsStayApart([Values(6, 7, 8)] int count, [Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            yield return Show(CrowdedMiniaturesGame(count));
            var pod = _renderer.CommPodOf(P1);
            var floor = pod.Find("Miniature Holo Floor");
            var rims = pod.Find(ScreenRenderer.RimLayerName);
            var columns = floor.Cast<Transform>().OrderBy(c => ((RectTransform)c).anchoredPosition.x).ToArray();
            Assert.AreEqual(count, columns.Length);
            var cards = columns.Select(c => Bounds((RectTransform)c.GetComponentInChildren<CardView>().transform)).ToArray();
            var gaps = Enumerable.Range(1, count - 1).Select(i => cards[i].xMin - cards[i - 1].xMax).ToArray();
            var complete = columns.Select(c => rims != null && rims.Find(ScreenRenderer.RimNamePrefix + c.name) != null).ToArray();
            Assert.IsTrue(complete.Any(c => c), "The scripted game has a Complete System.");
            var squeezed = false;
            for (var i = 0; i < gaps.Length; i++)
            {
                if (gaps[i] < -0.1f) continue;
                var beside = complete[i] || complete[i + 1];
                if (beside) Assert.GreaterOrEqual(gaps[i], 8f - 0.1f, $"The gap {i} beside a Complete column keeps 8 px while cards stay apart.");
                else if (gaps[i] < 6f - 0.1f) squeezed = true;
            }
            // Seven columns on the landscape pod are the in-between case: too wide for 6 px gaps at the minimum scale, yet apart.
            if (count == 7 && !portrait) Assert.IsTrue(squeezed, "Ordinary gaps give way before any card overlaps.");
        }

        /// <summary>A crowded opponent Table, also used for the ScreenshotTool comparison.</summary>
        internal static Game CrowdedMiniaturesGame(int count)
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            var systems = new[] { "aquila", "andromeda", "cygnus", "draco", "phoenix", "pegasus", "orion", "cassiopeia" };
            var positions = new[] { 1, 3, 5, 7, 9, 12, 13, 16 };
            for (var i = 0; i < count; i++) deck[positions[i]] = definitions.First(d => d.Id == "planet." + systems[i]);
            deck[17] = definitions.First(d => d.Id == "planet.draco");
            var game = Game.Create(2, deck, new Pcg32(7UL));
            for (var turn = 0; turn < 3; turn++)
            {
                foreach (var card in game.ViewFor(P0).Hand.Take(2).ToArray())
                    Assert.IsTrue(game.Execute(new PlayToVault(P0, card.InstanceId)).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P0, forced: true)).Accepted);
                foreach (var card in game.ViewFor(P1).Hand.Where(c => c.Definition.IsPlanet).Take(3).ToArray())
                    Assert.IsTrue(game.Execute(new PlacePlanet(P1, card.InstanceId, card.Definition.Systems[0])).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P1, forced: true)).Accepted);
            }
            return game;
        }

        [UnityTest]
        public IEnumerator MiniatureLabels_ShowHeldAndSizeInSystemColour_AndKeepThemThroughTaxPlayback([Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(c => c.Id == "money.1"), 40).ToArray();
            deck[1] = deck[3] = definitions.First(c => c.Id == "planet.lyra");
            deck[5] = definitions.First(c => c.Id == "planet.draco");
            var game = Game.Create(2, deck, new Pcg32(7UL), startingPlayer: 1);
            foreach (var card in game.ViewFor(P1).Hand.Where(c => c.Definition.IsPlanet).ToArray())
                Assert.IsTrue(game.Execute(new PlacePlanet(P1, card.InstanceId, card.Definition.Systems[0])).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(P1)).Accepted);
            yield return Show(game);

            var complete = _renderer.GroupAreaOf(P1, StarSystemId.Lyra).Find("Amount").GetComponent<TMP_Text>();
            var incomplete = _renderer.GroupAreaOf(P1, StarSystemId.Draco).Find("Amount").GetComponent<TMP_Text>();
            Assert.AreEqual("2/2", complete.text);
            Assert.AreEqual("1/2", incomplete.text);
            complete.ForceMeshUpdate();
            incomplete.ForceMeshUpdate();
            Assert.AreEqual((Color32)Tokens.Colors.Background, complete.textInfo.characterInfo[0].color);
            var pill = complete.transform.parent.Find("Complete pill").GetComponent<Image>();
            Assert.AreEqual(CardPalette.SystemColour(StarSystemId.Lyra), pill.color);
            Assert.IsNull(complete.transform.parent.Find("Star"));
            Assert.AreEqual((Color32)CardPalette.SystemColour(StarSystemId.Draco), incomplete.textInfo.characterInfo[0].color);
            Assert.IsFalse(complete.isTextTruncated);
            Assert.IsFalse(incomplete.isTextTruncated);
            Assert.GreaterOrEqual(complete.fontSize, 8f, "The miniature label stays legible, not shrunk to the autosize floor.");
            Assert.GreaterOrEqual(incomplete.fontSize, 8f, "The miniature label stays legible, not shrunk to the autosize floor.");

            var cue = FeedbackCue.PlayTaxUpdate(P1, StarSystemId.Lyra, 0, 1, 2);
            _renderer.HoldPlayback(new[] { cue });
            Assert.AreEqual("2/2", complete.text);
            _renderer.ShowTaxNow(cue);
            Assert.AreEqual("2/2", complete.text);
            _renderer.ReleasePlayback();
            Assert.AreEqual("2/2", complete.text);
        }

        [UnityTest]
        public IEnumerator ArenaPods_ShowAvatarArcs_AndMiniatureCardStacksWithCounts([Values(false, true)] bool portrait)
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
            var dial = avatar.GetComponent<PlayerAvatar>();
            Assert.IsNotNull(dial, "The avatar is the shared Dial.");
            Assert.IsEmpty(avatar.GetComponentsInChildren<Image>(true), "The pod draws no disc or arcs of its own.");
            Assert.AreEqual(1, Enumerable.Range(0, PlayerAvatar.SegmentCount).Count(dial.IsSegmentFull),
                "The full segments are the player's Complete Systems.");
            Assert.AreEqual(ScreenRenderer.CommPodColour(P1), dial.Colour, "An earned segment is the player's colour, not the accent colour.");
            Assert.AreNotEqual(Tokens.Colors.Accent, dial.Colour);
            var earned = Enumerable.Range(0, PlayerAvatar.SegmentCount).Single(dial.IsSegmentFull);
            foreach (var unearned in Enumerable.Range(0, PlayerAvatar.SegmentCount).Where(i => i != earned))
            {
                Assert.Greater(SegmentAlpha(dial, earned), 0, "The earned segment is drawn.");
                Assert.Greater(SegmentAlpha(dial, unearned), 0, "An unearned segment is still drawn.");
                Assert.Less(SegmentAlpha(dial, unearned), SegmentAlpha(dial, earned) / 2, "An unearned segment is drawn clearly dimmer than the earned one.");
            }
            Assert.IsNull(pod.Find("Sphere"));
            Assert.IsFalse(Texts(pod).Contains("SYSTEMS"));
            Assert.IsNull(pod.Find("Hand icon"));
            Assert.AreEqual($"{game.ViewFor(P0).OpponentHandSizes[P1]} cards", pod.Find("Hand size").GetComponent<TMP_Text>().text);
            Assert.AreEqual(0, pod.GetComponentsInChildren<Image>().Count(i => i.name == "Card back"));
            var group = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.IsNotNull(group);
            Assert.AreEqual("2/2", group.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Amount").text);
            Assert.IsNotNull(group.Find("Complete pill"), "A Complete System carries a colour pill.");
            Assert.IsNull(group.Find("Complete glow"), "The old fill-and-outline glow is gone.");
            Assert.IsNotNull(RimOf(StarSystemId.Lyra));
            CollectionAssert.AreEqual(game.ViewFor(P0).Tables[P1].Single().Cards.Concat(game.ViewFor(P0).Tables[P1].Single().AddOns).Select(c => c.ToString()),
                group.GetComponentsInChildren<CardView>().Select(c => c.name));
        }

        [UnityTest]
        public IEnumerator FourPopulatedPods_ShowOneMiniaturePerGroup_AndFitBothLayouts([Values(false, true)] bool portrait)
        {
            yield return Open(5);
            yield return UseLayout(portrait);
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            for (var seat = 1; seat < 5; seat++)
            {
                deck[seat] = deck[5 + seat] = definitions.First(d => d.Id == "planet.lyra");
                deck[10 + seat] = definitions.First(d => d.Id == "planet.draco");
            }
            var game = Game.Create(5, deck, new Pcg32(7UL));
            Assert.IsTrue(game.Execute(new EndTurn(P0)).Accepted);
            for (var seat = 1; seat < 5; seat++)
            {
                var player = new PlayerId(seat);
                foreach (var card in game.ViewFor(player).Hand.Where(c => c.Definition.IsPlanet).ToArray())
                    Assert.IsTrue(game.Execute(new PlacePlanet(player, card.InstanceId, card.Definition.Systems[0])).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            }
            yield return Show(game);
            var opponents = HotSeatSession.Start(game, openHands: true).Screen.Opponents;
            Assert.AreEqual(4, opponents.Count);
            var screen = Bounds((RectTransform)Object.FindFirstObjectByType<DeviceLayout>().transform);
            var area = Bounds((RectTransform)_renderer.CommPodOf(opponents[0].Player).parent);
            AssertWithin(area, screen, "The Comm Pods area lies on the screen.");
            Rect? previous = null;
            foreach (var opponent in opponents)
            {
                var pod = _renderer.CommPodOf(opponent.Player);
                var within = Bounds(pod);
                AssertWithin(within, screen, $"{opponent.Player}'s Comm Pod lies on the screen.");
                AssertWithin(within, area, $"{opponent.Player}'s Comm Pod lies in the Comm Pods area.");
                var floor = pod.Find("Miniature Holo Floor");
                Assert.AreEqual(2, floor.childCount);
                Assert.AreEqual(3, floor.GetComponentsInChildren<CardView>().Length);
                Assert.IsFalse(floor.GetComponentsInChildren<Image>().Any(i => i.sprite == Surfaces.DashedCardOutline),
                    "Miniatures have no dashed frames or missing-Planet outlines.");
                Assert.AreEqual(1, floor.GetComponentsInChildren<Image>().Count(i => i.name == "Complete pill"));
                Assert.IsFalse(pod.GetComponentsInChildren<Image>().Any(i => i.name == "Card back"));
                // Every card, count pill and Complete frame stays inside its pod.
                foreach (var graphic in floor.GetComponentsInChildren<Graphic>().Where(g => g.name != ScreenRenderer.RimGlowName && g.name != "Sheen band"))
                    AssertWithin(Bounds(graphic.rectTransform), within, $"{graphic.name} of {opponent.Player}'s miniature lies in their pod.");
                foreach (Transform column in floor)
                {
                    var label = column.Find("Amount").GetComponent<TMP_Text>();
                    var cards = column.GetComponentsInChildren<CardView>();
                    Assert.Less(Bounds(label.rectTransform).yMax,
                        cards.Min(card => Bounds((RectTransform)card.transform).yMin),
                        "The held count stays below every miniature column.");
                }
                if (previous.HasValue)
                {
                    Assert.IsFalse(previous.Value.Overlaps(within), "The Comm Pods do not overlap.");
                    Assert.Greater(within.center.x, previous.Value.center.x, "The Comm Pods lie side by side across the screen.");
                }
                previous = within;
            }
        }

        internal static Game AdjacentCompleteMiniaturesGame()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 60).ToArray();
            var ids = new[] { "planet.lyra", "planet.lyra", "planet.draco", "planet.draco" };
            for (var i = 0; i < ids.Length; i++) deck[1 + 2 * i] = definitions.First(d => d.Id == ids[i]);
            var game = Game.Create(2, deck, new Pcg32(7UL));
            for (var turn = 0; turn < 2; turn++)
            {
                foreach (var card in game.ViewFor(P0).Hand.Take(2).ToArray())
                    Assert.IsTrue(game.Execute(new PlayToVault(P0, card.InstanceId)).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P0, forced: true)).Accepted);
                foreach (var card in game.ViewFor(P1).Hand.Where(c => c.Definition.IsPlanet).Take(3).ToArray())
                    Assert.IsTrue(game.Execute(new PlacePlanet(P1, card.InstanceId, card.Definition.Systems[0])).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P1, forced: true)).Accepted);
            }
            return game;
        }

        [UnityTest]
        public IEnumerator AdjacentCompleteMiniatures_KeepTheirGlowsApartAndBelowThePodBox([Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            yield return Show(AdjacentCompleteMiniaturesGame());
            var pod = _renderer.CommPodOf(P1);
            var glows = new[] { RimGlow(StarSystemId.Lyra), RimGlow(StarSystemId.Draco) }
                .Select(g => Bounds(g.rectTransform)).OrderBy(b => b.xMin).ToArray();
            Assert.LessOrEqual(glows[0].xMax, glows[1].xMin + 0.01f, "Adjacent Complete miniature glows stay apart.");
            foreach (var glow in glows)
            {
                foreach (var name in new[] { "Pill", "Name", "Vault" })
                    Assert.LessOrEqual(glow.yMax, Bounds((RectTransform)pod.Find(name)).yMin + 0.01f,
                        "The glow stays below the pod box, name and Vault.");
            }
        }

        [UnityTest]
        public IEnumerator CompleteMiniature_HasASystemColouredFrame_WithoutFillOrOutline([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            var group = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.IsNull(group.Find("Complete glow"));
            Assert.IsNull(group.GetComponent<Outline>(), "No uGUI Outline on the group.");
            var frame = RimOf(StarSystemId.Lyra);
            Assert.IsNotNull(frame);
            Assert.IsNull(frame.GetComponent<Graphic>(), "The frame has no fill.");
            Assert.IsEmpty(frame.GetComponentsInChildren<Outline>(), "No uGUI Outline in the frame.");
            var colour = CardPalette.SystemColour(StarSystemId.Lyra);
            foreach (var edge in new[] { "Top", "Bottom", "Left", "Right" }) Assert.IsNull(frame.Find(edge), $"No frame line ({edge}).");
            var glow = RimGlow(StarSystemId.Lyra).color;
            Assert.AreEqual(colour.r, glow.r, 0.01f);
            Assert.AreEqual(colour.g, glow.g, 0.01f);
            Assert.AreEqual(colour.b, glow.b, 0.01f);
            foreach (var card in group.GetComponentsInChildren<CardView>())
                AssertWithin(Bounds((RectTransform)card.transform), Bounds(frame), "The frame surrounds the stack.");
            Assert.IsNotNull(group.Find("Complete pill"), "The Complete label is a colour pill.");
        }

        /// <summary>The rim of Player 1's Complete <paramref name="system"/> miniature, which lies in the layer over all the miniature's columns.</summary>
        private RectTransform RimOf(StarSystemId system) => (RectTransform)_renderer.CommPodOf(P1)
            .Find(ScreenRenderer.RimLayerName + "/" + ScreenRenderer.RimNamePrefix + _renderer.GroupAreaOf(P1, system).name);

        private RectTransform SheenBand(StarSystemId system) =>
            (RectTransform)RimOf(system).Find("Sheen").GetChild(0);

        private Image RimGlow(StarSystemId system) => _renderer.GroupAreaOf(P1, system).Find(ScreenRenderer.RimGlowName).GetComponent<Image>();

        [UnityTest]
        public IEnumerator CompleteMiniatureFrame_Breathes_AndSweepsASheen_WithNoComet([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            _renderer.ReduceMotion = false;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            var group = _renderer.GroupAreaOf(P1, StarSystemId.Lyra);
            Assert.IsNull(RimOf(StarSystemId.Lyra).Find("Comet"), "No travelling comet.");
            Assert.IsEmpty(group.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Comet")), "No comet panels remain.");
            var glow = RimGlow(StarSystemId.Lyra);
            var colour = CardPalette.SystemColour(StarSystemId.Lyra);
            Assert.AreEqual(colour.r, glow.color.r, 0.01f, "The glow is in the Star System's colour.");
            var low = float.MaxValue;
            var high = 0f;
            var band = SheenBand(StarSystemId.Lyra);
            var frame = (RectTransform)band.parent.parent;
            var xs = new System.Collections.Generic.List<float>();
            for (var waited = 0f; waited < 4.2f; waited += Time.unscaledDeltaTime)
            {
                low = Mathf.Min(low, glow.color.a);
                high = Mathf.Max(high, glow.color.a);
                xs.Add(frame.InverseTransformPoint(Bounds(band).center).x);
                yield return null;
            }
            Assert.Less(low, high * 0.6f, "The glow breathes down to roughly half strength.");
            Assert.Greater(xs.Max() - xs.Min(), frame.rect.width * 0.5f, "The sheen sweeps across the frame.");
            Assert.IsNotNull(band.parent.GetComponent<RectMask2D>(), "The sheen is clipped to the frame.");
            Assert.IsFalse(band.GetComponent<Image>().raycastTarget);
        }

        [UnityTest]
        public IEnumerator CompleteMiniatureRimGlow_IsABandOutsideTheFrame_AndSwingsClearlyHalfABreathApart([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            _renderer.ReduceMotion = false;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            var glow = RimGlow(StarSystemId.Lyra);
            var frame = RimOf(StarSystemId.Lyra);
            Assert.AreSame(Surfaces.RimGlow, glow.sprite);
            Assert.AreEqual(Image.Type.Sliced, glow.type);
            var frameBounds = Bounds(frame);
            var glowBounds = Bounds((RectTransform)glow.transform);
            Assert.GreaterOrEqual(frameBounds.xMin - glowBounds.xMin, 3f, "The band reaches past the frame on the left.");
            Assert.GreaterOrEqual(glowBounds.xMax - frameBounds.xMax, 3f, "...right.");
            Assert.GreaterOrEqual(glowBounds.yMax - frameBounds.yMax, 3f, "...top.");
            Assert.GreaterOrEqual(frameBounds.yMin - glowBounds.yMin, 3f, "...bottom.");
            Assert.Less(glowBounds.width, frameBounds.width * 1.8f, "It hugs the frame.");
            Assert.IsNull(glow.GetComponentInParent<Mask>(), "No mask clips the band.");
            Assert.IsNull(glow.GetComponentInParent<RectMask2D>(), "...nor a rect mask.");

            yield return PlayModeWait.Until(() => glow.color.a > 0.6f * 0.97f, "the glow to reach full strength", 6f);
            var high = glow.color.a;
            var start = Time.unscaledTimeAsDouble;
            yield return PlayModeWait.Until(() => Time.unscaledTimeAsDouble - start >= ScreenRenderer.RimBreathPeriod / 2f, "half a breath", 6f);
            Assert.Less(glow.color.a, high * 0.6f, "Half a breath later the glow is much dimmer.");
            Assert.Greater(glow.color.a, high * 0.3f, "...but still visible.");
        }

        [UnityTest]
        public IEnumerator CompleteMiniatureFrame_KeepsItsPhaseAcrossPodRebuild([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            _renderer.ReduceMotion = false;
            var game = TablesInPlay();
            yield return Show(game);
            var screen = HotSeatSession.Start(game, openHands: true).Screen;
            var frame = RimOf(StarSystemId.Lyra);
            float BandX() => frame.InverseTransformPoint(Bounds(SheenBand(StarSystemId.Lyra)).center).x;
            yield return PlayModeWait.Until(() => BandX() > frame.rect.center.x, "the sheen to cross the middle of the frame", 6f);
            var before = BandX();
            var glowBefore = RimGlow(StarSystemId.Lyra).color.a;
            _renderer.Render(screen, false);
            var rebuilt = RimOf(StarSystemId.Lyra);
            Assert.Less(Mathf.Abs(before - rebuilt.InverseTransformPoint(Bounds(SheenBand(StarSystemId.Lyra)).center).x), frame.rect.width * 0.1f,
                "Rebuilding the pod preserves the sheen's phase.");
            Assert.AreEqual(glowBefore, RimGlow(StarSystemId.Lyra).color.a, 0.1f, "Rebuilding the pod preserves the breath's phase.");
        }

        [UnityTest]
        public IEnumerator CompleteMiniatureFrame_IsStillAtFullStrength_UnderReduceMotion()
        {
            yield return Open();
            _renderer.ReduceMotion = true;
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            var frame = RimOf(StarSystemId.Lyra);
            Assert.IsNotNull(frame, "The frame stays.");
            Assert.IsNull(frame.Find("Sheen"), "No sheen.");
            var glow = RimGlow(StarSystemId.Lyra);
            var first = glow.color.a;
            Assert.Greater(first, 0f, "The glow stays.");
            for (var i = 0; i < 40; i++) yield return null;
            Assert.AreEqual(first, glow.color.a, 0f, "No breath.");
            Assert.AreEqual(first, RimGlow(StarSystemId.Lyra).color.a);
        }

        [UnityTest]
        public IEnumerator CompleteMiniatureFrames_FitTheirOwnColumn([Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var game = SixGroups();
            yield return Show(game);
            var pod = _renderer.CommPodOf(P1);
            var floor = pod.Find("Miniature Holo Floor");
            var rims = pod.Find(ScreenRenderer.RimLayerName).Cast<Transform>().Select(t => (RectTransform)t).ToArray();
            Assert.AreEqual(2, rims.Length, "Andromeda and Cassiopeia are Complete.");
            foreach (var frame in rims)
            {
                var root = floor.Find(frame.name.Substring(ScreenRenderer.RimNamePrefix.Length));
                var cards = root.GetComponentsInChildren<CardView>().Select(c => Bounds((RectTransform)c.transform)).ToArray();
                var bottom = cards.Min(c => c.yMin);
                var top = cards.Max(c => c.yMax);
                var margin = Bounds(frame).yMax - top;
                Assert.AreEqual(margin, bottom - Bounds(frame).yMin, 0.5f, "The frame hugs its own cards, equal margin at both ends.");
                Assert.Less(margin, 10f * frame.lossyScale.y + 1f, "No room beyond the thin margin.");
            }
        }

        /// <summary>
        /// Five players; Player 2 gets ten groups, Andromeda and Cassiopeia Complete (next to each other) and eight more, one
        /// Planet each but two in Aquila: more than a pod of four opponents holds side by side at the smallest card size.
        /// </summary>
        private static Game TenGroups()
        {
            var definitions = DeckFactory.CreateDeck();
            CardDefinition Planet(string id) => definitions.First(d => d.Id == id);
            var planets = new[]
            {
                "andromeda", "andromeda", "andromeda", "cassiopeia", "cassiopeia", "cassiopeia",
                "aquila", "cygnus", "centaurus", "draco", "lyra", "orion", "pegasus", "phoenix", "aquila",
            }.Select(n => Planet("planet." + n)).ToArray();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 100).ToArray();
            // Five players are dealt five cards one by one, then each turn draws two: Player 2 holds cards 1, 6, 11, 16 and 21,
            // and draws cards 27 and 28 on its first turn and ten cards later on each turn after.
            var seat1 = new List<int> { 1, 6, 11, 16, 21 };
            for (var turn = 0; turn < 5; turn++) { seat1.Add(27 + 10 * turn); seat1.Add(28 + 10 * turn); }
            for (var i = 0; i < planets.Length; i++) deck[seat1[i]] = planets[i];
            var game = Game.Create(5, deck, new Pcg32(7UL));
            for (var turn = 0; turn < 5; turn++)
            for (var seat = 0; seat < 5; seat++)
            {
                var player = new PlayerId(seat);
                if (seat == 1)
                {
                    foreach (var card in game.ViewFor(player).Hand.Where(c => c.Definition.IsPlanet).Take(3).ToArray())
                    {
                        var placed = game.Execute(new PlacePlanet(player, card.InstanceId, card.Definition.Systems[0]));
                        Assert.IsTrue(placed.Accepted, placed.RejectionReason);
                    }
                }
                else
                {
                    // The others bank two cards, so the Hand limit never asks them to discard.
                    foreach (var card in game.ViewFor(player).Hand.Take(2).ToArray())
                        Assert.IsTrue(game.Execute(new PlayToVault(player, card.InstanceId)).Accepted);
                }
                Assert.IsTrue(game.Execute(new EndTurn(player, forced: true)).Accepted);
            }
            return game;
        }

        /// <summary>Whether <paramref name="a"/> is drawn before <paramref name="b"/>: it comes first in the hierarchy's depth-first order.</summary>
        private static bool DrawnBefore(Transform a, Transform b)
        {
            List<int> Path(Transform t)
            {
                var path = new List<int>();
                for (; t.parent != null; t = t.parent) path.Insert(0, t.GetSiblingIndex());
                return path;
            }
            var (pathA, pathB) = (Path(a), Path(b));
            for (var i = 0; i < Mathf.Min(pathA.Count, pathB.Count); i++)
                if (pathA[i] != pathB[i]) return pathA[i] < pathB[i];
            return pathA.Count < pathB.Count;
        }

        [UnityTest]
        public IEnumerator OnACrowdedMiniature_NoColumnsCardsAreDrawnOverAnyCompleteSystemsRim()
        {
            yield return Open(5);
            yield return UseLayout(false);
            var game = TenGroups();
            yield return Show(game);
            var pod = _renderer.CommPodOf(P1);
            var floor = pod.Find("Miniature Holo Floor");
            var columns = floor.Cast<Transform>().Select(c => (RectTransform)c).OrderBy(c => c.anchoredPosition.x).ToArray();
            Assert.AreEqual(10, columns.Length, "The scripted game gives ten groups.");
            Assert.Less(columns[1].anchoredPosition.x - columns[0].anchoredPosition.x, columns[0].rect.width,
                "The miniature is crowded: the two Complete Systems, side by side, overlap.");

            var layer = pod.Find(ScreenRenderer.RimLayerName);
            Assert.IsNotNull(layer, "The rims lie in a layer of their own.");
            Assert.AreEqual(2, layer.childCount, "A rim for each Complete System.");
            var cards = floor.GetComponentsInChildren<CardView>();
            foreach (Transform rim in layer)
            {
                foreach (var card in cards)
                    Assert.IsTrue(DrawnBefore(card.transform, rim), $"{card.name} is drawn under {rim.name}, whichever column it lies in.");
                var own = floor.Find(rim.name.Substring(ScreenRenderer.RimNamePrefix.Length)).GetComponentsInChildren<CardView>()
                    .Select(c => Bounds((RectTransform)c.transform));
                foreach (var bounds in own) AssertWithin(bounds, Bounds((RectTransform)rim), $"{rim.name} surrounds its own cards.");
            }
        }

        [UnityTest]
        public IEnumerator MiniatureCards_FitTheLowerFloorInLandscape_AndShowOnlyTheirBadgeWhenCovered()
        {
            yield return Open();
            yield return UseLayout(false);
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            yield return Show(game, OneHuman);
            var cards = _renderer.GroupAreaOf(P1, StarSystemId.Lyra).GetComponentsInChildren<CardView>().Select(c => (RectTransform)c.transform).ToArray();
            Assert.GreaterOrEqual(cards.Length, 2);
            var scale = cards[0].localScale.x;
            // The floor starts under the Last Move Tag (#581), which takes a part of its height from the tallest column's scale.
            Assert.That(scale, Is.InRange(0.24f, 0.28f), "The lower floor keeps miniatures near their preferred scale.");
            Assert.AreEqual(34f * scale, Mathf.Abs(cards[1].anchoredPosition.y - cards[0].anchoredPosition.y), 0.05f, "A covered card shows 34 px of itself.");
            Assert.IsFalse(cards[0].GetComponent<CardView>().PlateOnTop, "Its Cash Value badge, not its plate, is what shows.");
        }

        /// <summary>Player 2 gets six groups: Andromeda 3/3, Cassiopeia 3/3, Centaurus, Pegasus, Aquila and Cygnus 2/3.</summary>
        private static Game SixGroups()
        {
            var definitions = DeckFactory.CreateDeck();
            CardDefinition Planet(string id) => definitions.First(d => d.Id == id);
            var planets = new[]
            {
                "andromeda", "andromeda", "andromeda", "cassiopeia", "cassiopeia", "cassiopeia", "centaurus", "centaurus",
                "pegasus", "pegasus", "aquila", "aquila", "cygnus", "cygnus",
            }.Select(n => Planet("planet." + n)).ToArray();
            var deck = Enumerable.Repeat(Planet("planet.orion"), 60).ToArray();
            var seat1 = new List<int> { 1, 3, 5, 7, 9 };
            for (var turn = 0; turn < 5; turn++) { seat1.Add(12 + 4 * turn); seat1.Add(13 + 4 * turn); }
            for (var i = 0; i < planets.Length; i++) deck[seat1[i]] = planets[i];
            for (var i = 0; i < deck.Length; i++)
                if (!seat1.Take(planets.Length).Contains(i)) deck[i] = definitions.First(d => d.Id == "money.1");
            var game = Game.Create(2, deck, new Pcg32(7UL));
            for (var turn = 0; turn < 5; turn++)
            {
                // Player 0 banks two cards, so the Hand limit never asks them to discard.
                foreach (var card in game.ViewFor(P0).Hand.Take(2).ToArray())
                    Assert.IsTrue(game.Execute(new PlayToVault(P0, card.InstanceId)).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P0, forced: true)).Accepted);
                foreach (var card in game.ViewFor(P1).Hand.Where(c => c.Definition.IsPlanet).Take(3).ToArray())
                {
                    var placed = game.Execute(new PlacePlanet(P1, card.InstanceId, card.Definition.Systems[0]));
                    Assert.IsTrue(placed.Accepted, placed.RejectionReason);
                }
                Assert.IsTrue(game.Execute(new EndTurn(P1, forced: true)).Accepted);
            }
            return game;
        }

        [UnityTest]
        public IEnumerator SixGroups_ShrinkToFit_InsideThePod_AndAboveTheTurnBanner([Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var game = SixGroups();
            yield return Show(game);
            var table = HotSeatSession.Start(game, openHands: true).Screen.Opponents.Single();
            Assert.AreEqual(6, table.Floor.Count, "The scripted game gives six groups.");
            var pod = _renderer.CommPodOf(P1);
            var floor = pod.Find("Miniature Holo Floor");
            var pods = Bounds(pod);
            var banner = Bounds((RectTransform)_renderer.TurnText.parent);
            foreach (var graphic in floor.GetComponentsInChildren<Graphic>().Where(g => g.name != ScreenRenderer.RimGlowName && g.name != "Sheen band"))
            {
                var bounds = Bounds(graphic.rectTransform);
                AssertWithin(bounds, pods, $"{graphic.name} lies inside the pod.");
                Assert.GreaterOrEqual(bounds.yMin, banner.yMax, $"{graphic.name} stays above the turn banner.");
            }
            var columns = floor.Cast<Transform>().Select(c => (RectTransform)c).OrderBy(c => c.anchoredPosition.x).ToArray();
            Assert.AreEqual(6, columns.Length);
            var steps = Enumerable.Range(1, 5).Select(i => columns[i].anchoredPosition.x - columns[i - 1].anchoredPosition.x).ToArray();
            for (var i = 0; i < steps.Length; i++)
                Assert.AreEqual(i < 2 ? 8f : 6f, steps[i] - columns[i].rect.width, 0.1f,
                    "Complete columns have 8 px beside them; other gaps stay 6 px.");
            Assert.GreaterOrEqual(steps[0], columns[0].rect.width, "Six columns fit side by side before reaching the minimum scale.");
            var scale = floor.GetComponentInChildren<CardView>().transform.localScale.x;
            Assert.That(scale, Is.InRange(0.22f, 0.28f), "Stacks shrink to fit within the allowed range.");
            Assert.AreEqual(2, pod.Find(ScreenRenderer.RimLayerName).childCount, "Only Complete Systems carry a frame.");
        }

        /// <summary>Five players; every opponent has Lyra 2/2 and Phoenix 2/2, so all four are at Match Point.</summary>
        private static Game FourOpponentsAtMatchPoint() => OpponentsAtMatchPoint(5);

        /// <summary>The same game for <paramref name="players"/> players: every opponent has Lyra 2/2 and Phoenix 2/2.</summary>
        internal static Game OpponentsAtMatchPoint(int players)
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 80).ToArray();
            for (var seat = 1; seat < players; seat++)
            {
                deck[seat] = deck[players + seat] = definitions.First(d => d.Id == "planet.lyra");
                deck[2 * players + seat] = deck[3 * players + seat] = definitions.First(d => d.Id == "planet.phoenix");
            }
            var game = Game.Create(players, deck, new Pcg32(7UL));
            for (var round = 0; round < 2; round++)
                for (var seat = 0; seat < players; seat++)
                {
                    var player = new PlayerId(seat);
                    // The viewer banks two cards, so the Hand limit never asks them to discard.
                    if (seat == 0)
                        foreach (var card in game.ViewFor(player).Hand.Take(2).ToArray())
                            Assert.IsTrue(game.Execute(new PlayToVault(player, card.InstanceId)).Accepted);
                    else
                        foreach (var card in game.ViewFor(player).Hand.Where(c => c.Definition.IsPlanet).Take(3).ToArray())
                        {
                            var placed = game.Execute(new PlacePlanet(player, card.InstanceId, card.Definition.Systems[0]));
                            Assert.IsTrue(placed.Accepted, $"round {round} seat {seat}: {placed.RejectionReason}");
                        }
                    var ended = game.Execute(new EndTurn(player, forced: true));
                    Assert.IsTrue(ended.Accepted, $"round {round} seat {seat}: {ended.RejectionReason}");
                }
            return game;
        }

        [UnityTest]
        public IEnumerator FilledCommPodPills_CentreTheirGlyphs(
            [Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                yield return Open(2);
                yield return UseLayout(portrait: false);
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var seats = new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer };
                var difficulties = new[] { Difficulty.Normal, Difficulty.Hard };

                yield return Show(Game.Create(2, 7UL), seats, difficulties);
                var pod = _renderer.CommPodOf(P1);
                var next = (RectTransform)pod.Find("Next");
                AssertPillTextCentred(next, 1080f, next.GetComponentInChildren<TMP_Text>());
                var difficulty = pod.GetComponentsInChildren<TMP_Text>().Single(t => t.text == "HARD");
                AssertPillTextCentred((RectTransform)difficulty.transform.parent, 1080f, difficulty);

                yield return Show(OpponentsAtMatchPoint(2), seats, difficulties);
                pod = _renderer.CommPodOf(P1);
                var matchPoint = (RectTransform)pod.Find("Match Point");
                AssertPillTextCentred(matchPoint, 1080f, matchPoint.GetComponentInChildren<TMP_Text>());
                var group = pod.Find("Miniature Holo Floor/Lyra");
                AssertPillTextCentred((RectTransform)group.Find("Complete pill"), 1080f, group.Find("Amount").GetComponent<TMP_Text>());
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator DifficultyFollowsTheAIName_AndStaysClearOfCornerTags([Values(false, true)] bool portrait)
        {
            yield return Open(5);
            yield return UseLayout(portrait);
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.HumanPlayer };
            var difficulties = new[] { Difficulty.Normal, Difficulty.Easy, Difficulty.Normal, Difficulty.Hard, Difficulty.Normal };
            var names = new[] { "You", new string('W', 60), "Nyra", "Vex", "Korr" };

            foreach (var matchPoint in new[] { false, true })
            {
                yield return Show(matchPoint ? FourOpponentsAtMatchPoint() : Game.Create(5, 7UL), seats, difficulties, names);
                for (var seat = 1; seat < 5; seat++)
                {
                    var pod = _renderer.CommPodOf(new PlayerId(seat));
                    var labels = pod.GetComponentsInChildren<TMP_Text>();
                    var difficulty = labels.SingleOrDefault(t => t.text == difficulties[seat].ToString().ToUpperInvariant());
                    if (seats[seat] == SeatKind.HumanPlayer)
                    {
                        Assert.IsNull(difficulty);
                        continue;
                    }

                    Assert.IsNotNull(difficulty);
                    Assert.IsFalse(difficulty.isTextOverflowing);
                    AssertWithin(Bounds(difficulty.rectTransform), Bounds(pod), "Difficulty stays inside its Comm Pod.");
                    var name = (RectTransform)pod.Find("Name");
                    Assert.LessOrEqual(Bounds(name).xMax, Bounds(difficulty.rectTransform).xMin + 0.01f);
                    // Wherever the name and tag stand (beside each other, or on the row under the stats of a crowded landscape pod),
                    // they cover none of the pod's other content.
                    foreach (var other in new[] { "Vault", "Hand size", "Miniature Holo Floor", "No systems", "Next", "Match Point" })
                        foreach (var content in pod.GetComponentsInChildren<RectTransform>().Where(r => r.name == other))
                            // A portrait name's box is 24 high over 16 px text and stands 2 px into the Vault row's box; only its tag must be clear there.
                            foreach (var shape in portrait ? new[] { difficulty.rectTransform } : new[] { name, difficulty.rectTransform })
                                Assert.IsFalse(Bounds(shape).Overlaps(Bounds(content)), $"Seat {seat}, {(matchPoint ? "match point" : "normal")}: {shape.name} overlaps {other}.");
                    if (!matchPoint && seat != 1) continue;
                    var corner = (RectTransform)pod.Find(matchPoint ? "Match Point" : "Next");
                    Assert.IsFalse(Bounds(difficulty.rectTransform).Overlaps(Bounds(corner)));
                }
            }
        }

        [UnityTest]
        public IEnumerator MatchPointTag_SitsBesideTheAvatarInPortrait_ClearOfTheFloor_AndTheMiniaturesGrow()
        {
            yield return Open(5);
            yield return UseLayout(true);
            _renderer.OneCommPodAtATime = true;
            _renderer.ReduceMotion = true;
            var game = FourOpponentsAtMatchPoint();
            yield return Show(game);
            var opponents = HotSeatSession.Start(game, openHands: true).Screen.Opponents;
            Assert.AreEqual(4, opponents.Count);
            Assert.IsTrue(opponents.All(o => o.IsMatchPoint), "The scripted game puts every opponent at Match Point.");
            var area = Bounds((RectTransform)_renderer.CommPodOf(opponents[0].Player).parent);
            foreach (var opponent in opponents)
            {
                var pod = _renderer.CommPodOf(opponent.Player);
                Assert.IsNull(pod.Find("Match Point pulse"), "A Match Point pod has no glow.");
                var tag = (RectTransform)pod.Find("Match Point");
                Assert.IsNotNull(tag, $"{opponent.Player} shows the Match Point tag.");
                var tagBounds = Bounds(tag);
                var avatar = Bounds(_renderer.AvatarOf(opponent.Player));
                var floor = Bounds((RectTransform)pod.Find("Miniature Holo Floor"));
                Assert.GreaterOrEqual(tagBounds.yMin, avatar.yMin - 0.1f, "The tag lies in the avatar's row.");
                Assert.LessOrEqual(tagBounds.yMax, avatar.yMax + 0.1f, "The tag lies in the avatar's row.");
                Assert.IsTrue(tagBounds.xMin >= avatar.xMax || tagBounds.xMax <= avatar.xMin, "The tag sits beside the avatar, not over it.");
                Assert.IsFalse(tagBounds.Overlaps(floor), "The tag does not touch the Holo Floor.");
                AssertWithin(tagBounds, area, "The tag stays in the Comm Pods area.");
                foreach (var other in opponents)
                {
                    var pill = Bounds((RectTransform)_renderer.CommPodOf(other.Player).Find("Pill"));
                    Assert.IsFalse(tagBounds.Overlaps(pill), $"The tag does not cover {other.Player}'s avatar pill.");
                }
                var label = tag.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.AreEqual("MATCH POINT", label.text, "The wording stays.");
                Assert.LessOrEqual(label.textBounds.size.x, tag.rect.width + 0.5f, "The words fit inside the tag.");
                var scale = pod.Find("Miniature Holo Floor").GetComponentInChildren<CardView>().transform.localScale.x;
                Assert.GreaterOrEqual(scale, 0.24f, "The lower floor retains room for two-card stacks above minimum scale.");
            }
        }

        [UnityTest]
        public IEnumerator NextAndMatchPoint_SitOnATabOverThePillsTopEdge_AndLeaveTheNameWhole([Values(2, 5)] int players, [Values(false, true)] bool matchPoint)
        {
            yield return Open(players);
            yield return UseLayout(false);
            var seats = Enumerable.Range(0, players).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            var difficulties = Enumerable.Repeat(Difficulty.Normal, players).ToArray();
            var names = Enumerable.Range(0, players).Select(i => i == 0 ? "You" : "Vex").ToArray();
            names[players - 1] = "Zaelorian Vantab Extra Long Commander Of The Outer Rim Fleet";
            yield return Show(matchPoint ? OpponentsAtMatchPoint(players) : Game.Create(players, 7UL), seats, difficulties, names);
            var screen = Bounds((RectTransform)_renderer.CommPodOf(P1).GetComponentInParent<Canvas>().rootCanvas.transform);
            var tagName = matchPoint ? "Match Point" : "Next";
            for (var seat = 1; seat < players; seat++)
            {
                var pod = _renderer.CommPodOf(new PlayerId(seat));
                var pill = Bounds((RectTransform)pod.Find("Pill"));
                var tag = (RectTransform)pod.Find(tagName);
                var expectsTag = matchPoint || seat == 1;
                Assert.AreEqual(expectsTag, tag != null, matchPoint
                    ? $"Seat {seat}: every opponent is at Match Point and carries the tag."
                    : $"Seat {seat}: only the player after the viewer is NEXT.");
                if (tag == null) continue;
                var tagBounds = Bounds(tag);
                Assert.That(tagBounds.center.y, Is.EqualTo(pill.yMax).Within(1.5f), $"Seat {seat}: the tag is half above the pill's top edge.");
                Assert.LessOrEqual(tagBounds.xMax, pill.xMax + 0.1f, $"Seat {seat}: the tab stays over the pill.");
                Assert.GreaterOrEqual(tagBounds.xMax, pill.xMax - 32f, $"Seat {seat}: the tab sits at the pill's right end.");
                AssertWithin(tagBounds, screen, $"Seat {seat}: the tag stays on the screen.");
                var name = (TMP_Text)pod.Find("Name").GetComponent<TMP_Text>();
                var difficulty = pod.GetComponentsInChildren<TMP_Text>().Single(t => t.text == "NORMAL");
                Assert.IsFalse(tagBounds.Overlaps(Bounds(name.rectTransform)), $"Seat {seat}: the tag is clear of the name.");
                Assert.IsFalse(tagBounds.Overlaps(Bounds(difficulty.rectTransform)), $"Seat {seat}: the tag is clear of the Difficulty tag.");
                for (var other = 1; other < players; other++)
                    if (other != seat)
                        Assert.IsFalse(tagBounds.Overlaps(Bounds(_renderer.CommPodOf(new PlayerId(other)).Find("Pill") as RectTransform)), $"Seat {seat}: the tag is clear of seat {other}'s pill.");
                if (seat == players - 1)
                {
                    name.ForceMeshUpdate();
                    Assert.IsTrue(name.isTextTruncated, "The long name is cut with an ellipsis.");
                    Assert.LessOrEqual(Bounds(name.rectTransform).xMax, Bounds(difficulty.rectTransform).xMin + 0.01f, "A long name is cut before the Difficulty tag.");
                }
                else
                {
                    name.ForceMeshUpdate();
                    Assert.AreEqual("VEX", name.text.ToUpperInvariant());
                    Assert.GreaterOrEqual(name.rectTransform.rect.width, name.GetPreferredValues(name.text).x - 0.5f, $"Seat {seat}: VEX is shown whole.");
                    Assert.IsFalse(name.isTextOverflowing, $"Seat {seat}: VEX is not cut.");
                }
            }
        }

        private static void AssertWithin(Rect inner, Rect outer, string message)
        {
            Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.1f, message);
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.1f, message);
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.1f, message);
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.1f, message);
        }

        [UnityTest]
        public IEnumerator TouchingAMiniatureCard_OpensTheCommPodDrawer()
        {
            yield return Open();
            var game = TablesInPlay();
            yield return Show(game);
            var miniature = _renderer.CommPodOf(P1).GetComponentInChildren<CardView>();
            Assert.IsNotNull(miniature);
            yield return Click(Bounds((RectTransform)miniature.transform).center);
            Assert.IsTrue(_renderer.IsCommPodOpen(P1));
            Assert.IsNotNull(_renderer.CommPodDrawerOf(P1));
        }

        [UnityTest]
        public IEnumerator EmptyPods_SpreadEvenlyAcrossTheTop([Values(2, 5)] int players, [Values(false, true)] bool portrait)
        {
            yield return Open(players);
            yield return UseLayout(portrait);
            _renderer.Render(HotSeatSession.Start(Game.Create(players, 7UL), openHands: true).Screen, false);
            yield return null;
            var pods = Enumerable.Range(1, players - 1).Select(i => _renderer.CommPodOf(new PlayerId(i))).ToArray();
            foreach (var pod in pods) CollectionAssert.Contains(Texts(pod), "No systems yet");
            var area = (RectTransform)pods[0].parent;
            var edge = area.TransformPoint(new Vector3(area.rect.xMin, 0f)).x;
            var right = area.TransformPoint(new Vector3(area.rect.xMax, 0f)).x;
            var centres = pods.Select(p => p.TransformPoint(p.rect.center).x).ToArray();
            Assert.That(centres[0] - edge, Is.EqualTo(right - centres[centres.Length - 1]).Within(1f));
            if (centres.Length == 1) yield break;
            var gap = centres[1] - centres[0];
            Assert.That(gap, Is.EqualTo(2f * (centres[0] - edge)).Within(1f), "Each opponent occupies an equal share of the top row.");
            for (var i = 2; i < centres.Length; i++) Assert.That(centres[i] - centres[i - 1], Is.EqualTo(gap).Within(1f));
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
        public IEnumerator AClosedCommPod_ShowsNameAndVaultValue_WithoutDifficulty()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));

            yield return Show(game, OneHuman,
                new[] { Difficulty.Normal, Difficulty.Hard, Difficulty.Easy });

            var view = game.ViewFor(P0);
            var first = Texts(_renderer.CommPodOf(P1));
            StringAssert.Contains("PLAYER 2", first.Single(t => t.ToUpperInvariant().Contains("PLAYER 2")).ToUpperInvariant());
            StringAssert.DoesNotContain("Hard", string.Join("|", first));
            StringAssert.DoesNotContain("Hand ", string.Join("|", first));
            StringAssert.Contains(Crystals.Format(view.VaultValue(P1)), string.Join("|", first));
            var second = string.Join("|", Texts(_renderer.CommPodOf(P2)));
            StringAssert.DoesNotContain("Easy", second);
            StringAssert.DoesNotContain("Hand ", second);
            StringAssert.Contains(Crystals.Format(10), second, "Player 3 holds 10 in the Vault.");
        }

        [UnityTest]
        public IEnumerator OnlyTheViewersFloorShowsMissingPlanets_AfterHotSeatHandoff([Values(false, true)] bool portrait)
        {
            yield return Open(2);
            yield return UseLayout(portrait);
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            deck[0] = deck[1] = definitions.First(d => d.Id == "planet.draco");
            deck[2] = definitions.First(d => d.Id == "rogue.planet");
            var game = Game.Create(2, deck, new Pcg32(7UL));
            foreach (var player in new[] { P0, P1 })
            {
                foreach (var card in game.ViewFor(player).Hand.Where(c => c.Definition.IsPlanet).ToArray())
                    Assert.IsTrue(game.Execute(new PlacePlanet(player, card.InstanceId,
                        card.Definition.Kind == CardKind.RoguePlanet ? (StarSystemId?)null : StarSystemId.Draco)).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            }
            var session = HotSeatSession.Start(game);
            for (var turn = 0; turn < 2; turn++)
            {
                session.PlaybackFinished();
                Assert.IsTrue(session.Screen.ShowsHandoffScreen);
                session.ConfirmHandoff();
                session.PlaybackFinished();
                Assert.IsFalse(session.Screen.ShowsHandoffScreen);
                _renderer.Render(session.Screen, false);
                yield return null;
                Assert.AreEqual(new PlayerId(turn), session.Screen.Viewer);
                Assert.IsNull(_renderer.CommPodOf(session.Screen.Viewer));
                Assert.IsTrue(_renderer.HoloFloor.GetComponentsInChildren<Image>().Any(i => i.sprite == Surfaces.DashedCardOutline),
                    "The current viewer keeps missing-Planet outlines on their own Holo Floor.");
                foreach (var opponent in session.Screen.Opponents)
                {
                    var pod = _renderer.CommPodOf(opponent.Player);
                    Assert.IsFalse(pod.GetComponentsInChildren<Image>().Any(i => i.sprite == Surfaces.DashedCardOutline),
                        "Opponents' miniatures have no dashed frames or missing-Planet outlines.");
                }
                if (turn == 0) session.EndTurn();
            }
            var rogue = _renderer.CommPodOf(P0).GetComponentsInChildren<Transform>().Single(t => t.name == "Unassigned");
            StringAssert.StartsWith("1", rogue.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held").text);
        }
        private IEnumerator UseLayout(bool portrait)
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            var versionBefore = layout.Version;
            var drawsBefore = _renderer.DrawCount;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0, 0, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return PlayModeWait.ForRedrawAfterSimulating(versionBefore, drawsBefore);
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator OpeningACommPod_ShowsTheirTableCardByCard_AndTheirVault_AndClosingHidesThem()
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
        public IEnumerator TheOpenCommPodDrawer_HasAnOpaqueSurface([Values(false, true)] bool portrait)
        {
            yield return Open();
            yield return UseLayout(portrait);
            _renderer.ToggleCommPod(P1);

            var drawer = _renderer.CommPodDrawerOf(P1);
            Assert.IsNotNull(drawer);
            var surface = drawer.GetComponent<Image>();
            yield return PlayModeWait.Until(() => surface.canvasRenderer.GetInheritedAlpha() == 1f, "the Comm Pod drawer to finish opening");
            Canvas.ForceUpdateCanvases();
            var texture = surface.sprite.texture;
            var opacity = texture.GetPixel(texture.width / 2, texture.height / 2).a
                * surface.color.a * surface.canvasRenderer.GetInheritedAlpha();
            Assert.That(opacity, Is.GreaterThanOrEqualTo(0.95f));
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
        public IEnumerator VaultCardsAreUprightMiniatureFaces_AndTheDrawerEndsBelowThem()
        {
            yield return Open();
            yield return Show(TablesInPlay());
            _renderer.ReduceMotion = true;
            _renderer.ToggleCommPod(P2);
            Canvas.ForceUpdateCanvases();
            var drawer = _renderer.CommPodDrawerOf(P2);
            var row = drawer.Find("Vault cards");
            var faces = row.GetComponentsInChildren<CardView>();
            Assert.IsNotEmpty(faces, "Vault cards show their actual faces, including the Crystal chip.");
            foreach (var face in faces)
            {
                var bounds = Bounds((RectTransform)face.transform);
                Assert.Greater(bounds.height, bounds.width, "Each face is upright.");
                Assert.AreEqual(56f, bounds.width / drawer.lossyScale.x, 0.1f, "The face is the Comm Pod miniature size.");
            }
            Assert.AreEqual(8f, (Bounds((RectTransform)row).yMin - Bounds(drawer).yMin) / drawer.lossyScale.y, 0.1f);
        }

        [UnityTest]
        public IEnumerator AnEmptyVaultDrawerEndsUnderItsLabel()
        {
            yield return Open();
            yield return Show(TablesInPlay());
            _renderer.ReduceMotion = true;
            _renderer.ToggleCommPod(P1);
            Canvas.ForceUpdateCanvases();
            var drawer = _renderer.CommPodDrawerOf(P1);
            var label = (RectTransform)drawer.Find("Vault");
            Assert.That((Bounds(label).yMin - Bounds(drawer).yMin) / drawer.lossyScale.y, Is.InRange(0f, 8.1f),
                "An empty Vault leaves only bottom padding below its label, rather than an unused card row.");
        }

        internal static Game MixedVaultGame()
        {
            var definitions = DeckFactory.CreateDeck();
            var ids = new[] { "money.1", "money.5", "action.bounty", "money.3" };
            var deck = Enumerable.Range(0, 100).Select(i => definitions.First(d => d.Id == ids[i % ids.Length])).ToArray();
            var game = Game.Create(2, deck, new Pcg32(7UL));
            for (var turn = 0; turn < 6; turn++)
            {
                foreach (var card in game.ViewFor(P0).Hand.Take(2).ToArray())
                    Assert.IsTrue(game.Execute(new PlayToVault(P0, card.InstanceId)).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P0, forced: true)).Accepted);
                foreach (var card in game.ViewFor(P1).Hand.Take(3).ToArray())
                    Assert.IsTrue(game.Execute(new PlayToVault(P1, card.InstanceId)).Accepted);
                Assert.IsTrue(game.Execute(new EndTurn(P1, forced: true)).Accepted);
            }
            return game;
        }

        [UnityTest]
        public IEnumerator MixedVaultFacesOverlapInValueOrder_Scroll_AndLiftWhenHoveredOrHeld([Values(-1, 0)] int pointerId)
        {
            yield return Open();
            var game = MixedVaultGame();
            yield return Show(game);
            _renderer.ReduceMotion = true;
            _renderer.ToggleCommPod(P1);
            Canvas.ForceUpdateCanvases();
            var row = _renderer.CommPodDrawerOf(P1).Find("Vault cards");
            var scroll = row.GetComponent<ScrollRect>();
            Assert.IsTrue(scroll.horizontal);
            Assert.Greater(scroll.content.rect.width, ((RectTransform)row).rect.width);
            var faces = row.GetComponentsInChildren<CardView>();
            var ordered = game.ViewFor(P0).Vaults[P1].OrderByDescending(c => c.Definition.CashValue).ToArray();
            CollectionAssert.AreEqual(ordered.Select(c => c.ToString()), faces.Select(f => f.name));
            Assert.IsTrue(ordered.Any(c => c.Definition.Kind != CardKind.Money));
            for (var i = 1; i < faces.Length; i++)
                Assert.IsTrue(Bounds((RectTransform)faces[i - 1].transform).Overlaps(Bounds((RectTransform)faces[i].transform)));
            var first = (RectTransform)faces[0].transform;
            var rest = first.anchoredPosition;
            var pointer = new PointerEventData(EventSystem.current) { pointerId = pointerId };
            if (pointerId < 0) ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            yield return PlayModeWait.Until(() => first.anchoredPosition.y > rest.y + 3.9f, "the covered miniature to lift");
            Assert.AreEqual(scroll.content.childCount - 1, first.GetSiblingIndex());
            if (pointerId < 0) ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            else ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            yield return PlayModeWait.Until(() => first.GetSiblingIndex() == 0 && first.anchoredPosition == rest, "the miniature to return");
            scroll.horizontalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            Assert.Less(scroll.content.anchoredPosition.x, 0f, "The row can scroll to the cards at its end.");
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
        public IEnumerator OnAPhone_OpeningACommPodClosesTheOthers_AndItOpensAsADrawerBelowTheRowOfCommPods()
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
        public IEnumerator ThePlayingAIPodRisesWithItsColourBorderAndUnderline_InBothLayouts(
            [Values(false, true)] bool portrait, [Values(false, true)] bool reduceMotion)
        {
            yield return Open();
            yield return UseLayout(portrait);
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            _renderer.ReduceMotion = reduceMotion;
            yield return Show(game, OneHuman);

            var active = _renderer.CommPodOf(P1);
            var idle = _renderer.CommPodOf(P2);
            Assert.IsTrue(_renderer.CommPodIsActive(P1));
            Assert.IsFalse(_renderer.CommPodIsActive(P2));
            var area = (RectTransform)active.parent;
            var activeTop = area.InverseTransformPoint(active.Find("Pill").position).y;
            var idleTop = area.InverseTransformPoint(idle.Find("Pill").position).y;
            Assert.AreEqual(reduceMotion || portrait ? 0f : 6f, activeTop - idleTop, 0.01f);
            AssertWithin(Bounds(active), Bounds(area), "The playing pod stays inside its area.");
            var border = active.Find("Pill").GetComponent<Outline>();
            Assert.AreEqual(ScreenRenderer.CommPodColour(P1), border.effectColor);
            Assert.AreEqual(new Vector2(2f, 2f), border.effectDistance);
            Assert.IsNull(active.Find("Pulse"), "The old glow disc is gone.");
            var underline = active.Find("AI step underline");
            Assert.IsNotNull(underline);
            Assert.IsNull(idle.Find("AI step underline"));
            Assert.AreEqual(4f, ((RectTransform)underline).rect.height);
            AssertWithin(Bounds((RectTransform)underline), Bounds((RectTransform)active.Find("Pill")), "The underline overlays the pill's bottom padding.");
            Assert.IsFalse(Bounds((RectTransform)underline).Overlaps(Bounds((RectTransform)active.Find("Name"))), "The underline stays clear of the name.");
            Assert.IsFalse(Bounds((RectTransform)underline).Overlaps(Bounds((RectTransform)active.Find("Miniature Holo Floor"))), "The underline stays above the miniatures.");
            if (reduceMotion) Assert.AreEqual(1f, underline.GetComponent<Image>().fillAmount);

            _renderer.ToggleCommPod(P1);
            Assert.IsNotNull(_renderer.CommPodDrawerOf(P1));
            if (reduceMotion) Assert.AreEqual(1f, _renderer.CommPodDrawerOf(P1).localScale.y);
        }

        [UnityTest]
        public IEnumerator TheUnderlineFillsOverAISpeedDelay_AndRestartsForTheNextStep(
            [Values(AISpeed.Slow, AISpeed.Normal, AISpeed.Fast)] AISpeed speed)
        {
            var settings = GameLaunch.Settings;
            var previousSpeed = settings.AISpeed;
            var previousMotion = settings.ReduceMotion;
            try
            {
                settings.AISpeed = speed;
                settings.ReduceMotion = false;
                GameLaunch.Setup = new GameSetup(3, seed: 7UL, seats: OneHuman, startingPlayer: 1);
                yield return PlayModeWait.LoadGameScene();
                _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var playback = Object.FindFirstObjectByType<EventPlayer>();
                Image Underline()
                {
                    var pod = _renderer.CommPodOf(P1);
                    var line = pod != null ? pod.Find("AI step underline") : null;
                    return line != null ? line.GetComponent<Image>() : null;
                }
                yield return PlayModeWait.Until(() => !playback.IsPlaying && Underline() != null
                    && Underline().fillAmount > 0.2f && Underline().fillAmount < 0.7f, "the AI step underline to start filling");
                var first = Underline();
                var started = Time.unscaledTime;
                var fillBefore = first.fillAmount;
                yield return PlayModeWait.Until(() => first == null || first.fillAmount >= 0.8f, "the underline to fill towards the right");
                Assert.IsNotNull(first, "The same step stays visible while the line fills.");
                Assert.AreEqual((Time.unscaledTime - started) / Settings.StepDelayOf(speed),
                    first.fillAmount - fillBefore, 0.04f, "The line uses the chosen AI Speed delay.");
                yield return PlayModeWait.Until(() => !playback.IsPlaying && Underline() != null && Underline() != first
                    && Underline().fillAmount < 0.5f, "the next AI step to restart the underline");
            }
            finally
            {
                settings.AISpeed = previousSpeed;
                settings.ReduceMotion = previousMotion;
            }
        }

        [UnityTest]
        public IEnumerator UnderReduceMotion_TheUnderlineStaysFullThroughoutTheStep()
        {
            yield return Open();
            var game = TablesInPlay();
            game.Execute(new EndTurn(P0));
            _renderer.ReduceMotion = true;
            yield return Show(game, OneHuman);
            var line = _renderer.CommPodOf(P1).Find("AI step underline").GetComponent<Image>();
            foreach (var remaining in new[] { 1.2f, 0.6f, 0f })
            {
                _renderer.ShowAIStepProgress(remaining, 1.2f);
                Assert.AreEqual(1f, line.fillAmount);
            }
        }

        [UnityTest]
        public IEnumerator OnTheViewersTurn_NoCommPodHasAnAIUnderline()
        {
            yield return Open();
            yield return Show(TablesInPlay());
            Assert.IsNull(_renderer.CommPodOf(P1).Find("AI step underline"));
            Assert.IsNull(_renderer.CommPodOf(P2).Find("AI step underline"));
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
        public IEnumerator ACommPodHoldingTheCardsToChoose_IsLit_AndOpensOnlyWhenZoomed_WhilePlayChoosesThem()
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

            var holder = session.Screen.Opponents.Single(o => o.Floor.Where(c => !c.IsUnassigned).SelectMany(c => c.Cards).Any(c => session.Screen.HighlightedCards.Contains(c.InstanceId)));
            Assert.AreEqual(CardChoiceSide.Opponent, session.Screen.ChoiceSide);
            Assert.IsFalse(_renderer.IsCommPodOpen(holder.Player), "The Comm Pod holding the cards does not open by itself.");
            Assert.IsNull(_renderer.CommPodDrawerOf(holder.Player));
            var group = _renderer.CommPodOf(holder.Player).GetComponent<CanvasGroup>();
            Assert.IsTrue(group == null || group.alpha == 1f, "The Comm Pod holding the cards is lit, not dimmed.");
            _renderer.ToggleCommPod(holder.Player);
            Assert.IsTrue(_renderer.IsCommPodOpen(holder.Player));
            Assert.IsNotNull(_renderer.CommPodDrawerOf(holder.Player));
        }

        // --- Last Move Tag ---

        /// <summary>The tags of the pods in <see cref="TagGame"/>: a long one, a short one with a Crystal amount, one with a target and one without.</summary>
        internal static readonly string[] SampleTags =
        {
            "SPY SATELLITE → KORR", "BOUNTY → YOU", "TAX LEVY · DRACO", "SYSTEM INVASION → NYRA",
        };

        /// <summary>
        /// <paramref name="screen"/> with <paramref name="tags"/> as the Last Move Tags of its opponents in turn order (a null tag is a pod
        /// that has not moved), and <paramref name="active"/>, if given, the opponent whose turn it is, without a tag as theirs has just started.
        /// </summary>
        internal static ScreenModel WithLastMoveTags(ScreenModel screen, IReadOnlyList<string> tags, PlayerId? active = null, int? sequence = null)
        {
            var opponents = (IList<OpponentTable>)screen.Opponents;
            for (var i = 0; i < opponents.Count; i++)
            {
                var o = opponents[i];
                opponents[i] = new OpponentTable(o.Player, o.Floor, o.HandSize, o.VaultTotal, o.VaultCards, o.CompleteSystems,
                    o.Player == active ? 3 : (int?)null, o.IsNext, o.Player == active ? null : tags[i % tags.Count], sequence);
            }
            return screen;
        }

        private IEnumerator ShowTagged(Game game, SeatKind[] seats, Difficulty[] difficulties, string[] names, IReadOnlyList<string> tags, PlayerId? active = null)
        {
            var drawsBefore = _renderer.DrawCount;
            var screen = WithLastMoveTags(HotSeatSession.Start(game, names, openHands: true, seats: seats, difficulties: difficulties).Screen, tags, active);
            _renderer.Render(screen, false);
            yield return PlayModeWait.Until(() => _renderer.DrawCount > drawsBefore, "the shown game to be drawn");
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator LastMoveTag_SitsOnThePillsBottomEdge_AndOverlapsNothingInItsCommPod(
            [Values(2, 5)] int players, [Values(false, true)] bool portrait, [Values(false, true)] bool matchPoint)
        {
            yield return Open(players);
            yield return UseLayout(portrait);
            _renderer.OneCommPodAtATime = portrait;
            _renderer.ReduceMotion = true;
            var seats = Enumerable.Range(0, players).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            var difficulties = Enumerable.Repeat(Difficulty.Normal, players).ToArray();
            var names = new[] { "You", "Vex", "Nyra", "Korr", "Zael" }.Take(players).ToArray();
            var tags = new[] { "PLACED A ROGUE PLANET IN LYRA", Crystals.ToTmp("CHARGED YOU 5 Cr"), "CHARGED CENTAURUS TAX", "TOOK NYRA'S DRACO SYSTEM" };
            yield return ShowTagged(matchPoint ? OpponentsAtMatchPoint(players) : Game.Create(players, 7UL), seats, difficulties, names, tags);

            for (var seat = 1; seat < players; seat++)
            {
                var pod = _renderer.CommPodOf(new PlayerId(seat));
                var tag = (RectTransform)pod.Find(ScreenRenderer.LastMoveTagName);
                Assert.IsNotNull(tag, $"Seat {seat}: the pod shows its player's Last Move Tag.");
                var label = tag.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.AreEqual(tags[(seat - 1) % tags.Length], label.text, $"Seat {seat}: the tag's words.");
                Assert.IsFalse(label.isTextTruncated, $"Seat {seat}: the full message fits.");

                var tagBounds = Bounds(tag);
                var pill = Bounds((RectTransform)pod.Find("Pill"));
                Assert.That(tagBounds.center.y, Is.EqualTo(pill.yMin).Within(1.5f), $"Seat {seat}: the tag sits on the pill's bottom edge, half inside it.");
                var podBounds = Bounds(pod);
                Assert.GreaterOrEqual(tagBounds.xMin, podBounds.xMin - 0.1f, $"Seat {seat}: the tag stays within its pod's width.");
                Assert.LessOrEqual(tagBounds.xMax, podBounds.xMax + 0.1f, $"Seat {seat}: the tag stays within its pod's width.");
                var others = new List<string> { "Name", "Vault", "Hand size", "Miniature Holo Floor", "No systems", "Next", "Match Point", AvatarNameForTests };
                foreach (var other in others)
                    foreach (var content in pod.GetComponentsInChildren<RectTransform>().Where(r => r.name == other))
                        Assert.IsFalse(tagBounds.Overlaps(Bounds(content)), $"Seat {seat}: the tag overlaps {other}.");
                foreach (var difficulty in pod.GetComponentsInChildren<TMP_Text>().Where(t => t.text == "NORMAL"))
                    Assert.IsFalse(tagBounds.Overlaps(Bounds(difficulty.rectTransform)), $"Seat {seat}: the tag overlaps the Difficulty tag.");
                for (var other = 1; other < players; other++)
                {
                    if (other == seat) continue;
                    var neighbour = _renderer.CommPodOf(new PlayerId(other));
                    Assert.IsFalse(tagBounds.Overlaps(Bounds((RectTransform)neighbour.Find("Pill"))), $"Seat {seat}: the tag covers seat {other}'s pill.");
                    Assert.IsFalse(tagBounds.Overlaps(Bounds((RectTransform)neighbour.Find(ScreenRenderer.LastMoveTagName))), $"Seat {seat}: the tag meets seat {other}'s tag.");
                }
            }
        }

        private const string AvatarNameForTests = "Avatar";

        [UnityTest]
        public IEnumerator LastMoveTag_AnimatesThenExpires_AndTheNextMoveReplacesIt([Values(false, true)] bool reduceMotion)
        {
            yield return Open(2);
            yield return UseLayout(false);
            _renderer.ReduceMotion = reduceMotion;
            var screen = HotSeatSession.Start(Game.Create(2, 7UL), openHands: true).Screen;
            var opponent = new PlayerId(1);
            RectTransform Tag() => (RectTransform)_renderer.CommPodOf(opponent).Find(ScreenRenderer.LastMoveTagName);

            _renderer.Render(WithLastMoveTags(screen, new[] { "PLACED PEGASUS" }, sequence: 1), false);
            var first = Tag();
            var yAtEntry = first.anchoredPosition.y;
            var fade = first.GetComponent<CanvasGroup>();
            Assert.IsNotNull(fade);
            if (reduceMotion) Assert.Less(fade.alpha, 1f);
            yield return PlayModeWait.Until(() => fade.alpha == 1f, "the first tag to finish entering");
            if (reduceMotion) Assert.AreEqual(yAtEntry, first.anchoredPosition.y);
            else Assert.Greater(first.anchoredPosition.y, yAtEntry + 1f);

            // A second play of the same Planet is a new move even though its message is identical.
            _renderer.Render(WithLastMoveTags(screen, new[] { "PLACED PEGASUS" }, sequence: 2), false);
            var replacement = Tag();
            var replacedAt = Time.unscaledTime;
            Assert.AreEqual("PLACED PEGASUS", replacement.GetComponentInChildren<TMP_Text>().text);
            Assert.Less(replacement.GetComponent<CanvasGroup>().alpha, 1f, "The next move starts its own animation.");
            yield return PlayModeWait.Until(() => replacement.GetComponent<CanvasGroup>().alpha == 1f, "the replacement tag to finish entering");

            _renderer.Render(screen, false);
            var redrawn = Tag();
            var redrawnFade = redrawn.GetComponent<CanvasGroup>();
            Assert.AreEqual(1f, redrawnFade.alpha, "Redrawing the same move does not restart the animation.");
            var restY = redrawn.anchoredPosition.y;
            yield return PlayModeWait.Until(() => redrawnFade != null && redrawnFade.alpha < 1f, "the tag to begin fading out", 5f);
            Assert.AreEqual(restY, redrawn.anchoredPosition.y, "The tag fades away in place.");
            yield return PlayModeWait.Until(() => Tag() == null, "the faded tag to disappear", 1f);
            Assert.That(Time.unscaledTime - replacedAt, Is.InRange(3.8f, 5f));

            _renderer.Render(screen, false);
            Assert.IsNull(Tag(), "A redraw does not bring back an expired tag.");
        }

        [UnityTest]
        public IEnumerator TheActingPlayersPod_HasNoTag_UntilTheyPlay([Values(false, true)] bool portrait)
        {
            yield return Open(5);
            yield return UseLayout(portrait);
            _renderer.OneCommPodAtATime = portrait;
            _renderer.ReduceMotion = true;
            var seats = Enumerable.Range(0, 5).Select(i => i == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer).ToArray();
            yield return ShowTagged(Game.Create(5, 7UL), seats, Enumerable.Repeat(Difficulty.Normal, 5).ToArray(), null,
                new[] { Crystals.ToTmp("CHARGED YOU 5 Cr"), "PLACED ORION", Crystals.ToTmp("BANKED 3 Cr"), "DREW 2 CARDS" }, active: new PlayerId(2));

            Assert.IsNull(_renderer.CommPodOf(new PlayerId(2)).Find(ScreenRenderer.LastMoveTagName), "The acting player has not played yet.");
            foreach (var seat in new[] { 1, 3, 4 })
                Assert.IsNotNull(_renderer.CommPodOf(new PlayerId(seat)).Find(ScreenRenderer.LastMoveTagName), $"Seat {seat} still shows its last move.");
        }
    }
}
