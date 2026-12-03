# Main menu Command deck evidence (#399)

Compare with [the selected mockup](../frames/menu-command-deck.jpg) and `index22.html`, tab 2, panel B, crew size B.

| Crew size | Landscape (1920 x 1080) | Portrait (1080 x 2340) |
| --- | --- | --- |
| 2 | [Capture](command-deck-landscape.png) | [Capture](command-deck-portrait.png) |
| 5 | [Capture](command-deck-five-landscape.png) | [Capture](command-deck-five-portrait.png) |

Captured from the MainMenu scene with `StarCartel.Tests.MenuScreenshotTool` in Unity 6000.3.19f1. The Editor's developer settings remain visible beside the Command deck in landscape and below it in portrait; release builds omit them and centre the Command deck. Five crew cards use three compact rows so the Turn Clock and LAUNCH remain inside the panel.

The explicit screenshot test renders both aspect ratios without changing the desktop resolution. Run it with graphics enabled (no `-nographics`):

```powershell
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter StarCartel.Tests.MenuScreenshotTool -testResults Logs/TestResults-399-screenshots.xml
```

The four captures are written under `Logs/` as `menu-landscape.png`, `menu-portrait.png`, `menu-five-landscape.png` and `menu-five-portrait.png`.
