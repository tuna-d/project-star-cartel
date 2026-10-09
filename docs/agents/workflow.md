# Ticket workflow

How Claude finishes a ticket, handles a Codex PR, and runs `/implement-spec`. Branch
and merge-approval basics are in `CLAUDE.md` ("Working on tickets").

## When a ticket is done

For a ticket Claude implemented, once the PR is open:

1. **Summary.** Write the repo owner a summary in Turkish of what was done for the
   ticket: what changed, where, and anything notable (decisions, trade-offs, open
   points). Never skip it.
2. **Merge and close.** Don't ask a merge question. Merge the PR into `development`,
   then close the ticket's issue with `gh issue close <number>`. Merging into
   `development` does not close the issue by itself, since GitHub only auto-closes on
   merges into the default branch. Tell the repo owner once it is merged.

## After reviewing a Codex PR

For a Codex PR, Codex writes the Turkish summary and stops; the repo owner then tests
it, or asks Claude to review it when the ticket has `needs-claude-review`. After that
review, ask the merge question with `AskUserQuestion`: one question with exactly these
three options, so they pick one instead of typing an answer:

1. **Merge and close the issue.** Merge the PR into `development`, then close the
   ticket's issue with `gh issue close <number>`, as above.
2. **I'll test it first.** The repo owner tests the branch in the Unity Editor (there
   is no dev server to start). Tell them which branch to check out and, if relevant,
   which scene to open or which EditMode tests to run. Then show an interactive
   checklist with `show_widget` (load it with `read_me` first). List the concrete
   things to check for this ticket, taken from its acceptance criteria and what the
   change touches, one checkbox each. When every box is ticked, the widget calls
   `sendPrompt` with a message saying all checks passed, and that message is the
   go-ahead: merge the PR and close the issue as in option 1. Until then, do nothing.
   If the owner reports a problem instead, fix it on the same branch and ask the
   three-option question again.
3. **I'll merge it myself.** Do nothing more for this ticket, not merge, not close, not
   follow up, until the repo owner gives a new instruction.

## Implementing a spec

When running `/implement-spec`, these rules apply on top of the skill:

1. **Scope.** Implement only the spec's `ready-for-claude` tickets. Skip
   `ready-for-codex` tickets; Codex builds those on their own branches and PRs when the
   repo owner starts them.
2. **Branches.** The integration branch is `spec/<spec-issue-number>-<short-slug>`, cut
   from `development`. This replaces the per-ticket `ticket/...` branches and PRs;
   implementer worktree branches are temporary and deleted at the end.
3. **Codex blockers.** Keep working every Claude ticket that is not blocked. When the
   only tickets left are blocked by an open Codex ticket, stop and list the waiting
   Claude tickets with the Codex tickets blocking them, then wait for the repo owner's
   go-ahead.

   The same applies in reverse. Before stopping, check whether any open `ready-for-codex`
   ticket of the spec is blocked by a Claude ticket that is already done. Codex branches
   off `development`, so it cannot see work that only lives on the integration branch.
   If so, open an interim PR from the integration branch into `development` with the
   finished Claude tickets, run the code review on it, merge it without asking, and
   close those tickets. Keep the integration branch and continue from `development`
   afterwards. Tell the repo owner which Codex tickets are now unblocked.
4. **Resuming.** On the go-ahead, check with `gh` that the Codex ticket's PR is merged
   into `development`. If it is, merge `development` into the integration branch and
   continue. If not, say so and keep waiting.
5. **Getting stuck.** Don't guess. If an implementer hits a gap or contradiction in the
   spec, a conflict with an ADR or `docs/rules.md`, a test that stays red after two
   attempts, or a design choice with more than one reasonable answer, ask the repo
   owner, naming the ticket and the options briefly. Unrelated tickets keep going
   meanwhile.
6. **Model choice is the orchestrator's.** Give each subagent the cheapest model that
   can do its job safely:
   - Light work (exploration, mechanical well-specified tickets, merges): Haiku 5.5
     (Agent tool `model: "haiku"`).
   - Default for implementers and review fixes: Sonnet 5.5.
   - Opus only with the repo owner's approval: before starting, list the tickets that
     need it with a one-sentence reason each and wait. Ask again before moving a ticket
     to Opus after it fails twice on Sonnet.
   - Subagents inherit the session's effort level; don't change it.
7. **Finishing.** Open one PR from the integration branch into `development` that lists
   the spec issue and every Claude ticket it implements. After the code review, merge it
   without asking, then close the implemented Claude tickets with `gh issue close`, and
   the spec issue too unless a Codex ticket of the spec is still open.
8. **Summary.** End with one short Turkish summary as bullet points: what each ticket
   did, decisions, open points, skipped Codex tickets. Keep it brief.
