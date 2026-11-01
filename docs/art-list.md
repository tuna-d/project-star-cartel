# Art list

Every image of the game screen (Planet Horizon, Vault, Move Log, Comm Pods) ships as a placeholder PNG in
`Assets/_Project/Art/Placeholders/`. The scene builder (`PlaceholderArt`, run by `GameSceneBuilder`) writes a missing
placeholder once and never overwrites an existing file, and wires each image into the screen (`ScreenRenderer`,
`PlanetHorizon` or the scene itself) through a serialized sprite field. To use final art, overwrite the PNG at the same path with the same file name (keep the import settings:
Sprite, Single, no mip maps). The Sprite reference stays valid because the file keeps its GUID, so no code or scene
change is needed. Rebuild the game scene
(Star Cartel → Build Game Scene) only after adding a new placeholder, never to pick up a replaced image.

## Regenerating placeholders

Star Cartel → Regenerate Placeholders rewrites the placeholder images with the current generator, so an improved
placeholder reaches an existing checkout. It never touches final art: the generator records a SHA-256 hash of every
file it writes in `Assets/_Project/Editor/placeholder-manifest.txt` (one `<hash> <path>` line per file). Regenerating
rewrites a file only if it is missing or its hash still matches the manifest (still our placeholder). A file with a
different hash, or an existing file without a manifest entry, counts as final art and is skipped. The bytes are
overwritten in place, so the file keeps its `.meta` (GUID and import settings) and the sprite references in the game
scene stay valid. Replacing a placeholder with final art needs no extra step: overwrite the PNG, and regenerating leaves
it alone. Commit the manifest after regenerating.

Each section belongs to the ticket that added it. Add new sections below, and keep the table columns.
`ArtListTests` checks that every placeholder file is listed here with its real size.

## Holo Floor (spec #346, tickets #353 and #354)

The Holo Floor replaced the orbit map in v0.7.7, and its placeholders (`orbit-ring.png`, `planet-dot.png`,
`planet-ring.png`, `node-star.png`, `addon-mark.png`) left the game with it. The simple shapes the rest of the screen
still uses (a disc, a thin ring, a thick ring and a star) are drawn in code (`Surfaces`) and need no art. The dark glass
over the nebula and the reflection of each column are drawn in code too.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |

## Comm Pods (spec #287, ticket #292)

Comm Pod avatars use the code-drawn thin ring for their three arcs and the disc for their seat-coloured letter badge. Their mini cards and portrait chips are drawn with shared UI shapes.

## Planet Horizon (spec #287, ticket #289)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `space-background.png` | Deep space with layered nebulae, stretched over the whole screen behind everything: a soft dim blue glow toward the upper left, a soft dim purple glow toward the right, a near-black navy lane through the middle so the HUD text stays readable, no stars (the star tile adds those). | 3840x2160 | PNG, opaque | Full screen, both layouts, reaching past the safe area | Overwrite `Art/Placeholders/space-background.png` |
| `stars.png` | A dense field of stars, drawn twice at two scales over the background; the near layer twinkles unless Reduce Motion is on. Mostly small, dim stars, with a few bright ones that have a soft glow and a few with cross spikes, in white, pale blue, teal and violet. | 1024x1024 | PNG, transparent background, tiles seamlessly (imported with Repeat wrap) | Full screen over the background | Overwrite `Art/Placeholders/stars.png` |
| `planet-rim.png` | The giant planet curving along the bottom, its horizon glowing; the hand rests on it. Stretched to the screen width and 40 % of the screen height in landscape, 29 % in portrait. A large, thick curve with an atmospheric halo. | 4096x1024 source; 2048x512 imported | PNG, transparent above the halo | Bottom of the screen, behind the hand, both layouts | Overwrite `Art/Placeholders/planet-rim.png` |
| `card-back-emblem.png` | The planet-and-ring emblem shown faint grey inside the dashed outline of an empty discard pile. | 256x256 | PNG, transparent background, white or light grey | Middle of the empty discard pile | Overwrite `Art/Placeholders/card-back-emblem.png` |
| `warp-ring.png` | The End Turn control: a thin glowing teal inner ring, twin forward arrows, two partial outer arcs and a bright spark. END TURN is overlaid as text. | 512x512 | PNG, transparent background, already coloured | Bottom right in landscape; above the hand on the right in portrait | Overwrite `Art/Placeholders/warp-ring.png` |

## Vault (spec #287, ticket #293)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |

## Move Log (spec #327, ticket #333)

The pill, list icon, newest entry, unread badge and full log use shared UI shapes and text, with no image assets.

## Payment Ledger (spec #287, ticket #300; Payment Ledger since #357)

The panel itself, its rows and the cards in it use the shared panel surface and the card faces and need no image. Each player badge reuses the seat-coloured letter avatar.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `payment-spark.png` | A soft glowing dot. Tinted in the accent colour, it is left along the path of the payment cards flying to their receiver (the trail) and thrown out where they land (the burst). Reduce Motion leaves both out. | 64x64 | PNG, transparent background, white soft-edged dot | Behind the cards flying from the Payment Ledger to the receiver's Vault or Planet Groups | Overwrite `Art/Placeholders/payment-spark.png` |

System Invasion draws its moving Complete System with the code-drawn ring, disc and star, and the payment spark sprite for its optional trail. It adds no image assets.

Planet Swap reuses the card ghosts, the payment spark sprite for its optional trails and the code-drawn star for a lost star. It adds no image assets.

Spy Satellite draws its satellite and beam from the existing rounded sprite and the payment spark sprite for the trail. It adds no image assets.

## Ambient sky (spec #327, ticket #335)

Decorations stay behind all controls in both layouts. Reduce Motion freezes the asteroids, comets and satellite, including its blinking light; every picture stays visible. Comet trails and the horizon glow reuse the soft `payment-spark.png` shape.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `ringed-planet.png` | Distant planet with a tilted ring, tinted violet. | 512x512 | PNG, transparent background | Right side of the sky behind the game screen | Overwrite `Art/Placeholders/ringed-planet.png` |
| `ambient-moon.png` | Small, softly lit moon with a mottled surface. | 256x256 | PNG, transparent background | Left side of the sky | Overwrite `Art/Placeholders/ambient-moon.png` |
| `asteroid.png` | Rough rock, reused for three slowly drifting and turning asteroids. | 256x256 | PNG, transparent background | Edges of the sky around the Holo Floor | Overwrite `Art/Placeholders/asteroid.png` |
| `satellite.png` | Small satellite with solar panels and an antenna; its light is a separate layer. | 256x256 | PNG, transparent background | Passing slowly between the Comm Pods and banner | Overwrite `Art/Placeholders/satellite.png` |
| `ship-fighter.png` | Cartel fighter. | 256x128 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-fighter.png` |
| `ship-raider.png` | Pirate raider. | 256x128 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-raider.png` |
| `ship-cruiser.png` | Neutral cruiser. | 512x256 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-cruiser.png` |
| `ship-interceptor.png` | Cartel interceptor. | 256x128 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-interceptor.png` |
| `ship-bomber.png` | Cartel bomber. | 256x128 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-bomber.png` |
| `ship-corvette.png` | Cartel corvette. | 512x256 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-corvette.png` |
| `ship-drone.png` | Pirate drone. | 128x64 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-drone.png` |
| `ship-gunship.png` | Pirate gunship. | 512x256 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-gunship.png` |
| `ship-scout.png` | Neutral scout. | 128x64 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-scout.png` |
| `ship-carrier.png` | Neutral carrier. | 1024x512 | PNG, transparent background | Sky traffic | Overwrite `Art/Placeholders/ship-carrier.png` |

## Card back (spec #346, ticket #348)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `card-back.png` | A planet-and-ring emblem on a navy field, with a calm margin and no baked border; cyan border, rounded corners and glow are drawn in code. | 750x1050 | PNG, opaque | Deck, cards flying from the deck and Handoff Screen | Overwrite `Art/Placeholders/card-back.png`; see art book 6.1 |

## Vault door and Horizon Arena (spec #407, ticket #422)

The painted art for v0.7.7.3, with the prompts in `docs/art/game-screen-art-book.md` 9.1 and `docs/art/visual-prompt-book.md` section 10. The files arrive with the art tickets (#423 vault door, #424 menu layers); until then the Vault door is drawn in code and the main menu scene runs on the placeholders its ticket (#421) adds. The placeholder manifest gains an entry only when the generator writes a file, so this section adds none. Menu layers live in `Art/Menu/`, not in `Art/Placeholders/`; the vault door goes to `Art/Placeholders/`. The two full-frame menu layers keep their old names, so overwriting them keeps their GUIDs; the old `Art/Menu/menu.mid.png` is retired with the scene rebuild (#421).

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `vault-door.png` | Round vault door, polished rim, four bolts, engraved dial ring, **empty dark centre**; the Crystal total is live text over it. | 512x512 | PNG, transparent background | The viewer's Vault icon (about 130 x 130) | Save as `Art/Placeholders/vault-door.png`; see art book 9.1 |
| `menu.bg.png` | Nebula background with its own stars, teal at the left, magenta and violet at the right, a calm dark centre. | 2880x1620 | PNG, opaque | Full-screen main menu background, slowest layer | Overwrite `Art/Menu/menu.bg.png`; see visual prompt book 10.1 |
| `menu.station.png` | Far space station, a thin ring with a spine and hub (beacons are drawn by Unity). | 512x256 | PNG, transparent background | Main menu, upper left, about 220 x 110 | Save as `Art/Menu/menu.station.png`; see 10.2 |
| `menu.gasgiant.png` | Banded violet gas giant with a tilted ring that passes behind its top and in front of its bottom. | 1280x800 | PNG, transparent background | Main menu, upper right, about 640 x 400 | Save as `Art/Menu/menu.gasgiant.png`; see 10.3 |
| `menu.moon.png` | Cratered pale grey moon. | 512x512 | PNG, transparent background | Main menu, left, about 104 x 104 | Save as `Art/Menu/menu.moon.png`; see 10.4 |
| `menu.horizon.png` | The glowing horizon planet: rim light, atmosphere, aurora and warm city lights on the night side. | 4096x1024 | PNG, transparent above the glow | Bottom of the main menu, 1.5 times the screen width | Save as `Art/Menu/menu.horizon.png`; see 10.5 |
| `menu.fg.png` | Dark out-of-focus asteroids in the four corners, centre transparent. | 2880x1620 | PNG, transparent background | Full-screen main menu, nearest layer | Overwrite `Art/Menu/menu.fg.png`; see 10.6 |
