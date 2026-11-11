# v0.7.8.2 polish: grilling log

Spec: #497. Date: 2026-11-11/12. Source: the repo owner's notes after playing v0.7.8.1 (thirteen notes, ten screenshots). Mockup: `index27.html`.

## Round 1

| # | Question | Decision |
|---|---|---|
| Q1 | Crystal cards: the top-left value pill shows again (v0.7.8 Clarity decision 3 turned the owner's "remove" into "restyle as the pill", and #455 dropped the chip exception). Keep it only on Crystal cards that other cards cover? | No. Crystal cards carry no corner value anywhere, covered or not: the centre chip reads well enough when stacked, and hover shows the whole card. Every card that is not a Crystal keeps its pill. |
| Q2 | Drop the "0◆ · 0 cards" caption under VAULT, so only VAULT stays? | Yes. |
| Q3 | Repeated information on the game screen: remove the idle "x plays left, or end your turn" prompt (the prompt line shows only while a choice asks something); remove "owes x" under each Payment Ledger name (the right-hand amount shows the debt until paid, then the paid total; the viewer's "Selected x / owes y" stays); the Tax table heading only on Dual Planets; the payment "+N" no longer lands on the VAULT heading. Keep the HAND "7/7" number, the Comm Pod and drawer Vault values, the three Complete System marks and the Rogue Planet label. | Yes, as recommended. |
| Q4 | Holding Space speeds up only once (the key is read on its press frame, and each new AI step resets playback to Normal). While Space is held, skip the AI pause and play at Fast; letting go returns to Normal; the Normal → Fast → Skip press cycle goes. | Yes. |
| Q5 | Move the "Hold SPACE to speed up" hint into the hand's layer, under an enlarged card like the HAND strip. | Yes. |
| Q6 | Paying from the Vault column: the hovered back card jumps over the cards in front of it. Which fix? | Drawn as interactive alternatives first (round 2). |
| Q7 | The Comet rim (eight square panels, a pure white head): draw alternatives, same drawing on the Holo Floor and the Comm Pod miniatures? | Yes; picked in round 2. |
| Q8 | The column popover ("CASSIOPEIA TAX", empty teal bar, "Tax now"): its row text is cut (a Cut Gem line taller than its 24 px row), and everything in it is already on the cards. Remove it; clicking a column does nothing. | Yes. |
| Q9 | Comm Pod miniature after System Invasion: every Complete System frame takes the tallest column's height, and overlapping columns cover the previous frame's edge. One bug ticket; done when each frame wraps its own cards and no neighbour covers it, checked on a screenshot. | Yes. |
| Q10 | Main menu Online button, disabled, "coming soon" on click: draw concepts? | Yes; picked in round 2. |
| Q11 | Hand card second-stage enlarge: dwell 0.35 s → 0.6 s, and the card stays enlarged until the pointer leaves, through any redraw (today an AI step rebuilds the hand and the new hover state never learns the pointer is on it). | Yes. |
| Q12 | Auto-sort works whenever the hand is on screen, on an AI Player's turn and during playback too; dragging to change the Hand order likewise. | Yes. |
| Q13 | The teal target ring around Comm Pod avatars sits 6 px above the Dial (the pod body is shifted before the ring is added). Bug ticket: one even ring, centred on the Dial, outside its segments with a clear gap. | Yes. |
| Q14 | Planet Swap / System Invasion confirm opens every opponent's drawer (all picks made, but the pickable cards are still lit). At confirm only the picked Planet's owner's drawer stays open, the pick marked. | Yes. |
| Q15 | One "v0.7.8.2 polish" spec, one ticket per item, version 0.7.8.2, written after the mockup picks. | Yes. |

## Round 2

`index27.html` drew each open question as an interactive mockup: four ways to pay from the Vault column next to today's bug, four Comet rim styles next to today's (on the Holo Floor and a Comm Pod miniature, with a Reduce Motion switch), four Online buttons.

| # | Question | Decision |
|---|---|---|
| Q16 | Paying from the Vault column: A Accordion, B Side by side, C Grouped by value, D Highlight + preview? | **A · Accordion**: the cards in front of the hovered one slide down until it shows whole; nothing changes order. |
| Q17 | Comet rim: R1 Glow trail, R2 Twin sparks, R3 Breathe + sheen, R4 Orbit beads? | **R3 · Breathe + sheen**: nothing travels round; the frame in the Star System's colour glows softly and breathes, and every 4 s a sheen of light sweeps across the cards inside. On the Holo Floor and the Comm Pod miniatures. |
| Q18 | Online button: A top bar, B locked tab, C under LAUNCH, D side card? | **B · Locked tab**: an ONLINE tab beside NEW MISSION, greyed with a lock; a click shakes the lock and a note drops under the tab. |
| Q19 | The opponent's Vault row in a Comm Pod drawer loses its readable values with the pill gone. Hovering one of its cards lifts it slightly so it shows whole, without changing the row? | Yes. |

## Assumed without asking

- The Online note reads "Online play is coming soon." The tab cannot be selected; NEW MISSION stays the open tab.
- R3 keeps the rim's timing on the shared clock, so rebuilding a column (every AI step) does not restart its breath or sheen. Reduce Motion leaves the still frame, no breath, no sheen.
- The accordion is used wherever the payment layout stacks cards: the Vault column and the Planet columns under the Payment Ledger.
- Space is the keyboard's speed-up; touch has no hold equivalent in this version, as today.
- The version becomes 0.7.8.2.
