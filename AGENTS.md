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
When implementing a spec as a subagent, follow "As an implement-spec subagent" below.

## Working on a ticket

1. Read the issue (`gh issue view <number> --repo tuna-d/project-star-cartel`) and any
   spec it links to.
2. Branch off the latest `development` (this form also works in a worktree):

       git fetch origin
       git checkout -b ticket/<issue-number>-<short-slug> origin/development

3. Use TDD by default (`/tdd` if the skill is installed): write a failing test,
   implement the behavior to make it pass, then refactor while keeping tests green.
   Writing and running the required tests is part of the authorized ticket work;
   proceed without asking the owner whether to use TDD, write tests, or run them.
4. Run the tests through `tools/unity.ps1` (see `CLAUDE.md`, "Çalışma") before opening
   the PR and report the result honestly. It does not work while the Unity Editor has
   this checkout open: ask the repo owner to close it, and leave launching the Editor to
   them.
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

## As an implement-spec subagent

When the brief says you are a subagent of `/implement-spec`, the orchestrator (Claude)
owns branches, PRs, merges and issue closing. You build one ticket:

1. Work in your worktree on its temporary branch, based on the integration branch the
   brief names. Merge the integration branch tip into your branch before reporting done.
2. Use TDD. Get the Library with `tools/provision-library.ps1` as the brief says. Run
   your ticket's tests plus the classes `tools/affected-tests.ps1` lists, through
   `tools/unity.ps1`; the orchestrator runs the full suite.
3. Skip "Finishing a ticket": open no PR, merge nothing, close no issue.
4. Review: if the ticket has `needs-claude-review`, skip it. Otherwise review your own
   diff against the ticket and `CODING_STANDARDS.md` and fix what you find; you cannot
   start the subagents `/code-review` needs.
5. Report in your final message: what changed and where, decisions, open points, the
   actual test results (including failures or tests that could not run).
6. Stuck (spec gap, ADR or `docs/rules.md` conflict, test red after two attempts, design
   choice with several reasonable answers): stop and say what is missing.

## Scope

- Do only what the ticket asks. Anything out of scope that you notice goes into the
  PR description as a note.
- Edit `CLAUDE.md`, `AGENTS.md`, `docs/rules.md` or ADRs only when the ticket asks.
