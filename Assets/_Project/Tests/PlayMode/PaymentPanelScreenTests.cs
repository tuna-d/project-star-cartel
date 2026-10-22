using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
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
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The payment panel on the real game screen: a payer chooses 3 Cr and a Draco Planet for a 5 Cr Bounty, and the panel
    /// plays back what they handed over (with the viewer receiving and with the viewer paying) before the cards reach the
    /// receiver's Vault and Planet Groups.
    /// </summary>
    public class PaymentPanelScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId Creditor = new PlayerId(0);
        private static readonly PlayerId Payer = new PlayerId(1);

        private Mouse _mouse;
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberSettings() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
        }

        /// <summary>What the panel showed while it held, and what the screen did around it.</summary>
        private sealed class Watched
        {
            public PaymentPanelView Panel;
            public PaymentScene Scene;
            public int[] Landed;
            public string Total;
            public string Note;
            public string Title;
            public bool HadPlayedCard;
            public bool VaultOpenBefore;
            public bool SawVaultOpen;
            public bool SawSpark;
            public int ChargedMarks;
        }

        [UnityTest]
        public IEnumerator WhenTheViewerReceives_ThePanelShowsExactlyTheCardsGiven_AndTheMoneyArrivesInTheOpenedVault()
        {
            yield return Open(SeatKind.HumanPlayer, SeatKind.HumanPlayer);
            var money = IdOf(Asset("money.3"));
            var planet = ChoosePlanetFromRail();
            var chosen = new[] { money, planet };

            var watched = new Watched();
            yield return PayAndWatch(watched);

            Assert.IsNotNull(watched.Panel, "The payment panel opened.");
            Assert.AreEqual(PaymentKind.Unknown, watched.Scene.Kind, "The scenario began at the payment, so the card played is not known.");
            Assert.AreEqual(Payer, watched.Scene.Rows.Single().Payer);
            Assert.AreEqual(Creditor, watched.Scene.Creditor);
            CollectionAssert.AreEqual(chosen, watched.Landed, "The row holds exactly the cards given, in the order given.");
            Assert.AreEqual(Crystals.Format(3 + 4), watched.Total);
            StringAssert.Contains("Overpaid by " + Crystals.Format(2), watched.Note);
            StringAssert.Contains("Paid with a Planet", watched.Note);
            StringAssert.DoesNotContain("Kr", watched.Title);
            Assert.IsFalse(watched.VaultOpenBefore);
            Assert.IsTrue(watched.SawVaultOpen, "The Vault bubble opened to show the money arrive.");
            Assert.IsTrue(watched.SawSpark, "Without Reduce Motion the cards leave a trail.");

            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.AreEqual(Creditor, renderer.Viewer);
            Assert.IsFalse(renderer.IsVaultOpen, "The Vault bubble closed again.");
            Assert.IsNull(Object.FindFirstObjectByType<EventPlayer>().PaymentPanel);
            renderer.VaultOf(Creditor).GetComponent<VaultBubble>().SetOpen(true);
            Assert.IsTrue(renderer.VaultOf(Creditor).GetComponentsInChildren<CardView>().Any(c => IdOf((RectTransform)c.transform) == money),
                "The money card is in the receiver's Vault.");
            Assert.IsTrue(renderer.RailNodes.Any(n => n.name == "Node Draco"), "The Planet lies on the receiver's rail.");
        }

        [UnityTest]
        public IEnumerator WhenTheViewerPays_ThePanelShowsTheSameRow_AndTheCardsEndWithTheReceiver()
        {
            yield return Open(SeatKind.AIPlayer, SeatKind.HumanPlayer);
            var money = IdOf(Asset("money.3"));
            var planet = ChoosePlanetFromRail();

            var watched = new Watched();
            yield return PayAndWatch(watched);

            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.AreEqual(Payer, renderer.Viewer, "The viewer is the one paying.");
            Assert.IsNotNull(watched.Panel);
            Assert.AreEqual(Payer, watched.Scene.Rows.Single().Payer);
            CollectionAssert.AreEqual(new[] { money, planet }, watched.Landed);
            Assert.AreEqual(Crystals.Format(7), watched.Total);
            Assert.IsFalse(watched.SawVaultOpen, "The viewer's Vault only opens when the viewer receives.");
            Assert.IsNotNull(renderer.CommPodOf(Creditor), "The receiver is an commPod.");
            Assert.AreEqual(3, renderer.DrawnVaultTotal(Creditor), "The money reached the receiver's Vault.");
            Assert.AreNotEqual(renderer.TableOf(Creditor), renderer.GroupAreaOf(Creditor, StarSystemId.Draco),
                "The Planet joined a Planet Group of the receiver's commPod.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_DropsTheTrailsAndBursts_ButTheCardsStillMove()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return Open(SeatKind.HumanPlayer, SeatKind.HumanPlayer);
            var money = IdOf(Asset("money.3"));
            var planet = ChoosePlanetFromRail();

            var watched = new Watched();
            yield return PayAndWatch(watched);

            CollectionAssert.AreEqual(new[] { money, planet }, watched.Landed, "Every card still flew into the panel.");
            Assert.IsTrue(watched.SawVaultOpen, "And on to the Vault.");
            Assert.IsFalse(watched.SawSpark, "No trails or bursts.");
        }

        [UnityTest]
        public IEnumerator ATaxLevyPanel_ShowsTheLevyLarge_TheDoubleTax_AndMarksTheChargedPlanetGroup()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var levy = new Card(9001, deck.First(d => d.Kind == CardKind.UniversalTaxLevy));
            var doubleTax = new Card(9002, deck.First(d => d.ActionType == ActionType.DoubleTax));
            var opponent = new PlayerId((viewer.Index + 1) % 2);
            var scene = PaymentBreakdown.Of(new GameEvent[]
            {
                new TaxLevied(viewer, levy, new[] { doubleTax }, StarSystemId.Draco, 6),
                new PaymentRequired(opponent, viewer, 6),
                new PaymentMade(opponent, viewer, new Card[0]),
            }).Single();

            var view = renderer.CreatePaymentPanel(scene, (RectTransform)renderer.OverlayArea.parent);
            view.MarkCharged();
            yield return null;

            Assert.IsNotNull(view.Root.Find("Played card"), "The played Tax Levy is shown large.");
            StringAssert.Contains("TAX LEVY", view.Root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Title").text);
            StringAssert.Contains("DOUBLE TAX x1", view.Root.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Title").text);
            var node = renderer.RailNodes.Single(n => n.name == "Node Draco");
            var mark = node.Find("Charged");
            Assert.IsNotNull(mark, "The charged Planet Group's node is marked.");
            StringAssert.Contains("TAX", mark.GetComponentInChildren<TMP_Text>().text);
            view.Destroy();
            yield return null;
            Assert.IsNull(node.Find("Charged"));
        }

        [UnityTest]
        public IEnumerator AGalacticGalaPanel_ShowsTheGalaLarge_ARowPerPayer_AndNoChargedMark_AndFillsEachRowWithWhatWasGiven()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay), openHands: true);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9101, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var money = new Card(9102, deck.First(d => d.Id == "money.3"));
            var payer1 = new PlayerId((viewer.Index + 1) % 3);
            var payer2 = new PlayerId((viewer.Index + 2) % 3);
            var scene = PaymentBreakdown.Of(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new PaymentRequired(payer1, viewer, CoreInfo.GalacticGalaAmount),
                new PaymentMade(payer1, viewer, new[] { money }),
                new PaymentMade(payer2, viewer, new Card[0]),
            }).Single();

            var view = renderer.CreatePaymentPanel(scene, (RectTransform)renderer.OverlayArea.parent);
            view.MarkCharged();
            yield return null;

            var texts = view.Root.GetComponentsInChildren<TMP_Text>();
            Assert.IsNotNull(view.Root.Find("Played card"), "The Galactic Gala is shown large.");
            StringAssert.Contains("GALACTIC GALA", texts.Single(t => t.name == "Title").text);
            Assert.AreEqual(2, view.RowCount, "A row per payer.");
            Assert.AreEqual(2, texts.Count(t => t.name == "Owes"), "Each payer owed the Galactic Gala's amount.");
            Assert.IsFalse(renderer.RailNodes.Any(n => n.Find("Charged") != null), "A Galactic Gala charges no Planet Group.");

            view.Land(0, 0);
            view.ShowNotes(0);
            view.ShowNotes(1);
            CollectionAssert.AreEqual(new[] { 9102 }, view.LandedCards(0).ToArray());
            Assert.AreEqual(Crystals.Format(3), view.TotalText(0));
            StringAssert.Contains("Overpaid by " + Crystals.Format(1), view.NoteText(0));
            Assert.AreEqual("Nothing to pay with", view.NoteText(1));
            view.Destroy();
        }

        [UnityTest]
        public IEnumerator AGalacticGalaPaidByTwoAIPlayersInSeparateSteps_IsOnePanel_ThatFadesToATagBetweenThem_AndClosesAfterTheLastPayer()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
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
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            yield return DragPayment(Asset("action.galactic-gala"), Centre(renderer.DropAreaOf(DropZone.DiscardPile)));
            yield return null;
            var confirm = Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "CONFIRM");
            // Dropping the Galactic Gala charges every opponent at once; a Confirm is only there when the drop asks for one.
            if (confirm != null)
            {
                Set(_mouse.position, Centre((RectTransform)confirm.transform));
                yield return null;
                Press(_mouse.leftButton);
                yield return null;
                Release(_mouse.leftButton);
            }

            var panels = new List<PaymentPanelView>();
            var demands = new HashSet<int>();
            var sawTagOfOneRow = false;
            var priorRowFilledWhenGrown = false;
            var grownHadPlayedCard = false;
            var drawnWhileTag = 0;
            var shownWhileTag = 0;
            var sampledTag = false;
            for (var waited = 0f; waited < 90f; waited += Time.unscaledDeltaTime)
            {
                var panel = playback.PaymentPanel;
                if (panel != null)
                {
                    if (!panels.Contains(panel))
                    {
                        panels.Add(panel);
                        demands.Add(panel.Scene.DemandId);
                        if (panel.RowCount == 2)
                        {
                            priorRowFilledWhenGrown = panel.LandedCards(0).Count > 0;
                            grownHadPlayedCard = panel.Root.Find("Played card") != null;
                        }
                    }
                    if (panel.RowCount == 1 && panel.IsTag) sawTagOfOneRow = true;
                    if (panel.RowCount == 1 && panel.IsTag && !playback.IsPlaying && !sampledTag)
                    {
                        sampledTag = true;
                        foreach (var given in panel.Scene.Rows[0].Given)
                        {
                            var drawn = renderer.FindCard(given.InstanceId);
                            if (drawn == null) continue;
                            drawnWhileTag++;
                            if (!drawn.TryGetComponent<CanvasGroup>(out var shown) || shown.alpha > 0f) shownWhileTag++;
                        }
                    }
                }
                else if (panels.Any(p => p.RowCount == 2) && !playback.IsPlaying) break;
                yield return null;
            }

            Assert.AreEqual(1, demands.Count, "Both payers answer the one Galactic Gala.");
            Assert.IsTrue(sawTagOfOneRow, "After the first payer the panel faded down to a tag while the next payer was asked.");
            Assert.IsTrue(priorRowFilledWhenGrown, "The row of the first payer stays filled when the second joins.");
            Assert.IsTrue(grownHadPlayedCard, "The Galactic Gala is shown large in the panel.");
            Assert.Greater(drawnWhileTag, 0, "The cards the first payer gave are drawn at the receiver.");
            Assert.AreEqual(0, shownWhileTag, "They stay hidden there while the panel is open, so nothing shows twice.");
            Assert.AreEqual(2, panels.Max(p => p.RowCount));
            Assert.IsNull(playback.PaymentPanel, "The panel closed after the last payer.");
            Assert.Greater(renderer.DrawnVaultTotal(renderer.Viewer), 0, "The money reached the receiver's Vault.");
        }

        private IEnumerator Open(params SeatKind[] seats)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true, seats: seats);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
        }

        /// <summary>Opens the Draco node on the payer's rail so its Planet can be dragged, and returns the Planet's instance id.</summary>
        private int ChoosePlanetFromRail()
        {
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            if (renderer.OverlayArea.Find("Payment decision") != null) return IdOf(Asset("planet.draco"));
            var node = renderer.RailNodes.Single(n => n.name == "Node Draco");
            ExecuteEvents.Execute(node.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            return IdOf(Asset("planet.draco"));
        }

        /// <summary>Drags the 3 Cr and the Draco Planet onto the payment area, presses PAY and watches the playback to its end.</summary>
        private IEnumerator PayAndWatch(Watched watched)
        {
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return null;
            yield return DragPayment(Asset("money.3"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            yield return DragPayment(Asset("planet.draco"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            var pay = Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .Single(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "PAY");
            Assert.IsTrue(pay.interactable, "The chosen cards cover the Bounty.");
            Set(_mouse.position, Centre((RectTransform)pay.transform));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);

            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var sampled = false;
            for (var waited = 0f; waited < 40f; waited += Time.unscaledDeltaTime)
            {
                var panel = playback.PaymentPanel;
                if (panel != null && !sampled)
                {
                    sampled = true;
                    watched.VaultOpenBefore = renderer.IsVaultOpen;
                }
                if (panel != null && watched.Panel == null && panel.NoteText(0).Length > 0)
                {
                    watched.Panel = panel;
                    watched.Scene = panel.Scene;
                    watched.Landed = panel.LandedCards(0).ToArray();
                    watched.Total = panel.TotalText(0);
                    watched.Note = panel.NoteText(0);
                    watched.Title = panel.Root.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Title").text;
                    watched.HadPlayedCard = panel.Root.Find("Played card") != null;
                }
                if (renderer.IsVaultOpen && watched.Panel != null) watched.SawVaultOpen = true;
                if (Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "Spark")) watched.SawSpark = true;
                if (!playback.IsPlaying && watched.Panel != null) break;
                yield return null;
            }
            Assert.IsFalse(playback.IsPlaying, "The playback ended.");
            yield return null;
        }

        private IEnumerator DragPayment(RectTransform card, Vector2 to)
        {
            var from = ClickablePoint(card);
            Set(_mouse.position, from);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            for (var step = 1; step <= 10; step++)
            {
                Set(_mouse.position, Vector2.Lerp(from, to, step / 10f));
                yield return null;
            }
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static RectTransform Asset(string definition)
        {
            var overlay = Object.FindFirstObjectByType<ScreenRenderer>().OverlayArea;
            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() != null).ToArray();
            return (RectTransform)(cards.FirstOrDefault(c => c.transform.IsChildOf(overlay)) ?? cards.Single()).transform;
        }

        /// <summary>The instance id of a drawn card, which its name ends with after the '#'.</summary>
        private static int IdOf(RectTransform card) => int.Parse(card.name.Substring(card.name.IndexOf('#') + 1).Split(' ')[0]);

        private static Vector2 ClickablePoint(RectTransform card)
        {
            var hits = new List<RaycastResult>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            Assert.Fail("No part of the card can be reached by the pointer.");
            return default;
        }

        private static Vector2 Centre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));
    }
}
