# Planet Horizon placeholder art

All images are replaceable placeholders. Import replacements as Sprite (2D and UI), Single, with alpha transparency and no mipmaps. Place them under `Assets/_Project/Resources/GameArt/` with the filenames below (the extension may change). Resources lookup selects the replacement at scene load; no code or scene changes are needed. The Game scene builder owns the structure.

| Image | Purpose and placement | Recommended size | Format |
| --- | --- | --- | --- |
| `planet-rim` | Giant planet horizon behind the hand at the bottom, both layouts | 2048 × 512 | PNG RGBA |
| `portal` | Spinning draw portal above the rim, left in landscape and in the portrait utility row | 512 × 512 | PNG RGBA |
| `moon` | Dim discard moon; touching opens all discards | 512 × 512 | PNG RGBA |
| `complete-system-star` | Three HUD progress stars, tinted per viewer Complete System | 256 × 256 | PNG RGBA |
| `warp-ring` | End Turn control, bottom right in landscape and above the hand in portrait | 512 × 512 | PNG RGBA |

The background uses the existing generated `Surfaces.Table` nebula and `Surfaces.Stars` far/near star tiles from `TableSurface`. The near stars twinkle; Reduce Motion disables twinkling and portal rotation. The HUD's three star sprites light up per viewer Complete System. Their generated five-point silhouettes can be replaced through the same Resources path.

| Existing background layer | Purpose | Recommended size | Format / replacement |
| --- | --- | --- | --- |
| `space-background` | Full screen dark nebula | 2048 × 2048 | PNG RGB; Resources/GameArt/space-background |
| `stars` | Transparent repeating stars, two scales | 512 × 512 | PNG RGBA; Resources/GameArt/stars, Repeat wrap |

Vault art is listed in [vault-bubble.md](vault-bubble.md); Move Log art is listed in [move-log-art.md](move-log-art.md). Later tickets add Orbit Rail, Player Orb and action animation assets.
