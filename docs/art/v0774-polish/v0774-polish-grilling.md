# v0.7.7.4 polish grilling (2026-11-03)

Source: owner's notes `notes/v0.7.7.4 polish.md` after playing v0.7.7.4 (screenshots in `assets/v0774/`), plus the AI-turn stutter diagnosis in `ai-turn-stutter-fix-note.md`. Spec #433, tickets #434 to #448; the version goes to 0.7.7.5.

| # | Item | Decision | Status |
|---|---|---|---|
| 1 | Comm Pod Complete System glow too strong | Today: 0.2 colour fill plus a uGUI Outline (four stacked copies at 0.55), which reads as a solid teal block. Six alternatives in `index24.html` tab 1. | round 2 |
| 2 | Holo Floor drop light too strong | Today: fill 0.12/0.32 plus a full-alpha Outline, about 50 % teal (85 % under the cursor). Six alternatives in tab 2. | round 2 |
| 3 | Payment Ledger padding and glass | Padding about 1.5× (row inset 12 → 18, row gap 8 → 12, header to rows +6). The glass is drawn (translucency, inner gradient, bright top edge, sheen, grain), not a real backdrop blur. Three strengths in tab 4. | round 2 (strength) |
| 4 | Card title too big, art too small | Title sizes and art heights to compare in tab 5; body text and tax rows keep today's size. | round 2 |
| 5 | Dashed missing-Planet outlines over the cards | The outlines draw only below the cards, where the missing Planets go; never over or behind a card. | decided |
| 6 | Overlapping text on the dual Planet card | No text overlaps on any card; a test checks all 106 cards for overflow. How the dual rows fit is in tab 5 (no per-card autosize: owner asked whether every card would get its own size). | round 2 |
| 7 | Holo Floor touches the HAND strip | The Floor's lowest point (a 4-Planet column's last outline included) stays at least ~16 px above the HAND strip; the Floor moves up, and tall columns shrink a little if needed. | decided |
| 8 | Game over overlaps | System columns shrink to fit between the heading and the table; the buttons go below the table and cover nothing. Checked landscape and portrait with the screenshot tool. | decided |
| 9 | Move Log | The pill shows no entry and no counter: a "LOG" pill with its icon. A click opens a window over the game with today's scrolling list; Esc or a click outside closes it. GLOSSARY updated. | decided |
| 10 | Rename the discard pile | Played actions and Tax Levies go there too, so "discard" is wrong. Void / Black Hole / Scrap Heap / Spent Pile rejected; owner wants something like "move deck". | round 2 |
| 11 | AI pays the viewer with a Planet | Bug: the Floor is drawn from the post-payment state, so the received card's column, label and dashed outlines show while the Ledger is open. Received cards appear only after the Ledger closes, each flying from the payer's Ledger row to its place on the viewer's Holo Floor with a short stagger. Reduce Motion: they fade in. | decided |
| 12 | Comm Pod miniatures too small | Height caps them today (each covered card shows 82 px). Sizes to compare in tab 6, with covered cards showing only their band; columns overlap sideways instead of shrinking. | round 2 |
| 13 | Main menu tagline touches NEW MISSION | The tagline box ends at y ≈ 288, the tab starts at 290. Gap of at least ~16 px; how it moves is open. | round 2 |
| 14 | AI-turn stutter | Three tickets in order: (1) a development-build measurement that logs frame spikes and their parts (Render, Instantiate, GC, AI decision) to `Player.log`, so before/after is checked without the Profiler; (2) AI JIT warm-up and own Canvases for moving layers; (3) `ScreenRenderer` reuses card views by `CardInstanceId` instead of destroying and recreating them, with PlayMode regression tests. 2 and 3 depend on 1. Background-thread AI and IL2CPP are out of scope. | decided |
| 15 | Hand not centred | The hand area runs x 24-1700, so the hand and the HAND strip sit 98 px left of the screen centre. Both centre on the screen; a crowded hand narrows its fan instead of shifting. | decided |
| 16 | Double Tax glows on its own | Not a rules bug (Double Tax cannot be played alone), but the hand marks it usable whenever a Tax Levy play could include it. It no longer glows on its own; it glows only once a Tax Levy is chosen and Double Tax is offered. | decided |
| 17 | Horizon planet looks low quality | `planet-rim.png` is 4096×1024 but imported at max 2048. Standalone max size 4096 and High Quality compression, Android stays 2048; check with a screenshot, and only if still weak open a `needs-art` ticket. | decided |
| 18 | Process | Same as before: one spec issue, one ticket per item, version 0.7.7.5, log and mockups to `development` in a docs PR; who builds what decided per ticket. | decided |

## Round 2 decisions
- Comm Pod Complete glow: E Comet rim (thin frame in the Star System colour, one bright arc travels around the stack every 4 s); Reduce Motion: A Hairline, still.
- Holo Floor drop light: C Landing ghost (the floor never lights up; only the new-group spot and the next empty slot of each group the card fits light up and breathe), drawn nicer in round 3.
- Ledger row: A Two tiers, without the empty card slots; round 3 decides what shows the picked cards.
- Ledger glass: Medium (about 65-75 % opacity, diagonal sheen, lit top 40 %, brighter rim), padding 1.5×.
- Cards: title 13.5 (from 18), art 132 (+10 %, as far as the body text allows); dual Planet rows B, one smaller size shared by every dual card, the largest that fits the widest dual card. Body text and single-system tax rows stay as they are.
- Comm Pod miniatures: +40 % (scale 0.28), covered cards show 34 px; columns overlap sideways when they do not fit.
- Discard pile becomes the **Played Pile** ("PLAYED PILE" / "PLAYED" label), in the screen, GLOSSARY, How to Play and code; the verb "discard" stays. GLOSSARY: new term Played Pile, the old "discard pile" mentions replaced.
- Main menu: emblem, wordmark and tagline move up ~20 px together, gaps unchanged; the panel stays.

## Round 3 decisions
- Landing ghost: C1 Hologram card (thin solid frame in the colour of what it lands on, light rising from the bottom, fine scan lines, a "+", a soft glow under it; "NEW GROUP" under the new-group spot). A group's slot shows only below its last card.
- Ledger row: picked cards appear in the viewer's row as small cards, each with a × that takes it back; no empty slots before anything is picked. The UNDO button stays as well (greyed while nothing is picked).
- Played Pile label: "PLAYED" under the pile, "PLAYED PILE · N · TOP CARD LAST" on the viewer panel; the hand-limit "DISCARD" verb stays.

Mockups: `index24.html` (tabs 1-6 round 2, tabs 7-8 round 3).
