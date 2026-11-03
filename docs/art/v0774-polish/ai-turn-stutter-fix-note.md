# Fix note: stutter on AI turns (v0.7.7.4, Windows build)

Date: 2026-11-03. Diagnosis only; no code was changed. Line numbers are from that day.

## Symptom
The game hitches slightly while an AI Player plays. It hitches once per AI step and repeats at the AI Step Delay interval.

## Causes (most important first)

### 1. Every AI step tears down and rebuilds the whole game screen (main cause)
- `GameScreen.Act` → `Show()` → `ScreenRenderer.Render` → `ShowGame` clears these areas with `Ui.Clear` (`SetActive(false)` + `Destroy`) every time: `tableArea`, `handArea`, `commPodsArea`, `commPodDrawersArea`, `drawPileArea`, `discardPileArea`, `overlayArea`, `playsArea`. Then it creates every card again with `Instantiate(cardPrefab)` (`ScreenRenderer.cs:1331`, `:1442`).
- `Show()` also calls `Canvas.ForceUpdateCanvases()` (`GameScreen.cs:436`), which rebuilds every TMP mesh and the layout synchronously in that frame.
- One AI step triggers this full rebuild at least **twice**: once in `Act(_session.StepAI)`, once in `OnPlaybackFinished` → `Show()` after the events. On Hard AI it is **three times**, because of `BeginAIThinking`. An AI turn draws 2 cards, plays 3 and ends, so the screen is rebuilt about 10-15 times per turn, each time dozens of card prefabs, Images and TMP objects. The result is a CPU spike followed by `Destroy`/GC garbage.
- A Human Player's turn runs the same path, but there it hides behind the click and drag animations. On AI turns the rebuilds come back to back on their own, so they show.

### 2. The AI decision is computed on the main thread, in the same frame
- `HotSeatSession.StepAI` (`Interaction/HotSeatSession.cs:653`) calls `policy.Decide(...)` synchronously.
- Measured (`[AI timing]` lines in `Logs/*.log`, in the Editor, NormalPolicy, n=21): mean 8.2 ms, max 26.6 ms. 4 of 21 decisions exceed 16.7 ms, the 60 fps frame budget. The expensive ones are usually the first decisions of a game (~16 ms); later ones take ~0.3 ms.
- The Windows build uses **Mono** (`scriptingBackend: Standalone: 0`). The first decisions are most likely expensive because of JIT: an AI code path is compiled the first time it runs.
- Hard AI (24 samples × 4 moves × 2-turn play-out) can take hundreds of ms. That freeze is deliberate (with the "thinking" indicator), but it is still a freeze.
- This decision time adds to the rebuild of cause 1 in the same frame.

### 3. Side factor: moving layers live in the main Canvas
Sky Traffic (`PlanetHorizon.cs:37`, no Canvas of its own), `HorizonAmbient`, `HintPulse` and `CardJuice` sway dirty the main Canvas every frame, so the large, freshly rebuilt Canvas of cause 1 is re-batched every frame. Not the main cause, but it makes the spikes bigger.

## Suggested fixes (measure first, then fix)

**0. Verify (before any fix):** record an AI turn with a Development Build and Autoconnect Profiler. The spike frame should show `GameScreen.Update` → `ScreenRenderer.Render` / `Instantiate`, `Canvas.ForceUpdateCanvases` / TMP mesh rebuild, `HotSeatSession.StepAI`, and `GC.Collect` a few frames later. A development build also writes the `[AI timing]` lines to `Player.log` (`DeveloperTools.Available` = `Debug.isDebugBuild`).

**A. Update in place instead of rebuilding (largest gain)**
- `ScreenRenderer` keeps card views by `CardInstanceId` and reuses them: a new card gets a view, a leaving card's view goes back to a pool, the rest only update position and state.
- A cheaper first step: a per-area pool (`ObjectPool<T>` for `CardView`) instead of `Ui.Clear` + `Instantiate`. The screen is still redrawn every time, but GameObject creation, destruction and the GC they cause are gone.
- Check whether `Canvas.ForceUpdateCanvases()` in `Show()` is needed on every call; it should run only where a measurement is read (`PromptEnd` and the like).
- `OnPlaybackFinished` → `Show()`: when the screen model changed after the events only by unlocking, update only the affected parts instead of a full render (like the split in `ShowTimeLeft`).

**B. Take the AI decision out of the frame**
- Option 1: run `policy.Decide` on a background thread (`Task.Run`) and `Execute` the result on the main thread. GameCore/AI are plain C# and the Player View is a copy, so it looks feasible, but `Game.Determinize`, thread safety of the RNG and determinism must be checked: the seeded RNG may only be used on that thread.
- Option 2 (simpler): a hidden `NormalPolicy.Decide` warm-up call at game start, during the transition from the menu, to pay the JIT cost. Removes the ~16 ms of the first decisions.
- Option 3: switch the Windows build to IL2CPP. No JIT cost and a faster AI overall; longer builds, and the Windows IL2CPP module is needed.

**C. Own Canvases for moving layers**
Separate `Canvas` components (with a `GraphicRaycaster` only where needed) for the `SkyTraffic`, `HorizonAmbient` and `HintPulse` roots and for the hand area. A one-line change, but visual order (sorting) must be checked.

## Suggested order
1. Verify with the Profiler (0).
2. B-2 (JIT warm-up) and C: small, low-risk, quick wins.
3. A: the real fix, but a medium-to-large refactor of `ScreenRenderer` (1969 lines). Its own ticket, with PlayMode regression tests.
4. B-1 only if the Hard AI freeze is also judged a problem.

Spec #433 turned step 1 into a development-build frame-spike log (#446), step 2 into #447 and step 3 into #448; B-1 and B-3 are out of scope.
