# v0.7.7.3 polish grilling (2026-11-01)

Source: owner's notes `notes/v0.7.7.3 polish.md` after playing v0.7.7.3 (the "Today" options use one of them, `assets/v0773/shot-154109.jpg`). One spec "v0.7.7.3 polish" (#407), one ticket per item (#408 to #426); the version goes to 0.7.7.4.

| # | Item | Decision | Status |
|---|---|---|---|
| 1 | End Turn with more than 7 cards and plays left | GameCore rule (ADR 0007, `docs/rules.md` updated): End Turn is not a legal move while the player has plays left and more than seven cards in hand; they play on until the hand is down to seven or the plays are spent, then discard any excess as before. Applies to AI Players too. The Turn Timer still ends the turn and discards. Pressing END TURN in that state shows a warning in the turn status line ("Play 2 more cards first: 9 of 7 in hand") and the button shakes; it does not look disabled. | decided |
| 2 | Hand dims on other players' turns | No dimming; the hand looks the same on every turn. Interaction rules are unchanged (usable special cards still glow). | decided |
| 3 | Font size | Card texts +20 %, all other in-game text +10 % (menus included). Checked for overflow with the screenshot tool, landscape and portrait. | decided |
| 4 | Comm Pod miniature dashed frame | Removed on every opponent's miniature, with the missing-Planet ghosts; the "1/3 · 1◆" label stays. The viewer's own Holo Floor keeps its dashed frames and outlines. | decided |
| 5 | Vault icon art | Art book prompt for the A vault door (dial ring, bolts), replacing 9.1 Vault crystal; centre left empty, the total stays live text. `needs-art`, integration is a separate ticket. | decided |
| 6 | END TURN button | 4 alternative mockups (normal, hover, refused/shake). Art book 9.2 may change with the pick. | round 2 |
| 7 | Payment Ledger look | 4 alternatives for the whole Ledger, not only its corners. | round 2 |
| 8 | Ledger covers the viewer's own Planets | 4 placement concepts, landscape and portrait: A top strip, B side panel, C Floor re-laid under the Ledger, D Planets as large pickable cards inside a compact Ledger. | round 2 |
| 9 | Spy Satellite animation satellite | Reuse the background satellite image (art book 8.7). | decided |
| 10 | Exploding ship | No gravity fall: white flash, expanding shockwave ring, sparks scattering and fading, ship gone in ~0.3 s, ~0.8 s in all. Reduce Motion: flash and fade only. | decided |
| 11 | Taxed Planet Group highlight | The opaque teal block over the taxed Planet Group goes everywhere (own Holo Floor and Comm Pod miniatures); nothing replaces it. | decided |
| 12 | "each" on a single payer | The Ledger title says "each" only when more than one player pays (so not on a Universal Tax Levy, nor a Regional Tax Levy in a 2-player game). | decided |
| 13 | Crew size row | Option A Stepper from `index22.html`, but a cleaner version; drawn inside the main menu alternatives. | round 2 |
| 14 | Main menu | At least 5 full-screen alternatives (background and panel); emblem and wordmark stay. | round 2 |
| 15 | Process | One spec issue, one ticket per item, version 0.7.7.4, log and mockups to `development` in a separate docs PR; who builds what is decided per ticket. | decided |

## Round 2 decisions
- END TURN: A Thruster key (slanted key, three play pips above it, fills teal with a light sweep once the plays are spent, flashes amber and shakes when refused).
- Payment Ledger look: A Glass slate (frosted dark glass, hairline border fading from teal to the Star System colour, no corner brackets).
- Ledger placement: C, the Floor laid out again under a compact Ledger with large value badges; a cleaner drawing in round 3.
- Main menu: A Horizon Arena, but with a much richer, "very cool" background; redrawn in round 3.
- Crew size stepper: drawn close up in round 3 before it is confirmed.

## Round 3 decisions
- Ledger placement C as drawn in tab 5: compact Glass slate Ledger at the top; the viewer's Holo Floor cards themselves move into one row under it (Vault first, then each Planet Group as a cascade, Unassigned Rogue Planets last, greyed with "CAN'T PAY"), each with a large value badge; a picked card lifts and turns teal; the hand sinks below the screen edge. Portrait: a 4-column grid. When the payment ends the cards return to their places.
- Main menu A as drawn in tab 6. Two pieces of work: art book prompts for each layer (`needs-art`: nebula background, banded gas giant with ring, moon, far station, horizon planet with city lights and aurora, foreground asteroids), replacing the old three main menu layers in `visual-prompt-book.md` §10; and a Claude ticket that composes the scene with parallax and slow drift, reusing the game screen's Sky Traffic for fleets, lasers and the in-place blast, on placeholders until the art lands.
- Crew size stepper as drawn in tab 7: round ‹ › arrows (‹ off at 2, › off at 5), big numeral over PLAYERS, five seats (filled ones in the player's colour with their initial, the viewer's seat first and marked YOU, empty ones "+"); tapping a seat sets the crew size to it (never below 2); crew cards slide in and out; on a phone the arrows are 60 px and the seats sit under the numeral.
- Art book 9.2 Warp ring is removed; END TURN is drawn in Unity UI, no painted image.

## Round 4 decisions
- During a payment the Vault Shelf does not open; the Vault cards are the first column of the laid-out Table. The Vault Shelf stays only for opening the Vault to look at it. GLOSSARY: Payment Ledger and Vault Shelf updated.
- The Table layout must animate in, never pop: the Ledger glides down from the top, the hand sinks, and each card flies from its Holo Floor spot (Vault cards out of the Vault icon) to its place in the row with a short stagger, settling with a slight overshoot; the glass tray fades in behind them; the reverse plays when the payment ends. Reduce Motion: a quick crossfade.
- GLOSSARY: new term **Hand limit** (seven cards; no ending the turn over it with plays left; ADR 0007).

Mockups: `index23.html` (tabs 1-4 round 2, tabs 5-7 round 3, tab 8 the payment Table animation from round 4).
