# Star Cartel

Star Cartel is a space-themed strategy card game for 2–5 players. Collect Planets, bank Crystals in your Vault, and outmaneuver rivals to complete three different Star Systems before anyone else.

**[Play in your browser](https://tuna-d.itch.io/star-cartel)** · **[Download for Windows](https://github.com/tuna-d/project-star-cartel/releases/latest)**

![A Star Cartel match showing three opponents, two Complete Systems, and a hand of Planet, Action, and Crystal cards](docs/portfolio/gameplay.webp)

*Gameplay from a development build.*

## Gameplay

- Build a crew of local hot-seat players and AI opponents with three difficulty levels.
- Make up to three plays each turn. Build up your Star Systems, use Tax Levies to collect payments, or play Action cards to disrupt a rival's plans.
- Learn the cards and turn structure from **How to Play** in the main menu. The [rules and card reference](docs/rules.md) is written in Turkish.

## How it's built

Built with **Unity 6, C#, URP 2D, and the Unity Input System**.

| Area | Implementation |
| --- | --- |
| [GameCore](Assets/_Project/Scripts/GameCore) | A pure C# rules engine validates commands, advances game state, and emits events for the UI to animate. Seeded randomness makes matches reproducible in tests. |
| [AI](Assets/_Project/Scripts/AI) | Easy and Normal score legal moves with a heuristic. Hard samples possible hidden hands and deck orders, then uses Monte Carlo rollouts to compare moves. Each bot starts from its own Player View. |
| [Presentation](Assets/_Project/Scripts/Presentation) | A uGUI and TextMeshPro interface handles drag-to-play, card inspection, event playback, and landscape and portrait layouts. |
| [Tests](Assets/_Project/Tests) | NUnit Edit Mode tests exercise rules and AI. Unity Play Mode tests cover interactions through the UI. |

Read the design notes for the [command-driven rules engine](docs/adr/0001-gamecore-as-command-driven-state-machine.md) and [AI opponents](docs/adr/0003-ai-players-heuristic-and-determinized-search.md).

## Run from source

1. Install **Unity 6000.3.19f1** with Unity Hub and enable **Git LFS** with `git lfs install`.
2. Clone `https://github.com/tuna-d/project-star-cartel.git` and open the repository root in Unity Hub.
3. Open `Assets/_Project/Scenes/Splash.unity` and enter Play Mode.

Run the Edit Mode and Play Mode suites from **Window → General → Test Runner**. The `main` branch tracks the stable Windows release. Active work is on [`development`](https://github.com/tuna-d/project-star-cartel/tree/development).

Star Cartel is an independent project inspired by the set-collection mechanics of Monopoly Deal. See the in-game **Credits** for third-party assets and tools.
