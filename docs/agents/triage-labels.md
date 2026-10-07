# Triage Labels

The skills speak in terms of five canonical triage roles. This file maps those roles to the actual label strings used in this repo's issue tracker.

| Label in mattpocock/skills | Label in our tracker | Meaning                                  |
| -------------------------- | -------------------- | ---------------------------------------- |
| `needs-triage`             | `needs-triage`       | Maintainer needs to evaluate this issue  |
| `needs-info`               | `needs-info`         | Waiting on reporter for more information |
| `ready-for-agent`          | `ready-for-claude`   | Fully specified, but the builder must make design decisions: Claude implements |
| `ready-for-agent`          | `ready-for-codex`    | Fully specified, execution only: Codex implements |
| _(project-specific)_       | `needs-claude-review`| Only on `ready-for-codex` tickets: the Codex PR gets a Claude review (`/code-review medium`) before merge |
| `ready-for-human`          | `ready-for-human`    | Requires human implementation            |
| `wontfix`                  | `wontfix`            | Will not be actioned                     |

When a skill mentions a role (e.g. "apply the AFK-ready triage label"), use the corresponding label string from this table.

## Choosing the builder label

When writing a ticket (`to-tickets`), Claude picks the label by asking: will whoever
builds this have to make design decisions, or only carry out a spec?

- `ready-for-codex`: the work is execution. The ticket already states the acceptance
  criteria, the files to touch and the expected behaviour. Examples: UI layout and
  screens, builder scripts, scene and prefab regeneration, text, colours and fonts,
  adding tests around an existing rule, narrow single-module work with a clear spec.
- `ready-for-claude`: the builder has to decide something. Examples: new game rules or
  card effect logic, AI decision logic, architecture or module-boundary changes, work
  spanning several modules, any ticket whose spec has gaps.
- When unsure, label it `ready-for-claude`. Fixing a hard ticket that went to Codex
  costs more than doing an easy one in Claude.

Every ticket gets one line, "Why this label", giving the reason for its label.

Claude adds `needs-claude-review` only to `ready-for-codex` tickets whose PR deserves
a Claude review: changes to `GameCore` or `AI` rule logic, work spanning several
modules, and anything hard to reverse (asmdef, `ProjectSettings`, scene structure).
A `ready-for-claude` ticket never gets it, since Claude builds that one itself. Codex
tickets without it get no Claude review; the repo owner tests them in the Unity Editor.
The owner can still ask for a review of any PR. Use `/code-review medium` at most;
never `ultra`.

Edit the right-hand column to match whatever vocabulary you actually use.
