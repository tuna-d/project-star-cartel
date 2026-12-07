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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// While the viewer pays, their Table lies in one row under the Payment Ledger (Vault first, then each Planet Group,
    /// the Unassigned Rogue Planets last), non-Crystal cards with positive Cash Value keep their pill; Crystal values stay in their chip, the hand sinks away and the
    /// Vault door stays shut. When the payment ends everything returns; another player's payment leaves the Holo Floor be.
    /// </summary>
    public class PaymentTableScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberMotion() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyMotionSettings();
            if (_layout != null) _layout.StopSimulating();
        }

        private IEnumerator Open(bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            _layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator Draw(HotSeatSession session)
        {
            _renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private static HotSeatSession Paying() =>
            HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);

        private RectTransform CanvasRect => (RectTransform)_layout.transform;

        private Rect Bounds(RectTransform rect) => GameAreas.LocalRect(CanvasRect, rect);

        private static CardView CardOf(RectTransform column, string definitionId) =>
            column.GetComponentsInChildren<CardView>().Single(c => c.name.StartsWith(definitionId));

        /// <summary>The text of the badge (<paramref name="textName"/>) lying in <paramref name="column"/> over <paramref name="card"/>, or null when it has none.</summary>
        private static string BadgeText(RectTransform column, CardView card, string textName)
        {
            var text = column.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.name == textName
                && (t.transform.parent.name == $"Badge {Id(card)}" || t.transform.parent.name == $"Cant pay {Id(card)}"));
            return text != null ? text.text : null;
        }

        private static string Id(CardView card) => card.name.Substring(card.name.IndexOf('#') + 1);

        private static void Tap(CardView card) =>
            card.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));

        [UnityTest]
        public IEnumerator WhileTheViewerPays_TheVaultStacksLieOverTheRowOfPlanetGroupsUnderTheLedger([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var vault = _renderer.PaymentVaultColumn;
            Assert.IsNotNull(vault, "The Vault is the first column of the laid-out Table.");
            Assert.AreEqual(session.Screen.Vault.Count, vault.GetComponentsInChildren<CardView>().Length, "Every Vault card lies in its stacks.");
            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var ledger = Bounds(_renderer.Ledger.Root);
            foreach (var column in new[] { vault, draco })
            {
                var bounds = Bounds(column);
                Assert.LessOrEqual(bounds.yMax, ledger.yMin + 1f, column.name + " lies under the Ledger, not over the Table.");
                Assert.GreaterOrEqual(bounds.yMin, CanvasRect.rect.yMin - 1f, column.name + " is on screen.");
            }
            Assert.GreaterOrEqual(Bounds((RectTransform)vault.Find("Stack 3")).yMin, Bounds(draco).yMax - 1f, "The Vault's stacks lie over the Planet Groups, in a row of their own.");
        }

        [UnityTest]
        public IEnumerator OnlyNonCrystalPaymentCardsShowTheirValueUnderTheNameBand([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            yield return Draw(Paying());
            var columns = _renderer.FloorColumns.Concat(new[] { _renderer.PaymentVaultColumn });
            foreach (var column in columns)
            foreach (var card in column.GetComponentsInChildren<CardView>())
            {
                var badge = card.GetComponentsInChildren<Transform>(true).Single(t => t.name == "CashBadge");
                Assert.AreEqual(card.Definition.Kind != CardKind.Money && card.Definition.CashValue > 0, badge.gameObject.activeInHierarchy,
                    card.name + " keeps Crystal values in the chip and other positive values in the pill.");
                if (card.Definition.Kind == CardKind.Money || card.Definition.CashValue == 0) continue;
                var own = Bounds((RectTransform)card.transform);
                var pill = Bounds((RectTransform)badge);
                var scale = own.width / 200f;
                Assert.AreEqual(own.xMin + CardView.BadgeInset * scale, pill.xMin, 1f, card.name);
                Assert.LessOrEqual(pill.yMax, own.yMax - CardView.PlateHeight * scale, card.name + " pill stays below the name band.");
            }
        }

        [UnityTest]
        public IEnumerator NoCardCarriesAValueBadge_AndRoguePlanetsAreGreyedWithCantPay([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var vault = _renderer.PaymentVaultColumn;
            foreach (var column in new[] { draco, vault })
            {
                Assert.IsEmpty(column.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Badge ") || t.name == "Value badge text"),
                    "A payable card carries no gold value badge.");
            }

            var rogue = CardOf(draco, "rogue.planet");
            Assert.AreEqual("CAN'T PAY", BadgeText(draco, rogue, "Cant pay text"));
            var pill = Bounds((RectTransform)draco.Find($"Cant pay {Id(rogue)}"));
            var own = Bounds((RectTransform)rogue.transform);
            Assert.GreaterOrEqual(pill.xMin, own.xMin - 0.5f, "The pill lies within its own card, not over the column beside it.");
            Assert.LessOrEqual(pill.xMax, own.xMax + 0.5f);
            Assert.LessOrEqual(pill.yMax, own.yMax + 0.5f, "It does not reach up into the card above, picked and lifted or not.");
            Assert.Less(rogue.GetComponentInChildren<CanvasGroup>().alpha, 1f, "A Rogue Planet is greyed.");
        }

        [UnityTest]
        public IEnumerator CantPayPill_CentresItsGlyphs([Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                yield return Open(portrait: false);
                yield return Draw(Paying());
                var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
                var rogue = CardOf(draco, "rogue.planet");
                var pill = (RectTransform)draco.Find($"Cant pay {Id(rogue)}");
                AssertPillTextCentred(pill, 1080f, pill.GetComponentInChildren<TMP_Text>());
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
        }

        /// <summary>Where a pointer lies when a test does not say: far outside every column.</summary>
        private static readonly Vector2 Away = new Vector2(-99999f, -99999f);

        /// <summary>The pointer enters or leaves <paramref name="card"/> at <paramref name="at"/>; on leaving it is now over <paramref name="over"/> (a card, or nothing).</summary>
        private static void Hover(CardView card, bool on, Vector2? at = null, CardView over = null)
        {
            var data = new PointerEventData(EventSystem.current) { position = at ?? Away, pointerCurrentRaycast = new RaycastResult { gameObject = over != null ? over.gameObject : null } };
            if (on) ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.pointerExitHandler);
        }

        /// <summary>The pointer moves to <paramref name="at"/> while over <paramref name="card"/>.</summary>
        private static void Move(CardView card, Vector2 at) =>
            ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current) { position = at }, ExecuteEvents.pointerMoveHandler);

        /// <summary>The screen point of a point of the canvas (the test canvas has no camera, so the screen is the canvas).</summary>
        private Vector2 ScreenPoint(Vector2 canvasPoint) => CanvasRect.TransformPoint(canvasPoint);

        private static TMP_Text ValueAbove(CardView card) =>
            card.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.name == "Hover value");

        /// <summary>How visible the value over <paramref name="card"/> is: 0 without one, 1 once the hover has fully come on.</summary>
        private static float HoverShown(CardView card)
        {
            var label = ValueAbove(card);
            return label == null ? 0f : label.GetComponentInParent<CanvasGroup>().alpha;
        }

        /// <summary>Waits until <paramref name="card"/>'s hover is fully on and the card has stopped moving (lifted, and the cards in front slid).</summary>
        private static IEnumerator UntilHovered(CardView card)
        {
            var rect = (RectTransform)card.transform;
            var last = float.NaN;
            yield return PlayModeWait.Until(() =>
            {
                var y = rect.anchoredPosition.y;
                var still = Mathf.Approximately(y, last);
                last = y;
                return still && HoverShown(card) >= 0.999f;
            }, $"the hover of {card.name} to be fully on");
        }

        /// <summary>Waits until <paramref name="card"/> is back at <paramref name="restY"/> and shows no value.</summary>
        private static IEnumerator UntilRested(CardView card, float restY)
        {
            var rect = (RectTransform)card.transform;
            yield return PlayModeWait.Until(() => ValueAbove(card) == null && Mathf.Abs(rect.anchoredPosition.y - restY) < 0.5f,
                $"{card.name} to settle back");
        }

        [UnityTest]
        public IEnumerator HoveringAPayableCard_LiftsItAndShowsItsValue_AndLettingGoPutsItBack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            var rect = (RectTransform)vaultCard.transform;
            var restY = rect.anchoredPosition.y;
            var restTop = Bounds(rect).yMax;
            Assert.IsNull(ValueAbove(vaultCard), "At rest a card shows no value over it.");

            Hover(vaultCard, true);
            yield return UntilHovered(vaultCard);
            Assert.Greater(rect.anchoredPosition.y, restY, "A hovered payable card lifts like a hand card.");
            var label = ValueAbove(vaultCard);
            Assert.IsNotNull(label, "A hovered payable card shows its value.");
            Assert.AreEqual("+" + Crystals.Format(value), label.text);
            Assert.IsTrue(Bounds(rect).Contains(Bounds(label.rectTransform).center),
                "The first card of a column lies right under the column heading: the value lies on the card, not above it.");
            Assert.IsFalse(Bounds(label.rectTransform).Overlaps(Bounds((RectTransform)_renderer.PaymentVaultStacks[0].Find("Label"))),
                "It never lies over the column heading.");
            Assert.Greater(Bounds(rect).yMax, restTop, "The card is lifted.");

            Hover(vaultCard, false);
            yield return UntilRested(vaultCard, restY);
            Assert.AreEqual(restY, rect.anchoredPosition.y, 0.5f, "Letting go puts the card back.");
            Assert.IsNull(ValueAbove(vaultCard), "The value goes with the hover.");
        }

        [UnityTest]
        public IEnumerator TheHoverValue_NeverLiesOverAColumnHeading_OnAnyPayableCard([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            yield return Draw(Paying());

            var hovered = 0;
            foreach (var column in new[] { _renderer.PaymentVaultColumn }.Concat(_renderer.FloorColumns).ToArray())
            {
                var heading = column.Find("Label");
                if (heading == null) continue;
                var all = column.GetComponentsInChildren<CardView>();
                var rests = all.Select(c => ((RectTransform)c.transform).anchoredPosition.y).ToArray();
                foreach (var card in all.Where(c => c.GetComponent<PaymentCardHover>() != null).ToArray())
                {
                    Hover(card, true);
                    yield return UntilHovered(card);
                    Assert.IsFalse(Bounds(ValueAbove(card).rectTransform).Overlaps(Bounds((RectTransform)heading)),
                        $"{column.name}: the value of {card.name} does not cover the column heading.");
                    hovered++;
                    Hover(card, false);
                    yield return PlayModeWait.Until(() => all.All(c => ValueAbove(c) == null)
                        && all.Select((c, i) => Mathf.Abs(((RectTransform)c.transform).anchoredPosition.y - rests[i]) < 0.5f).All(ok => ok),
                        $"{column.name} to settle back");
                }
            }
            Assert.Greater(hovered, 0, "At least one payable card was hovered.");
        }

        private static IEnumerable<RectTransform> InFrontOf(RectTransform column, CardView card)
        {
            var behind = card.transform.GetSiblingIndex();
            for (var i = behind + 1; i < column.childCount; i++)
            {
                var child = column.GetChild(i);
                if (child.GetComponent<CardView>() != null || (child.name.StartsWith("Cant pay") && !child.name.EndsWith(Id(card))))
                    yield return (RectTransform)child;
            }
        }

        private static IEnumerable<RectTransform> StackedColumns(ScreenRenderer renderer) =>
            new[] { renderer.PaymentVaultColumn }.Concat(renderer.FloorColumns).Where(c => c != null && c.GetComponentsInChildren<CardView>().Length > 1);

        /// <summary>Waits until no card of <paramref name="column"/> changes its size or place any more: a hover has come on or gone, and the cards have slid.</summary>
        private IEnumerator UntilColumnStill(RectTransform column)
        {
            var cards = column.GetComponentsInChildren<CardView>().Select(c => (RectTransform)c.transform).ToArray();
            var last = Enumerable.Repeat(float.NaN, cards.Length).ToArray();
            yield return PlayModeWait.Until(() =>
            {
                var still = true;
                for (var i = 0; i < cards.Length; i++)
                {
                    var bounds = Bounds(cards[i]);
                    var now = bounds.yMin * 7f + bounds.yMax + bounds.width * 13f;
                    still &= Mathf.Approximately(now, last[i]);
                    last[i] = now;
                }
                return still;
            }, $"{column.name} to stop moving");
        }

        [UnityTest]
        public IEnumerator HoveringACoveredCard_SlidesTheCardsInFrontOfItDown_SoItShowsWhole_AndTheOrderIsKept([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var checkedColumns = 0;
            foreach (var column in StackedColumns(_renderer).ToArray())
            {
                var cards = column.GetComponentsInChildren<CardView>();
                var orderBefore = Enumerable.Range(0, column.childCount).Select(i => column.GetChild(i).name).ToArray();
                var restBottoms = cards.Select(c => Mathf.RoundToInt(Bounds((RectTransform)c.transform).yMin)).ToArray();
                var hovered = cards[0];
                Hover(hovered, true);
                yield return UntilColumnStill(column);

                var whole = Bounds((RectTransform)hovered.transform);
                foreach (var over in InFrontOf(column, hovered))
                    Assert.LessOrEqual(Bounds(over).yMax, whole.yMin + 1f, $"{column.name}: {over.name} no longer covers the hovered card.");
                CollectionAssert.AreEqual(orderBefore, Enumerable.Range(0, column.childCount).Select(i => column.GetChild(i).name).ToArray(),
                    "Nothing changes sibling order.");

                Hover(hovered, false);
                yield return UntilColumnStill(column);
                CollectionAssert.AreEqual(restBottoms, cards.Select(c => Mathf.RoundToInt(Bounds((RectTransform)c.transform).yMin)).ToArray(),
                    $"{column.name}: leaving slides them back.");
                checkedColumns++;
            }
            Assert.Greater(checkedColumns, 0, "At least one stacked column was checked.");
        }

        [UnityTest]
        public IEnumerator DuringTheSlide_NoCardLeavesTheScreen([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);
            var screen = CanvasRect.rect;

            foreach (var column in StackedColumns(_renderer).ToArray())
            {
                var first = column.GetComponentsInChildren<CardView>()[0];
                Hover(first, true);
                yield return UntilColumnStill(column);
                foreach (var card in column.GetComponentsInChildren<CardView>())
                {
                    var bounds = Bounds((RectTransform)card.transform);
                    Assert.GreaterOrEqual(bounds.yMin, screen.yMin - 1f, $"{column.name}: {card.name} stays on screen.");
                    Assert.LessOrEqual(bounds.yMax, screen.yMax + 1f);
                }
                Hover(first, false);
                yield return UntilColumnStill(column);
            }
        }

        [UnityTest]
        public IEnumerator TheCantPayPill_SlidesWithItsCard()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);
            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var rogue = CardOf(draco, "rogue.planet");
            var first = draco.GetComponentsInChildren<CardView>()[0];
            Assume.That(first != rogue, "The Rogue Planet is not the first card.");
            Hover(first, true);
            yield return UntilColumnStill(draco);
            var own = Bounds((RectTransform)rogue.transform);
            var pill = Bounds((RectTransform)draco.Find($"Cant pay {Id(rogue)}"));
            Assert.GreaterOrEqual(pill.xMin, own.xMin - 0.5f);
            Assert.GreaterOrEqual(pill.yMin, own.yMin - 0.5f, "The pill went down with its card.");
            Assert.LessOrEqual(pill.yMax, own.yMax + 0.5f);
        }

        [Test]
        public void TheRevealCurve_StartsFast_LandsSoftly_AndTakesAboutAFifthOfASecond()
        {
            Assert.AreEqual(0.22f, CardReveal.Seconds, 1e-4f);
            Assert.AreEqual(0f, CardReveal.Ease(0f), 1e-4f);
            Assert.AreEqual(1f, CardReveal.Ease(1f), 1e-4f);
            // cubic-bezier(.2, .8, .3, 1), the curve of the mockup's FIX cell.
            Assert.AreEqual(0.3684f, CardReveal.Ease(0.1f), 0.01f, "Fast start.");
            Assert.AreEqual(0.7187f, CardReveal.Ease(0.25f), 0.01f);
            Assert.AreEqual(0.93f, CardReveal.Ease(0.5f), 0.01f);
            Assert.AreEqual(0.9883f, CardReveal.Ease(0.75f), 0.01f);
            Assert.AreEqual(0.9985f, CardReveal.Ease(0.9f), 0.01f, "Soft landing.");
        }

        [Test]
        public void AMotion_ArrivesInTheSharedTime_OnTheCurve()
        {
            var motion = new RevealMotion();
            Assert.AreEqual(0f, motion.Value);
            motion.Advance(1f, CardReveal.Seconds * 0.5f, reduceMotion: false);
            Assert.AreEqual(0.93f, motion.Value, 0.02f, "Halfway through the time it is nearly there.");
            motion.Advance(1f, CardReveal.Seconds * 0.5f, reduceMotion: false);
            Assert.AreEqual(1f, motion.Value, 1e-4f);
            Assert.IsTrue(motion.IsAt(1f));
        }

        [Test]
        public void AMotionWhoseTargetChangesMidWay_GoesOnFromWhereItIs_WithNoJumpAndNoRestartFromRest()
        {
            var motion = new RevealMotion();
            motion.Advance(1f, CardReveal.Seconds * 0.25f, reduceMotion: false);
            var before = motion.Value;
            Assert.AreEqual(0.7187f, before, 0.02f);

            motion.Advance(0f, 0f, reduceMotion: false);
            Assert.AreEqual(before, motion.Value, 1e-5f, "The turn itself moves nothing: no jump.");
            motion.Advance(0f, 0.01f, reduceMotion: false);
            Assert.Less(motion.Value, before, "It heads for the new target...");
            Assert.Greater(motion.Value, 0.1f, "...from where it was, not from rest.");
            motion.Advance(0f, CardReveal.Seconds, reduceMotion: false);
            Assert.AreEqual(0f, motion.Value, 1e-4f, "And arrives.");
            Assert.IsTrue(motion.IsAt(0f));
        }

        [Test]
        public void AMotionThatTurnsAgainAndAgain_NeverLeavesTheRange()
        {
            var motion = new RevealMotion();
            for (var frame = 0; frame < 200; frame++)
            {
                motion.Advance(frame / 7 % 2 == 0 ? 1f : 0f, 1f / 60f, reduceMotion: false);
                Assert.That(motion.Value, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void ReduceMotion_MovesWithoutEasing()
        {
            var motion = new RevealMotion();
            motion.Advance(1f, CardReveal.Seconds * 0.25f, reduceMotion: true);
            Assert.AreEqual(0.25f, motion.Value, 1e-4f, "Evenly.");
            motion.Advance(1f, CardReveal.Seconds * 0.25f, reduceMotion: true);
            Assert.AreEqual(0.5f, motion.Value, 1e-4f);
            motion.Advance(0f, CardReveal.Seconds * 0.25f, reduceMotion: true);
            Assert.AreEqual(0.25f, motion.Value, 1e-4f, "Going back is as even as going.");
            motion.Advance(0f, CardReveal.Seconds, reduceMotion: true);
            Assert.AreEqual(0f, motion.Value, 1e-4f);
        }

        [UnityTest]
        public IEnumerator HoveringACoveredCard_DropsTheCardsInFrontByThreeQuartersOfACardsHeight([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var checkedColumns = 0;
            foreach (var column in StackedColumns(_renderer).ToArray())
            {
                var cards = column.GetComponentsInChildren<CardView>();
                var rests = cards.Select(c => Bounds((RectTransform)c.transform)).ToArray();
                foreach (var h in new[] { 0, cards.Length - 2 }.Distinct())
                {
                    Hover(cards[h], true);
                    yield return UntilColumnStill(column);
                    for (var i = h + 1; i < cards.Length; i++)
                        Assert.AreEqual(rests[i].y - 0.75f * rests[i].height, Bounds((RectTransform)cards[i].transform).y, 1f,
                            $"{column.name}: the card in front ({cards[i].name}) of card {h} dropped by 75 % of a card's height.");
                    for (var i = 0; i < h; i++)
                        Assert.AreEqual(rests[i].y, Bounds((RectTransform)cards[i].transform).y, 0.5f, $"{column.name}: a card behind stays put.");
                    Hover(cards[h], false);
                    yield return UntilColumnStill(column);
                    checkedColumns++;
                }
            }
            Assert.Greater(checkedColumns, 0, "At least one stacked column was checked.");
        }

        /// <summary>A stacked column whose first card can pay (so the pointer shows on it), with the cards.</summary>
        private (RectTransform Column, CardView[] Cards) PayableStack()
        {
            foreach (var column in StackedColumns(_renderer))
            {
                var cards = column.GetComponentsInChildren<CardView>();
                if (cards[0].GetComponent<PaymentCardHover>() != null) return (column, cards);
            }
            Assert.Inconclusive("No stacked column whose first card can pay.");
            return default;
        }

        [UnityTest]
        public IEnumerator ACardSlidingUnderARestingPointer_DoesNotMoveTheHoverToIt_TheHoverMovesOnlyWhenThePointerLeavesTheCardsOwnArea([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);
            var (column, cards) = PayableStack();
            var back = cards[0];
            var next = cards[1];
            var restBack = Bounds((RectTransform)back.transform);
            var restNext = Bounds((RectTransform)next.transform);
            var nextRestY = restNext.y;
            var accordion = column.GetComponent<PaymentAccordion>();

            // The pointer comes down onto the back card's top strip: the card in front starts to slide away.
            var top = ScreenPoint(new Vector2(restBack.center.x, restBack.yMax - 0.1f * restBack.height));
            Hover(back, true, top);
            yield return PlayModeWait.Until(() => Bounds((RectTransform)next.transform).y < nextRestY - 0.5f, "the card in front to start sliding away");

            // It rests lower on the back card, where the sliding card is on its way across: the card in front is under it now.
            var deep = ScreenPoint(new Vector2(restBack.center.x, restBack.yMax - 0.6f * restBack.height));
            Hover(back, false, deep, over: next);
            Hover(next, true, deep);
            Move(next, deep);
            yield return UntilColumnStill(column);
            Hover(next, false, deep, over: back);
            Hover(back, true, deep);
            yield return UntilHovered(back);
            Assert.AreEqual(0, accordion.Hovered, "The hover stayed on the back card.");
            Assert.IsNotNull(ValueAbove(back), "It still shows its value.");
            Assert.AreEqual(nextRestY - 0.75f * restNext.height, Bounds((RectTransform)next.transform).y, 1f, "The card in front went all the way down.");

            // The pointer leaves the back card's own area, downwards onto the card in front: now the hover moves on to it.
            var below = ScreenPoint(new Vector2(restBack.center.x, restBack.yMin - 0.05f * restBack.height));
            Hover(back, false, below, over: next);
            Hover(next, true, below);
            Move(next, below);
            yield return UntilColumnStill(column);
            Assert.AreEqual(1, accordion.Hovered, "The hover moved to the card in front.");
            yield return PlayModeWait.Until(() => ValueAbove(back) == null, "the back card to let go of its value");

            // Leaving the column altogether lets every card go back.
            Hover(next, false, Away);
            yield return UntilColumnStill(column);
            Assert.AreEqual(nextRestY, Bounds((RectTransform)next.transform).y, 1f);
            Assert.IsNull(ValueAbove(next));
        }

        [UnityTest]
        public IEnumerator HoveringACardThatCannotPay_DoesNothing()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);

            var rogue = CardOf(_renderer.FloorColumns.Single(c => c.name == "Column Draco"), "rogue.planet");
            var rect = (RectTransform)rogue.transform;
            var restY = rect.anchoredPosition.y;
            Hover(rogue, true);
            // Longer than the hover takes to come on: the point is that nothing comes on.
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.AreEqual(restY, rect.anchoredPosition.y, 0.01f, "A Rogue Planet does not lift.");
            Assert.IsNull(ValueAbove(rogue));
        }

        /// <summary>
        /// Taps <paramref name="card"/> and draws the session as the game screen would, the screen drawn before the tap being the
        /// last one drawn (the scene's own game screen answers the same click with a screen of its own game, which is put right).
        /// </summary>
        private IEnumerator TapAndDraw(HotSeatSession session, CardView card)
        {
            var before = session.Screen;
            Tap(card);
            _renderer.Render(before, false);
            yield return Draw(session);
        }

        private static IEnumerable<TMP_Text> PickValues() =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Pick value");

        private static TMP_Text TextIn(RectTransform root, string name) => root.GetComponentsInChildren<TMP_Text>().First(t => t.name == name);

        /// <summary>Where the glyphs of <paramref name="text"/> are drawn, in the canvas.</summary>
        private Rect GlyphBounds(TMP_Text text)
        {
            text.ForceMeshUpdate();
            var box = text.textBounds;
            var low = (Vector2)CanvasRect.InverseTransformPoint(text.transform.TransformPoint(box.min));
            var high = (Vector2)CanvasRect.InverseTransformPoint(text.transform.TransformPoint(box.max));
            return Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
        }

        [UnityTest]
        public IEnumerator PickingACard_ShowsItsValueBesideTheRowTotal_WithNoHoverNeeded_AsOnTouch([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);

            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            Assert.IsEmpty(PickValues());
            yield return TapAndDraw(session, vaultCard);

            var pick = PickValues().Single();
            Assert.AreEqual("+" + Crystals.Format(value), pick.text, "The picked card's value shows even without a hover (touch).");
            var total = TextIn(_renderer.Ledger.ViewerRow, "Selected");
            Assert.IsTrue(Bounds(total.rectTransform).Contains(Bounds(pick.rectTransform).center),
                "With Reduce Motion the value shows in the row total's line.");
            Assert.IsFalse(GlyphBounds(total).Overlaps(Bounds(pick.rectTransform)), "Beside the Selected text, never on it.");
            Assert.GreaterOrEqual(Bounds(pick.rectTransform).xMin, GlyphBounds(total).xMax, "It stands after the text.");
            yield return PlayModeWait.Until(() => !PickValues().Any(), "the value to end");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator PickingACard_RisesItsValueBesideTheRowTotal_InsideTheViewersLedgerRow([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.ApplyMotionSettings();
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);
            yield return PlayModeWait.Until(() => !_renderer.PaymentMotionPlaying, "the payment layout to be in place");

            // The first card of a column lies right under its heading: the value must not come up over it.
            yield return TapAndDraw(session, _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First());
            var row = Bounds(_renderer.Ledger.ViewerRow);
            var heading = Bounds((RectTransform)_renderer.PaymentVaultStacks[0].Find("Label"));
            var total = GlyphBounds(TextIn(_renderer.Ledger.ViewerRow, "Selected"));
            var seen = 0;
            // Every frame from the first one the value exists to the last: it never lies over the text it adds to.
            for (var pick = PickValues().SingleOrDefault(); pick != null; pick = PickValues().SingleOrDefault())
            {
                seen++;
                var bounds = Bounds(pick.rectTransform);
                Assert.IsTrue(row.Contains(bounds.center), "The value stays inside the viewer's Ledger row while it rises.");
                Assert.IsFalse(heading.Contains(bounds.center), "It never lies over a column heading.");
                Assert.IsFalse(total.Overlaps(bounds), "It rises beside the Selected text, never on it.");
                yield return null;
            }
            Assert.Greater(seen, 0, "The value showed.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator SelectingCards_GrowsTheRowForTheOutcomeBelowTheProgressBar([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            yield return PlayModeWait.Until(() => GameObject.Find("Turn banner") == null, "the opening turn banner to clear");
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);
            var row = _renderer.Ledger.ViewerRow;
            // Portrait keeps the fixed row; landscape's is as tall as its two tiers need (a 0.1 px margin over the type scale's rounding).
            var noNoteHeight = row.rect.height;
            Assert.LessOrEqual(noNoteHeight, 132f + 0.01f, "The viewer's row keeps its compact height without a note.");
            if (portrait) Assert.AreEqual(132f, noNoteHeight, 0.01f);
            Assert.IsEmpty(row.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Outcome"), "No outcome line before anything is selected.");
            Assert.IsEmpty(row.GetComponentsInChildren<TMP_Text>().Where(t => t.text.StartsWith("Paid")), "\"Paid\" is only shown after paying.");

            Tap(_renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First());
            yield return Draw(session);
            row = _renderer.Ledger.ViewerRow;
            var outcome = TextIn(row, "Outcome");
            Assert.AreEqual(session.Screen.PaymentOutcome, outcome.text);
            Assert.IsNull(OnScreenText.WhyUnreadable(outcome, CanvasRect), "The outcome line is readable.");
            Assert.IsTrue(outcome.textInfo.characterInfo.Take(outcome.textInfo.characterCount)
                .Any(c => c.elementType == TMP_TextElementType.Sprite && c.isVisible), "The Crystal amount shows its icon.");
            Assert.Greater(row.rect.height, noNoteHeight, "The row grows to fit the note.");
            var progress = Bounds((RectTransform)row.Find("Payment progress"));
            Assert.LessOrEqual(Bounds(outcome.rectTransform).yMax, progress.yMin, "The note lies below the progress bar.");
            Assert.LessOrEqual(Bounds(outcome.rectTransform).yMax, Bounds(TextIn(row, "Selected").rectTransform).yMin, "It lies below Selected.");
            foreach (var button in row.GetComponentsInChildren<HoloButton>())
                Assert.LessOrEqual(Bounds((RectTransform)button.transform).yMax, Bounds(outcome.rectTransform).yMin + 1f, "The buttons lie below it.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator TappingACardInTheTable_PicksItAndCountsItIntoPaid_TappingAgainTakesItBack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);

            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            var vaultName = vaultCard.name;
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            var restY = ((RectTransform)vaultCard.transform).anchoredPosition.y;
            Tap(vaultCard);
            Assert.AreEqual(1, session.Screen.ChosenCards.Count);
            yield return Draw(session);

            var picked = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().Single(c => c.name == vaultName);
            Assert.Greater(((RectTransform)picked.transform).anchoredPosition.y, restY, "A picked card lifts.");
            Assert.IsNotNull(picked.transform.Find("Chosen check"), "A picked card turns teal and shows its check.");
            Assert.LessOrEqual(Bounds((RectTransform)picked.transform).yMax, Bounds((RectTransform)_renderer.PaymentVaultStacks[0].Find("Label")).yMin + 1f,
                "The lifted card leaves its column header readable.");
            Assert.IsTrue(_renderer.Ledger.ViewerRow.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text == $"Selected {value} / owes {Crystals.Format(5)}"), "Its value counts into Selected.");

            Tap(picked);
            Assert.IsEmpty(session.Screen.ChosenCards);
            yield return Draw(session);
            Assert.IsNull(_renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First().transform.Find("Chosen check"));
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator TheHandSinksBelowTheScreenEdge_WhileThePlayerPays_AndComesBackAfterwards([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);
            var hand = _renderer.HandOf(session.Screen.Viewer);
            Assert.LessOrEqual(Bounds(hand).yMax, CanvasRect.rect.yMin + 1f, "The hand is below the screen edge.");

            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            session.PlaybackFinished();
            yield return Draw(session);
            Assert.Greater(Bounds(hand).yMax, CanvasRect.rect.yMin + 100f, "The hand is back on screen.");
            Assert.IsNull(_renderer.PaymentVaultColumn, "The Table row is gone.");
        }

        [UnityTest]
        public IEnumerator TheVaultDoesNotOpenForAPayment_ButStillOpensOutsideOne()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);
            _renderer.SetVaultOpen(true);
            Assert.IsFalse(_renderer.IsVaultOpen, "The Vault does not open over the Table while paying.");
            Assert.IsFalse(_renderer.VaultOf(session.Screen.Viewer).GetComponentsInChildren<CardView>(true).Any(),
                "The same cards never show in two places.");

            var quiet = HotSeatSession.Start(2, 7UL, openHands: true);
            yield return Draw(quiet);
            _renderer.SetVaultOpen(true);
            Assert.IsTrue(_renderer.IsVaultOpen, "Outside a payment the Vault opens to look at.");
        }

        [UnityTest]
        public IEnumerator AnotherPlayersPayment_LeavesTheHoloFloorWhereItIs()
        {
            yield return Open(false);
            var quiet = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return Draw(quiet);
            var before = Bounds(_renderer.HoloFloor);
            var handBefore = Bounds(_renderer.HandOf(quiet.Screen.Viewer));

            quiet.DropCard(quiet.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            if (quiet.Screen.SelectableSystems.Count > 0) quiet.SelectSystem(StarSystemId.Draco);
            quiet.Confirm();
            quiet.PlaybackFinished();
            Assert.IsFalse(quiet.Screen.ViewerPays, "The creditor watches the others pay.");
            yield return Draw(quiet);

            Assert.IsNotNull(_renderer.Ledger, "The Ledger shows their progress.");
            Assert.IsNull(_renderer.PaymentVaultColumn);
            Assert.AreEqual(before, Bounds(_renderer.HoloFloor), "The Holo Floor stays in place.");
            Assert.AreEqual(handBefore, Bounds(_renderer.HandOf(quiet.Screen.Viewer)), "So does the hand.");
        }

        [Test]
        public void ThePortraitTable_IsAFourColumnGrid_AndTheLandscapeTableOneRow()
        {
            var portrait = Enumerable.Range(0, 6).Select(i => PaymentTableGrid.CellOf(i, 6, ScreenLayout.Portrait)).ToArray();
            Assert.AreEqual(new[] { 0, 0, 0, 0, 1, 1 }, portrait.Select(c => c.Row).ToArray());
            Assert.AreEqual(new[] { 0, 1, 2, 3, 0, 1 }, portrait.Select(c => c.Column).ToArray());
            Assert.IsTrue(portrait.All(c => c.Rows == 2 && c.Columns == 4), "Rows line up on four columns even when the last is short.");
            var landscape = Enumerable.Range(0, 6).Select(i => PaymentTableGrid.CellOf(i, 6, ScreenLayout.Landscape)).ToArray();
            Assert.IsTrue(landscape.All(c => c.Row == 0 && c.Rows == 1 && c.Columns == 6));
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, landscape.Select(c => c.Column).ToArray());
            var few = PaymentTableGrid.CellOf(1, 2, ScreenLayout.Portrait);
            Assert.AreEqual(2, few.Columns, "Two columns share a single row without padding to four.");
        }
    }
}
