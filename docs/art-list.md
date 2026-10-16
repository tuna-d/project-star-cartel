# Art list

Every image of the game screen ships as a placeholder drawn in code. The final images are made outside the codebase
and dropped in without code changes: a sprite with the name given in "Replace by" goes into a `Resources/GameScreen/`
folder (`Assets/_Project/Resources/GameScreen/`), and the screen uses it instead of the placeholder.

Each section belongs to the ticket that added it. Add new sections below, and keep the table columns.

## Player Orbs (#292)

| Image | Purpose | Where it appears | Size | Format | Replace by |
| --- | --- | --- | --- | --- | --- |
| Player Orb body | The sphere of an opponent's orb; tinted per seat, so it should be light and neutral. Also drawn larger and softer behind the orb of the player whose turn it is, as its pulsing glow. | Top of the game screen, one per opponent | 256 x 256, transparent corners | PNG, white or light grey with shading, sRGB | `GameScreen/PlayerOrb` |
| Orbit ring | The small orbit of one Planet Group: a thin ring, tinted by its Star System (accent colour when complete). | Under each Player Orb, one per Planet Group and one for the Unassigned Rogue Planets | 128 x 128, transparent | PNG, white ring, sRGB | `GameScreen/OrbitRing` |
| Planet dot | One Planet on an orbit; filled in the Star System colour when the Planet is held, faint when it is still missing. | On the orbit ring, one per Planet the Star System needs | 32 x 32, transparent | PNG, white disc, sRGB | `GameScreen/PlanetDot` |

The complete-system glow behind an orbit reuses the Player Orb body.
