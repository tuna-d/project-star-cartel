# v0.7.7.2 polish grilling (2026-10-28)

Source: owner's notes `notes/v0.7.7.1 polish.md` after playing v0.7.7.1. One spec "v0.7.7.2 polish", one ticket per item.

| # | Item | Decision | Owner |
|---|---|---|---|
| 1 | Background art crops (horizon planet, cloud, top-right planet, moon, satellite) | Horizon planet centred, symmetric curve, bleeds past both edges on every aspect (portrait too). The cloud (`floor-nebula`) is removed; the Holo Floor colour tide stays. Top-right planet, moon and satellite show whole, with transparent edges, no box (the satellite only looked broken because the planet's opaque box covered it). If the satellite still looks bad after that, Codex regenerates it. | Claude |
| 2 | Viewer's hand size not shown | Concept mockup first (round 2). | open |
| 3 | Ship flames | One flame per nozzle, nozzle positions per ship type (some ships have 3 nozzles). White core + coloured halo: Cartel teal, Pirates magenta, neutral cold white-blue; slight flicker; longer when the ship speeds up. | open |
| 4 | Dragged card flies to the top-right on a Vault drop | Bug: a drag-drop on the Vault flies into the Vault crystal like a click does. Also: the Vault Shelf opens under the crystal, not at the top-right. | open |
| 5 | Card shrinks too much over a Drop Zone | Leaning B (90 % of hand size + soft glow); concept mockup first (round 2). | open |
| 6 | Comm Pod miniature column dashed frame loses its bottom edge | Frame closed on all four sides; the "1/3 · 2◆" label sits outside, under it, ~6 px gap. | open |
| 7 | Double Tax cannot be added | Regression: owner picked a Tax Levy, picked the Star System, the confirm step offered no Double Tax, only Confirm (earlier versions let them pick it there). Not a discoverability issue. | open |
| 8 | Usable special cards stand out in the hand | Raise Shields / Double Tax glow while usable and hop every now and then (not once, not constantly). Reduce Motion: glow only. | open |
| 9 | Splash screen | Alternatives for everything: emblem, wordmark/font, background. Mockup in round 2. | open |
| 10 | Vault icon, Payment Ledger window, main menu | 3-4 creative alternatives each as HTML mockups; main menu borrows game-screen embellishments and replaces the right-hand planet. | open |

## Round 2 decisions
- Hand size: B pip strip, centred above the hand's arc, pips up to the limit of 7, amber pips past it.
- Drop Zone: A, the card keeps hand size over a Drop Zone, only the zone lights up.
- Splash: wordmark B (Orbitron outline glow), background B (game-screen horizon). Owner rejected all four emblems: new emblem set in round 3.
- Vault icon: A vault door (dial ring, bolts, total in the centre). Vault Shelf always opens under the icon (click and payment alike), slides up if it would leave the screen, never covers the icon; portrait too.
- Payment Ledger: A holo invoice (chamfered hologram sheet, scanlines, corner brackets, invoice lines with dotted leaders, rotated stamps).
- Main menu: D nebula core scene; the title wordmark changes too and the game setup panel gets a cooler look (round 3).
- Ship flames: 3-nozzle ships get a flame per nozzle, the middle one longer and brighter.
- Special cards: steady glow while usable plus a hop at a regular interval (not random); two such cards do not hop together. Reduce Motion: glow only.

## Round 3 decisions
- Emblem: B Eclipse, as a placeholder; the owner will have the final art drawn by GPT.
- Main menu panel: B Command deck ("NEW MISSION" tab, crew cards, chevron LAUNCH bar), but the crew size row needs alternatives (round 4).
- The emblem also sits small above the main menu title; on the splash-to-menu hand-off the emblem and wordmark rise together into place.
- Special-card hop: every 5 s; two such cards take turns, 2.5 s apart.
- Pip strip: centred on the hand's arc just above the cards; a lifted card covers it; same spot in portrait.

## Round 4 decisions
- Crew size row on panel B: B round tables (four top-down tables with 2-5 seats; the chosen one glows and its seats light up).
- Main menu top-right buttons (CREDITS, HOW TO PLAY, SETTINGS, QUIT) are smaller (about 2/3 of today's size) so they keep clear of the emblem above the title.
- Who builds what: decided per ticket while writing the tickets.
- One issue "Spec: v0.7.7.2 polish" plus one ticket per item; the version goes to 0.7.7.2; the mockups and this log go to `development` in a separate docs PR.

Round-3 mockups: `docs/art/v0772-polish/index22.html` (tab 2 has the crew size alternatives A-E for panel B).

Round-2 mockups: `docs/art/v0772-polish/index21.html` (tabs: hand size A-D, Drop Zone A-D, splash emblem/wordmark/background, Vault icon A-D with the shelf opening under it, Payment Ledger A-D, main menu A-D). See README.md for how to open them; `#tab.option` in the URL opens a tab.

Double Tax finding: the session builds the Double Tax choice at the levy's confirm step (`HotSeatSession` `_maxDoubleTaxes`, `DoubleTaxesToChoose`); the regression is somewhere between that and the hand click/render path in v0.7.7.1. To be diagnosed test-first in its ticket.

Note (2026-10-29): the owner later decided to remove the Holo Floor colour tide (the wash that shifted the floor between purple, teal and pink) as well, together with the cloud image. The sentences above that say the tide stays record the decision of that day.
