# Agent instructions (Codex and other non-Claude agents)

`CLAUDE.md` is the project rulebook: read it before starting. Where it conflicts with
this file, `CLAUDE.md` wins. For finishing a ticket, follow "Finishing a ticket" below,
not the Claude-only steps in `docs/agents/workflow.md`.

Reach for the other docs when the ticket needs them: `docs/rules.md` for card values
and rules, `GLOSSARY.md` for names in code and PR text, `docs/agents/` for the issue
tracker and labels.

## Your role

You implement tickets labelled `ready-for-codex`. If a ticket is labelled
`ready-for-claude` or has no role label, stop and say so. If a `ready-for-codex`
ticket needs a design decision it does not cover, stop and say what is missing.
When implementing a spec, follow "Implementing a spec" below.

## Working on a ticket

1. Read the issue (`gh issue view <number> --repo tuna-d/project-star-cartel`) and any
   spec it links to.
2. Branch off the latest `development` (this form also works in a worktree):

       git fetch origin
       git checkout -b ticket/<issue-number>-<short-slug> origin/development

3. Build it test-first (`/tdd` if the skill is installed).
4. Run the tests with the command in `CLAUDE.md` ("Çalışma") before opening the PR and
   report the result honestly. It does not work while the Unity Editor has the project
   open: ask the repo owner to close it, and leave launching the Editor to them.
5. Commit to the ticket branch only and open the PR against `development`, referencing
   the issue.

Commit the `.meta` files Unity creates for files you added; leave the rest of `.meta`
and `Library/` to Unity.

## Finishing a ticket

Once the PR is open, follow these steps in order:

1. Always write a short summary **in Turkish**: what changed and where, notable
   decisions and trade-offs, open points, and the actual test results (including
   failures or tests that could not run). Keep `GLOSSARY.md` terms in English inside
   Turkish sentences. Include the PR link.
2. Run a code review on the PR (`/code-review medium` at most, never `ultra`), fix what
   it raises, and rerun the tests. Mention the review outcome in the summary.
3. If the ticket has `needs-claude-review`, do not merge and do not close the issue.
   Say in the summary that the label is set, give the branch, relevant scenes and
   tests to verify, and stop. The owner has Claude review the PR and merges it.
4. Otherwise, merge the PR into `development` without asking. After confirming the
   merge succeeded, close its issue with
   `gh issue close <number> --repo tuna-d/project-star-cartel`, and tell the owner it
   is merged.

Wait for the owner's instruction before starting the next ticket.

If the owner reports a problem, fix it on the same ticket branch, rerun the relevant
tests, update the PR and repeat the steps above.

## Implementing a spec

When running `/implement-spec` (or implementing a whole spec in one run), these rules
apply on top of the skill. They adapt "Implementing a spec" in
`docs/agents/workflow.md` for Codex:

1. **Scope.** Implement only the spec's `ready-for-codex` tickets. Skip
   `ready-for-claude` tickets; Claude builds those.
2. **Branches.** The integration branch is
   `spec/<spec-issue-number>-<short-slug>-codex`, cut from the latest
   `origin/development`. It replaces per-ticket `ticket/...` branches and PRs.
   Temporary per-ticket branches or worktrees may be merged into the integration
   branch without asking, and are deleted at the end. Merge the integration branch into
   `development` only through the PR in rule 7.
3. **Claude blockers.** Keep working every Codex ticket that is not blocked. When the
   only tickets left are blocked by an open `ready-for-claude` ticket, stop and list
   the waiting Codex tickets with the Claude tickets blocking them, then wait for the
   repo owner's go-ahead.

   The same applies in reverse. Before stopping, check whether any open
   `ready-for-claude` ticket of the spec is blocked by a Codex ticket that is already
   done. Claude branches off `development`, so it cannot see work that only lives on
   the integration branch. If so, open an interim PR from the integration branch into
   `development` with the finished Codex tickets and finish it as in rule 7. Keep the
   integration branch and continue from `origin/development` afterwards. Tell the repo
   owner which Claude tickets are now unblocked.
4. **Resuming.** On the go-ahead, check with `gh` that the Claude ticket's PR is merged
   into `development`. If it is, merge `origin/development` into the integration branch
   and continue. If not, say so and keep waiting.
5. **Getting stuck.** Don't guess. On a gap or contradiction in the spec, a conflict
   with an ADR or `docs/rules.md`, a test that stays red after two attempts, or a design
   choice with more than one reasonable answer, stop and ask the repo owner, naming
   the ticket and the options briefly. Unrelated tickets may keep going meanwhile.
6. **Model choice.** All subagents, including nested subagents, use the orchestrator's
   model and inherit its reasoning level. Spawn them without model or reasoning
   overrides. If the current settings are insufficient, ask the repo owner to change
   the orchestrator's settings, naming the ticket and a one-sentence reason. Ask again
   before escalating a ticket that failed twice.
7. **Finishing.** Open one PR from the integration branch into `development` that lists
   the spec issue and every Codex ticket it implements. Then follow "Finishing a
   ticket" for that single PR: run the code review, then merge it without asking and
   close the implemented Codex tickets with `gh issue close`, and the spec issue too
   unless a Claude ticket of the spec is still open. If any of the implemented tickets
   has `needs-claude-review`, do not merge or close anything: say which ticket has
   the label and stop; the owner has Claude review the PR and merges it. The same goes
   for an interim PR (rule 3).
8. **Summary.** The Turkish summary for a spec is short bullet points: what each ticket
   did, decisions, open points, skipped Claude tickets, actual test results, PR link.

## Scope

- Do only what the ticket asks. Anything out of scope that you notice goes into the
  PR description as a note.
- Edit `CLAUDE.md`, `AGENTS.md`, `docs/rules.md` or ADRs only when the ticket asks.
