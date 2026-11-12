# v0.7.8.3 polish: grilling log

Spec: #517. Date: 2026-11-12. Source: the repo owner's notes after playing v0.7.8.2 (nine notes, nine screenshots). Mockup: `index28.html`.

The owner's "kira" (rent) is the glossary's **Tax**.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | Main menu ONLINE tab: no gap, its left edge along NEW MISSION's slant, as the owner drew it; lock and "coming soon" note stay. | Yes, but the two must still read as two buttons. Drawn in round 2. |
| Q2 | Complete System rim does not breathe: the game's glow is a soft blob 1.8 times the column, behind the cards, so what shows is a faint, still border. Draw the breathing glow as a blurred band hugging the frame (as the R3 mockup did), on the Holo Floor and the Comm Pod miniatures; done when two screenshots show the breath clearly. | Yes. |
| Q3 | Match Point: remove the red "Match Point pulse" glow (it renders as a small red smudge in the middle of the Comm Pod); keep the red border and the blinking MATCH POINT tag. | Yes. |
| Q4 | Payment Accordion: the cards in front drop by 75 % of a card's height (today about 1.1, because the drop is computed from the enlarged hover card); one easing curve (0.22 s, fast start, soft landing) that continues from wherever the card is, instead of a one-way ease applied both ways; hover must not flicker when a card slides under the pointer. The shared `CardReveal` timing changes for the Vault row lift too. | Yes (the owner tried the mockup). |
| Q5 | Value pill covers the name in the payment layout (a side effect of v0.7.8.1 Q3, which put the pill in the very top-left corner there). Keep the pill in the corner and start the name after it? | Drawn first (round 2). |
| Q6 | Crystal cards' inner frame line is drawn in stairs on tilted cards (#487 fixed only the outer edge). One bug ticket: no stairs on any thin line inside a card face at 1080p, at fan angles, dragged and enlarged; checked on Crystal cards. | Yes. |
| Q7 | Live Tax on the viewer's Holo Floor: T1 heading, T2 chip under the stack, T3 ladder, T4 lit row, T5 coin? Holo Floor only; Comm Pod miniatures and drawers keep what they show. | **T2 · Chip under the stack**: a gold "TAX 2◆" chip under the column, solid gold when the System is Complete. |
| Q8 | Tax on the "Choose a Star System" buttons: S1 inline, S2 corner tag, S3 two lines, S4 chip + highest? | **S3 · Two lines**: the name on top, the amount under it in smaller gold with who pays ("each" for Regional, "from one opponent" for Universal). |
| Q9 | Which number: the Tax the Star System demands now (Add-ons included), not what an opponent can actually pay (they choose the cards and get no change)? | Yes. |
| Q10 | The opponent drawer's Vault row (a Crystal drawn as an empty dark tile with a white frame): V1 chips, V2 mini cards, V3 value tags? | **V2 · Mini cards**: small upright Crystal cards fanned like the Comm Pod miniatures; hovering one lifts it. |
| Q11 | Main menu: the button is the seat's AI/HUMAN toggle; a Human Player has no Difficulty, so hiding it is by design. Fix only the jump: the toggle stays where it was. | Yes. |
| Q12 | One "v0.7.8.3 polish" spec, one ticket per item, version 0.7.8.3, docs in `docs/art/v0783-polish/`, written after the mockup picks. | Yes. |

## Round 2

`index28.html` sections 6 and 7 drew the two open questions.

| # | Question | Decision |
|---|---|---|
| Q13 | Joined tabs that still read as two buttons: O1 dark seam, O2 bright edge, O3 lower tab? | **O1 · Dark seam**: the tabs touch with no gap in the outline, and a 4 px seam of the background runs down the shared slant. |
| Q14 | Value pill and name in the payment layout: P1 name after the pill, P2 pill under the band, P3 pill at the band's right end? | **P2 · Pill under the band**, as on the Holo Floor; this reverses v0.7.8.1 Q3. A covered card shows only its band again; the Accordion shows its value on hover. |
| Q15 | T2 chip: at the bottom of the column (under the last empty slot, or the last card of a Complete System); solid gold when Complete; the amount includes Add-ons and replaces the heading's Add-on Tax pill; hidden in the payment layout; none on the Unassigned Rogue Planets column; the Holo Floor layout reserves its row (columns shrink if needed) so it never covers the "Hold SPACE" hint or the hand; the same in portrait. | Yes. |
| Q16 | S3 wording: second line "7◆ each" (Regional) or "7◆ from one opponent" (Universal), the amount in gold, the words dimmer; CANCEL stays one line. | Yes. |
| Q17 | V2: Crystals in a drawer's Vault row as small upright cards at the Comm Pod miniature size, in their colour with the centre chip, highest first, overlapping; hover lifts one (the v0.7.8.2 lift); the row scrolls sideways when they do not fit; the drawer ends right under the row. | Yes. |

## Assumed without asking

- The ONLINE tab keeps its v0.7.8.2 behaviour: it cannot be selected, a click shakes the lock and drops the "Online play is coming soon." note.
- The Accordion's 75 % drop and new easing hold with Reduce Motion as today (the cards still move, evenly).
- The version becomes 0.7.8.3.

## Facts found

- Double Tax is offered at the confirm step, after the Star System is chosen, so the amounts on the choice buttons are never doubled.
- v0.7.8.1 Q2 removed the gold Tax label from the Holo Floor headings, keeping it only on a Complete System with an Add-on; Comm Pod drawers still show it ("3/3 · 7◆"), Comm Pod miniatures show only "held / size".
