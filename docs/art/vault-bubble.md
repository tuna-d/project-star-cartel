# Vault placeholder art

| Asset | Purpose | Size and format | Placement and replacement |
| --- | --- | --- | --- |
| Vault crystal bubble | Crystal bubble behind the readable Vault total; also the Vault Drop Zone. | 128 × 128 transparent RGBA PNG sprite; preserve clear central space for the value and Cut Gem. | Right side in landscape, row above the rim in portrait. `VaultCrystal.Placeholder` supplies the procedural placeholder. Place the final image at `Assets/_Project/Resources/GameScreen/VaultCrystal.png`, imported as Sprite (2D and UI), to replace it without code changes. A serialized ScreenRenderer sprite override is also supported. |

The drawer uses the existing glass surface and fonts. It needs no additional image. The total uses the existing Cut Gem text sprite.

