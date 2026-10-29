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
using UnityEngine.UI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>Dragging hand cards on the Game scene with simulated mouse and touch pointers.</summary>
    public class DragToPlayTests : PlayModeInputFixture
    {
        [UnityTest]
        public IEnumerator OverTheVault_TheHeldCardKeepsItsSizeAndOpacity_AndTheZoneLightsUp()
        {
            yield return OpenGame();
            var card = HandCard("money.3");
            var scale = card.localScale;
            var grab = ClickablePoint(card);
            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(Renderer().DropAreaOf(DropZone.Vault)));
            Assert.AreEqual(scale, card.localScale, "The held card keeps its hand size over a Drop Zone.");
            var appearanceOverZone = card.GetComponent<CanvasGroup>();
            Assert.IsTrue(appearanceOverZone == null || appearanceOverZone.alpha == 1f,
                "The held card stays fully opaque over a Drop Zone.");
            var vaultLight = Lights().Single(l => l.transform.IsChildOf(Renderer().DropAreaOf(DropZone.Vault)));
            var overColour = vaultLight.color;
            var label = Label();
            StringAssert.Contains("+3", label.GetComponentInChildren<TMP_Text>().text);
            Assert.Greater(label.GetComponent<Canvas>().sortingOrder, card.GetComponent<Canvas>().sortingOrder);
            var text = label.GetComponentInChildren<TMP_Text>();
            Assert.GreaterOrEqual(text.fontSize, 24f);
            var labelCorners = new Vector3[4];
            ((RectTransform)label.transform).GetWorldCorners(labelCorners);
            var cardCorners = new Vector3[4];
            card.GetWorldCorners(cardCorners);
            Assert.LessOrEqual(labelCorners.Max(c => c.y), cardCorners.Min(c => c.y), "The label lies below the held card.");
            yield return MoveTo(ScreenCentre(Renderer().DropAreaOf(DropZone.Vault)), ScreenCentre(Hand()));
            Assert.Greater(overColour.a, vaultLight.color.a, "The zone brightens only while the card is over it.");
            Assert.AreEqual(scale.x, card.localScale.x, 0.01f);
            yield return null;
            var appearance = card.GetComponent<CanvasGroup>();
            Assert.IsTrue(appearance == null || appearance.alpha == 1f, "The fade is undone and adds nothing that stays on the card.");
            Release();
        }

        private static readonly PlayerId Viewer = new PlayerId(0);
        private Mouse _mouse;
        private bool _reduceMotionBefore;

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
        }

        [UnityTest]
        public IEnumerator MouseNoOpDrop_RestoresTheHoverWithoutLeavingTheCard()
        {
            yield return OpenGame();
            var card = HandCard("money.3");
            var juice = card.GetComponent<CardJuice>();
            var drag = card.GetComponent<CardDrag>();
            var grab = ClickablePoint(card);
            Set(_mouse.position, grab);
            yield return new WaitForSecondsRealtime(0.4f);
            var home = card.anchoredPosition - Vector2.up * CardJuice.HoverLift;
            // Keep the same drawn card on a no-op drop, rather than replacing it with a redraw.
            drag.Init(_ => { card.anchoredPosition = home; drag.PutDown(); });
            yield return Press(grab);
            yield return MoveTo(grab, grab + Vector2.right * 18f);
            Assert.IsTrue(drag.IsHeld, "The Input System has started a real mouse drag.");
            Release();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(drag.IsHeld);
            Assert.Greater(juice.Hover, 0.9f, "Releasing a no-op drag under the mouse restores the lift without another enter.");
            Assert.IsFalse(Object.FindFirstObjectByType<CardZoom>().IsOpen);
        }

        [UnityTest]
        public IEnumerator ATouchDrag_KeepsTheCardHalfItsHeightAboveTheFinger_FromPickupThroughMovementAndRedraw()
        {
            yield return OpenGame();
            var card = HandCard("money.3");
            var touch = new ExtendedPointerEventData(EventSystem.current)
            {
                pointerType = UIPointerType.Touch,
                pointerId = 42,
                position = ClickablePoint(card),
                button = PointerEventData.InputButton.Left,
                dragging = true
            };

            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.beginDragHandler);
            AssertCardAboveFinger(card, touch.position);
            touch.position += new Vector2(180f, 250f);
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.dragHandler);
            AssertCardAboveFinger(card, touch.position);
            Redraw();
            AssertCardAboveFinger(card, touch.position);
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.endDragHandler);
        }

        private static void AssertCardAboveFinger(RectTransform card, Vector2 finger)
        {
            var bottom = RectTransformUtility.WorldToScreenPoint(null,
                card.TransformPoint(new Vector2(card.rect.center.x, card.rect.yMin)));
            Assert.AreEqual(finger.x, ScreenCentre(card).x, 0.5f, "The card stays centred above the finger.");
            Assert.AreEqual(finger.y, bottom.y, 0.5f, "The card centre is half a card height above the finger.");
        }

        [UnityTest]
        public IEnumerator ATouchDrop_UsesTheCardOverTheVault_WhenTheFingerIsOutsideIt()
        {
            yield return OpenGame();
            var card = HandCard("money.3");
            var cardName = card.name;
            var vault = Renderer().DropAreaOf(DropZone.Vault);
            var touch = new ExtendedPointerEventData(EventSystem.current)
            {
                pointerType = UIPointerType.Touch,
                pointerId = 42,
                position = ClickablePoint(card),
                button = PointerEventData.InputButton.Left,
                dragging = true
            };
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.beginDragHandler);
            var target = RectTransformUtility.WorldToScreenPoint(null,
                vault.TransformPoint(new Vector2(vault.rect.center.x, vault.rect.yMin + 5f)));
            var halfHeight = ScreenCentre(card).y - touch.position.y;
            touch.position = target - Vector2.up * halfHeight;
            Assert.IsFalse(new DropLights(_ => vault, null, null, null).Contains(vault, touch.position),
                "The fingertip is outside even the generous Vault hit area.");

            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.dragHandler);
            Assert.AreEqual(0f, (ScreenCentre(card) - target).magnitude, 0.5f);
            Assert.IsNotNull(Label(), "The card over the Vault shows its drop label.");
            StringAssert.StartsWith("Put in Vault", Label().GetComponentInChildren<TMP_Text>().text);
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.endDragHandler);
            yield return WaitForPlayback();

            vault.GetComponent<VaultBubble>().SetOpen(true);
            Assert.IsTrue(vault.GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName),
                "The card goes to the Vault where it was shown.");
            Assert.IsFalse(Hand().GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName));
        }

        [UnityTest]
        public IEnumerator ATouchDropInsideTheHand_ReordersWhereTheCardIsShown_EvenWithTheFingerOutsideTheHand()
        {
            yield return OpenGame();
            var before = HandNames();
            var card = HandCard("money.3");
            var cardName = card.name;
            var hand = Hand();
            var touch = new ExtendedPointerEventData(EventSystem.current)
            {
                pointerType = UIPointerType.Touch,
                pointerId = 42,
                position = ClickablePoint(card),
                button = PointerEventData.InputButton.Left,
                dragging = true
            };
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.beginDragHandler);
            var target = RectTransformUtility.WorldToScreenPoint(null,
                hand.TransformPoint(new Vector2(hand.rect.xMax - 60f, hand.rect.yMin + 5f)));
            var halfHeight = ScreenCentre(card).y - touch.position.y;
            touch.position = target - Vector2.up * halfHeight;
            Assert.IsFalse(new DropLights(_ => hand, null, null, null).Contains(hand, touch.position),
                "The finger is outside the hand, while the held card is over it.");

            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.endDragHandler);
            yield return null;
            yield return null;

            CollectionAssert.AreEquivalent(before, HandNames(), "A touch reorder plays no card.");
            Assert.AreEqual(cardName, HandNames().Last(), "The card lands at the end of the hand where it was shown.");
            Assert.IsEmpty(Lights());
        }

        [UnityTest]
        public IEnumerator DraggingAMoneyCardOutOfTheHand_LightsTheVault_ShowsTheLabelOverIt_AndDroppingPutsTheCardInTheVault()
        {
            yield return OpenGame();
            var card = HandCard("money.3");
            var cardName = card.name;
            var grab = ClickablePoint(card);
            var vault = Renderer().DropAreaOf(DropZone.Vault);

            yield return Press(grab);
            Assert.IsEmpty(Lights(), "Nothing is lit before the card is picked up.");
            yield return MoveTo(grab, ScreenCentre(Renderer().HandOf(Viewer)) + Vector2.up * 400f);
            Assert.AreEqual(1, Lights().Count, "The Vault lights up once the card is held.");
            Assert.IsTrue(Lights()[0].transform.IsChildOf(vault), "The light is the Vault's.");
            Assert.IsFalse(Label() != null && Label().activeInHierarchy, "No label shows while the card is not over the Vault.");

            yield return MoveTo(ScreenCentre(Renderer().HandOf(Viewer)) + Vector2.up * 400f, ScreenCentre(vault));
            Assert.IsNotNull(Label());
            StringAssert.StartsWith("Put in Vault", Label().GetComponentInChildren<TMP_Text>().text);

            Release();
            yield return WaitForPlayback();

            Assert.IsEmpty(Lights(), "The lights go out when the card is let go.");
            vault.GetComponent<VaultBubble>().SetOpen(true);
            Assert.IsTrue(vault.GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The card is in the Vault.");
            Assert.IsFalse(Hand().GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The card left the hand.");
        }

        [UnityTest]
        public IEnumerator ACardDroppedOnTheVault_FliesIntoTheVaultIcon_AsAClickDoes([Values(false, true)] bool portrait)
        {
            yield return OpenGame(portrait: portrait);
            var vault = Renderer().DropAreaOf(DropZone.Vault);
            var card = HandCard("money.3");
            var grab = ClickablePoint(card);
            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(vault));
            Release();
            var flights = GameObject.Find("Flights").transform;
            var target = vault.TransformPoint(vault.rect.center);
            var nearest = float.MaxValue;
            var seen = false;
            for (var elapsed = 0f; elapsed < 3f; elapsed += Time.unscaledDeltaTime)
            {
                foreach (var ghost in flights.GetComponentsInChildren<CardView>(false))
                {
                    seen = true;
                    nearest = Mathf.Min(nearest, Vector3.Distance(ghost.transform.position, target));
                }
                yield return null;
            }
            Assert.IsTrue(seen, "The dropped card flies.");
            Assert.Less(nearest, 12f, "The dropped card ends its flight on the middle of the Vault icon, as a click's does.");
        }

        [UnityTest]
        public IEnumerator DraggingAPlanet_DoesNotLightTheVault_AndLettingGoOutsideEveryLitZone_FliesTheCardBack()
        {
            yield return OpenGame();
            var card = HandCard("planet.andromeda");
            var home = card.anchoredPosition;
            var before = HandNames();
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(Renderer().DropAreaOf(DropZone.Vault)));
            Assert.IsFalse(Lights().Any(l => l.transform.IsChildOf(Renderer().DropAreaOf(DropZone.Vault))), "A Planet cannot go to the Vault, so it does not light up.");
            Release();

            Assert.Greater((card.anchoredPosition - home).magnitude, 1f, "The card flies back, so it is not home at once.");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(0f, (card.anchoredPosition - home).magnitude, 0.5f, "The card is back in its place.");
            CollectionAssert.AreEqual(before, HandNames(), "The Hand order is unchanged.");
        }

        [UnityTest]
        public IEnumerator WithReduceMotion_ACardLetGoOnNoZone_SnapsBackAtOnce_WhileTheVaultStillLights()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenGame();
            yield return null;
            var card = HandCard("money.3");
            var home = card.anchoredPosition;
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(Renderer().HandOf(Viewer)) + Vector2.up * 400f);
            Assert.AreEqual(1, Lights().Count, "The Vault still lights up with Reduce Motion on.");
            Release();
            yield return null;

            Assert.AreEqual(0f, (card.anchoredPosition - home).magnitude, 0.5f, "The card is back at once.");
            Assert.IsEmpty(Lights());
        }

        [UnityTest]
        public IEnumerator DroppingACardInsideTheHand_StillReordersIt_AndLightsNothingOnTheWay()
        {
            yield return OpenGame();
            var before = HandNames();
            var card = HandCard(before.First(n => n.StartsWith("money.3#")).Split('#')[0]);
            var grab = ClickablePoint(card);
            var hand = Renderer().HandOf(Viewer);
            var farEnd = RectTransformUtility.WorldToScreenPoint(null,
                hand.TransformPoint(new Vector2(hand.rect.xMax - 40f, hand.InverseTransformPoint(card.position).y)));

            yield return Press(grab);
            yield return MoveTo(grab, farEnd);
            Release();
            yield return null;
            yield return null;

            var after = HandNames();
            CollectionAssert.AreEquivalent(before, after);
            CollectionAssert.AreNotEqual(before, after, "The card moved along the hand.");
            Assert.IsEmpty(Lights());
        }

        [UnityTest]
        public IEnumerator DraggingAPlanetThatOnlyJoinsAGroup_LightsItsColumnAndTheUnassignedRoguePlanet_ButNotTheFloor_AndDroppingOnTheColumnPlacesIt()
        {
            yield return OpenGame();
            var card = HandCard("planet.orion");
            var cardName = card.name;
            var floor = Renderer().DropAreaOf(DropZone.Table);
            var group = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion));
            var unassigned = Renderer().DropAreaOf(DropZone.OfUnassignedRoguePlanet(0));
            Assert.IsTrue(Renderer().FloorColumns.Contains(group), "The Orion Planet Group is a column of the Holo Floor.");
            Assert.IsTrue(Renderer().FloorColumns.Contains(unassigned), "The Unassigned Rogue Planets are a column of the Holo Floor.");
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(group));

            Assert.AreEqual(2, Lights().Count, "Only the Orion column and the Unassigned Rogue Planet column light up.");
            Assert.IsTrue(Lights().Any(l => l.transform.parent == group), "The fitting column is lit.");
            Assert.IsTrue(Lights().Any(l => l.transform.parent == unassigned), "The Unassigned Rogue Planet column is lit.");
            Assert.IsFalse(Lights().Any(l => l.transform.parent == floor), "The floor is not lit: the Planet would only join the Orion group.");
            StringAssert.StartsWith("Place in Orion", Label().GetComponentInChildren<TMP_Text>().text);

            Release();
            yield return WaitForPlayback();

            Assert.IsEmpty(Lights());
            Assert.IsFalse(Hand().GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The card left the hand.");
            var held = Renderer().FloorColumns.Single(n => n.name == "Column Orion").GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held");
            Assert.AreEqual("2/4", held.text, "The Planet joined the Orion column of the Holo Floor.");
        }

        [UnityTest]
        public IEnumerator AfterDroppingAPlanetOnAColumn_NoDropZoneIsLit_OnTheScreenOrInTheFloor([Values(false, true)] bool portrait)
        {
            yield return OpenGame(portrait: portrait);
            var card = HandCard("planet.orion");
            var group = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion));
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(group));
            Assert.IsNotEmpty(Lights(), "Lit while the card is held.");
            Release();
            yield return WaitForPlayback();
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.IsEmpty(AllLights(), "No Drop Zone light is left, active or not.");
            Assert.IsEmpty(Renderer().HoloFloor.GetComponentsInChildren<Image>(true).Where(i => i.name == "DropHighlight" || i.name == "DropLabel"),
                "The Holo Floor shows no light with nothing held.");
        }

        [UnityTest]
        public IEnumerator AfterDroppingAMoneyCardOnTheVault_NoDropZoneIsLit_AndNoFloorColumnIsTinted([Values(false, true)] bool portrait)
        {
            yield return OpenGame(portrait: portrait);
            var card = HandCard("money.3");
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(Renderer().DropAreaOf(DropZone.Vault)));
            Assert.IsNotEmpty(Lights(), "Lit while the card is held.");
            Release();
            yield return WaitForPlayback();
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.IsEmpty(AllLights(), "No Drop Zone light is left after a drop on the Vault.");
            Assert.IsEmpty(Renderer().FloorColumns.Where(c => c.GetComponent<Outline>() != null && c.GetComponent<Image>().color.a > 0f).Select(c => $"{c.name} {c.GetComponent<Image>().color} {c.GetComponent<Outline>().effectColor}").ToArray(),
                "No Holo Floor column is lit or tinted with nothing held.");
        }

        [UnityTest]
        public IEnumerator AfterACancelledDrag_NoDropZoneIsLit([Values(false, true)] bool portrait)
        {
            yield return OpenGame(portrait: portrait);
            var card = HandCard("planet.orion");
            var group = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion));
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(group));
            Assert.IsNotEmpty(Lights(), "Lit while the card is held.");
            // Back over a lit zone, then let go on nothing: the drag is cancelled.
            yield return MoveTo(ScreenCentre(group), new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            Release();
            yield return WaitForPlayback();
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.IsEmpty(AllLights(), "No Drop Zone light is left after a cancelled drag.");
            Assert.IsFalse(CardDrag.AnyHeld, "Nothing is held.");
        }

        [UnityTest]
        public IEnumerator ALitPlanetGroup_GlowStaysInsideItsColumn_OutlineIncluded([Values(false, true)] bool portrait)
        {
            yield return OpenGame(portrait: portrait);
            var card = HandCard("planet.orion");
            var group = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion));
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(group));

            var light = Lights().Single(l => l.transform.parent == group);
            var corners = new Vector3[4];
            ((RectTransform)light.transform).GetWorldCorners(corners);
            var outline = light.GetComponent<Outline>();
            var spill = outline == null ? 0f : Mathf.Max(Mathf.Abs(outline.effectDistance.x), Mathf.Abs(outline.effectDistance.y));
            var low = group.InverseTransformPoint(corners[0]);
            var high = group.InverseTransformPoint(corners[2]);
            var bounds = group.rect;
            Assert.GreaterOrEqual(low.x - spill, bounds.xMin - 0.01f, "Glow stays right of the column's left edge.");
            Assert.GreaterOrEqual(low.y - spill, bounds.yMin - 0.01f, "Glow stays above the column's bottom edge.");
            Assert.LessOrEqual(high.x + spill, bounds.xMax + 0.01f, "Glow stays left of the column's right edge.");
            Assert.LessOrEqual(high.y + spill, bounds.yMax + 0.01f, "Glow stays below the column's top edge.");
            Release();
            yield return WaitForPlayback();
        }

        /// <summary>Player 1 has placed a Phoenix Planet and holds a Dual Planet of Phoenix and Orion, which joins that group or starts an Orion one.</summary>
        private static Scenario PhoenixGroupAndAPhoenixOrionDual()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            deck[0] = definitions.First(d => d.Id == "planet.phoenix");
            deck[2] = definitions.First(d => d.Id == "dual.phoenix-orion");
            return new Scenario("Phoenix and a Dual Planet", "A Phoenix group and a Dual Planet in hand.", 2, deck, new System.Func<Game, Command>[]
            {
                g => new PlacePlanet(Viewer, g.ViewFor(Viewer).Hand.First(c => c.Definition.Id == "planet.phoenix").InstanceId, StarSystemId.Phoenix),
            });
        }

        [UnityTest]
        public IEnumerator DraggingAPlanetThatCouldJoinOrStartAGroup_LightsTheColumnAndTheFloor_AndDroppingOnEmptyFloorStartsTheNewGroup()
        {
            yield return OpenGame(PhoenixGroupAndAPhoenixOrionDual());
            var card = HandCard("dual.phoenix-orion");
            var cardName = card.name;
            var phoenix = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Phoenix));
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(phoenix));
            var floor = Renderer().DropAreaOf(DropZone.Table);
            Assert.IsTrue(floor.IsChildOf(Renderer().HoloFloor), "The Table's Drop Zone is the Holo Floor.");
            Assert.AreEqual(2, Lights().Count, "The Phoenix column and the floor light up.");
            Assert.IsTrue(Lights().Any(l => l.transform.parent == phoenix), "The fitting column is lit.");
            Assert.IsTrue(Lights().Any(l => l.transform.parent == floor), "The whole floor is lit: it starts an Orion group.");
            yield return MoveTo(ScreenCentre(phoenix), EmptyFloorPoint());
            StringAssert.StartsWith("Place in Orion", Label().GetComponentInChildren<TMP_Text>().text);
            Release();
            yield return WaitForPlayback();

            Assert.IsFalse(Hand().GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The card left the hand.");
            Assert.IsTrue(Renderer().FloorColumns.Any(n => n.name == "Column Orion"), "A new Orion Planet Group joined the floor.");
            var held = Renderer().FloorColumns.Single(n => n.name == "Column Phoenix").GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held");
            Assert.AreEqual("1/2", held.text, "The Phoenix group is unchanged.");
        }

        [UnityTest]
        public IEnumerator DraggingAPlanetThatFitsNoColumn_LightsTheWholeFloor_AndDroppingAnywhereOnItStartsANewPlanetGroup()
        {
            yield return OpenGame();
            var card = HandCard("planet.andromeda");
            var floor = Renderer().DropAreaOf(DropZone.Table);
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion))));

            Assert.IsTrue(floor.IsChildOf(Renderer().HoloFloor), "The Table's Drop Zone is the Holo Floor.");
            Assert.IsTrue(Lights().Any(l => l.transform.parent == floor), "The whole floor is lit.");
            Assert.IsFalse(Lights().Any(l => l.transform.parent == Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion))), "The Orion column does not light up: the Planet fits no Planet Group.");
            StringAssert.StartsWith("Place in Andromeda", Label().GetComponentInChildren<TMP_Text>().text);
            Release();
            yield return WaitForPlayback();

            Assert.IsTrue(Renderer().FloorColumns.Any(n => n.name == "Column Andromeda"), "A new Planet Group joined the floor.");
        }

        [UnityTest]
        public IEnumerator DroppingADualPlanetOnTheEmptyTable_OpensTheStarSystemChoice_AndCancelLeavesItInTheHand()
        {
            yield return OpenGame();
            var card = HandCard("dual.cygnus-lyra");
            var cardName = card.name;
            var table = Renderer().DropAreaOf(DropZone.Table);
            var empty = RectTransformUtility.WorldToScreenPoint(null, table.TransformPoint(new Vector2(table.rect.xMax - 60f, table.rect.center.y)));
            foreach (var zone in new[] { DropZone.OfPlanetGroup(StarSystemId.Orion), DropZone.OfUnassignedRoguePlanet(0) })
                Assert.IsFalse(RectTransformUtility.RectangleContainsScreenPoint(Renderer().DropAreaOf(zone), empty), "The point is on empty Table.");
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, empty);
            StringAssert.StartsWith("Place Dual Planet", Label().GetComponentInChildren<TMP_Text>().text);
            Release();
            yield return WaitForPlayback();

            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => t.isActiveAndEnabled && t.text.ToUpperInvariant() == "CANCEL"),
                "The Star System choice is open, with a Cancel button.");
            Assert.IsTrue(Hand().GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The card is still in the hand.");
        }

        [UnityTest]
        public IEnumerator DroppingADualPlanetOnAPlanetGroupItDoesNotFit_CountsAsTheTable_AndOpensTheStarSystemChoice()
        {
            yield return OpenGame();
            var card = HandCard("dual.cygnus-lyra");
            var cardName = card.name;
            var orion = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Orion));
            Assert.IsNotNull(orion, "The Orion group has a Drop Zone area on the Table.");
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(orion));
            Assert.IsFalse(Lights().Any(l => l.transform.IsChildOf(orion) && l.transform.parent == orion), "A Dual Planet does not fit the group, so it is not lit.");
            StringAssert.StartsWith("Place Dual Planet", Label().GetComponentInChildren<TMP_Text>().text);
            Release();
            yield return WaitForPlayback();

            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => t.isActiveAndEnabled && t.text.ToUpperInvariant() == "CANCEL"),
                "The Star System choice is open.");
            Assert.IsTrue(Hand().GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The card is still in the hand.");
        }

        [Test]
        public void ADropZoneAreaSmallerThanAFinger_StillTakesADropWithinTheMinimumHitSize_ButNotBeyondIt()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var area = new GameObject("Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(canvas.transform, false);
            area.anchorMin = area.anchorMax = Vector2.zero;
            area.pivot = new Vector2(0.5f, 0.5f);
            area.sizeDelta = new Vector2(20f, 200f);
            area.anchoredPosition = new Vector2(500f, 500f);
            var lights = new DropLights(_ => area, null, null, null);
            try
            {
                var half = DropLights.MinHitSize / 2f;
                Assert.IsTrue(lights.Contains(area, new Vector2(500f + half - 1f, 500f)), "A narrow zone is as wide as the minimum.");
                Assert.IsFalse(lights.Contains(area, new Vector2(500f + half + 1f, 500f)), "And no wider.");
                Assert.IsTrue(lights.Contains(area, new Vector2(500f, 500f + 99f)), "A tall zone keeps its own height.");
            }
            finally
            {
                Object.DestroyImmediate(canvas.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ARedrawWhileACardIsHeld_KeepsTheLightsAndTheLabel_AndTheCardStillDropsOnTheVault()
        {
            yield return OpenGame();
            var cardName = HandCard("money.3").name;
            var grab = ClickablePoint(HandCard("money.3"));
            var vault = Renderer().DropAreaOf(DropZone.Vault);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(vault));
            Assert.IsNotNull(Label());

            Redraw();
            yield return null;
            yield return MoveTo(ScreenCentre(vault), ScreenCentre(vault) + Vector2.down * 20f);

            Assert.AreEqual(1, Lights().Count, "The Vault is still lit after the screen was drawn again.");
            Assert.IsNotNull(Label(), "The label still shows over the Vault.");
            Release();
            yield return WaitForPlayback();

            Assert.IsEmpty(Lights());
            vault.GetComponent<VaultBubble>().SetOpen(true);
            Assert.IsTrue(vault.GetComponentsInChildren<CardView>().Any(c => c != null && c.isActiveAndEnabled && c.name == cardName), "The held card was still dropped in the Vault.");
        }

        [UnityTest]
        public IEnumerator ARedrawWhileACardFliesBack_LeavesItInItsPlace_NoLongerHeld()
        {
            yield return OpenGame();
            var card = HandCard("money.3");
            var cardName = card.name;
            var home = card.anchoredPosition;
            var grab = ClickablePoint(card);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(Renderer().HandOf(Viewer)) + Vector2.up * 400f);
            Release();
            yield return null;
            Redraw();
            yield return new WaitForSecondsRealtime(0.6f);

            var drawn = HandCard("money.3");
            Assert.AreEqual(cardName, drawn.name);
            Assert.AreEqual(0f, (drawn.anchoredPosition - home).magnitude, 0.5f, "The card is in its place.");
            Assert.IsEmpty(Hand().GetComponentsInChildren<Canvas>().Where(c => c.overrideSorting).ToList(), "No card is still drawn as held.");
            Assert.IsEmpty(Lights());
        }

        [UnityTest]
        public IEnumerator DiscardDrops_MarkTwoCards_AllowReturningOneToTheHand_AndOnlyTheButtonDiscardsThem()
        {
            yield return OpenGame(Scenarios.OverTheHandLimit);
            var before = HandNames();
            var moneyName = HandCard("money.5").name;
            var planetName = HandCard("planet.lyra").name;
            var pile = Renderer().DropAreaOf(DropZone.DiscardPile);

            yield return DragCard(HandCard("money.5"), ScreenCentre(pile));
            Assert.IsTrue(HasDiscardTag(HandCard("money.5")));
            Assert.IsFalse(DiscardButton().interactable);
            CollectionAssert.AreEquivalent(before, HandNames(), "Marking keeps every card in the hand.");

            yield return DragCard(HandCard("money.5"), ScreenCentre(Hand()));
            Assert.IsFalse(HasDiscardTag(HandCard("money.5")), "A marked card returned to the hand is unmarked.");
            yield return DragCard(HandCard("money.5"), ScreenCentre(pile));
            yield return DragCard(HandCard("planet.lyra"), ScreenCentre(pile));
            Assert.IsTrue(HasDiscardTag(HandCard("money.5")));
            Assert.IsTrue(HasDiscardTag(HandCard("planet.lyra")));
            Assert.IsTrue(DiscardButton().interactable);
            CollectionAssert.AreEquivalent(before, HandNames(), "Both marked cards still wait for the button.");
            Assert.IsFalse(pile.GetComponentsInChildren<CardView>().Any(c => c.name == moneyName || c.name == planetName));

            var confirm = DiscardButton();
            Set(_mouse.position, ScreenCentre((RectTransform)confirm.transform));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return WaitForPlayback();

            pile.GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            var discarded = Renderer().OverlayArea.GetComponentsInChildren<CardView>().Select(c => c.name).ToArray();
            CollectionAssert.Contains(discarded, moneyName);
            CollectionAssert.Contains(discarded, planetName);
            Assert.IsFalse(Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .Any(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "DISCARD"));
        }

        private IEnumerator DragCard(RectTransform card, Vector2 to)
        {
            var grab = ClickablePoint(card);
            yield return Press(grab);
            yield return MoveTo(grab, to);
            Release();
            yield return null;
            yield return null;
        }

        /// <summary>The Holo Floor column with this name, whose cards lie face up in it.</summary>
        private static RectTransform Column(string name) => Renderer().FloorColumns.Single(n => n.name == name);

        private static bool HasDiscardTag(RectTransform card) => card.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "DISCARD");

        private static HoloButton DiscardButton() => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .Single(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "DISCARD");

        private static void Redraw() => typeof(GameScreen).GetMethod("Redraw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(Object.FindFirstObjectByType<GameScreen>(), null);

        [UnityTest]
        public IEnumerator DraggingADualPlanetOnTheTable_MovesItToTheFittingPlanetGroup()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            deck[0] = definitions.First(d => d.Id == "dual.phoenix-orion");
            deck[2] = definitions.First(d => d.Id == "planet.phoenix");
            var scenario = new Scenario("Move a Dual Planet", "A Dual Planet moves from Orion to Phoenix.", 2, deck,
                new System.Func<Game, Command>[]
                {
                    g => new PlacePlanet(Viewer, g.ViewFor(Viewer).Hand.First(c => c.Definition.Id == "dual.phoenix-orion").InstanceId, StarSystemId.Orion),
                    g => new PlacePlanet(Viewer, g.ViewFor(Viewer).Hand.First(c => c.Definition.Id == "planet.phoenix").InstanceId, StarSystemId.Phoenix),
                    g => new EndTurn(Viewer), g => new EndTurn(new PlayerId(1)),
                });
            yield return OpenGame(scenario);
            Assert.IsNull(Column("Column Phoenix").GetComponentsInChildren<CardView>().Single(c => c.name.StartsWith("planet.phoenix#"))
                .GetComponent<CardDrag>(), "An ordinary Planet cannot be dragged.");
            var dual = (RectTransform)Column("Column Orion").GetComponentsInChildren<CardDrag>().Single(d => d.name.StartsWith("dual.phoenix-orion#")).transform;
            var name = dual.name;
            var target = Renderer().DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Phoenix));
            var grab = ClickablePoint(dual);
            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(target));
            Assert.AreEqual("Move to Phoenix", Label().GetComponentInChildren<TMP_Text>().text);
            Release();
            yield return WaitForPlayback();
            Assert.IsFalse(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.text == "CONFIRM"));
            var column = Renderer().FloorColumns.Single();
            Assert.AreEqual("Column Phoenix", column.name, "The Orion column is gone and the Dual Planet joined Phoenix.");
            Assert.AreEqual("2/2", column.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Held").text);
            Assert.IsTrue(column.GetComponentsInChildren<CardView>().Any(c => c.name == name), "The Dual Planet lies in the Phoenix column.");
        }

        [UnityTest]
        public IEnumerator DroppingBountyOnTheDiscardPile_LightsIt_ThenChoosesAPlayerAndConfirms()
        {
            yield return OpenGame(Scenarios.ActionsToPlay, 3);
            var card = HandCard("action.bounty");
            var cardName = card.name;
            var grab = ClickablePoint(card);
            var discard = Renderer().DropAreaOf(DropZone.DiscardPile);

            yield return Press(grab);
            yield return MoveTo(grab, ScreenCentre(discard));
            Assert.IsTrue(Lights().Any(l => l.transform.parent == discard), "The discard pile lights up for Bounty.");
            Assert.AreEqual("Play Bounty", Label().GetComponentInChildren<TMP_Text>().text);
            Release();
            yield return null;
            yield return null;

            Assert.IsTrue(Shows("Choose a player"));
            Assert.IsTrue(Hand().GetComponentsInChildren<CardView>().Any(c => c.name == cardName), "Bounty waits in the hand until confirmed.");
            var target = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "PLAYER 2");
            yield return Press(ScreenCentre((RectTransform)target.transform));
            Release();
            yield return null;
            yield return null;

            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.text.Contains("Charge Player 2 5")), "The selected Bounty waits for Confirmation.");
            Assert.IsTrue(Shows("CONFIRM"));
            Assert.IsEmpty(Lights());
        }

        private static bool Shows(string text) => Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Any(t => t.isActiveAndEnabled && t.text == text);

        private IEnumerator OpenGame(string scenario, int playerCount = 2) => OpenGame(Scenarios.Find(scenario), playerCount);

        private IEnumerator OpenGame(Scenario scenario = null, int playerCount = 2, bool portrait = false)
        {
            var seats = Enumerable.Repeat(SeatKind.HumanPlayer, playerCount).ToArray();
            GameLaunch.Setup = new GameSetup(scenario ?? Scenarios.Find(Scenarios.PlanetsToPlace), openHands: true, seats: seats);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            if (portrait) yield return UsePhoneScreen();
            yield return WaitForPlayback();
        }

        /// <summary>Lays the screen out as on a phone held upright, in world space so that screen points follow the canvas.</summary>
        private static IEnumerator UsePhoneScreen()
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            const int width = 720;
            const int height = 1280;
            layout.Simulate(DevicePlatform.Mobile, 360f, new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            // The whole phone screen is shrunk to lie inside the game window, so every point of it is a point of the screen.
            var fit = Mathf.Min(1f, Mathf.Min(Screen.width / (float)width, Screen.height / (float)height));
            rect.localScale = new Vector3(fit, fit, 1f);
            rect.position = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
            // A camera that maps one world unit to one screen pixel lets the pointer reach the world-space canvas.
            var camera = new GameObject("Phone screen camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Screen.height / 2f;
            camera.transform.position = new Vector3(Screen.width / 2f, Screen.height / 2f, -100f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            canvas.worldCamera = camera;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private static IEnumerator WaitForPlayback()
        {
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            yield return null;
        }

        private IEnumerator Press(Vector2 at)
        {
            Set(_mouse.position, at);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private IEnumerator MoveTo(Vector2 from, Vector2 to)
        {
            for (var step = 1; step <= 10; step++)
            {
                Set(_mouse.position, Vector2.Lerp(from, to, step / 10f));
                yield return null;
            }
            yield return null;
        }

        private void Release() => Release(_mouse.leftButton);

        private static ScreenRenderer Renderer() => Object.FindFirstObjectByType<ScreenRenderer>();

        private static RectTransform Hand() => Renderer().HandOf(Viewer);

        private static RectTransform HandCard(string definitionId) => (RectTransform)Hand().GetComponentsInChildren<CardDrag>()
            .First(d => d.name.StartsWith(definitionId + "#")).transform;

        private static string[] HandNames() => Hand().GetComponentsInChildren<CardDrag>()
            .OrderBy(d => ((RectTransform)d.transform).anchoredPosition.x).Select(d => d.name).ToArray();

        private static List<Image> Lights() => Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
            .Where(i => i.isActiveAndEnabled && i.name == "DropHighlight").ToList();

        /// <summary>Every Drop Zone light that still exists, active or not.</summary>
        private static List<Image> AllLights() => Resources.FindObjectsOfTypeAll<Image>()
            .Where(i => i.gameObject.scene.IsValid() && (i.name == "DropHighlight" || i.name == "DropLabel")).ToList();

        private static GameObject Label() => Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
            .FirstOrDefault(i => i.name == "DropLabel" && i.gameObject.activeInHierarchy)?.gameObject;

        /// <summary>A point of the Holo Floor that lies on no column: near its bottom right corner.</summary>
        private static Vector2 EmptyFloorPoint()
        {
            var floor = Renderer().HoloFloor;
            var point = RectTransformUtility.WorldToScreenPoint(null, floor.TransformPoint(new Vector2(floor.rect.xMax - 12f, floor.rect.yMin + 12f)));
            Assert.IsFalse(Renderer().FloorColumns.Any(c => RectTransformUtility.RectangleContainsScreenPoint(c, point)), "The point is empty floor.");
            return point;
        }

        private static Vector2 ScreenCentre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        /// <summary>A screen point on <paramref name="card"/> where the card itself is the first thing the pointer hits.</summary>
        private static Vector2 ClickablePoint(RectTransform card)
        {
            var hits = new List<RaycastResult>();
            // A card overlapped by its neighbours is reached at its left edge, which the next card leaves bare.
            foreach (var x in new[] { 0.5f, 0.2f, 0.1f, 0.8f })
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.xMin + card.rect.width * x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            Assert.Fail("No part of the hand card can be reached by the pointer.");
            return default;
        }
    }
}
