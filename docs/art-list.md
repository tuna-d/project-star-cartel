# Art list

Every image of the game screen ships as a placeholder. The final images are made outside the codebase and swapped in by
replacing the file at the same path (keep the file name, size and format); the sprite slots in the scene keep pointing at
it, so no code changes. Placeholders are plain generated shapes written by `Star Cartel > Build Game Scene`
(`Assets/_Project/Editor/PlaceholderArt.cs`); once a final image replaces one, the generator leaves existing files alone.

Folder of all placeholders: `Assets/_Project/Art/Placeholders/`.

## Orbit Rail (spec #287, ticket #290)

| File | Purpose | Size | Format | Where it appears |
| --- | --- | --- | --- | --- |
| `orbit-ring.png` | The orbit of a Planet Group: a thin ring the Planet dots sit on. Tinted in the Star System's colour, or the accent colour when the system is complete. | 256x256 | PNG, transparent background, white ring so it can be tinted | Behind the dots of every Orbit Rail node |
| `planet-dot.png` | One Planet on an orbit. Tinted filled (Star System colour) or empty (muted). | 64x64 | PNG, transparent background, white disc | On the ring of every Orbit Rail node |
| `node-star.png` | The star that marks a Complete System. Tinted in the accent colour. | 128x128 | PNG, transparent background, white star | Top right of a complete Orbit Rail node |
| `addon-mark.png` | The mark of a Planet Group that carries a Space Station or an Orbital Colony. | 128x128 | PNG, transparent background, white shape | Bottom right of an Orbit Rail node with add-ons |
