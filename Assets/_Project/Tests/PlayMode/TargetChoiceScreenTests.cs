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
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>Choosing the target of a play on the Game scene, with a simulated mouse.</summary>
    public class TargetChoiceScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private static readonly PlayerId Planets = new PlayerId(1);
        private static readonly PlayerId Draco = new PlayerId(2);

        /// <summary>Spy Satellite and Planet Swap pick a Planet of Player 2 (id 1); Player 3 (id 2) holds only a Complete System. System Invasion is in the Comm Pod tests, as it needs two Complete Systems to choose from.</summary>
        private static readonly string[][] Actions =
        {
            new[] { "action.spy-satellite", "Steal a Planet", "1" },
            new[] { "action.planet-swap", "Swap Planets", "1" },
        };

        private IEnumerator StartChoice(int action)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            yield return Open(GameLaunch.GameScene);
            yield return OpenMenuOf(Actions[action][0], Actions[action][1]);
            yield return Click(Actions[action][1]);
            Assert.AreEqual(CardChoiceSide.Opponent, SceneSession().Screen.ChoiceSide);
            yield return null;
        }

        private static PlayerId Holder(int action) => new PlayerId(int.Parse(Actions[action][2]));

        private static PlayerId Other(int action) => Holder(action) == Planets ? Draco : Planets;

        private static ScreenRenderer Renderer => Object.FindFirstObjectByType<ScreenRenderer>();

        private static bool IsLit(PlayerId player)
        {
            var group = Renderer.CommPodOf(player).GetComponent<CanvasGroup>();
            return group == null || group.alpha == 1f;
        }

        private static HotSeatSession SceneSession() => (HotSeatSession)typeof(GameScreen)
            .GetField("_session", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(Object.FindFirstObjectByType<GameScreen>());

        internal static ScreenModel PlayerChoice()
        {
            var screen = HotSeatSession.Start(Scenarios.Find(Scenarios.ActionsToPlay).CreateGame(), openHands: true).Screen;
            return new ScreenModel(
                viewer: screen.Viewer, view: screen.View, playerNames: screen.PlayerNames, difficulties: new StarCartel.AI.Difficulty?[] { null, StarCartel.AI.Difficulty.Normal, StarCartel.AI.Difficulty.Normal },
                opponents: screen.Opponents.Select(t => new OpponentTable(t.Player, t.Floor, t.HandSize, t.VaultTotal, t.VaultCards, t.CompleteSystems, t.Player == new PlayerId(1) ? 3 : (int?)null, false)).ToArray(), vault: screen.Vault, hand: screen.Hand, autoSort: screen.AutoSort,
                selectableCards: screen.SelectableCards, selectedCard: screen.SelectedCard, playOptions: screen.PlayOptions,
                selectableSystems: screen.SelectableSystems, canSelectUnassigned: screen.CanSelectUnassigned,
                selectablePlayers: screen.Opponents.Select(t => t.Player).ToArray(), confirmation: screen.Confirmation, chosenCards: screen.ChosenCards,
                highlightedCards: screen.HighlightedCards, targetedCards: screen.TargetedCards, targetText: screen.TargetText,
                playedPile: screen.PlayedPile, moveLog: screen.MoveLog, canEndTurn: screen.CanEndTurn, canConfirm: screen.CanConfirm,
                canAcceptAction: screen.CanAcceptAction, canRaiseShields: screen.CanRaiseShields, shieldPrompt: screen.ShieldPrompt,
                canCancel: true, prompt: "Choose a player, or cancel", panel: screen.Panel, panelText: screen.PanelText,
                shieldsWindowTimeLeft: screen.ShieldsWindowTimeLeft, turnTimeLeft: screen.TurnTimeLeft,
                eventsToPlay: new GameEvent[0], playback: PlaybackSpeed.Normal, showsHandoffScreen: false, inputLocked: false,
                rejection: screen.Rejection, winnerScreen: screen.WinnerScreen, waitingOnAI: screen.WaitingOnAI,
                aiStepDue: screen.AIStepDue, aiThinking: screen.AIThinking, hands: screen.Hands, dropZones: screen.DropZones,
                floor: screen.Floor, ledgersToPlay: screen.LedgersToPlay, ledger: screen.Ledger, choiceSide: CardChoiceSide.Opponent);
        }

        [UnityTest]
        public IEnumerator PlayerChoiceRing_IsConcentricAndClearOfTheDial(
            [Values(false, true)] bool portrait, [Values(false, true)] bool reduceMotion)
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            Renderer.OneCommPodAtATime = portrait;
            Renderer.ReduceMotion = reduceMotion;
            Renderer.Render(PlayerChoice(), false);
            Canvas.ForceUpdateCanvases();
            foreach (var player in new[] { Planets, Draco })
            {
                var dial = Renderer.AvatarOf(player);
                var ring = Renderer.CommPodOf(player).GetComponentsInChildren<Image>()
                    .Single(i => i.name == "Avatar highlight");
                var centre = dial.TransformPoint(dial.rect.center);
                Assert.Less(Vector3.Distance(centre, ring.rectTransform.TransformPoint(ring.rectTransform.rect.center)), 0.01f,
                    "The choice ring stays centred on the Dial in playing and idle pods.");
                // Sample the rendered sprite radially: the Dial's whole bounding circle and a visible gap stay clear.
                var texture = ring.sprite.texture;
                for (var degree = 0; degree < 360; degree += 5)
                {
                    var direction = new Vector2(Mathf.Cos(degree * Mathf.Deg2Rad), Mathf.Sin(degree * Mathf.Deg2Rad));
                    for (var radius = 0f; radius <= 34f; radius += 1f)
                    {
                        var world = dial.TransformPoint(dial.rect.center + direction * radius);
                        var local = (Vector2)ring.rectTransform.InverseTransformPoint(world) - ring.rectTransform.rect.min;
                        var uv = local / ring.rectTransform.rect.size;
                        Assert.Less(texture.GetPixelBilinear(uv.x, uv.y).a, 0.05f, "No backing disc or ring covers the Dial or its gap.");
                    }
                    var ringPoint = dial.TransformPoint(dial.rect.center + direction * 36f);
                    var ringLocal = (Vector2)ring.rectTransform.InverseTransformPoint(ringPoint) - ring.rectTransform.rect.min;
                    var ringUv = ringLocal / ring.rectTransform.rect.size;
                    Assert.Greater(texture.GetPixelBilinear(ringUv.x, ringUv.y).a, 0.8f, "The teal ring is complete at every angle.");
                }
                Assert.IsFalse(Renderer.CommPodOf(player).GetComponentsInChildren<Image>().Any(i => i.name == "Avatar backing"),
                    "The Dial segment gaps have no backing disc.");
            }
        }

        [UnityTest]
        public IEnumerator BountyShowsFullAndEmptyPaymentsAndLetsTheEmptyPlayerBeChosen()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay), openHands: true);
            yield return Open(GameLaunch.GameScene);
            var option = $"Charge a player {Crystals.Format(5)}";
            yield return OpenMenuOf("action.bounty", option);
            yield return Click(option);
            var session = SceneSession();
            var full = session.Screen.NameOf(Planets);
            var empty = session.Screen.NameOf(Draco);

            Assert.AreEqual($"pays {Crystals.Format(5)}", PaymentLine(full).text);
            var nothing = PaymentLine(empty);
            Assert.AreEqual("nothing to pay", nothing.text);
            Assert.AreEqual(Tokens.Colors.TextMuted, nothing.color);
            yield return Click(empty.ToUpperInvariant());
            Assert.AreEqual("CHARGE ANYWAY", session.Screen.ConfirmLabel);
        }

        [UnityTest]
        public IEnumerator DoubledUniversalTaxShowsHowMuchTheShortPlayerCanPay()
        {
            var scenario = Scenarios.Find(Scenarios.TaxesToLevy);
            GameLaunch.Setup = new GameSetup(scenario, openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(scenario.CreateGame(), openHands: true);
            session.DropCard(session.Screen.Hand.Single(c => c.Definition.Id == "tax.universal").InstanceId, DropZone.PlayedPile);
            session.SelectSystem(StarSystemId.Andromeda);
            session.ClickCard(session.Screen.Hand.First(c => c.Definition.Id == "action.double-tax").InstanceId);
            Renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => Renderer.OverlayArea.GetComponentsInChildren<HoloButton>()
                .Any(b => b.isActiveAndEnabled && b.name == session.Screen.NameOf(Draco)), "the player choices");

            Assert.AreEqual($"pays {Crystals.Format(8)}", PaymentLine(session.Screen.NameOf(Planets)).text);
            Assert.AreEqual($"can pay only {Crystals.Format(6)}", PaymentLine(session.Screen.NameOf(Draco)).text);
        }

        private static TMP_Text PaymentLine(string playerName) => Renderer.OverlayArea.GetComponentsInChildren<HoloButton>()
            .Single(b => b.isActiveAndEnabled && b.name == playerName).GetComponentsInChildren<TMP_Text>()
            .Single(t => t.name == "Payment offer");

        [UnityTest]
        public IEnumerator AStarSystemChoiceThatIsNotATaxLevy_DrawsNoAmountOnItsButtons()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToPlace), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame(), openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Kind == CardKind.DualPlanet).InstanceId, DropZone.Table);
            Assert.Greater(session.Screen.SelectableSystems.Count, 1);
            Assert.IsEmpty(session.Screen.SystemTaxOffers);

            Renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => Renderer.OverlayArea.GetComponentsInChildren<HoloButton>().Any(x => x.isActiveAndEnabled), "the choice buttons");

            var buttons = Renderer.OverlayArea.GetComponentsInChildren<HoloButton>().Where(b => b.isActiveAndEnabled).ToArray();
            foreach (var id in session.Screen.SelectableSystems)
            {
                var button = buttons.Single(b => b.LabelText() == StarSystems.Get(id).Name.ToUpperInvariant());
                Assert.IsFalse(button.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Tax"), "A Planet's placement shows names only, as before.");
                Assert.AreEqual(52f, ((RectTransform)button.transform).rect.height, 0.01f, "The button keeps its one-line height.");
            }
        }

        [UnityTest]
        public IEnumerator ATaxLevysStarSystemButtons_AreTallerThanOtherChoices_AndKeepTheirColouredEdge()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            Assert.IsNotEmpty(session.Screen.SystemTaxOffers);

            Renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => Renderer.OverlayArea.GetComponentsInChildren<HoloButton>().Any(x => x.isActiveAndEnabled), "the choice buttons");

            var buttons = Renderer.OverlayArea.GetComponentsInChildren<HoloButton>().Where(b => b.isActiveAndEnabled).ToArray();
            CollectionAssert.AreEqual(new[] { "ANDROMEDA", "DRACO", "CANCEL" }, buttons.Select(b => b.LabelText()));
            foreach (var offer in session.Screen.SystemTaxOffers)
            {
                var button = buttons.Single(b => b.LabelText() == StarSystems.Get(offer.System).Name.ToUpperInvariant());
                var stripe = button.GetComponentsInChildren<Image>().Single(i => i.name == "Stripe");
                Assert.AreEqual(CardPalette.SystemColour(offer.System), stripe.color, "The coloured left edge is unchanged.");
                Assert.Greater(((RectTransform)button.transform).rect.height, 52f);
            }
            var cancel = buttons.Single(b => b.LabelText() == "CANCEL");
            Assert.AreEqual(52f, ((RectTransform)cancel.transform).rect.height, 0.01f, "CANCEL is unchanged.");
        }

        [UnityTest]
        public IEnumerator ChoosingAnOpponentsCard_OpensNoDrawer_LightsThePodsWithTargets_AndDimsTheOthers(
            [Values(0, 1)] int action)
        {
            yield return StartChoice(action);

            Assert.IsFalse(Renderer.IsCommPodOpen(Planets), "No drawer opens by itself.");
            Assert.IsFalse(Renderer.IsCommPodOpen(Draco), "No drawer opens by itself.");
            Assert.IsTrue(IsLit(Holder(action)), "The Comm Pod with a valid target is lit.");
            Assert.IsFalse(IsLit(Other(action)), "The Comm Pod without one is dimmed.");
        }

        [UnityTest]
        public IEnumerator ClickingALitPod_ZoomsItsPlanets_AndPickingOneChoosesItForASpySatellite()
        {
            yield return StartChoice(0);

            yield return ClickPod(Planets);
            Assert.IsTrue(Renderer.IsCommPodOpen(Planets), "Clicking the lit pod zooms its Holo Floor.");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(IsLit(Draco), "Everything else stays dimmed.");

            var andromeda = ZoomedCard(Planets, "planet.andromeda");
            var outline = andromeda.GetComponent<Outline>();
            Assert.IsTrue(outline != null && outline.effectColor == CardPalette.Accent, "The Planet to take is outlined in the accent colour.");
            Assert.IsTrue(andromeda.GetComponent<CardView>() != null && andromeda.localScale.x >= 0.3f, "The Planet is a full card, not a small caption card.");
            Assert.IsTrue(andromeda.GetComponentsInParent<CanvasGroup>().All(g => g.alpha == 1f), "The Planet to take is not dimmed.");

            yield return ClickTop(andromeda);

            Assert.IsTrue(ShowsContaining("Andromeda Planet?"), "Clicking the Planet asks to confirm stealing it.");
        }

        [UnityTest]
        public IEnumerator ClickingADimmedPod_OpensNothing_AndCancelStillCancelsThePlanetSwap()
        {
            yield return StartChoice(1);

            yield return ClickPod(Draco);
            Assert.IsFalse(Renderer.IsCommPodOpen(Draco), "The pod of a Complete System has no Planet to take, so it cannot be zoomed.");
            Assert.AreEqual(CardChoiceSide.Opponent, SceneSession().Screen.ChoiceSide, "Clicking it leaves the play waiting.");

            yield return Click("CANCEL");
            Assert.AreNotEqual(CardChoiceSide.Opponent, SceneSession().Screen.ChoiceSide, "Cancel still cancels the Planet Swap.");
        }

        [UnityTest]
        public IEnumerator EscapeAndAClickOutside_ShrinkTheZoomedPodBackToChoosing_ForEveryAction(
            [Values(0, 1)] int action, [Values(false, true)] bool withEscape)
        {
            yield return StartChoice(action);
            var holder = Holder(action);

            yield return ClickPod(holder);
            Assert.IsTrue(Renderer.IsCommPodOpen(holder));
            if (withEscape)
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                Press(keyboard.escapeKey);
                yield return null;
                Release(keyboard.escapeKey);
                yield return null;
            }
            else
            {
                // Outside the canvas is empty screen space, with no card, control or drawer under the pointer.
                Set(_mouse.position, new Vector2(-100f, -100f));
                yield return null;
                Press(_mouse.leftButton);
                yield return null;
                Release(_mouse.leftButton);
                yield return null;
            }

            Assert.IsFalse(Renderer.IsCommPodOpen(holder), "The zoomed pod shrinks back.");
            Assert.IsTrue(IsLit(holder), "It is lit again, ready to be chosen or to choose another opponent.");
            Assert.AreEqual(CardChoiceSide.Opponent, SceneSession().Screen.ChoiceSide, "The play is still choosing its target.");
        }

        private IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
        }

        /// <summary>Clicks the hand card of <paramref name="definitionId"/> until its menu offers <paramref name="option"/>, once the deal and draws have played.</summary>
        private IEnumerator OpenMenuOf(string definitionId, string option)
        {
            for (var attempt = 0; attempt < 60 && !Shows(option); attempt++)
            {
                var card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                    .FirstOrDefault(c => c.isActiveAndEnabled && c.name.StartsWith(definitionId + "#") && c.GetComponent<CardPointer>() != null);
                if (card != null) yield return ClickAtScreenPoint(GrabPoint((RectTransform)card.transform));
                yield return new WaitForSecondsRealtime(0.25f);
            }
            Assert.IsTrue(Shows(option), $"The {definitionId} menu offers \"{option}\".");
        }

        private IEnumerator ClickPod(PlayerId player)
        {
            var pod = Renderer.CommPodOf(player);
            yield return Click(pod, new Vector2(pod.rect.center.x, pod.rect.yMax - 40f));
        }

        /// <summary>The card of <paramref name="definitionId"/> in the zoomed Table of <paramref name="owner"/>, drawn at full card size.</summary>
        private static RectTransform ZoomedCard(PlayerId owner, string definitionId) =>
            (RectTransform)Renderer.CommPodDrawerOf(owner).GetComponentsInChildren<CardPointer>()
                .First(p => p.isActiveAndEnabled && p.name.StartsWith(definitionId + "#")).transform;

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private static bool ShowsContaining(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text.Contains(text));

        private IEnumerator Click(string label)
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.LabelText() == label);
            yield return Click((RectTransform)button.transform);
        }

        private IEnumerator Click(RectTransform target) => Click(target, target.rect.center);

        /// <summary>Clicks a small card just under its top edge, which the cards fanned below it leave in view.</summary>
        private IEnumerator ClickTop(RectTransform card) => Click(card, new Vector2(card.rect.center.x, card.rect.yMax - 10f));

        private IEnumerator Click(RectTransform target, Vector2 local) =>
            ClickAtScreenPoint(RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(local)));

        private IEnumerator ClickAtScreenPoint(Vector2 point)
        {
            Set(_mouse.position, point);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
