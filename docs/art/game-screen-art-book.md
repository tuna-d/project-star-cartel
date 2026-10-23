# Star Cartel Game Screen Art Book

Prompts, rules and file specs for the final art of the game screen in v0.7.7 (Table & Payment polish): the card back, the Holo Floor, the sky and the controls that today ship as placeholders. Claude wrote this book. The repo owner generates the images with the tool of their choice and drops them into the project, and Claude integrates them.

It follows the style of the card illustrations in `visual-prompt-book.md` (Holo Arcade, section 2 there). Read that section first: palette, lighting, rendering and "what to avoid" apply here too unless this book says otherwise. Terms follow `GLOSSARY.md`. A short Turkish how-to is at the end.

## Contents

1. How the art is used (read this first)
2. Style notes for the game screen
3. Checklist for accepting an image
4. Order and reference images
5. Asset list (13 images)
6. Prompts: card back
7. Prompts: Holo Floor
8. Prompts: sky
9. Prompts: controls
10. Images that are not drawn
11. Import notes
12. Turkce kisa rehber

---

## 1. How the art is used

- Every image here replaces a placeholder PNG in `Assets/_Project/Art/Placeholders/`. **Overwrite the file at the same path, with the same file name.** The file keeps its `.meta` (GUID and import settings), so the game picks the new image up with no code or scene change. `docs/art-list.md` describes where each placeholder appears.
- Two images are new in v0.7.7 (`card-back.png` and `floor-nebula.png`). Their placeholders arrive with the v0.7.7 tickets; until then, save them in the same folder under these names and Claude wires them in.
- Deliver each image at the **delivery size** in section 5. Where it is larger than today's placeholder, Claude updates `docs/art-list.md` to the new size when the file lands (a test checks that the list and the files agree).
- Unity draws every frame, glow edge, text and number over these images: the card back's rounded border and cyan glow, the Vault value in the crystal, END TURN on the warp ring. **No image contains text, numbers or UI frames.**
- The screen is dark and busy with cards. Background art must stay **darker and calmer than the cards** in front of it: if a background element is as bright as a card, it is wrong.
- Reduce Motion stops all movement of the sky and the Holo Floor, but the images stay. So every image must look finished when it stands still.

## 2. Style notes for the game screen

Same Holo Arcade palette as the cards: background space `#0A0E1A`, surfaces `#121A30` / `#1A2440`, accent teal `#2FE6C4`, text white `#EEF1FB`, money gold `#F2C14E`. Sky glows stay in the **blue `#2B4C9A` to violet `#6B3FA0`** range with teal accents, like today's background.

- **Background layers** (space background, Holo Floor nebula): soft, low contrast, no hard shapes, no stars baked in (the star tile adds those), edges that fade to transparent or to `#0A0E1A`.
- **Objects** (ringed planet, moon, asteroid, satellite, crystal, warp ring): crisp silhouettes with a thin rim light, as on the card illustrations, isolated on a transparent background with no glow cut off by the edge.
- **Tintable images** (none in this book except the emblem): white or light grey on transparent, so Unity can colour them.
- Lighting direction for every object: light from the **upper left**, rim light on the lower right in teal.

## 3. Checklist for accepting an image

Reject and re-roll on any "no".

1. Size and format match section 5. Transparent images have clean alpha: no halo, no fringe, no leftover background colour (check on black and on white).
2. No text, letters, numbers, logos, frames, watermarks, faces.
3. Squint test: in the game it is darker and calmer than the cards in front of it.
4. Objects: the silhouette reads at its in-game size (section 5, "shown at").
5. Background layers: no hard edges and no visible seams; a tiling image (stars) tiles with no visible join when placed 2 x 2.
6. Same style as the anchor (section 4): same rim light, glow level and grain.
7. It still looks right when it stands still (Reduce Motion).

## 4. Order and reference images

1. **Anchor 1, the card back (6.1).** It is seen on every deck and is the most important image here. Attach an existing card illustration (`Cards/Illustrations/Systems/planet.orion.png`) as the style reference.
2. **Anchor 2, the space background (8.1).** Every other sky image and the Holo Floor nebula use it as their reference, so their blues and violets match.
3. Then the Holo Floor nebula (7.1), the planet rim (8.3), the objects (8.4 to 8.7), and the controls (9.1, 9.2).
4. Use image reference for every later image: attach the anchor and say "same style, rendering and glow as the reference image, but a different subject". Keep the style tail at the end of each prompt unchanged.
5. Generate 4 candidates, pick one, run the checklist. After two failed wording tweaks, change the reference instead.
6. If the tool cannot reach the delivery size, generate at its largest size in the same aspect ratio and upscale with the tool's upscaler. Never stretch.
7. Transparency: prefer a tool with real alpha. Otherwise generate on solid black for glowing images (then luminance to alpha) or on solid pure green `#00FF00` for solid objects (then remove the green and check the edge on a dark background).
8. Save as PNG, sRGB, 8-bit. No JPEG.

## 5. Asset list (13 images)

All files go to `Assets/_Project/Art/Placeholders/`.

| # | File | Delivery size (px) | Format | Shown at (landscape) | New or replaces |
|---|---|---|---|---|---|
| 6.1 | `card-back.png` | 750 x 1050 | opaque | about 100 x 140 (deck), larger in animations | new |
| 6.2 | `card-back-emblem.png` | 256 x 256 | transparent, white/light grey | about 48 x 48 (empty discard pile) | replaces |
| 7.1 | `floor-nebula.png` | 2048 x 1024 | transparent edges | about 1400 x 520, in perspective | new |
| 8.1 | `space-background.png` | 3840 x 2160 | opaque | full screen | replaces (was 2048 x 1152) |
| 8.2 | `stars.png` | 1024 x 1024 | transparent, seamless tile | tiled at two scales | replaces (was 512 x 512) |
| 8.3 | `planet-rim.png` | 4096 x 1024 | transparent above the halo | full width, 40 % of the height | replaces (was 2048 x 512) |
| 8.4 | `ringed-planet.png` | 512 x 512 | transparent | about 150 x 150 | replaces (was 256 x 256) |
| 8.5 | `ambient-moon.png` | 256 x 256 | transparent | about 24 to 40 | replaces (was 128 x 128) |
| 8.6 | `asteroid.png` | 256 x 256 | transparent | about 20 to 50, three copies, turning | replaces (was 128 x 128) |
| 8.7 | `satellite.png` | 256 x 256 | transparent | about 60 x 60 | replaces (was 128 x 128) |
| 9.1 | `vault-crystal.png` | 512 x 512 | transparent | about 120 x 120 | replaces |
| 9.2 | `warp-ring.png` | 512 x 512 | transparent | about 130 x 130, turning | replaces |
| 9.3 | `payment-spark.png` | 64 x 64 | transparent, white | tiny, tinted | replaces (optional) |

## 6. Prompts: card back

### 6.1 Card back
File `card-back.png`, 750 x 1050 (5:7), opaque. The back of every face-down card: the draw pile, cards flying from the deck, the Handoff Screen. Unity rounds the corners and draws the glowing cyan border on top, so **leave a calm 6 % margin on every side** and draw no border yourself. It must read at 100 x 140 px: one strong central emblem, a quiet pattern around it.

> The back of a sci-fi trading card, portrait 5:7, a deep navy-to-indigo field #121A30 to #1D3062 with a very subtle radial glow in the centre, in the centre a bold emblem of a planet with a tilted ring glowing in teal #2FE6C4 and soft cyan #5FE8FF, around it a faint symmetric pattern of thin concentric orbits and small star points, perfectly symmetric top to bottom so the card looks the same upside down, the outer 6 percent of every side calm and dark. Holo Arcade style: stylised digital painting, crisp clean shapes with soft gradients, glowing rim light, subtle holographic sheen in teal #2FE6C4, no text, no letters, no numbers, no logo, no border, no frame, no watermark.

### 6.2 Card back emblem
File `card-back-emblem.png`, 256 x 256, transparent, **white or light grey only** (Unity tints it). The same planet-and-ring emblem as 6.1, alone, shown faint inside the dashed outline of an empty discard pile. Generate it from 6.1 as the reference.

> The planet-with-a-tilted-ring emblem from the reference image, alone, centred, flat white and light grey only, clean crisp shapes, a thin ring crossing in front of and behind the planet, isolated on a fully transparent background, no glow beyond the shape, no text, no border.

## 7. Prompts: Holo Floor

### 7.1 Holo Floor nebula
File `floor-nebula.png`, 2048 x 1024 (2:1), transparent edges. The colour that lies under the dark glass of the Holo Floor, where the viewer's own Planet Groups lie face up. Unity lays it in perspective, puts the dark glass over it, makes it drift a few percent and shifts its hue slowly between purple, teal and pink (the "colour tide"), so **paint it in its middle hues and keep it soft**. The cards lie on top, so it must be darker than any card and have no detail that could be mistaken for a card or a symbol.

> Three large soft nebula clouds seen from above, a violet #8C7BFF cloud on the left, a teal #2FE6C4 cloud on the right and a smaller magenta-pink #E257C8 cloud at the bottom centre, gently blending into each other, very soft edges, no stars, no hard shapes, no bright points, the whole image fading smoothly to fully transparent toward every edge in an oval, medium-low brightness. Holo Arcade style: soft painterly gradients, a faint fine grain, transparent background, no text, no letters, no frame, no watermark, 2:1 landscape.

The glass itself, its reflections and its edge that melts into space are drawn by Unity; do not draw them.

## 8. Prompts: sky

### 8.1 Space background
File `space-background.png`, 3840 x 2160 (16:9), opaque. Behind everything, stretched over the whole screen, phones included (they crop the sides). Keep a darker, calm lane through the middle so the banner and the Holo Floor read.

> Deep space panorama, a near-black navy #0A0E1A base, a soft dim blue nebula glow toward the upper left, a soft dim violet nebula glow toward the right, a darker calm horizontal lane through the middle third, very low contrast, no stars, no planets, no bright points, smooth and dreamy. Holo Arcade style: stylised digital painting, soft gradients, a faint fine grain, subtle holographic sheen in teal #2FE6C4, no text, no letters, no logo, no border, no watermark, 16:9 landscape.

### 8.2 Star tile
File `stars.png`, 1024 x 1024, transparent, **tiles seamlessly** (check 2 x 2). Drawn twice at two scales over the background; the near layer twinkles.

> A seamless tileable field of stars on a fully transparent background, mostly tiny dim white stars, some pale blue, teal and violet ones, a few brighter stars with a soft glow and a very few with small four-point cross spikes, evenly spread with no clusters and no empty patches, no nebula, no planets. Clean crisp points, transparent background, no text, no watermark, square.

### 8.3 Planet rim
File `planet-rim.png`, 4096 x 1024 (4:1), transparent above the halo. The giant planet curving along the bottom; the hand rests on it and the Vault Shelf slides along it. Stretched to the screen width.

> The top of a giant planet seen from orbit, a wide gentle curve rising to its highest point in the middle of the frame, a thin bright white-blue atmosphere line along the horizon with a soft blue halo above it fading to transparent, the planet body deepening from sky blue #3A7BD5 to navy #0D1B3D with faint horizontal cloud bands, everything above the halo fully transparent. Holo Arcade style: stylised digital painting, crisp horizon, soft gradients, glowing rim light, transparent sky, no text, no watermark, 4:1 panorama.

### 8.4 Ringed planet
File `ringed-planet.png`, 512 x 512, transparent. A distant planet on the right of the sky, behind everything.

> A distant gas giant with a tilted thin ring, violet #6B3FA0 with darker bands, lit from the upper left, a thin teal rim light on the lower right, the ring passing in front of the planet at the bottom and behind it at the top, isolated on a transparent background, soft but crisp. Holo Arcade style: stylised digital painting, crisp clean shapes, subtle glow, transparent background, no text, no watermark, square.

### 8.5 Moon
File `ambient-moon.png`, 256 x 256, transparent. A small moon on the left of the sky.

> A small grey-blue moon with a softly mottled cratered surface, lit from the upper left, a thin teal rim light on the lower right, isolated on a transparent background. Holo Arcade style: stylised digital painting, crisp silhouette, transparent background, no text, no watermark, square.

### 8.6 Asteroid
File `asteroid.png`, 256 x 256, transparent. One rock used three times at different sizes; it turns slowly, so **make it irregular but with no obvious "up"**.

> A single rough irregular asteroid rock, dark grey-brown with a few lighter facets, lit from the upper left, a thin teal rim light on the lower right, no obvious top or bottom, isolated on a transparent background. Holo Arcade style: stylised digital painting, crisp silhouette, transparent background, no text, no watermark, square.

### 8.7 Satellite
File `satellite.png`, 256 x 256, transparent. A small satellite that crosses the sky slowly. Its blinking light is drawn by Unity, so **draw no light on it**.

> A small sci-fi satellite seen from the side, a compact body with two flat solar panel wings and a short antenna, dark metal with teal-blue panel cells, lit from the upper left, a thin teal rim light, no lights, isolated on a transparent background. Holo Arcade style: stylised digital painting, crisp silhouette, transparent background, no text, no watermark, square.

## 9. Prompts: controls

### 9.1 Vault crystal
File `vault-crystal.png`, 512 x 512, transparent. The viewer's Vault on the right of the screen; the Vault value is written over its middle, so **keep the middle darker and calm** where the number sits. The Vault Shelf opens out of it.

> A faceted cut crystal gem in teal #2FE6C4 and deep green-teal, seen from the front, inside a softly glowing round glass bubble, the centre of the gem slightly darker and calm, bright facet highlights on the upper left, isolated on a transparent background, the glow fading to transparent before the edge. Holo Arcade style: stylised digital painting, crisp facets, glowing rim light, transparent background, no text, no numbers, no watermark, square.

### 9.2 Warp ring (End Turn)
File `warp-ring.png`, 512 x 512, transparent. The End Turn control at the bottom right; it turns slowly and END TURN is written over it, so **keep the inside empty**.

> A circular sci-fi warp gate seen from the front, a thin glowing teal #2FE6C4 inner ring, two partial outer arcs, a pair of small forward chevrons at the top of the ring, one small bright spark on the ring, the centre empty and transparent, isolated on a transparent background. Holo Arcade style: crisp clean glowing lines, soft glow, transparent background, no text, no letters, no watermark, square.

### 9.3 Payment spark (optional)
File `payment-spark.png`, 64 x 64, transparent, **white only** (Unity tints it). A soft glowing dot for trails and bursts. Today's placeholder already works; replace it only if you want a softer shape.

> A single soft round glowing dot, white, bright centre fading smoothly to transparent, isolated on a transparent background, no text.

## 10. Images that are not drawn

- **Orbit map images** (`orbit-ring.png`, `planet-dot.png`, `planet-ring.png`, `node-star.png`, `addon-mark.png`): the orbit map leaves the game in v0.7.7, so do not draw them. The v0.7.7 tickets remove them or keep them only where the code still needs a simple shape.
- **The glass of the Holo Floor**, its reflections and its fading edge: drawn by Unity.
- **The Vault Shelf, the Payment Ledger, the Comm Pods and their drawers**: drawn by Unity from shared UI shapes and the card faces.
- **Comets and the horizon glow**: drawn by Unity from the payment spark.

## 11. Import notes (for Claude and the repo owner)

- Overwrite the placeholder at the same path; keep the file name. The `.meta` stays, so the sprite references stay valid.
- Import settings stay as they are (Sprite, Single, no mip maps). For a file delivered larger than the placeholder, Claude raises the Max Size (2048 for the floor nebula and the planet rim, 4096 for the space background) and updates `docs/art-list.md`.
- After overwriting, do not run "Regenerate Placeholders" expecting a change: it skips final art by design (it compares against `placeholder-manifest.txt`).
- Note the tool and the date of each batch in `docs/art/ai-art-sources.md` for the credits screen.

## 12. Turkce kisa rehber

1. Once **kart arkasini** (6.1) uret; stil referansi olarak mevcut `planet.orion.png` gorselini ekle. Sonra **uzay arka planini** (8.1) uret. Bu ikisi diger tum gorsellerin referansidir.
2. Digerlerini uretirken referans gorseli ekle ve promptu aynen yapistir. Promptun son cumlesini (Holo Arcade style...) degistirme.
3. Her prompt icin 4 aday uret, birini sec, bolum 3'teki kontrol listesiyle kontrol et.
4. Gorseli bolum 5'teki **tam dosya adiyla** PNG olarak kaydet ve `Assets/_Project/Art/Placeholders/` icindeki ayni isimli dosyanin **ustune yaz**. Kod ya da sahne degisikligi gerekmez.
5. Saydam gorsellerin kenarini koyu ve acik bir zeminde kontrol et: hale ya da renk sacagi olmamali.
6. Kart arkasinda cerceve cizme (Unity ciziyor), kenarlarda %6 bos birak. Vault kristalinin ve warp halkasinin ortasi sakin kalsin: uzerine sayi ve yazi geliyor.
7. Holo Floor nebulasi (7.1) kartlardan daha koyu ve yumusak olmali; rengini Unity yavasca degistirecek.
8. Hangi aracla, hangi tarihte uretildigini `docs/art/ai-art-sources.md` dosyasina not et (kredi ekrani icin).
