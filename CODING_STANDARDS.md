# Coding standards

Read during review, on top of the architecture rules in `CLAUDE.md` and the names in `GLOSSARY.md`. Rules a tool
can check live in the tool instead: the Unity null trap (`??` and `?.` on a `UnityEngine.Object`) is a compile error
through `Assets/Default.ruleset`.

## PlayMode tests

- **Wait on state, not on frames.** A test waits until what it checks has happened: the Table is rendered, the
  animation has ended, the scene has loaded and the object exists. A fixed number of `yield return null` or a fixed
  time is a race that passes on one machine and fails on a slower load. To measure a motion, watch it from the first
  frame its object exists (for example track the lowest point a rising object reaches), not from one frame after load.
- **A test pins one expected state.** An assertion like `A || B` that holds in every state the code can reach checks
  nothing; assert the state the scenario must be in.
- **When a change removes or renames something, tests elsewhere follow it.** A test outside the ticket's own classes
  that still expects the old object, name or count is part of the change (`tools/affected-tests.ps1` lists them).

## Presentation

- **Layout grows with the type.** A text box sized as a constant breaks when the design-system type scale changes;
  size it from the text's preferred size, or give it the room the larger type needs, and keep text at its token size.
