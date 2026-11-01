# Star Cartel Visual Prompt Book

Prompts, rules and file specs for the AI-generated illustrations of Milestone 8 (spec #226, "Card faces" and the menu key art). Claude wrote this book; the repo owner generates the images with the tool of their choice and drops them into the project; Claude integrates them.

Terms follow `GLOSSARY.md` (Star System, Planet, Dual Planet, Rogue Planet, Regional/Universal Tax Levy, Complete System). Star System colours come from `docs/rules.md`. A short Turkish how-to is at the end.

## Contents

1. How the art is used (read this first)
2. Style guide: Holo Arcade
3. Checklist for accepting an image
4. Reference-image workflow
5. Asset list (35 images)
6. Prompts: 10 Star Systems
7. Prompts: 7 Dual Planets
8. Prompts: Rogue Planet and Universal Tax Levy
9. Prompts: 10 action cards
10. Prompts: main menu Horizon Arena (6 layers)
11. Import notes
12. Turkce kisa rehber

---

## 1. How the art is used

- A card is 200 x 280 px at table size (5:7). The illustration fills the top ~45% of the card, edge to edge, bleeding from the card's **top edge** and **fading into the card body** at its bottom edge. It is not framed.
- Nothing is printed over the illustration except the Cash Value badge in its top-left corner. The name sits on a plate in the Star System (or category) colour right under the art, and the rule text or Tax table below that. So **the top-left corner and the bottom edge must stay calm** (dark, low contrast, no fine detail).
- Cards are read at table size, as small as roughly 78 x 46 px in a Planet Group fan. **Silhouette and dominant colour** carry the recognition, not detail.
- 29 card illustrations are made. The rest are composed in Unity from them:
  - **Dual Planet** has its own illustration (section 7): two planets in one shared orbit, one per Star System.
  - **Regional Tax Levy** is Split Art: the two System illustrations cut diagonally. Every System image must therefore survive a diagonal cut: keep the subject near the centre, never rely on a corner.
  - Money cards (Crystal chips) have no illustration.
- The enlarged card shows the same image bigger, so use full quality and avoid compression artefacts.
- The main menu scene (the Horizon Arena, v0.7.7.3) is six separate layers (nebula, far station, gas giant, moon, horizon planet, foreground asteroids) that drift and move at different speeds (parallax). The fleets, lasers and the burst are drawn live by Unity.

## 2. Style guide: Holo Arcade

The look is today's dark space UI turned into glass panels and glowing edges, with arcade energy. Illustrations must sit naturally on those panels.

### Palette

| Role | Hex |
|---|---|
| Background space | `#0A0E1A` |
| Surface | `#121A30`, `#1A2440` |
| Accent (teal) | `#2FE6C4` |
| Text / highlight white | `#EEF1FB` |
| Crystal gold (money only) | `#F2C14E` |

Star System dominant colours (the identity of each System illustration):

| Star System | Dominant colour |
|---|---|
| Orion | `#F1F4FA` (ice white) |
| Andromeda | `#2ECC71` (emerald) |
| Cassiopeia | `#D63AF9` (magenta) |
| Centaurus | `#FFD43B` (sun yellow) |
| Pegasus | `#FF8C2B` (orange) |
| Aquila | `#FF7EB6` (pink) |
| Cygnus | `#4CC9F0` (light blue) |
| Draco | `#4361EE` (royal blue) |
| Lyra | `#A0683A` (copper brown) |
| Phoenix | `#B5E61D` (lime) |

Action families (accent light only; the object stays dark, cool and man-made):

| Family | Cards | Accent |
|---|---|---|
| Attack | System Invasion, Spy Satellite, Planet Swap, Bounty, Galactic Gala, Double Tax | red `#FF3B47` |
| Defence | Raise Shields | teal `#2FE6C4` |
| Build / utility | Space Station, Orbital Colony, Warp Jump | slate blue `#6B7A99` with white-teal glints |

### Lighting

- One dominant light colour per image (the dominant colour above), plus a thin **rim light** on the main shape.
- Deep, nearly empty background in `#0A0E1A`; darkest areas never pure black (stay around `#05070F`-`#0A0E1A`) so the card body blends.
- A **holographic sheen**: a faint diagonal gradient of the accent teal and the dominant colour, as if the picture is a hologram. Subtle: it must not add a second dominant colour.
- Glow and bloom around light sources, soft and limited to the subject.

### Rendering

- Stylised digital painting: **crisp, clean shape edges**, smooth gradients, a little fine grain. Not photoreal, not pixel art, not flat vector.
- Chunky readable shapes. Maximum 3 to 5 main shapes. A few stars as small dots; no dense star fields behind the subject.
- Slight arcade drama: strong contrast between the subject and the dark background.

### Composition (card illustrations, 5:4 landscape)

- Subject: one clear focal shape, centred horizontally, slightly above the vertical middle (centre at about 42% from the top).
- **Top band (top 18%): calm.** Dark, low detail, nothing brighter than 25% of the subject's brightness. The Cash badge sits here, in the left corner.
- **Lower area (bottom 25%): calm and fading to dark.** The card fades the image out there into its body, ahead of the name plate. Nothing important there.
- Safe area: keep the subject inside the central 70% of the width. Edges are cropped, cut diagonally (Tax Levies) or covered (badges).
- Distinct silhouette: the shape alone, filled black, must be recognisable and different from the other 21 illustrations.

### What to avoid

- Any text, letters, numbers, runes that look like text, logos, watermarks, signatures.
- Borders, frames, card outlines, UI elements, buttons, panels (Unity draws those).
- Faces, humans, hands, cartoon mascots, realistic animals.
- Photoreal planets, lens-flare spam, busy nebula noise filling the frame, white or bright backgrounds.
- More than one dominant colour; rainbow effects (except Rogue Planet and Universal Tax Levy, which are meant to).
- Constellation line-art overlays, grids, HUD circles.
- Bright detail in the top band or bottom text area.

## 3. Checklist for accepting an image

Check every result against this list. Reject and re-roll on any "no".

1. Size and format match the asset table (section 5).
2. Dominant colour is the one stated for this asset, and it is obvious at a glance.
3. Squint test: shrink it to about 80 px wide. The silhouette still reads and differs from its neighbours.
4. Top 18% is calm and dark. Bottom 35% fades to dark and is empty of detail.
5. Subject sits inside the central 70% and is not cut by any edge.
6. No text, letters, logos, frames, faces, watermark.
7. Palette matches section 2: background space `#0A0E1A`-ish, teal-white highlights only as sheen.
8. Same style as the anchor image (section 4): same line crispness, glow level, grain.
9. Layers only: transparency is clean (no halo or fringe) where the table says "transparent".
10. Side by side with three other cards of other Systems: it does not look like a different game.

## 4. Reference-image workflow

For consistency across 25 images:

1. **Make the anchor first.** Generate Orion (`planet.orion`, prompt 6.1) until it satisfies the checklist. It is the style anchor.
2. **Make the second anchor for objects.** Generate Raise Shields (prompt 9.9) as the style anchor of the action cards.
3. **Use image reference** for every later image: attach the anchor, and say "same style, rendering and glow as the reference image, but a different subject". Tool settings: the lowest "style reference / reference strength" that still keeps the look (about 30-50%).
4. **Keep the tail of the prompt unchanged.** The last sentence of each prompt ("Holo Arcade style: ...") is the shared style tail. Do not edit it; only change it when the style guide changes, and then change it everywhere.
5. **Fix the seed or style code** when the tool supports it (Midjourney `--sref` with the anchor URL; other tools: a saved style or seed).
6. **Generate 4 candidates, pick one**, run the checklist. Do not fix a bad image with a wording tweak more than twice; instead change the reference image.
7. **Compare in a grid.** After every 5 images put them in one row at 80 px each. Dominant colours and silhouettes must be clearly different.
8. **Aspect ratio.** The card images are 5:4. If the tool only offers 1:1 or 3:2, generate that and **crop to 5:4 (1000 x 800)**, so the prompt asks for the subject in the central 70%, safe to crop. Do not stretch.
9. **Upscale** with the tool's upscaler if the result is smaller than the required size; do not add detail with a second AI pass.
10. **Transparency (menu layers).** Prefer a tool that outputs real alpha. Otherwise generate the glowing horizon planet on solid black and the solid objects (station, gas giant, moon, asteroids) on solid pure green `#00FF00`, then remove the background (see section 10).
11. **Save as PNG, sRGB, 8-bit.** No JPEG. File name exactly as in section 5.

Midjourney-style flags to append if needed (other tools: use their ratio setting): `--ar 5:4 --style raw --no text, letters, border, frame, face, watermark`.

## 5. Asset list (35 images)

All paths are under `Assets/_Project/Art/`. File names are the card id used by `DeckFactory` and the CardVisual assets (`Assets/_Project/Data/CardVisuals`), so integration is a name match.

| # | File | Size (px) | Format | Folder |
|---|---|---|---|---|
| 6.1 | `planet.orion.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.2 | `planet.andromeda.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.3 | `planet.cassiopeia.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.4 | `planet.centaurus.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.5 | `planet.pegasus.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.6 | `planet.aquila.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.7 | `planet.cygnus.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.8 | `planet.draco.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.9 | `planet.lyra.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 6.10 | `planet.phoenix.png` | 1000 x 800 | opaque | `Cards/Illustrations/Systems/` |
| 7.1 | `dual.draco-andromeda.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 7.2 | `dual.andromeda-orion.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 7.3 | `dual.cygnus-orion.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 7.4 | `dual.phoenix-orion.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 7.5 | `dual.cygnus-lyra.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 7.6 | `dual.aquila-pegasus.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 7.7 | `dual.cassiopeia-centaurus.png` | 1000 x 800 | opaque | `Cards/Illustrations/Duals/` |
| 8.1 | `rogue.planet.png` | 1000 x 800 | opaque | `Cards/Illustrations/Special/` |
| 8.2 | `tax.universal.png` | 1000 x 800 | opaque | `Cards/Illustrations/Special/` |
| 9.1 | `action.system-invasion.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.2 | `action.spy-satellite.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.3 | `action.planet-swap.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.4 | `action.bounty.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.5 | `action.galactic-gala.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.6 | `action.double-tax.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.7 | `action.space-station.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.8 | `action.orbital-colony.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.9 | `action.raise-shields.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 9.10 | `action.warp-jump.png` | 1000 x 800 | opaque | `Cards/Illustrations/Actions/` |
| 10.1 | `menu.bg.png` | 2880 x 1620 | opaque | `Menu/` |
| 10.2 | `menu.station.png` | 512 x 256 | transparent (alpha) | `Menu/` |
| 10.3 | `menu.gasgiant.png` | 1280 x 800 | transparent (alpha) | `Menu/` |
| 10.4 | `menu.moon.png` | 512 x 512 | transparent (alpha) | `Menu/` |
| 10.5 | `menu.horizon.png` | 4096 x 1024 | transparent (alpha) above the glow | `Menu/` |
| 10.6 | `menu.fg.png` | 2880 x 1620 | transparent (alpha) | `Menu/` |

That is 35 files (10 + 7 + 2 + 10 + 6). In v0.7.7.3 the three menu layers became six: `menu.bg.png` and `menu.fg.png` keep their names (overwrite them), the old mid layer is retired and four new files join them. The Regional Tax Levy art needs **no extra files**: Claude composes it in Unity from the System images.

Notes:

- 1000 x 800 is 5:4. The card is 5:7, so the image is scaled to the card width (200 px at table size, so 5x oversampling for crisp enlarged views) and its lower edge fades out. Do not pre-bake the fade or any vignette: Unity does the fade.
- The two full-frame menu layers (`menu.bg.png`, `menu.fg.png`) are 2880 x 1620 (16:9) with 12.5% extra over a 2560 x 1440 view so they can drift without showing edges. Keep every important shape inside the central 2560 x 1440 and the central 16:9 area, because phones (20:9) crop the sides and the top. The four object layers are cropped tight to their picture (plus a transparent margin for glow) and placed by Unity; section 10 gives each one's size and place.
- The existing icon sprites in `Assets/_Project/Art/Icons/Cards` stay for the card's small icon; these new images are the illustrations only.

## 6. Prompts: 10 Star Systems

Shared rule for all ten: a celestial subject (planet, star, nebula, galaxy), one dominant colour, one clear silhouette, central, deep dark background. The Star System is named only so the reader knows which card it is; **never put the name in the image**.

### 6.1 Orion
File `planet.orion.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour ice white `#F1F4FA`. Silhouette: a **diagonal row of three bright stars** (the belt) with a small ice planet.

> A diagonal row of three bright, evenly spaced blue-white stars crossing the centre of the frame from upper left to lower right, with a small pale ice planet and a thin ring in front of the middle star, faint white-blue nebula wisps behind them. Dominant colour ice white #F1F4FA, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.2 Andromeda
File `planet.andromeda.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour emerald `#2ECC71`. Silhouette: a **wide tilted spiral disc**.

> A large tilted spiral galaxy seen at an angle, a bright emerald core with two sweeping spiral arms, a small green planet in the foreground at the lower left of the galaxy, a few distant sparkling stars. Dominant colour emerald green #2ECC71, only dark teal shadows besides it. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.3 Cassiopeia
File `planet.cassiopeia.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour magenta `#D63AF9`. Silhouette: a **W / zig-zag chain of five glowing stars**.

> Five large glowing stars linked by a soft magenta light trail forming a bold W zig-zag shape across the centre, each star with a halo, a faint violet-magenta nebula cloud behind the zig-zag. Dominant colour magenta #D63AF9, with darker plum shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.4 Centaurus
File `planet.centaurus.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour sun yellow `#FFD43B`. Silhouette: **two suns, one big and one small, side by side**.

> A binary star system: one large radiant golden-yellow sun on the left and a much smaller bright sun on the right, close together, with a thin arc of glowing gas bridging them, and a tiny dark planet crossing in front of the big sun. Dominant colour sun yellow #FFD43B, with warm dark amber shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.5 Pegasus
File `planet.pegasus.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour orange `#FF8C2B`. Silhouette: **a swept wing, one big upward-curving arc**.

> A bright orange comet-like star streaking diagonally upward, trailing two long, elegant, wing-shaped sweeping arcs of glowing orange gas that curve like a spread wing, small sparks along the arcs. Dominant colour orange #FF8C2B, with deep rust shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.6 Aquila
File `planet.aquila.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour pink `#FF7EB6`. Silhouette: **a V / chevron of two swooping wings with a bright point at its tip**.

> A bright pink pulsar star at the centre with two broad swooping pink nebula wings sweeping down and outward from it in a V shape, like a diving bird of prey made of glowing gas, a few pink sparks. Dominant colour pink #FF7EB6, with deep rose shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.7 Cygnus
File `planet.cygnus.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour light blue `#4CC9F0`. Silhouette: **a cross (long vertical neck, short horizontal wings)**.

> A cross-shaped constellation of five bright light-blue stars, a long vertical line of stars crossed by a shorter horizontal one, wrapped in a soft glowing cyan-blue nebula shaped like a swan in flight seen from above, a small ringed ice planet near the lower arm. Dominant colour light blue #4CC9F0, with deep blue shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.8 Draco
File `planet.draco.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour royal blue `#4361EE`. Silhouette: **a coiled S-curve serpent of nebula**.

> A long serpentine nebula coiling in a bold S-shape through the frame like a dragon made of gas and light, a bright blue star at its head end glowing like an eye, a faint ridge of scales of lighter blue along its back, no face. Dominant colour royal blue #4361EE, with deep indigo shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.9 Lyra
File `planet.lyra.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour copper brown `#A0683A`. Silhouette: **a U-shaped lyre / horseshoe arc around one bright star**.

> A warm copper-brown rocky planet in the centre with a thin glowing asteroid ring bent into a tall U-shape like the frame of a lyre, one bright star shining between the two arms of the U, drifting copper dust. Dominant colour copper brown #A0683A, with dark chocolate shadows and a small warm gold glint. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 6.10 Phoenix
File `planet.phoenix.png`, 1000 x 800, `Cards/Illustrations/Systems/`. Dominant colour lime `#B5E61D`. Silhouette: **an upward fan of flame-like solar flares from one point**.

> A lime-green star erupting upward, a fan of flame-shaped plasma flares and long feathery tongues of light rising from it like a phoenix taking off, a small bright core at the bottom of the fan, glowing embers drifting up. Dominant colour lime #B5E61D, with deep olive shadows. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

## 7. Prompts: 7 Dual Planets

Each Dual Planet has its own illustration: **two planets bound in one shared orbit**, the first Star System on the **left** and the second on the **right**, in the same order as the card's split name plate. The planets are linked by a glowing ribbon of light that blends from one colour to the other. Each planet carries a small hint of its Star System's silhouette (section 6), so the pair reads as "these two systems" even at table size. Use `planet.orion.png` as the style reference. Dual Planets are the one exception to the single-dominant-colour rule: exactly two colours, split left and right.

### 7.1 Draco / Andromeda
File `dual.draco-andromeda.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left royal blue `#4361EE`, right emerald green `#2ECC71`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from royal blue on the left to emerald green on the right. Left: a royal blue planet wrapped by a coiled S-shaped serpent of nebula, colour royal blue #4361EE. Right: an emerald planet with a small tilted spiral galaxy swirling behind it, colour emerald green #2ECC71. Exactly two dominant colours, royal blue on the left half and emerald green on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 7.2 Andromeda / Orion
File `dual.andromeda-orion.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left emerald green `#2ECC71`, right ice white `#F1F4FA`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from emerald green on the left to ice white on the right. Left: an emerald planet with a small tilted spiral galaxy swirling behind it, colour emerald green #2ECC71. Right: a pale ice planet with a thin ring, three small blue-white belt stars in a diagonal row behind it, colour ice white #F1F4FA. Exactly two dominant colours, emerald green on the left half and ice white on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 7.3 Cygnus / Orion
File `dual.cygnus-orion.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left light blue `#4CC9F0`, right ice white `#F1F4FA`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from light blue on the left to ice white on the right. Left: a light blue planet with a bright cross-shaped star glint at its edge, colour light blue #4CC9F0. Right: a pale ice planet with a thin ring, three small blue-white belt stars in a diagonal row behind it, colour ice white #F1F4FA. Exactly two dominant colours, light blue on the left half and ice white on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 7.4 Phoenix / Orion
File `dual.phoenix-orion.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left lime `#B5E61D`, right ice white `#F1F4FA`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from lime on the left to ice white on the right. Left: a lime planet with flame-like solar flares fanning up from its top, colour lime #B5E61D. Right: a pale ice planet with a thin ring, three small blue-white belt stars in a diagonal row behind it, colour ice white #F1F4FA. Exactly two dominant colours, lime on the left half and ice white on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 7.5 Cygnus / Lyra
File `dual.cygnus-lyra.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left light blue `#4CC9F0`, right copper brown `#A0683A`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from light blue on the left to copper brown on the right. Left: a light blue planet with a bright cross-shaped star glint at its edge, colour light blue #4CC9F0. Right: a copper brown planet cradled in a glowing U-shaped horseshoe arc, colour copper brown #A0683A. Exactly two dominant colours, light blue on the left half and copper brown on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 7.6 Aquila / Pegasus
File `dual.aquila-pegasus.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left pink `#FF7EB6`, right orange `#FF8C2B`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from pink on the left to orange on the right. Left: a pink planet with two swooping wing-like arcs forming a V behind it, colour pink #FF7EB6. Right: an orange planet with one large upward-curving wing arc sweeping behind it, colour orange #FF8C2B. Exactly two dominant colours, pink on the left half and orange on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 7.7 Cassiopeia / Centaurus
File `dual.cassiopeia-centaurus.png`, 1000 x 800, `Cards/Illustrations/Duals/`. Left magenta `#D63AF9`, right sun yellow `#FFD43B`.

> Two planets of equal size locked in one shared orbit, side by side on a slight diagonal from lower left to upper right, joined by a thin common orbit ring and a glowing ribbon of light that blends from magenta on the left to sun yellow on the right. Left: a magenta planet under a zig-zag W-shaped chain of five small stars, colour magenta #D63AF9. Right: a sun yellow planet lit by a small twin sun glowing beside it, colour sun yellow #FFD43B. Exactly two dominant colours, magenta on the left half and sun yellow on the right half, nothing else saturated. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.


## 8. Prompts: Rogue Planet and Universal Tax Levy

### 8.1 Rogue Planet
File `rogue.planet.png`, 1000 x 800, `Cards/Illustrations/Special/`. Dominant colour: pale white `#EEF1FB` with a **thin prismatic rim** (the only image allowed several hues, and only in the rim). Silhouette: **one lone round planet with an off-centre crescent of light and a long comet-like tail**. The card carries a rainbow band, so the rim echoes it.

> A lone dark planet drifting through empty space, seen as a round shape with a bright thin crescent of pale white light on its upper left edge and a thin rainbow prismatic rim light, a long faint tail of stardust trailing to the lower right, no star nearby, utterly alone, a few distant dim stars. Dominant colour pale white #EEF1FB, the rainbow only as a thin rim. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 8.2 Universal Tax Levy
File `tax.universal.png`, 1000 x 800, `Cards/Illustrations/Special/`. Shows **every system's colours** (the ten dominant colours of section 2). Silhouette: **a ring of ten glowing orbs around one dark core**. Unity puts the Tax emblem on top, so leave the very centre dark and simple.

> A perfect ring of ten glowing orbs evenly spaced around a dark empty centre, one orb in each of these colours going clockwise: ice white, emerald green, magenta, sun yellow, orange, pink, light blue, royal blue, copper brown, lime. A thin soft ring of light connects them, the centre stays dark and calm. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

## 9. Prompts: 10 action cards

Shared rule: a man-made object or scene (ship, satellite, station), dark cool metal in slate/navy with **one accent light** in the family colour (section 2). The object's silhouette must differ from every other action. No creatures, no people.

### 9.1 System Invasion
File `action.system-invasion.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent red `#FF3B47`. Silhouette: **an arrowhead formation of warships pointed at a planet**.

> A tight arrowhead formation of angular dark warships flying in from the upper left towards a large ringed planet at the lower right, red engine glows and a thin red energy beam touching the planet's surface, sharp aggressive shapes. Dark cool metal ships, one accent light red #FF3B47. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.2 Spy Satellite
File `action.spy-satellite.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent red `#FF3B47` (scan beam). Silhouette: **a dish with two solar wings and a thin cone of beam pointing down**.

> A small spy satellite with a round dish antenna and two long rectangular solar panels, floating above a planet's curved horizon, a thin red scanning beam in a narrow cone sweeping down towards the surface, tiny red blinking light. Dark cool metal, one accent light red #FF3B47. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.3 Planet Swap
File `action.planet-swap.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent red `#FF3B47`. Silhouette: **two spheres joined by two curved arrows in a circle (a yin-yang-like loop)**.

> Two planets, a small one at the upper left and a small one at the lower right, exchanging places along two curved glowing red light trails that loop around each other in an S-shaped swirl, motion blur trails, tiny sparks where the trails cross. Dark cool tones, one accent light red #FF3B47. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.4 Bounty
File `action.bounty.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent red `#FF3B47` with a small crystal-gold `#F2C14E` glint for the loot only. Silhouette: **a single large faceted crystal on a hook-like tractor beam, held from above**.

> One large faceted crystal gem floating at the centre, pulled upward by a red tractor beam from a dark claw-shaped drone at the top, a small cluster of tiny crystal shards falling away below, sharp angular shapes. Dark cool metal drone, one accent light red #FF3B47, crystal with a pale gold glint. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.5 Galactic Gala
File `action.galactic-gala.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent red `#FF3B47` with festive confetti-like sparks. Silhouette: **a radial burst, many short rays and drifting ribbons from a central ring station**.

> A round ring-shaped space station in the centre throwing a burst of festive fireworks, many short rays and curling ribbons of red light and tiny star-shaped sparks radiating outward in a circle, small bursts of confetti, celebration in space. Dark cool metal station, one accent light red #FF3B47. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.6 Double Tax
File `action.double-tax.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent red `#FF3B47`. Silhouette: **two identical overlapping discs / coins, one offset behind the other (a doubled echo)**.

> Two identical round glowing red-rimmed energy discs, one in front and an exact copy offset behind it to the upper right, overlapping, with a doubled echo trail of light, simple geometric concentric rings on each disc, no symbols or numbers. Dark cool metal, one accent light red #FF3B47. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.7 Space Station
File `action.space-station.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent slate blue `#6B7A99` with white-teal window glints. Silhouette: **a central hub with a tall cross of four modules (a plus sign)**.

> A small modular space station in orbit above a planet, a central round hub with four arms in a plus shape, each arm ending in a module, tiny glowing windows in white-teal, solar panels as thin rectangles. Dark cool slate-blue metal, one accent colour slate blue #6B7A99. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.8 Orbital Colony
File `action.orbital-colony.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent slate blue `#6B7A99`. Silhouette: **a large wheel (torus) with spokes, a hub in the middle, a bigger and heavier version of the Space Station**.

> A large rotating ring colony in space, a huge wheel-shaped torus with four spokes meeting at a central hub, rows of tiny lit windows along the ring, a small space station docked at the hub, a planet's curve far below. Dark cool slate-blue metal, one accent colour slate blue #6B7A99, white-teal window glints. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.9 Raise Shields (style anchor for actions)
File `action.raise-shields.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent teal `#2FE6C4`. Silhouette: **a large hexagonal energy shield, a honeycomb dome**.

> A large translucent hexagonal energy shield, a glowing teal honeycomb pattern forming a dome, standing in front of a small planet, a streak of incoming red-orange light dissolving into sparks against the shield, bright rim along the hexagon edges. One accent colour teal #2FE6C4. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

### 9.10 Warp Jump
File `action.warp-jump.png`, 1000 x 800, `Cards/Illustrations/Actions/`. Accent slate blue `#6B7A99` with white-teal streaks. Silhouette: **a small ship at the centre of a star tunnel, radial streaking lines (a hyperspace burst)**.

> A tiny dark spaceship at the centre of a hyperspace jump, long thin white-teal star streaks radiating outward from it in all directions into a tunnel shape, a bright flash ring around the ship, speed and depth. Dark cool slate-blue ship, one accent colour slate blue #6B7A99 with white-teal light streaks. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, deep navy-black space background #0A0E1A, a single strong silhouette in the central 70% of the frame, top fifth calm and dark, lower third fading to dark and empty, no text, no letters, no border, no frame, no watermark, 5:4 landscape.

## 10. Prompts: main menu Horizon Arena (6 layers)

The main menu is a scene, the **Horizon Arena** (mockup tab 6 in `docs/art/v0773-polish/index23.html`, frame `docs/art/v0773-polish/frames/menu-horizon-arena.jpg`). Six painted layers are stacked back to front and drift slowly at different speeds (parallax). The Cartel and Pirate fleets, their laser bolts and the exploding ship are **not drawn**: Unity flies them live between the station and the horizon planet.

Layers, back to front (the scene is laid out on a 1920 x 1080 stage; positions below are on that stage):

| # | File | Size (px) | Transparency | Sits at | Drift |
|---|---|---|---|---|---|
| 10.1 | `menu.bg.png` | 2880 x 1620 | opaque | full screen, reaching past every edge | slowest |
| 10.2 | `menu.station.png` | 512 x 256 | transparent | upper left, about 220 x 110 shown, top-left corner near (90, 260) | slow |
| 10.3 | `menu.gasgiant.png` | 1280 x 800 | transparent | upper right, about 640 x 400 shown, planet body centred near (1640, 360), the ring running off the right edge | slow |
| 10.4 | `menu.moon.png` | 512 x 512 | transparent | left, about 104 x 104 shown, centred near (190, 550) | medium |
| 10.5 | `menu.horizon.png` | 4096 x 1024 | transparent above the glow | bottom, centred, shown about 2920 x 730 (1.5 times the screen width), the bottom edge on the screen's bottom edge | fast |
| 10.6 | `menu.fg.png` | 2880 x 1620 | transparent | full screen, rocks in the four corners | fastest |

Layout rules for all six:
- The setup panel (glass, **centre, from about x 620 to 1300 and y 370 down**) and the wordmark (**top centre**) sit on top of the scene, and the fleets fly through the middle. So the **centre of the frame must stay calm and darker than the sides**: no bright object, no fine detail behind the panel or the wordmark. The art lives at the left (station, moon), the upper right (gas giant), the bottom (horizon planet) and the corners (asteroids).
- Palette: the Holo Arcade palette (section 2). The scene is a hero image, so it may use teal `#2FE6C4`, magenta `#E24BD8` (the Pirate colour), violet `#5b3fa8` to `#8a64cc`, deep blue `#2b6fd8` and one warm hue, amber `#FFB84A` (city lights only).
- **One key light for the whole scene, from the upper left**, with a faint blue-white rim light on the lit edge. Every object is lit the same way.
- Keep everything **darker and calmer than the card faces and the menu text** that will sit in front of it.
- No text, no logo, no frame, no ships (Unity flies those), no lasers.
- Make the six as a set. Generate the nebula (10.1) first, then use it as the reference image for the other five so colours and light agree.

### 10.1 Nebula background (opaque)
File `menu.bg.png`, 2880 x 1620, opaque, `Menu/`. Replaces the old background in place (keep the file name). The slowest layer: deep space with a rich nebula and its own stars. Everything else is stacked on it, so this is the one place where the stars live.

> A deep space panorama, a rich layered nebula, a teal #2FE6C4 and green-teal glow cloud at the upper left, a magenta #E24BD8 and violet glow cloud at the upper right, a soft deep blue #3a5bd8 haze behind the middle, a calm near-black navy #0A0E1A lane through the centre and the lower third so the menu stays readable, thousands of tiny distant stars of varied brightness and a few bright stars with soft glow and cross spikes, one faint thin shooting streak at the upper right, dust lanes and soft wispy structure inside the clouds, no planets, no moons, no ships, no foreground objects, the brightest clouds toward the left and right edges and the centre dark. Holo Arcade style: stylised digital painting, soft gradients, subtle holographic sheen in teal #2FE6C4, no text, no letters, no logo, no border, no watermark, 16:9 landscape.

### 10.2 Far station (transparent)
File `menu.station.png`, 512 x 256, **transparent PNG (alpha)**, `Menu/`. A distant space station drifting at the upper left, about 220 x 110 on the 1920 stage. It is far away: a small clear silhouette, soft detail.

> A distant orbital space station seen from the front, a wide thin ring-shaped habitat in steel grey-blue with a tall central spine and a cross arm, a round hub in the middle, small solar panels, tiny dark window lights, no bright beacon lights, lit from the upper left with a thin cool rim light on the upper left edges, the lower right in shadow, the whole station centred with a small transparent margin, isolated on a transparent background. Holo Arcade style: stylised digital painting, crisp clean silhouette, soft gradients, subtle glow, transparent background, no text, no letters, no ships, no watermark, 2:1 landscape.

Unity places three blinking lights (red, teal, amber) on the ring and the spine. Do not paint bright beacons.

### 10.3 Banded gas giant with ring (transparent)
File `menu.gasgiant.png`, 1280 x 800, **transparent PNG (alpha)**, `Menu/`. The big planet at the upper right, about 640 x 400 on the stage. The planet body is about 380 on the stage (a little over half of the image width); the ring is wider than the planet and **tilted about 16 degrees** (the right side higher), passing **behind the upper half of the planet and in front of the lower half**. The ring may run off the right edge of the screen, so draw it whole and let Unity place it.

> A large banded gas giant planet in violet and purple, horizontal cloud bands in #5b3fa8, #6c4cb8, #52359a and light #8a64cc with soft storm swirls, a thin bright atmosphere rim on the upper left, the lower right in deep shadow melting into the dark #0A0E1A, a wide thin planetary ring in pale lavender #c9a7ff tilted about 16 degrees, the ring passing behind the top of the planet and in front of its lower half, a soft violet glow around the planet, lit from the upper left, centred with a transparent margin, isolated on a transparent background, the glow fading to transparent before the edge. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, transparent background, no text, no letters, no moons, no ships, no watermark, 8:5 landscape.

### 10.4 Cratered moon (transparent)
File `menu.moon.png`, 512 x 512, **transparent PNG (alpha)**, `Menu/`. A small moon at the left, about 104 x 104 on the stage. Not the game screen's moon (8.5): this one has bigger craters and a pale cool grey.

> A small cratered moon in pale cool grey-blue, several clearly readable craters of different sizes with soft shadows inside them, a mottled surface, a faint cool blue-white glow around it, lit from the upper left, the lower right in shadow fading into dark, a perfect circle centred with a small transparent margin, isolated on a transparent background. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, transparent background, no text, no letters, no watermark, square.

### 10.5 Horizon planet with city lights and aurora (transparent above the glow)
File `menu.horizon.png`, 4096 x 1024, **transparent above the glow**, `Menu/`. The planet's curved horizon along the bottom, the largest shape in the scene, drawn 1.5 times as wide as the screen so it can drift. Anchored to the bottom edge and centred horizontally. This is the layer the fleets fight above, so the glow on the limb should carry the scene.

- **The limb** (the curve) is a gentle arc: its highest point is about **45 % of the image height above the bottom edge**, in the middle, and it falls to about 25 % of the height above the bottom at the left and right edges. Everything below the limb is the planet; above the limb is a glow that fades to fully transparent before the top edge.
- **Rim and atmosphere**: a thin bright blue-white rim line on the limb, then a layered atmosphere glow above it in light blue `#7fc4ff` to teal `#2FE6C4`.
- **Aurora**: a soft curtain of teal `#2FE6C4` fading to violet `#9a6fd8` hugging the limb just above it, brightest toward the middle left and middle right, wide and low, with soft vertical streaks.
- **Night side and city lights**: the planet body is deep blue `#2b6fd8` at the limb falling to near-black navy `#050a1c`. Warm amber `#FFB84A` and pale gold `#ffd88a` city lights glow on the night side as clusters and thin lines (roads and coasts), dense in the left third and the right third, sparse and dim in the **middle third** (the setup panel covers it).
- No bright clouds, no continents lit as day, no ships, no orbital structures.

> The curved night-side horizon of a huge planet along the bottom of the frame, a gentle wide arc, a thin bright blue-white rim of light on the limb, a layered blue and teal atmosphere glow above it, a soft teal #2FE6C4 to violet #9a6fd8 aurora curtain hugging the limb with vertical streaks, the planet body deep blue #2b6fd8 at the rim falling to near-black navy #050a1c below, hundreds of warm amber #FFB84A and gold city lights as clusters and thin road lines scattered across the night side, denser at the left and right and sparse and dim in the middle, the glow fading to fully transparent toward the top edge, nothing above the glow, no stars, no ships, no moons, no space background, isolated on a transparent background. Holo Arcade style: stylised digital painting, soft gradients, glowing rim light, subtle holographic sheen, transparent above the glow, no text, no letters, no logo, no watermark, 4:1 landscape.

### 10.6 Foreground asteroids (transparent)
File `menu.fg.png`, 2880 x 1620, **transparent PNG (alpha)**, `Menu/`. Replaces the old foreground in place (keep the file name). The nearest, fastest layer: dark rocks framing the corners, **out of focus** (a soft depth-of-field blur) so they never compete with the menu.

Where the rocks sit, on the 1920 x 1080 stage (on the 2880 x 1620 image multiply by 1.5): a large rock in the **lower left**, partly off the frame (about 300 x 240, around x -60 to 240, y 880 to 1120); a medium rock in the **lower right** (about 240 x 190, around x 1700 to 1940, y 840 to 1030); a small, nearly sharp rock in the **upper right** (about 80 x 65, around x 1790, y 140); a tiny rock in the **upper left** (about 46 x 36, around x 40, y 120). The **whole centre and the upper middle stay fully transparent**.

> Dark silhouetted asteroid rocks framing the corners of the frame, a large soft out-of-focus rock in the lower left partly cut off by the edge, a medium soft out-of-focus rock in the lower right, one small nearly sharp rock in the upper right and one tiny rock in the upper left, irregular rounded shapes with chipped edges, dark grey-brown surfaces #2c2f3c with a thin teal #2FE6C4 rim light on the upper left edges, deep shadow on the lower right, a few small floating dust motes, the entire centre and the whole upper middle fully empty and transparent, shallow depth of field blur on the big rocks, isolated on a transparent background. Holo Arcade style: stylised digital painting, strong dark silhouettes, teal rim light, transparent background, no text, no letters, no logo, no border, no watermark, 16:9 landscape.

### If your tool cannot output alpha
- **Glowing layer** (the horizon planet's glow): generate the same prompt "on a solid pure black background #000000", then convert black to alpha (luminance to alpha) in an image editor. The glow must fade smoothly to transparent with no hard edge.
- **Solid objects** (station, gas giant, moon, asteroids): generate on solid pure green `#00FF00`, remove the green with a background remover, check the edges on a dark background for a green fringe, then export as PNG with alpha.

### What Unity draws on top
- The fleets, lasers and the exploding ship (Sky Traffic), the blinking station beacons, a slow brightness pulse on the aurora, the stars' twinkle, and the glass setup panel. None of these are in the images.
- The old mid layer (nebula and ringed planet) is retired: the nebula moved into `menu.bg.png` and the planet became `menu.gasgiant.png`. Do not draw it.

## 11. Import notes (for Claude and the repo owner)

- Drop files into the folders in section 5. No sub-folders other than those. Keep the exact file names.
- Unity import settings for all illustrations: Texture Type = Sprite (2D and UI), Sprite Mode = Single, sRGB on, Generate Mipmaps off, Filter = Bilinear, Compression = High Quality, Max Size = 1024 for cards and 4096 for the menu layers, Alpha Is Transparency on for the five transparent menu layers.
- Claude links each file to its `CardVisual` by name (`planet.orion` -> `Cards/Illustrations/Systems/planet.orion.png`), builds the diagonal Tax Levy split in Unity (a Dual Planet without its own file falls back to blending its two System images), and does the bottom fade in the card shader or mask.
- The game runs with its current icon-only card faces where an illustration has not arrived yet (spec user story 81), so files can arrive one at a time.
- The credits screen lists the generation tool and its terms for each image batch. Note the tool name and the date in `docs/art/` when you generate a batch (`ai-art-sources.md`, not yet created) so the credits are correct.

## 12. Turkce kisa rehber

1. Once **Orion** (6.1) ve **Raise Shields** (9.9) promptlarini dene; sonucu bolum 3'teki kontrol listesiyle kontrol et. Bunlar tum diger gorsellerin stil referansidir.
2. Digerlerini uretirken bu iki gorseli "referans gorsel" olarak ekle ve promptu aynen yapistir. Promptun son cumlesini (Holo Arcade style...) degistirme.
3. Her prompt icin 4 aday uret, birini sec. Boyut 1000 x 800 degilse ayni oranda (5:4) kirp, esitleme (germe) yapma.
4. Gorseli bolum 5'teki tablodaki **tam dosya adiyla** PNG olarak kaydet ve ilgili klasore koy (ornek: `Assets/_Project/Art/Cards/Illustrations/Systems/planet.orion.png`).
5. Her 5 gorselde bir, hepsini 80 px genislikte yan yana koy: baskin renkler ve siluetler birbirinden net ayrilmali.
6. Menu katmanlari (alti tane: nebula, istasyon, gaz devi, ay, ufuk gezegeni, on plandaki asteroitler) PNG olmali; sadece nebula opak, digerleri saydam. Aracin saydamlik destegi yoksa bolum 10'daki yedek yontemi kullan.
7. Dual Planet kartlarinin her birinin kendi gorseli var (bolum 7, `Cards/Illustrations/Duals/`). Bolgesel Vergi Faturasi icin ayri gorsel uretme: Claude onu Unity'de Yildiz Sistemi gorsellerinden olusturur.
8. Hangi aracla, hangi tarihte uretildigini not et (kredi ekrani icin).
