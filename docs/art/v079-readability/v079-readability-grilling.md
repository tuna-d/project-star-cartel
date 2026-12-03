# v0.7.9 Readability: grilling log

Spec: #575. Mockup: `index33.html`. Date: 2026-12-03. Source: bucket B of the v0.7.8.4 playtest triage (`docs/art/v0785-polish/v0785-polish-grilling.md`), from Claude's and Codex's v0.7.8.4 playtest reports (finding ids B-19 … B-22, A-03, 7.1 … 7.8, and Codex's areas for improvement). The reports stay outside the repo.

## Already covered before this grilling

| Bucket B item | State |
|---|---|
| Holo Floor Tax chip size (B-22) | Done in v0.7.8.7: the Tax is a second header line (#569). |
| Double Tax discoverability (B-21) | Done in v0.7.8.7: a Double Tax can be added from the first step of a Tax Levy (#571), and while a levy is being chosen the Double Taxes in hand pulse, hop and are tagged "DOUBLE" once added. |
| Hand hidden while paying | Done in v0.7.8.7: the HAND button (#570). The crowded hand (7.7) stays open. |
| Planet Swap asking for the target first (7.4) | Already the game's order: "Choose a Planet to take", then "Choose one of your Planets to give". |

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | One spec for every open item, "v0.7.9 Readability", version 0.7.9, mockup `index33.html`, docs in `docs/art/v079-readability/`, rather than two specs (layout, flow). | Yes. |
| Q2 | Crowded Vault while paying (B-20): group the Vault by Cash Value, sorted and laid out sideways, and add an AUTO-PICK button that preselects the payment covering the debt with the least overpay, Vault first. | Draw it in a mockup first. Three options drawn: (A) Value Stacks, (B) one sorted row, (C) value chips. Picked **(A)** (round 2). |
| Q3 | Crowded hand and portrait (7.7, Codex finding 4): every card's Cash Value and name readable without hovering at any hand size; in portrait the hand uses the empty lower half. | Draw it in a mockup first. Landscape (A) two rows, (B) SPREAD button; portrait (A) two rows in a taller hand area, (C) scrolling strip. Picked **(A)** in both (round 2). |
| Q4 | Comm Pod readability (7.2): coloured chips "ORI 2/3" instead of the small cards, hover shows the cards, one card size in the drawer. | No. The owner asked why; the pods already show each group's "2/3" in its system colour (added in v0.7.8) and a Complete System as a filled pill, so the strategic information reads; the recommendation had been carried over from the report without checking the current build. Dropped. |
| Q5 | Reserved new-group Drop Zone at the right end of the Holo Floor with 7+ groups (B-19). | No. The whole Holo Floor already starts a new group; the playtest drop landed in the 380 px band right of the floor, which only looks empty, and only with 7+ groups. Dropped. |
| Q6 | Highlight Double Taxes in hand while a levy is chosen (rest of B-21). | Withdrawn before an answer: the game already does it (see above). |
| Q7 | Target choice (7.3): under each player "can pay up to X◆" or a dimmed "nothing to pay" (still selectable); a Tax Levy's Star Systems by amount, highest first. | Yes. |
| Q8 | Planet Swap target first (7.4). | Withdrawn before an answer: already the game's order. |
| Q9 | Tutorial Game (7.1): two more steps, a Spy Satellite steal and a Dual Planet; no Planet Swap, System Invasion or Rogue Planet; an "Every card: How to Play → Reference" link on Tutorial Complete. | Yes. |
| Q10 | "Since your turn" recap (A-03): a short panel at the start of the Human Player's turn, up to five lines and "+N more · LOG", closed by a click or the first play, following the Action Summary setting; the speed-up stops at the winning move. | Yes. |
| Q11 | A before → after line in the Action Summary ("Centaurus 2/3 → 3/3") and the AI's last move on its Comm Pod. | Yes. |
| Q12 | A last-move line on the winner screen ("Zael won with System Invasion on Vex's Cygnus"). | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q13 | Auto-Pick replaces the current selection; it never picks a Planet while the Vault alone covers the debt (an EditMode test pins it); a Table worth less than the debt picks everything. A click on a stack takes its top card, a click on a picked card puts it back, hovering a stack lifts it with "+N◆". Portrait keeps one row (at most six stacks). The `Clamp(…, 82, 80)` card step is fixed in the same ticket. | Yes. |
| Q14 | Two rows from 8 cards in landscape and from 6 in portrait; reading order back row then front row, dragging works across rows; portrait moves the Holo Floor and piles up for good and gives the hand about the bottom 40%, with a larger arc at 5 cards or fewer; the hand raised by the HAND button uses the same rows. Proposed: an odd extra card goes to the back row. | Yes, except **an odd extra card goes to the front row** (9 → 4 back + 5 front). |
| Q15 | Each player button shows "pays 5◆", "can pay only 3◆" (from Vault plus Planets) or a dimmed "nothing to pay"; Raise Shields in hand is hidden and not counted; amounts include Double Taxes; Star Systems by amount with ties in today's order. | Yes. |
| Q16 | New steps go before the finale: 10 a Dual Planet and its Star System choice, 11 a Spy Satellite steal from an incomplete group of Vex's, 12 completing the system ("STEP n OF 12"); Vex's script follows; the Reference link opens How to Play on the Reference tab. | Yes. |
| Q17 | The recap lists every opponent move since the Human Player's previous turn, including those against them, as short Move Log lines; it sits under the LOG pill, where the Action Summary sits, and opens after the Action Summary cards; not in the Spectator View; in hot-seat each Human Player gets their own after the Handoff Screen; the winning move plays at 1× while Space is held. | Yes. |
| Q18 | Before → after lines: a payment "Your Vault 7◆ → 2◆", a steal "Your Andromeda 3/3 → 2/3 · Vex's 1/3 → 2/3", a swap on one line, an invasion "Your Systems 2 → 1". Comm Pod tag "BOUNTY → NYRA" until that player's next turn starts, the latest move of several, in portrait too. | Yes. |
| Q19 | Winner line from the winning event: "You completed Andromeda"; "Zael won with System Invasion on Vex's Cygnus"; "Korr completed Draco with Nyra's payment"; none after Deck Exhaustion. | Yes. |
| Q20 | Glossary names: Auto-Pick, Value Stack, Turn Recap (titled "SINCE YOUR TURN" on screen), Last Move Tag. | Yes. |
| Q21 | `index33.html` also draws Q7, Q10, Q11 and Q12, and marks the picks of Q2 and Q3. | Yes. |
| Q22 | Ticket split between Claude and Codex, and the docs branch. | Later: the split is decided when the tickets are written. The docs go on `docs/575-v079-readability`. |

## Round 3

| # | Question | Decision |
|---|---|---|
| Q23 | Sections 4–7 of `index33.html` as drawn: target choice, Turn Recap, before → after line and Last Move Tag, winner line. | Yes. |
| Q24 | Moves without a target. Last Move Tag: "PLANET · ORION", "VAULT +3◆", "WARP JUMP", "TAX LEVY · DRACO". Turn Recap: "placed Orion", "put 3◆ in the Vault", "drew 2 cards", "Regional Tax Levy · Draco 3◆ each". Each Move Log event is one recap line; the payments of a move go on that move's line. | Yes. |

## Assumed without asking

- A Turn Timer that runs out during a payment makes the Auto-Pick payment instead of today's cheapest payment, so the game has one automatic payment rule (found while writing the spec; see Facts found). AI Players keep their own payment choice.
- Auto-Pick sits in the viewer's Ledger row next to UNDO, Raise Shields and PAY, does not pay by itself, and is disabled when there is nothing to pay.
- The Turn Recap, Last Move Tag and before → after line are built from the events the viewer may see (Event filtering), so a Warp Jump's drawn cards never show.
- The Turn Recap's first appearance in a game covers the moves since the game started when the viewer is not the Starting Player.
- The winner line names others in the third person ("Korr completed Andromeda") and the viewer as "You".
- The Last Move Tag sits on the Comm Pod's bottom edge, half inside, as drawn; the small Holo Floor under the pod moves down if it needs the room.
- Closing How to Play opened from Tutorial Complete returns to Tutorial Complete.

## Buckets

**This spec:** B-20, 7.7 with Codex finding 4, 7.3, 7.1, A-03 (recap and the winning move at 1×), 7.8, the before → after line, the AI's last move on its Comm Pod.

**Dropped:** 7.2 Comm Pod chips (Q4), B-19 reserved Drop Zone (Q5).

**Already done:** B-21, B-22, 7.4, the hand while paying.

**Still bucket C (from earlier logs):** AI strength measurements with the tournament tool; the first click not taken in the main menu (B-08); Quit relaunching once (B-02, note only).

## Facts found

- **Payment tray.** While paying, the Vault is the tray's first column, cascading downward with the name plate on top; landscape uses one row of columns, portrait a four-column grid (`ScreenRenderer.PaymentTable.cs`). The Vault's card count is used as the tallest column, so a crowded Vault shrinks every column, down to a 0.2 scale floor. The card step comes from `Clamp(…, PlateOnTopReveal = 82, FloorCardStep = 80)`, a minimum above the maximum (`ScreenRenderer.Floor.cs`). Vault cards are already sorted by Cash Value, highest first (`HotSeatSession`).
- **Cheapest payment.** `PaymentChoice.Cheapest()` (`LegalMoves.cs`) takes the smallest covering total first and keeps Planets only between equal totals, so with a 2◆ debt, a lone 5◆ in the Vault and a 2◆ Planet it gives the Planet. Only `TimeRanOut` (Turn Timer) uses it; the AI has its own choice in `Lookahead.cs`. Hence Auto-Pick needs its own Vault-first rule in GameCore.
- **Hand.** One arc, step `min(160, (width − 360) / (n − 1))`, cards 200 × 280; a hand card's name plate sits under the art, so a covered card shows only its left `step` px. Landscape width 1480: 124 px at 10 cards. Portrait width 688: 36 px at 10 cards. Portrait areas at 720 × 1280: Comm Pods 16–242, Holo Floor 412–708, piles 718–848, hand 958–1274 (`GameAreas.cs`).
- **Comm Pod.** Shows the avatar Dial, name, Difficulty tag, Vault, hand size, NEXT / MATCH POINT and a small Holo Floor of real cards at 0.22–0.28 with a "Planets/Size" label per column, in a filled pill in the system colour when complete (`ScreenRenderer.CommPods.cs`).
- **Drop Zone.** `DropZone.Table` is the whole Holo Floor; the "New group" ghost is visual only; the floor ends 380 px from the screen's right edge, and a drop outside every lit area returns the card to the hand.
- **Target choice.** Player buttons show the name only, in seat order; Star System buttons are in `StarSystems.All` order with the amount, "×M" for Double Taxes and "each" / "from one opponent".
- **Speed-up.** Held, not toggled; events play at 4× while held, and nothing slows the winning event; the winner screen shows after playback (`EventPlayer.cs`, `HotSeatSession.cs`).
- **Action Summary.** Only for actions against the viewer ("Vex charged you 5◆ (Bounty) · you paid 3◆ and 2◆.", steals, swaps, invasions, blocked by shields), one at a time for 5 s (`ActionSummaries.cs`, `SummaryQueue.cs`). Nothing recaps other moves; the acting Comm Pod only gets a stronger outline and a lift.
- **Tutorial Game.** Ten steps (`TutorialGame.cs`): place Draco, 2◆ to the Vault, END TURN, Regional Tax Levy on Draco, 3◆ to the Vault, END TURN, pay Vex's 2◆ without the Planet, END TURN keeping Raise Shields, Raise Shields, the second Draco. Tutorial Complete offers PLAY A REAL MATCH and MAIN MENU.
- **This checkout.** The facts come from `development` at 1cd859f (v0.7.8.7 plus the README).
