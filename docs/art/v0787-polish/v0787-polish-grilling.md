# v0.7.8.7 polish: grilling log

Spec: #562. Mockup: `index32.html`. Date: 2026-11-21. Sources: the owner's play notes "v0.7.8.6 polish" (eight screenshots, quoted below as "note 1" … "note 8") and Claude's verification and QA report on v0.7.8.6 (`output/qa/v0786-qa-report-claude.md`, findings `N-01` … `N-04`, check ids `553-1` … `560-2`). Both stay outside the repo.

## The owner's notes

1. "NEW MISSION" is too close to its tab's right edge (main menu).
2. The TAX chip under a Holo Floor column sits between the column and its coloured glow, and does not look good. Asked for alternatives.
3. In the Payment Ledger a paid card's thumbnail touches the payer's name.
4. A Comm Pod's "2/2" is too close to its pill's bottom edge.
5. A Complete System's header pill on the Holo Floor ("ANDROMEDA 3/3") is too close to its bottom edge.
6. In the viewer's Ledger row, "Selected 2 / owes 2" and "1 Planet goes to Nyra" run into each other.
7. While paying (a Galactic Gala here) the viewer cannot see their hand, nor the cards they could play.
8. After choosing a Universal Tax Levy, Double Tax cannot be used.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | One "v0.7.8.7 polish" spec from the owner's eight notes and QA's N-01 to N-04 and 554-2: version 0.7.8.7, mockup `index32.html`, docs in `docs/art/v0787-polish/`. Bucket B stays separate. | Yes. |
| Q2 | Note 1: NEW MISSION and ONLINE size to their text with at least 24 px of inner padding on each side, at every Text Size. | Yes. |
| Q3 | Note 2: four places for the TAX chip: (a) a second header line under the name, (b) a tab on the column's bottom edge, half in and half out, (c) beside the name on the header row, (d) under the glow with a gap. All four drawn in `index32.html` with 1, 3 and 5 columns. Claude's pick: (a). | Draw all four; the owner picks in the mockup. Picked **(a)** (Q21). |
| Q4 | Note 3: the name gets a column as wide as the widest name in the Ledger, up to a cap, cut with "…" beyond it; thumbnails start at least 12 px after it. | Yes. |
| Q5 | Notes 4 and 5 share a root: text in a filled pill is centred vertically by its glyph bounds. The ticket checks every filled pill (Comm Pod count, Complete System header, TAX chip, Difficulty tag, NEXT and MATCH POINT tab, CAN'T PAY). | Yes. |
| Q6 | Note 6: the note gets its own line under the progress bar and the row grows to fit it. `GLOSSARY.md` follows the game: "Selected x / owes y". | Yes. `GLOSSARY.md` (Payment Ledger) updated. |
| Q7 | Note 7: (a) a smaller, lower hand strip under the Table tray, (b) a HAND button that raises the hand over the tray, (c) the hand in its usual place with a shorter Table tray. Rule: while paying and while the Shields Window is open the hand is always visible. Drawn at 1920 × 1080 and in portrait. Claude's pick: (a). | Draw all three; the owner picks in the mockup. Picked **(b)** (Q22). |
| Q8 | Note 8: a Double Tax can be added from the moment a Tax Levy is chosen (Star System choice, opponent choice, confirm). The choice bar's amounts include it, and "Click a Double Tax to add or take it off." shows from the first step. | Yes. |
| Q9 | N-01: SYSTEMS x / 3 moves under the PLAYS LEFT pips on its own row; the status line has the whole width under the turn title and never shares a row with SYSTEMS. This also clears "… or cancel. SYSTEMS 1/3" in note 8's screenshot. | Yes. |
| Q10 | N-02: with the coach top-left, it starts to the right of the Pause and LOG column, at every Text Size and window size. | Yes. |
| Q11 | N-03: a disabled Raise Shields names the real reason: first "Not in hand", then "No plays left". | Yes. |
| Q12 | N-04: the Ledger's Raise Shields with no card in hand is dimmed, takes no click and says "Not in hand", as in the Shields Window. | Yes. |
| Q13 | 554-2: the expectation stays; an EditMode test pins the Shield Chain's status line. | Yes. |
| Q14 | Note 8's screenshot also shows five Holo Floor headers touching ("PEGASUS 3/3CASSIOPEIA"). Neighbouring headers keep at least 8 px apart; a header that does not fit shrinks first, then is cut with "…"; with (a) or (c) the TAX part counts too. | Yes. |
| Q15 | QA's two observations (a window resized by hand is not remembered; a long AI name shrinks at 115 % instead of being cut) stay notes. | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q16 | Tickets, with Q3 and Q14 in one ticket. Claude: TAX chip and headers (Q3+Q14), hand while paying (Q7), Double Tax from the first step (Q8), turn header (Q9), Shield Chain status line test (Q13). Codex: tabs and version bump (Q2), Ledger name column (Q4), filled pills (Q5), Ledger note line (Q6), coach (Q10), Raise Shields reasons (Q11+Q12). | Later, then written after Q21 and Q22: Codex #564 (tabs, version), #565 (pills), #566 (Ledger row: Q4 and Q6 merged, one row), #567 (Raise Shields reason, Q11+Q12, needs Claude review, waits for #566), #568 (coach); Claude #569 (Tax header, Q3+Q14, waits for #565), #570 (HAND button), #571 (Double Tax), #572 (turn header), #573 (Shield Chain test). |
| Q17 | `index32.html`: Q3's four options with 1, 3 and 5 columns and Q14's spacing; Q7's three options at 1920 × 1080 and portrait; before and after for Q2, Q4+Q6, Q5, Q9, Q8 (and Q19), Q11+Q12. | Yes. |
| Q18 | Docs on `docs/562-v0787-polish` from `origin/development` in a separate worktree: mockup, this log, the `GLOSSARY.md` edit; then the spec issue and a docs PR. | Yes. |
| Q19 | Q8's details: at most plays left − 1 Double Taxes, as today; cancelling the levy keeps them in hand and spends no play; a Double Tax clicked with no levy shows a dimmed "Play with a Tax Levy" entry with "Choose a Tax Levy first" and lights up the Tax Levies in hand. No new flow. | Yes. |
| Q20 | Q7's rule, whatever the layout: while paying and under the Shields Window only cards playable right then are lit (in practice Raise Shields against an action played on the viewer); every other card is dimmed and takes no click (no Vault, no card menu). | Yes. |

## Round 3 · picks in the mockup

| # | Question | Decision |
|---|---|---|
| Q21 | Q3: which place for the TAX? | **(a)**, a second header line: "TAX x◆" in small gold under the Star System's name and count, filled in the system's colour for a Complete System. Nothing sits under the column but the glow. |
| Q22 | Q7: how does the hand show while paying? | **(b)**, a HAND button. The Table tray keeps its room; a "HAND n" button at the bottom raises the whole hand over the tray, and pressing it again lowers it. Q20's rule holds inside the raised hand. |

With (b), Q7's "the hand is always visible while paying" becomes "the hand is one click away while paying". Under the Shields Window with no payment the hand is already in its place and stays there, with Q20's dimming.

## Assumed without asking

- "Playable right then" in Q20 follows the rules as they are: Raise Shields answering an action played on the viewer does not count against plays (`docs/rules.md` §Diğer), so it is lit even with no plays left.
- The choice bar's "×2" marker in the mockup is only a sketch of "the amount includes Double Taxes"; the ticket may show it differently as long as the amount is right.
- Q14's 8 px and Q4's 12 px are game pixels at 1920 × 1080 and scale with the screen like other spacing.
- Q22 (HAND button): the button shows the hand size; it glows in the accent colour while the hand holds a card playable right then (Raise Shields), so a player who never opens it still learns they can shield. The raised hand dims the tray and Ledger behind it; a click on that dimmed area, Esc, or playing Raise Shields lowers it. Choosing a Table card to pay with needs the hand lowered first. The hand starts lowered at every new payment.
- Q21 (TAX on the second header line): with Q14, the header's fit is checked on its wider line; the TAX line shrinks with the name line so the two keep one size.

## Buckets

**A · this spec:** the owner's notes 1–8, N-01 to N-04, 554-2, and the touching Holo Floor headers (Q14).

**B · later spec:** unchanged from spec #537's grilling log (`docs/art/v0785-polish/v0785-polish-grilling.md`).

**C · note only:** a window resized by hand is not saved as the resolution; a long AI name shrinks at 115 % and is cut only at 130 %.

## Facts found

- **Double Tax.** GameCore offers every Tax Levy with 0 … min(Double Taxes in hand, plays left − 1) Double Taxes (`Game.TaxLevies`). The hot-seat session offers each levy without them and lets the viewer add them only at the confirm step (`HotSeatSession.Pick`, `DoubleTaxesToChoose`, `LevyToConfirm`). With a Regional Tax Levy, choosing the Star System goes straight to confirm, so Double Tax is reachable at once; a Universal Tax Levy has the opponent step in between, so while choosing the Star System (note 8) it is dimmed. `DropActionSessionTests.UniversalTaxLevy_FollowsTheClickChoices_DoubleTaxAndConfirmation_ToTheSameResult` shows the confirm-step path works.
- **Hand while paying.** The hand sinks below the screen edge on purpose while the viewer pays (`GameAreas.PlaceForPayment`, comment in `ScreenRenderer.ShowHand`); the Table tray takes its place (`ScreenRenderer.PaymentTable.cs`).
- **TAX chip.** It is drawn under the column's stack, after its outlines (`ScreenRenderer.Floor.ShowTaxChip`), and is filled in the system's colour for a Complete System.
- **Ledger headline.** The viewer's row reads "Selected x / owes y◆" (`Notifications`), while `GLOSSARY.md` said "Paid x / y".
- **This checkout.** The docs branch starts at `origin/development` 02a2d80 (PR #561, v0.7.8.6).
