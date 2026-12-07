# v0.7.9.1 Polish: grilling log

Spec: #587. Mockup: `index34.html`. Date: 2026-12-07. Source: Claude's and Codex's v0.7.9 QA reports (Claude N-01 … N-18 and S-1 … S-7; Codex N-01 … N-07 and questions 1–5). The reports stay outside the repo.

## Reading the two reports together

| Point | Finding |
|---|---|
| "Portrait" in both reports | A computer always uses the landscape layout (`LayoutRule`): every narrow-window test in both reports (552×900, 549×900, 483×900, 469×900) saw the landscape layout shrunk, not the portrait layout. Codex's portrait findings (its N-01, N-02, N-03) are landscape findings; Claude's N-02 named the cause. Neither report saw the real portrait layout. |
| Action Summary after a steal or swap | Claude saw none three times; Codex saw a Planet Swap summary. The summary text exists for both; it is not offered on some path, probably after LET IT THROUGH in the Shield Chain window. A bug to diagnose. |
| Banked Action Card in a payment | Codex N-06 confirmed in code: only Money cards count as Cash in the Action Summary and Turn Recap payment text, so a banked Action Card reads as a card given, and "Vault empty" is inferred wrongly. |
| Warp Jump tag without the drawn cards | Correct: the drawn cards are hidden information. Not a finding. |
| Hot-seat game not resumed after relaunch | No save and resume exists. A feature request, bucket C. |

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | One polish spec from both reports, "v0.7.9.1 polish", version 0.7.9.1, docs in `docs/art/v0791-polish/`, mockup `index34.html`. | Yes. |
| Q2 | Desktop portrait: (a) computers and browsers go portrait when the window is at least 1.5 times as tall as wide, live on resize, mobile unchanged; (b) no desktop portrait, a minimum Windowed width; (c) as is. The 1.5 comes from the portrait layout's fixed bands, which need a 720-wide canvas at least about 1080 high. | **(a).** 552×900 and 483×900 go portrait; 900×1000 stays landscape. Windows between 1:1 and 1.5:1 keep the squeezed landscape layout. |
| Q3 | Turn Recap in landscape: closes on selecting or picking up a hand card; never covers the Vault dial (place drawn in the mockup); its × closes only the panel and keeps a selected card. | Yes. |
| Q4 | Turn Recap lines: moves against the viewer are always among the five (the five oldest of them if more), the rest oldest first, shown in the order they happened. | Yes. |
| Q5 | Wording: a Rogue Planet placed in a Star System reads "placed a Rogue Planet in Aquila" (unassigned: "placed a Rogue Planet, unassigned"); a Turn Timer payment adds "time ran out, Auto-Pick paid" to the Action Summary, Turn Recap and Move Log. | Yes. |
| Q6 | Auto-Pick protects Complete Systems: Vault first as today; then Planets outside Complete Systems, cheapest first; a Planet of a Complete System only when those fall short, even if that overpays. The Turn Timer follows; the AI does not change. Codex's alternative (keep the pick, mark the system) was weaker: a player who does not notice still loses the system. | Yes, pinned by an EditMode test. |
| Q7 | Landscape payment tray: the tray grows into the empty middle and the Planet row doubles; Value Stacks unchanged; accepted at 1920×1080, 130%, 10 Vault cards, 7 Planet Groups. | Yes. |
| Q8 | Unassigned Rogue Planet joining without being asked (Claude N-08). Claude proposed changing the rule; ADR-0004 made joining the player's choice on purpose in v0.4.2. | The rule stays. See the correction below. |
| Q9 | Once the hand splits into two rows in a turn, it stays in two rows until the turn ends; the next turn lays it out by size. | Yes. |
| Q10 | Bugs without design choice: Action Summary missing after a steal or swap; banked Action Card counted as given; Planet Swap Last Move Tag losing its target; Turn Recap reopening after Settings or a resize; two seats named "Vex"; Planet Swap confirmation cutting the target's Planet Group. | Yes, all six. |
| Q11 | Small polish: system-complete banner and animation clear of Comm Pods, Last Move Tags and MATCH POINT; zoomed card clear of the status line and PLAYS LEFT; back-row card's name above the Discard panel; a refused tutorial move shakes the coach and flashes its instruction; RAISE SHIELDS in the Shield Chain window dimmed when not in hand; Sky Traffic behind the Tax HUD; How to Play's Reference bullets kept in a narrow window. | Yes, all. |
| Q12 | Out of scope: the Warp Jump tag, hot-seat resume (bucket C); scenarios neither report reached go to the next QA brief. | Yes. |

## Round 2

| # | Question | Decision |
|---|---|---|
| Q13 | Portrait hand of 5 cards or fewer: (a) keep the arc, never cover a name plate or Cash Value badge, shrink cards as needed; (b) two rows from 5 cards; (c) as is. | **(a).** |
| Q14 | Coach in portrait during a choice (target choice, Payment Ledger, Star System choice): a one-line strip over the Comm Pods with "STEP n OF 12" and the instruction, back in place when the choice closes; landscape unchanged. | Yes. |
| Q15 | Portrait payment tray: cards never below a minimum readable scale; the Planet section scrolls when it does not fit; the Value Stacks row never scrolls; accepted at 720×1280 and 552×900. | Yes. |
| Q16 | Portrait hints ("Over the Hand limit", "Hold SPACE to speed up", Auto-sort) in the strip above the hand, never over a card; checked in portrait, closed if already clean. | Yes. |
| Q17 | Portrait hand height share unchanged; acceptance is readability, not a percentage. | Yes. |
| Q18 | Verification: a layout-rule EditMode test (both sides of 1.5) and a 552×900 desktop capture in the screenshot tool. | Yes. |
| Q19 | `index34.html` draws Q3, Q7, Q13, Q14 and Q15. | Yes. |
| Q20 | Ticket split decided when the tickets are written; docs on `docs/587-v0791-polish`. | Yes. |

## Correction after the grilling

The code checks during the grilling ran on a local `development` 54 commits behind `origin/development` (v0.7.9 not merged). Rechecked on `origin/development`:

- **Q8.** Playing a Planet from the hand already offers the Unassigned Rogue Planet: the menu lists "Place in Draco on an Unassigned Rogue Planet", and an Unassigned Rogue Planet is its own Drop Zone, while a drop on the Holo Floor places the Planet without it. Claude most likely dropped the Dual Planet on the Rogue Planet, and the Star System choice that opened ("Andromeda / Draco") did not say the Rogue Planet would join. Decision (owner, 2026-12-07): the rule and the game are right; that choice says "Place on the Unassigned Rogue Planet in: …". The ticket first confirms this was the path.
- Every other fact used in the decisions holds on `origin/development`.

## Mockup

- **Turn Recap (Q3).** The Vault starts 16 px under the LOG pill and the panel is 440 wide, so no panel hanging under the pill can miss the Vault. In landscape the panel opens left of the LOG pill and Vault column, its top level with the pill; it may cover the right end of the Holo Floor, and the first hand card selected closes it.
- **Portrait hand (Q13).** A name plate spans the card's full width, so "never cover a name plate" means no sideways overlap: five cards shrink to about two-thirds, four to about four-fifths.

## Assumed without asking

- Browsers follow the same 1.5 rule as computers, replacing their "taller than wide" rule.
- The "time ran out, Auto-Pick paid" note appears only on a Human Player's payment; AI Players pay by their own choice.
- The Action Summary card moves with the Turn Recap in landscape, so game news keeps one place.
- The coach covering the HAND counter at landscape step 8 (Claude) is fixed under #585's "the coach never covers a button"; nothing else changes in landscape.
- No ADR: the desktop portrait rule is an easily reversed layout choice, and Q8 applies ADR-0004 as written.

## Glossary changes

- **Auto-Pick**: takes a Planet of a Complete System only when the Planets outside Complete Systems fall short, even if that overpays.
- **Turn Recap**: the moves against the viewer are always among the five lines; closes also when the viewer picks up or selects a hand card.
- **Hand order**: once in two rows, the hand stays in two rows until that turn ends.

## Next QA brief

Neither report reached these: the winner screen after Deck Exhaustion; the Universal Tax Levy player preview with Double Tax; Auto-Pick disabled with nothing to pay; holding Space through a winning move; the real portrait layout on a phone.
