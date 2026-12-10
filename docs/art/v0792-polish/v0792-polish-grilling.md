# v0.7.9.2 Polish: grilling log

Spec: not opened yet. Mockup: `index35.html`. Date: 2026-12-10. Sources:
- The owner's v0.7.9.1 notes: seven marked screenshots, plus two requests for alternative mockups (the Shields Window and the payment screen).
- Claude's v0.7.9.1 QA report: N-01 … N-19 and its grilling questions 1–9.

Neither the notes nor the report is kept in the repo.

## Reading the owner's notes

| Note | Read as |
|---|---|
| Main menu, marked labels need room above and below | New Mission: "CREW SIZE" runs into the large crew number, and "CREW" touches the crew cards. |
| Box borders are "pixel pixel" | The slanted Turn Clock buttons have jagged, aliased edges. The other slanted shapes on the menu are drawn the same way. |
| These gaps should not be there | In Settings, the Music and Sound volume fills start a few pixels right of the track's left end. |
| Did not understand why these texts are there | The Last Move Tags under the Comm Pods ("PLANET · PEGASUS", "TAX LEVY · CENTAURUS"). |
| Looks bad where marked | A long Star System name on the Holo Floor ("CENTAURUS 1/3") shrinks to fit its column, and its TAX pill shrinks with it. |
| This tab is too small, earlier versions were not | The paying viewer's Payment Ledger. A #587 review fix made it compact so the payment tray could grow, and it scales down to 0.89. |
| The text on top is mixed up | The Value Stacks labels run together in one line ("5◆ x14◆ x23◆ x2"), not over their own stacks. This is QA N-11. |

## Facts checked in code (`origin/development`)

- **Shields Window time.** The eight seconds are a deliberate glossary rule, so the question never tells anyone what is in their hand.
  - The session already stops the time while a Handoff Screen waits. QA still saw about 4 seconds left right after a Handoff, so the time must start before the window is shown.
  - Space answering the window is most likely the UI submit action on the focused LET IT THROUGH button. Both are for the ticket to diagnose.
- **Payment order.** GameCore asks one payer at a time: a `PaymentDecision` has a single payer.
- **CRYSTALS column on the winner screen.** It shows the Game Summary's "Crystals collected" from Tax Levies, Bounty and Galactic Gala, not the Vault.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | One polish spec from the owner's notes and Claude's QA report: "v0.7.9.2 polish", version 0.7.9.2, docs in `docs/art/v0792-polish/`, mockup `index35.html`. | Yes. |
| Q2 | Shields Window look: (A) on the table, (B) preview card before → after, (C) face-off band. Claude recommended B because portrait's own Holo Floor was tiny. | **A.** It works in portrait thanks to Q8's own Holo Floor band (mockup section 5). |
| Q3 | Payment screen: (A) bill on the side, (B) payment dock, (C) full-screen payment sheet. Claude recommended B. | **C.** The owner chose it because it adapts most easily to mobile. Claude agreed: header, Vault row, scrolling Planet grid and fixed footer stack without a second layout rule. Paying is a form, so hiding the table is fine at that moment. This folds in owner notes 6 and 7, N-06 and N-11. |
| Q4 | Shields Window time (N-01): (a) with the Turn Timer off it waits for an answer, with it on half the Turn Timer; (b) 8 s, bugs only; (c) a fixed 15 s. In every case Space never answers it, and the time never runs during a Handoff Screen or before the window is shown. | **(a).** Nobody times out, so the hand stays hidden. The cost is one click per steal in AI games for a player without Raise Shields. |
| Q5 | Last Move Tag: (a) verb first; (b) remove; (c) fades. | **(a), as a short message.** It slides up from under the Comm Pod and disappears after a short time (Q23). |
| Q6 | Planet Group labels at one size. | Replaced: the owner dropped the Star System name from the header and asked for concepts (Q24). |
| Q7 | Owner's small notes: New Mission labels get room at every Text Size; slanted menu shapes (Turn Clock, NEW MISSION/ONLINE tabs, LAUNCH) get anti-aliased edges; slider fills start at the track's left end. | Yes. |
| Q8 | Portrait own Holo Floor (N-02): its own band, cards never below a minimum readable size, larger than the Comm Pod cards. | Yes. |
| Q9 | Portrait coach (N-03): the strip at every step, so step 12's drop target stays clear. | Yes. |
| Q10 | Tutorial refusals (N-05): every refused input shakes and flashes the coach: click, drop, END TURN, a dimmed card. | Yes. |
| Q11 | Hot-seat after LET IT THROUGH (N-04): the victim gets the Action Summary, closed by a tap, before the Handoff Screen. | Yes. |
| Q12 | Landscape Recap/Summary over the Holo Floor (N-07): the Action Summary closes when a payment or a choice opens, and the landscape Holo Floor keeps its groups out from under the Recap/Summary column. | Yes. |
| Q13 | Human MATCH POINT (N-15): the red chip beside "SYSTEMS 2/3", with "1 PLANET TO WIN" under it, clear of it. | Yes. |
| Q14 | Squeezed landscape, 900×1000 (N-13): the portrait threshold stays 1.5; there the hand goes to two rows from 6 cards. | Yes. |
| Q15 | Winner screen (N-17, N-18): SYSTEMS and VAULT columns; on a tie broken by the Vault, "Tied on 2 Complete Systems; Vex had the larger Vault"; the CRYSTALS column is named for what it counts. | Yes. The check above found it counts Crystals collected. |
| Q16 | Bugs and polish without a design choice. N-08: 552×900 hand cards at least as large as at 483×900. N-09: the Move Log opens on top and closes the Turn Recap. N-10 and N-17: no title runs into its subtitle at 130%. N-12: the portrait winner title is not cut. N-14: low-value lines ("drew 2 cards") only fill the Recap's leftover slots, and a shielded move's line says so. N-16: the opponent Table panel fits or scrolls all groups. N-19: "6◆ (doubled)", not "6◆ ×2". One-offs: Galactic Gala's menu and confirmation use the same words; the Turn Recap says when the Played Pile was reshuffled; "Vault empty, you paid …" is reworded and names Double Tax; the Shields Window never overlaps the Ledger in hot-seat. | Yes, all. N-06 goes into the Payment Sheet. |
| Q17 | Out of scope: AI turn speed at Normal; Sky Traffic behind the Tax HUD and the Recap × keeping a selection go to the next QA brief. | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q18 | Every later link of a Shield Chain keeps the on-the-table view; only the decision bar's words change ("Vex raised shields against your Planet Swap. Raise yours to restore it, or let it go."). | Yes. |
| Q19 | The Payment Sheet opens only on the viewer's turn to pay. | **No.** It opens at once; the viewer need not wait for the others (Q26). |
| Q20 | A picked card glows and is checked where it lies; the footer shows "8 / 8◆" and any overpay; no separate row of picked cards. | Yes. |
| Q21 | The footer has Raise Shields (dimmed with "Not in hand") and HAND, which raises the hand over the sheet. | Yes. |
| Q22 | The other payers are one line in the sheet's header. | Yes, as a small info line. |
| Q23 | Last Move Tag: slides up from under the Comm Pod when the move resolves, about 4 seconds, then fades. The same player's next move replaces it. Reduce Motion fades only. No "LAST MOVE" caption. The term keeps its name; the Turn Recap and Move Log keep the record. | Yes. |
| Q24 | Group header without the Star System name: (A) count chip, (B) pips, (C) base plate, (D) corner badge. Claude recommended A. | **B**, the pips and the TAX pill centred together over the column. |
| Q25 | The first version of the question was unclear. | Asked again as Q25 in Round 3. |

## Round 3

| # | Question | Decision |
|---|---|---|
| Q26 | The Payment Sheet opens as soon as the charge is played against the viewer. If others pay first, Pay locks the payment in ("Ready · waiting for Nyra"), it is made when the viewer's turn comes, and Undo unlocks it. GameCore's order stays; the Interaction layer holds the choice. This is safe because the other payments never change the viewer's Table. Hot-seat with several Human payers stays sequential behind Handoff Screens. The Turn Timer's payment time runs from when the sheet opens until Pay. | Yes. |
| Q25 | The pips header is used on the Holo Floor, the Payment Sheet and an opponent's Table panel. The Comm Pod's small floor keeps "1/3". | Yes. |
| Q27 | Names: "Payment Sheet" for the new screen; the Payment Ledger stays the panel for watching payments; "Shields Window" keeps its name with a new definition. | Yes. |
| Q28 | Process: docs on a branch, a spec issue, the docs PR merged, the ticket split when the tickets are written. | **Docs only for now.** The spec issue, PR and tickets come later. |

## Mockup

`index35.html`. The chosen cells have a teal border; the others stay for the record.

- **Shields Window, A.** The decision bar sits above the hand, so the Raise Shields card is next to it. The mockup draws a Planet Swap; a Spy Satellite draws only the red half, and a System Invasion marks the whole Planet Group. In portrait the target glows in Q8's own Holo Floor band.
- **Payment Sheet, C.** In landscape: the Vault as a column of Value Stacks on the left, the Planet Groups in a grid on the right, the footer across the bottom. In portrait: header, Vault row, scrolling Planet grid, fixed footer. Both use the pips header (Q24, Q25).
- **Group headers, B.** Drawn with Lyra 1/2, Centaurus 1/3 and a Complete Cygnus 3/3.
- **Not redrawn.** The Holo Floor in sections 1 and 3 still shows today's named labels; the pips header replaces them everywhere a group is shown full size.

## Assumed without asking

- The Payment Sheet's Value Stacks keep today's rules (at most six, highest value first).
- The Payment Ledger keeps its full size while the viewer watches others pay; the compact landscape Ledger of #587 goes away with the tray it made room for.
- A Galactic Gala or Tax Levy with nothing to pay never opens a sheet: the "NOTHING TO PAY" stamp stays as it is.
- The Tutorial Game's pay and raise-shields steps use the Payment Sheet and the new Shields Window; the coach's steps keep their meaning.
- The decision bar's buttons answer only to a click, a tap or a deliberate focus-and-confirm; Space keeps only its speed-up meaning (Q4).
- No ADR. The Payment Sheet and the new Shields Window are big but easy to reverse presentation choices, and GameCore's payment order does not change.

## Glossary changes

- **Shields Window**: the move is shown on the table with a decision bar above the hand; with the Turn Timer off it waits, otherwise half the Turn Timer; later links of the Shield Chain keep the view.
- **Payment Sheet** (new): the full-screen sheet a viewer pays on, opened as soon as the charge is played, with a pay lock while others pay first.
- **Payment Ledger**: the panel for watching the payments; the viewer pays on the Payment Sheet.
- **Group Header** (new): pips and the TAX pill, no Star System name; the Comm Pod's small floor keeps "1/3".
- **Holo Floor**: Planet Groups sit under their Group Header.
- **Last Move Tag**: a short verb-first message that slides up and fades after about four seconds.
- **Comm Pod**: shows the Last Move Tag for a few seconds after each move.
- **Turn Timer**: payment time runs from when the Payment Sheet opens; a Shields Window gets half the time.
- **Auto-Pick**, **Value Stack**, **Vault Shelf**, **Drop Zone**: now refer to the Payment Sheet.
- **Game Summary**: adds the Complete Systems and the Vault at the end, and the tie-break line.
- **Action Summary**: also closes when a payment or a choice opens.

## Next QA brief

Not reached in v0.7.9.1:
- Sky Traffic behind the Tax HUD.
- The Turn Recap × keeping a selected card.
- The system-complete banner in landscape.
- A Planet joining an Unassigned Rogue Planet by drag and drop.
- Planet Swap's tag on a narrow Comm Pod.

New in v0.7.9.2 to check:
- A Payment Sheet locked in while AI payers ahead pay.
- A Shields Window with the Turn Timer off in an AI game, held Space included.
- The pips header on an opponent's Table with 6+ groups.
