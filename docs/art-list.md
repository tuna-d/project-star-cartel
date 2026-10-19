# Art list

Every image of the game screen (Planet Horizon, Vault, Move Log, Orbit Rail, Player Orbs) ships as a placeholder PNG in
`Assets/_Project/Art/Placeholders/`. The scene builder (`PlaceholderArt`, run by `GameSceneBuilder`) writes a missing
placeholder once and never overwrites an existing file, and wires each image into the screen (`ScreenRenderer`,
`PlanetHorizon` or the scene itself) through a serialized sprite field. To use final art, overwrite the PNG at the same path with the same file name (keep the import settings:
Sprite, Single, no mip maps). The Sprite reference stays valid because the file keeps its GUID, so no code or scene
change is needed. Both the Orbit Rail nodes and the Player Orbs use these same images. Rebuild the game scene
(Star Cartel → Build Game Scene) only after adding a new placeholder, never to pick up a replaced image.

## Regenerating placeholders

Star Cartel → Regenerate Placeholders rewrites the placeholder images with the current generator, so an improved
placeholder reaches an existing checkout. It never touches final art: the generator records a SHA-256 hash of every
file it writes in `Assets/_Project/Editor/placeholder-manifest.txt` (one `<hash> <path>` line per file). Regenerating
rewrites a file only if it is missing or its hash still matches the manifest (still our placeholder). A file with a
different hash, or an existing file without a manifest entry, counts as final art and is skipped. The bytes are
overwritten in place, so the file keeps its `.meta` (GUID and import settings) and the sprite references in the game
scene stay valid. Replacing a placeholder with final art needs no extra step: overwrite the PNG, and regenerating leaves
it alone. `move-log-signal.png` is not generated, so it is not in the manifest. Commit the manifest after regenerating.

Each section belongs to the ticket that added it. Add new sections below, and keep the table columns.
`ArtListTests` checks that every placeholder file is listed here with its real size.

## Orbit Rail (spec #287, ticket #290)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `orbit-ring.png` | The orbit of a Planet Group: a thin ring the Planet dots sit on. Tinted in the Star System's colour, or the accent colour when the system is complete. Also used for the small orbits of the Player Orbs. | 256x256 | PNG, transparent background, white ring so it can be tinted | Behind the dots of every Orbit Rail node; under each Player Orb | Overwrite `Art/Placeholders/orbit-ring.png` |
| `planet-dot.png` | One Planet on an orbit. Tinted filled (Star System colour) or empty (muted). Also used on the Player Orbs' small orbits. | 64x64 | PNG, transparent background, white disc | On the ring of every Orbit Rail node and of every orbit under a Player Orb | Overwrite `Art/Placeholders/planet-dot.png` |
| `planet-ring.png` | A Planet the Star System still needs: an empty ring on the orbit, tinted in the Star System's colour. Its middle must be transparent. | 64x64 | PNG, transparent background, white ring (thick, about a third of the radius) so it can be tinted | On the ring of every Orbit Rail node, one per missing Planet | Overwrite `Art/Placeholders/planet-ring.png` |
| `node-star.png` | The star that marks a Complete System. Tinted in the accent colour. | 128x128 | PNG, transparent background, white star | Top right of a complete Orbit Rail node | Overwrite `Art/Placeholders/node-star.png` |
| `addon-mark.png` | The mark of a Planet Group that carries a Space Station or an Orbital Colony. | 128x128 | PNG, transparent background, white shape | Bottom right of an Orbit Rail node with add-ons | Overwrite `Art/Placeholders/addon-mark.png` |

## Player Orbs (spec #287, ticket #292)

The orbits under a Player Orb reuse the orbit ring and planet dot images from the Orbit Rail section.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `player-orb.png` | Neutral sphere with smooth baked normal lighting, an upper-left highlight and a softly fading silhouette, tinted per seat. The surrounding soft glow and tilted ring are separate UI layers. Final replacement art supplies its own shading and silhouette and is shown directly, without a runtime surface shader. | 256x256 | PNG, transparent corners, white or light grey with smooth shading | Top of the game screen, one per opponent; also reused in payment rows | Overwrite `Art/Placeholders/player-orb.png` |

## Planet Horizon (spec #287, ticket #289)

The three Complete Systems stars in the HUD reuse `node-star.png` from the Orbit Rail section, tinted per Complete System.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `space-background.png` | Deep space with layered nebulae, stretched over the whole screen behind everything: a soft dim blue glow toward the upper left, a soft dim purple glow toward the right, a near-black navy lane through the middle so the HUD text stays readable, no stars (the star tile adds those). Final art must look the same and be at least this size. | 2048x1152 | PNG, opaque | Full screen, both layouts, reaching past the safe area | Overwrite `Art/Placeholders/space-background.png` |
| `stars.png` | A dense field of stars, drawn twice at two scales over the background; the near layer twinkles unless Reduce Motion is on. Mostly small, dim stars, with a few bright ones that have a soft glow and a few with cross spikes, in white, pale blue, teal and violet. | 512x512 | PNG, transparent background, tiles seamlessly (imported with Repeat wrap) | Full screen over the background | Overwrite `Art/Placeholders/stars.png` |
| `planet-rim.png` | The giant planet curving along the bottom, its horizon glowing; the hand rests on it. Stretched to the screen width and 40 % of the screen height in landscape, 29 % in portrait. A large, thick curve: a bright, thin white-blue atmosphere band along the horizon with a soft blue halo above it, and a body that deepens from sky blue to navy with faint cloud bands. Final art must look the same and be at least this size. | 2048x512 | PNG, transparent above the halo | Bottom of the screen, behind the hand, both layouts | Overwrite `Art/Placeholders/planet-rim.png` |
| `portal.png` | The draw pile as a glowing teal/violet conic portal with a dark centre. Spins slowly even under Reduce Motion; its glow pulses only with full motion. The draw count stays separate and upright. | 512x512 | PNG, transparent background, already coloured | Left above the rim in landscape; in the row above the rim in portrait | Overwrite `Art/Placeholders/portal.png` |
| `moon.png` | The discard pile as a dim moon showing the number of discards; touching it opens the whole pile. | 256x256 | PNG, transparent background | Right above the rim in landscape; next to the portal in portrait | Overwrite `Art/Placeholders/moon.png` |
| `warp-ring.png` | The End Turn control: a thin glowing teal inner ring, twin forward arrows, two partial outer arcs and a bright spark. END TURN is overlaid as text. | 512x512 | PNG, transparent background, already coloured | Bottom right in landscape; above the hand on the right in portrait | Overwrite `Art/Placeholders/warp-ring.png` |

## Vault (spec #287, ticket #293)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `vault-crystal.png` | The viewer's Vault as a faceted teal cut crystal inside a glowing glass bubble, with only the Vault value over its middle; it is also the Vault Drop Zone. The image keeps its circular proportions in both layouts. The drawer of Vault cards uses the shared panel surface and needs no image. | 512x512 | PNG, transparent background, already coloured | Right side in landscape; in the row above the rim in portrait | Overwrite `Art/Placeholders/vault-crystal.png` |

## Move Log (spec #287, ticket #294)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `move-log-signal.png` | Signal waves on the closed Move Log bubble, above its LOG label. The newest-entry toast and the open Move Log are text on the shared panel surface and need no image. | 128x128 | PNG, transparent background | Left side in landscape; top right in portrait | Overwrite `Art/Placeholders/move-log-signal.png` |

## Payment panel (spec #287, ticket #300)

The panel itself, its rows and the cards in it use the shared panel surface and the card faces and need no image. The player orb in each row reuses player-orb.png from the Player Orbs section.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `payment-spark.png` | A soft glowing dot. Tinted in the accent colour, it is left along the path of the payment cards flying to their receiver (the trail) and thrown out where they land (the burst). Reduce Motion leaves both out. | 64x64 | PNG, transparent background, white soft-edged dot | Behind the cards flying from the payment panel to the receiver's Vault or Planet Groups | Overwrite `Art/Placeholders/payment-spark.png` |

System Invasion reuses the existing orbit ring, Planet dot and completion star sprites for its moving Complete System, and the payment spark sprite for its optional trail. It adds no image assets.

Planet Swap reuses the card ghosts, the payment spark sprite for its optional trails and the completion star sprite for a lost star. It adds no image assets.

Spy Satellite draws its satellite and beam from the existing rounded sprite and the payment spark sprite for the trail. It adds no image assets.
