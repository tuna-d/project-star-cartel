# Move Log art

| Asset | Purpose and location | Size | Format | Replacement |
|---|---|---|---|---|
| `Assets/_Project/Art/GameScreen/MoveLogSignal.png` | Signal waves on the collapsed Move Log bubble, left in landscape and top right in portrait. | 128 × 128 px | PNG, transparent RGBA, imported as Sprite (2D and UI) | Replace the file at the same path, preserving its `.meta`, and regenerate the Game scene. |

The two-second newest-entry toast is text. The expanded drawer uses the shared UI surface; neither needs separate art.
