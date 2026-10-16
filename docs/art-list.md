# Art list

Every image of the game screen (Orbit Rail, Player Orbs) ships as a placeholder PNG in
`Assets/_Project/Art/Placeholders/`. The scene builder (`PlaceholderArt`, run by `GameSceneBuilder`) writes a missing
placeholder once and never overwrites an existing file, and wires each image into `ScreenRenderer` through a serialized
sprite field. To use final art, overwrite the PNG at the same path with the same file name (keep the import settings:
Sprite, Single, no mip maps). The Sprite reference stays valid because the file keeps its GUID, so no code or scene
change is needed. Both the Orbit Rail nodes and the Player Orbs use these same images.

Each section belongs to the ticket that added it. Add new sections below, and keep the table columns.
`ArtListTests` checks that every placeholder file is listed here with its real size.

## Orbit Rail (spec #287, ticket #290)

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `orbit-ring.png` | The orbit of a Planet Group: a thin ring the Planet dots sit on. Tinted in the Star System's colour, or the accent colour when the system is complete. Also used for the small orbits of the Player Orbs. | 256x256 | PNG, transparent background, white ring so it can be tinted | Behind the dots of every Orbit Rail node; under each Player Orb | Overwrite `Art/Placeholders/orbit-ring.png` |
| `planet-dot.png` | One Planet on an orbit. Tinted filled (Star System colour) or empty (muted). Also used on the Player Orbs' small orbits. | 64x64 | PNG, transparent background, white disc | On the ring of every Orbit Rail node and of every orbit under a Player Orb | Overwrite `Art/Placeholders/planet-dot.png` |
| `node-star.png` | The star that marks a Complete System. Tinted in the accent colour. | 128x128 | PNG, transparent background, white star | Top right of a complete Orbit Rail node | Overwrite `Art/Placeholders/node-star.png` |
| `addon-mark.png` | The mark of a Planet Group that carries a Space Station or an Orbital Colony. | 128x128 | PNG, transparent background, white shape | Bottom right of an Orbit Rail node with add-ons | Overwrite `Art/Placeholders/addon-mark.png` |

## Player Orbs (spec #287, ticket #292)

The orbits under a Player Orb reuse the orbit ring and planet dot images from the Orbit Rail section.

| File | Purpose | Size | Format | Where it appears | How to replace |
| --- | --- | --- | --- | --- | --- |
| `player-orb.png` | The sphere of an opponent's orb; tinted per seat, so it should be light and neutral. Also drawn larger and softer behind the orb of the player whose turn it is (its pulsing glow) and behind the orbit of a Complete System. | 256x256 | PNG, transparent corners, white or light grey with shading | Top of the game screen, one per opponent | Overwrite `Art/Placeholders/player-orb.png` |
