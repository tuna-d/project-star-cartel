export const meta = {
  name: 'star-cartel-pipeline',
  description: 'Star Cartel ticket pipeline: pick the next ticket, build it with a worker (or take over its Codex PR), branch, commit and gate it, review needs-claude-review tickets (dry-run only)',
  whenToUse: 'Only when the repo owner explicitly starts the ticket pipeline. Never on your own initiative.',
  phases: [
    { title: 'Select', detail: 'update the working copy and pick the next ticket' },
    { title: 'Take over', detail: 'check out the open PR of a ready-for-codex ticket instead of building it' },
    { title: 'Build', detail: 'a Claude worker or the Codex CLI implements the ticket' },
    { title: 'Commit', detail: 'the orchestrator creates the ticket branch and commits' },
    { title: 'Gates', detail: 'EditMode and PlayMode in the working copy' },
    { title: 'Review', detail: 'needs-claude-review only: /code-review medium, Claude fixes, gates again; at most two fix rounds' },
  ],
}

// The orchestrator of the autonomous ticket pipeline (spec #177). Every step runs in a
// subagent so this script's own context stays small; the deterministic work lives in
// the PowerShell scripts next to this file, which the subagents only run and report.
// The orchestrator, not the worker, owns git: workers change files, commit-ticket.ps1
// branches and commits.
//
// Every selected ticket takes one route, which select-ticket.ps1 decides:
//   claude    a Claude worker subagent builds it, then commit and gates
//   codex     run-codex-worker.ps1 builds it with the Codex CLI, then commit and gates
//   takeover  a ready-for-codex ticket that already has an open PR (the owner ran it in
//             the Codex app): takeover-pr.ps1 checks the PR branch out, then gates
// Any other ticket with a branch or PR is skipped by the selection and reported.
// After green gates, a needs-claude-review ticket goes through the review stage (#183).
//
// args (all optional):
//   dryRun      must be true for now. Real runs (push, PR, merge, close, relabel,
//               notify) arrive with #184; until then the script refuses them.
//   issue       only consider this issue number (the selection rules still apply).
//   scriptsDir  the folder with the pipeline scripts, default tools/pipeline (relative
//               to the session's folder, which is meant to be the working copy).
const opts = args || {}
if (opts.dryRun !== true) {
  throw new Error('Only dry-run exists so far (real merge rights arrive with #184). Start it with args {dryRun: true}.')
}
if (opts.issue !== undefined && !(Number.isInteger(opts.issue) && opts.issue > 0)) {
  throw new Error(`args.issue must be a positive issue number, got ${JSON.stringify(opts.issue)}.`)
}
const scripts = opts.scriptsDir || 'tools/pipeline'
const ps = (file, rest) => `powershell -NoProfile -ExecutionPolicy Bypass -File "${scripts}/${file}"${rest ? ' ' + rest : ''}`
const LONG_RUN = 'It can take longer than the 10-minute limit of a foreground shell call, so start it with run_in_background and wait for its completion notification instead of polling.'
const report = { mode: 'dry-run', ticket: null, steps: {}, outcome: null, wouldHaveDone: [] }

// What a real run would do when a step is red. Dry-run only reports it.
function stopAsFailure(step, what) {
  report.outcome = 'red'
  report.failedStep = step
  if (report.ticket) {
    report.wouldHaveDone.push(
      `label #${report.ticket.number} ready-for-human`,
      `comment on #${report.ticket.number}: ${step} failed: ${what}`,
    )
  }
  report.wouldHaveDone.push('notify the owner with a push notification', 'stop the whole run')
  log(`${step} is red: ${what}`)
  return report
}

// --- Select ------------------------------------------------------------------------
phase('Select')
const SELECTION_SCHEMA = {
  type: 'object',
  properties: {
    ok: { type: 'boolean', description: 'false when a script failed or printed an ERROR line' },
    error: { type: 'string', description: 'the error output when ok is false, else empty' },
    workingCopy: { type: 'string' },
    selected: {
      type: 'object',
      description: 'the selected ticket; leave it out when the script printed SELECTED: none',
      properties: {
        number: { type: 'integer' },
        title: { type: 'string' },
        labels: { type: 'array', items: { type: 'string' } },
        worker: { type: 'string', enum: ['claude', 'codex'] },
        route: { type: 'string', enum: ['claude', 'codex', 'takeover'] },
        branch: { type: 'string' },
        pullRequest: {
          type: 'object',
          description: 'the PR to take over; leave it out when it is null',
          properties: { number: { type: 'integer' }, branch: { type: 'string' }, url: { type: 'string' } },
          required: ['number', 'branch', 'url'],
        },
      },
      required: ['number', 'title', 'labels', 'worker', 'route', 'branch'],
    },
    skipped: {
      type: 'array',
      items: {
        type: 'object',
        properties: { number: { type: 'integer' }, title: { type: 'string' }, reason: { type: 'string' } },
        required: ['number', 'title', 'reason'],
      },
    },
  },
  required: ['ok', 'error', 'workingCopy', 'skipped'],
}
const selection = await agent(
  `You run two read-only pipeline scripts and report their result. Do nothing else: no other git or gh command, no file edits.

1. Run: ${ps('update-working-copy.ps1')}
   If it fails, stop and report ok=false with its error output.
2. Run: ${ps('select-ticket.ps1', opts.issue ? `-Issue ${opts.issue}` : '')}
   Its last line is "SELECTED: #<n> <worker> <title>", "SELECTED: none" or "SELECTED: ERROR".
   On ERROR, report ok=false with the output.
3. Otherwise read Logs\\pipeline-selection.json inside the working copy folder the script
   printed ("Working copy: <path>") and copy workingCopy, selected (leave it out when it is null)
   and skipped from it exactly as they are. Report ok=true and an empty error.`,
  { label: 'select ticket', phase: 'Select', schema: SELECTION_SCHEMA, effort: 'low' },
)
if (!selection) throw new Error('The selection agent did not return.')
report.steps.select = selection
report.workingCopy = selection.workingCopy
report.skipped = selection.skipped
if (!selection.ok) return stopAsFailure('select', selection.error)
if (!selection.selected) {
  report.outcome = 'nothing-to-do'
  report.wouldHaveDone.push('notify the owner that the queue is empty', 'finish the run')
  log('No ticket is ready.')
  return report
}
const ticket = selection.selected
const wc = selection.workingCopy
report.ticket = ticket
report.route = ticket.route
if (ticket.route === 'takeover' && !ticket.pullRequest) {
  return stopAsFailure('select', `#${ticket.number} has the takeover route but no pull request`)
}
log(`Selected #${ticket.number} (${ticket.worker}, route ${ticket.route}${ticket.pullRequest ? ` PR #${ticket.pullRequest.number}` : ''}): ${ticket.title}`)

const STEP_SCHEMA = {
  type: 'object',
  properties: {
    verdict: { type: 'string', description: 'the word after the script\'s final "COMMIT:", "GATES:", "CODEX:" or "TAKEOVER:" line, e.g. DONE, FAIL, PASS, ERROR' },
    lines: { type: 'array', items: { type: 'string' }, description: 'the result lines the prompt asks for, verbatim' },
    problem: { type: 'string', description: 'the ERROR/PROBLEM lines or failing tests when the verdict is not green, else empty' },
  },
  required: ['verdict', 'lines', 'problem'],
}
// STEP_SCHEMA plus the English summary and its Turkish version for the final report.
const withSummary = (what) => ({
  ...STEP_SCHEMA,
  properties: {
    ...STEP_SCHEMA.properties,
    summary: { type: 'string', description: `English, 1-5 sentences: ${what}` },
    summaryTr: { type: 'string', description: 'the same summary in Turkish, 1-3 sentences for the owner; CONTEXT.md terms and code names stay in English' },
  },
  required: [...STEP_SCHEMA.required, 'summary', 'summaryTr'],
})

if (ticket.route === 'takeover') {
  // --- Take over -------------------------------------------------------------------
  // The owner already built this ticket in the Codex app: no worker and no commit; the
  // PR's own branch goes straight to the gates.
  phase('Take over')
  const pr = ticket.pullRequest
  const takeover = await agent(
    `Run this one command and report its result. Do not try to fix anything.

  ${ps('takeover-pr.ps1', `-Issue ${ticket.number} -PullRequest ${pr.number} -Path "${wc}"`)}

Its last line is "TAKEOVER: DONE", "TAKEOVER: FAIL" or "TAKEOVER: ERROR". Report that word as verdict, the PR:, BRANCH:, MERGED: and SHA: lines verbatim in lines, and the PROBLEM:/ERROR: lines as problem.
Then read the PR, read-only: gh pr view ${pr.number} --repo tuna-d/project-star-cartel --json title,body
From its title and body, write what it changes as summary (English) and summaryTr (Turkish). Run no other git or gh command.`,
    { label: `take over PR #${pr.number}`, phase: 'Take over', schema: withSummary('what the PR changes and where'), effort: 'low' },
  )
  if (!takeover) return stopAsFailure('takeover', 'the takeover agent did not return')
  report.steps.takeover = takeover
  if (takeover.verdict !== 'DONE') return stopAsFailure('takeover', takeover.problem || `TAKEOVER: ${takeover.verdict}`)
} else {
  // --- Build -----------------------------------------------------------------------
  phase('Build')
  const summaryFile = `Logs\\${ticket.worker}-${ticket.number}.summary.md`
  if (ticket.route === 'codex') {
    // run-codex-worker.ps1 judges the run from the diff, the events and Codex's report,
    // not the exit code, and writes Codex's summary to summaryFile on DONE.
    const codex = await agent(
      `Run this one command and report its result. Do nothing else: no other git or gh command, no file edits, and do not try to fix anything.

  ${ps('run-codex-worker.ps1', `-Issue ${ticket.number} -Path "${wc}"`)}

${LONG_RUN} It runs the Codex CLI on the ticket and leaves the implementation as uncommitted changes. Its last line is "CODEX: DONE", "CODEX: FAIL" or "CODEX: ERROR". Report that word as verdict, the lines under "Changed files" verbatim in lines, the ERROR: line or the "Problems:" list as problem, the text after "SUMMARY:" as summary (empty if there is none) and its Turkish translation as summaryTr.`,
      { label: `codex #${ticket.number}`, phase: 'Build', schema: withSummary('what changed and where, copied from the SUMMARY: line'), effort: 'low' },
    )
    if (!codex) return stopAsFailure('worker', 'the Codex worker agent did not return')
    report.steps.worker = codex
    if (codex.verdict !== 'DONE') return stopAsFailure('worker', codex.problem || `CODEX: ${codex.verdict}`)
  } else {
    const WORKER_SCHEMA = {
      type: 'object',
      properties: {
        status: { type: 'string', enum: ['done', 'failed'] },
        failedSteps: { type: 'array', items: { type: 'string' }, description: 'what could not be done and why; empty when done' },
        summary: { type: 'string', description: 'English, 1-5 sentences: what changed and where. Same text as the summary file.' },
        summaryTr: { type: 'string', description: 'Turkish, 1-3 sentences for the owner; CONTEXT.md terms stay in English' },
        tests: { type: 'string', description: 'which tests were added and the last test run result' },
        openPoints: { type: 'string', description: 'decisions taken, trade-offs, open questions; empty if none' },
      },
      required: ['status', 'failedSteps', 'summary', 'summaryTr', 'tests', 'openPoints'],
    }
    const worker = await agent(
      `You are the Claude worker of the Star Cartel ticket pipeline. Implement ticket #${ticket.number} ("${ticket.title}") in the pipeline working copy:

      ${wc}

    Every file you read or change is inside that folder. If your session started in another checkout (for example the repo owner's own), do not read from it or write to it. The working copy's CLAUDE.md, CONTEXT.md and docs are the project rules; read them there.

    How to work:
    - Read the ticket with: gh issue view ${ticket.number} --repo tuna-d/project-star-cartel --comments
      Read its parent spec too if it names one.
    - Implement it the way a hand-started /implement would: test-first (red, green, refactor, at the seams the ticket and the code suggest; use the tdd skill if you have it), following the architecture rules (GameCore and AI stay pure C#, every rule gets an EditMode test). Meet every acceptance criterion.
    - Run tests only through the gate script, which runs Unity in batchmode and writes results to Logs:
        ${ps('run-gates.ps1', `-Path "${wc}" -Suites EditMode`)}
      (or -Suites PlayMode). ${LONG_RUN} Its last line is GATES: PASS, FAIL or ERROR. Leave the full gate run to the orchestrator, but make sure the suites your change touches are green before you finish.
    - Nobody is watching this run. Do not ask questions. If the ticket leaves a decision open, take the one the rules, CONTEXT.md and the existing code point to, and name it in openPoints. If you cannot finish (a decision you cannot take responsibly, a test you cannot make green, a blocker), stop and report status "failed" with failedSteps.

    What you must not do (the orchestrator does all of it):
    - No git command that writes: no add, commit, branch, checkout, switch, stash, reset, restore, merge, rebase, tag or push. Leave your work as uncommitted changes on the current branch (development).
    - No gh command that writes: no PR, comment, label, close or merge.
    - Skip the "When a ticket is done" steps of CLAUDE.md (Turkish summary to the owner, the merge question); your report below replaces them. Do not run /code-review.
    - Do not leave stray files (TestResults*.xml, scratch notes) in the working copy outside Logs.

    When you finish, write your English summary (what changed and where, 1-5 sentences, plain text, no AI attribution, no sign-off) to:
      ${wc}\\${summaryFile}
    It becomes the commit message body. Then return your report.`,
      { label: `worker #${ticket.number}`, phase: 'Build', schema: WORKER_SCHEMA },
    )
    if (!worker) return stopAsFailure('worker', 'the Claude worker did not return')
    report.steps.worker = worker
    if (worker.status !== 'done') return stopAsFailure('worker', worker.failedSteps.join('; ') || 'the worker reported failed')
  }

  // --- Commit ------------------------------------------------------------------
  phase('Commit')
  const commit = await agent(
    `Run this one command and report its result. Do nothing else; do not try to fix anything.

    ${ps('commit-ticket.ps1', `-Issue ${ticket.number} -Path "${wc}" -BodyFile "${summaryFile}"`)}

  Its last line is "COMMIT: DONE", "COMMIT: FAIL" or "COMMIT: ERROR". Report that word as verdict, the SUBJECT:, BRANCH: and SHA: lines verbatim in lines, and the PROBLEM:/ERROR: lines as problem.`,
    { label: `commit #${ticket.number}`, phase: 'Commit', schema: STEP_SCHEMA, effort: 'low' },
  )
  if (!commit) return stopAsFailure('commit', 'the commit agent did not return')
  report.steps.commit = commit
  if (commit.verdict !== 'DONE') return stopAsFailure('commit', commit.problem || `COMMIT: ${commit.verdict}`)
}

// --- Gates -------------------------------------------------------------------------
// Runs both suites on the working copy as it is. Returns {gates} when they are green,
// else {gates, failure} with the failure report to return.
async function runGates(label, phaseTitle) {
  const gates = await agent(
    `Run the pipeline gates and report the result. Do nothing else; do not try to fix anything.

  ${ps('run-gates.ps1', `-Path "${wc}"`)}

${LONG_RUN} Its last line is "GATES: PASS", "GATES: FAIL" or "GATES: ERROR". Report that word as verdict, the one-line-per-suite result lines verbatim in lines, and the failing tests (full name and message) or the ERROR line as problem.`,
    { label, phase: phaseTitle, schema: STEP_SCHEMA, effort: 'low' },
  )
  if (!gates) return { failure: stopAsFailure('gates', 'the gates agent did not return') }
  if (gates.verdict !== 'PASS') return { gates, failure: stopAsFailure('gates', gates.problem || `GATES: ${gates.verdict}`) }
  return { gates }
}
phase('Gates')
const firstGates = await runGates(`gates #${ticket.number}`, 'Gates')
if (firstGates.gates) report.steps.gates = firstGates.gates
if (firstGates.failure) return firstGates.failure

// The commit the last step left the branch at, from its "SHA:" line.
const shaOf = (step) => (step.lines.map((line) => /^SHA:\s*([0-9a-f]{7,40})\b/i.exec(line)).find(Boolean) || [])[1]
let head = shaOf(ticket.route === 'takeover' ? report.steps.takeover : report.steps.commit)

// --- Review ------------------------------------------------------------------------
// Only for needs-claude-review tickets. A Claude subagent runs /code-review at medium
// (never higher, CLAUDE.md) on the ticket branch. Findings go to a Claude fixer on the
// same branch (Claude, not Codex, fixes them even on a Codex ticket, so there is no
// ping-pong), commit-fix.ps1 commits them, and the gates run again before the next
// review. At most MAX_FIX_ROUNDS fix rounds: a review that still has findings after
// them is a failure, so a bad ticket cannot loop. Each review sees the branch as the
// previous fix left it, so the last review always judges what would be merged.
const MAX_FIX_ROUNDS = 2
const REVIEW_LEVEL = 'medium'
let fixRounds = 0
if (ticket.labels.includes('needs-claude-review')) {
  if (!head) return stopAsFailure('review', 'the previous step reported no SHA: line, so the review has no commit to start from')
  phase('Review')
  const REVIEW_SCHEMA = {
    type: 'object',
    properties: {
      ran: { type: 'boolean', description: 'true only when the code-review skill ran to the end on the ticket branch' },
      level: { type: 'string', description: 'the effort level the code-review skill ran at, as passed in its args' },
      findings: {
        type: 'array',
        description: 'every finding the review reported, none left out and none added; empty when it found nothing',
        items: {
          type: 'object',
          properties: {
            file: { type: 'string' },
            line: { type: 'integer' },
            summary: { type: 'string', description: 'the defect, one sentence' },
            failureScenario: { type: 'string', description: 'the concrete inputs or state and the wrong result' },
          },
          required: ['file', 'line', 'summary', 'failureScenario'],
        },
      },
      problem: { type: 'string', description: 'why the review could not run when ran is false, else empty' },
    },
    required: ['ran', 'level', 'findings', 'problem'],
  }
  const FIX_SCHEMA = {
    type: 'object',
    properties: {
      status: { type: 'string', enum: ['done', 'failed'] },
      failedSteps: { type: 'array', items: { type: 'string' }, description: 'which finding could not be fixed and why; empty when done' },
      summary: { type: 'string', description: 'English, 1-5 sentences: what the fix changed and where. Same text as the summary file.' },
      summaryTr: { type: 'string', description: 'Turkish, 1-3 sentences for the owner; CONTEXT.md terms stay in English' },
    },
    required: ['status', 'failedSteps', 'summary', 'summaryTr'],
  }
  const rounds = []
  report.steps.review = { rounds, fixRounds: 0 }
  for (let round = 1; ; round++) {
    const review = await agent(
      `You are the reviewer of the Star Cartel ticket pipeline. Review ticket #${ticket.number} ("${ticket.title}") as it stands on the branch ${ticket.branch} in the pipeline working copy:

      ${wc}

    Work only in that folder: cd into it first and check with git rev-parse --abbrev-ref HEAD and git rev-parse --short HEAD that it is on ${ticket.branch} at ${head}. If it is not, stop and report ran=false with what you found.

    1. Invoke the code-review skill (the Skill tool, skill "code-review") with args "medium ${ticket.branch}". The level is always medium: never pass another level, and never --fix, --comment or --post. The changes to review are the commits on ${ticket.branch} since origin/development (git log origin/development..HEAD), so the base is development, not main. The ticket's acceptance criteria: gh issue view ${ticket.number} --repo tuna-d/project-star-cartel
    2. Report ran=true, level "medium" and every finding the review reports (file, line, summary, failureScenario), exactly as it reports them. An empty list means the review found nothing.

    If the code-review skill is not available or fails, do not review by hand: report ran=false and the reason as problem.
    This is read-only: no file edits, no git command that writes (no add, commit, checkout, switch, stash, reset, merge, push) and no gh command that writes (no comment, review, label, close or merge).`,
      { label: `review #${ticket.number} round ${round}`, phase: 'Review', schema: REVIEW_SCHEMA },
    )
    if (!review) return stopAsFailure('review', `the review agent of round ${round} did not return`)
    const entry = { round, head, review }
    rounds.push(entry)
    if (!review.ran) return stopAsFailure('review', review.problem || `the review of round ${round} did not run`)
    if (review.level !== REVIEW_LEVEL) return stopAsFailure('review', `the review of round ${round} ran at level "${review.level}", not ${REVIEW_LEVEL}`)
    if (review.findings.length === 0) break
    const list = review.findings.map((f, i) => `${i + 1}. ${f.file}:${f.line}: ${f.summary} (${f.failureScenario})`).join('\n')
    if (fixRounds >= MAX_FIX_ROUNDS) {
      return stopAsFailure('review', `${review.findings.length} findings left after ${MAX_FIX_ROUNDS} review-fix rounds:\n${list}`)
    }

    // --- Fix ---------------------------------------------------------------------
    fixRounds = round
    report.steps.review.fixRounds = fixRounds
    const summaryFile = `Logs\\review-fix-${ticket.number}-${round}.summary.md`
    const fix = await agent(
      `You are the review fixer of the Star Cartel ticket pipeline. The code review of ticket #${ticket.number} ("${ticket.title}") found the problems below on the branch ${ticket.branch}, in the pipeline working copy:

      ${wc}

    Every file you read or change is inside that folder; the working copy's CLAUDE.md, CONTEXT.md and docs are the project rules. It is on ${ticket.branch} at ${head}. Read the ticket for context: gh issue view ${ticket.number} --repo tuna-d/project-star-cartel

    Findings of review round ${round}:
${list}

    Fix every finding, test-first where it is a behaviour bug (a test that fails for the finding, then the fix), following the architecture rules. Change nothing the findings do not need.
    - Run tests only through the gate script: ${ps('run-gates.ps1', `-Path "${wc}" -Suites EditMode`)} (or -Suites PlayMode). ${LONG_RUN} The orchestrator runs both suites afterwards.
    - Nobody is watching. Do not ask questions. If a finding cannot be fixed responsibly (it is wrong, it contradicts docs/rules.md or the ticket, or the fix needs a design decision), stop and report status "failed" naming that finding in failedSteps.
    - No git command that writes (no add, commit, branch, checkout, switch, stash, reset, restore, merge, rebase, push): leave the fix as uncommitted changes on ${ticket.branch}. No gh command that writes. Do not run /code-review. No stray files outside Logs.

    When you finish, write your English summary of the fix (what changed and where, 1-5 sentences, plain text, no AI attribution) to:
      ${wc}\\${summaryFile}
    It becomes the body of the fix commit. Then return your report.`,
      { label: `fix #${ticket.number} round ${round}`, phase: 'Review', schema: FIX_SCHEMA },
    )
    if (!fix) return stopAsFailure('review fix', `the fixer of round ${round} did not return`)
    entry.fix = fix
    if (fix.status !== 'done') return stopAsFailure('review fix', fix.failedSteps.join('; ') || `the fixer of round ${round} reported failed`)

    const commit = await agent(
      `Run this one command and report its result. Do nothing else; do not try to fix anything.

    ${ps('commit-fix.ps1', `-Issue ${ticket.number} -Round ${round} -ExpectedHead ${head} -Path "${wc}" -BodyFile "${summaryFile}"`)}

  Its last line is "COMMIT: DONE", "COMMIT: FAIL" or "COMMIT: ERROR". Report that word as verdict, the SUBJECT:, BRANCH: and SHA: lines verbatim in lines, and the PROBLEM:/ERROR: lines as problem.`,
      { label: `commit fix #${ticket.number} round ${round}`, phase: 'Review', schema: STEP_SCHEMA, effort: 'low' },
    )
    if (!commit) return stopAsFailure('review fix', `the commit agent of round ${round} did not return`)
    entry.commit = commit
    if (commit.verdict !== 'DONE') return stopAsFailure('review fix', commit.problem || `COMMIT: ${commit.verdict}`)
    head = shaOf(commit)
    if (!head) return stopAsFailure('review fix', `the fix commit of round ${round} reported no SHA: line`)

    const again = await runGates(`gates #${ticket.number} after fix ${round}`, 'Review')
    entry.gates = again.gates
    if (again.failure) return again.failure
  }
  log(`#${ticket.number} passed the review after ${fixRounds} fix round(s).`)
}

// --- Green: what a real run would do ------------------------------------------------
report.outcome = 'green'
const fixes = fixRounds > 0 ? `the ${fixRounds} review fix commit(s)` : null
if (ticket.route === 'takeover') {
  // The PR exists already. Only a merge of development into it and review fixes are
  // new, and the gates ran on them, so they have to reach the PR before it is merged.
  const pr = ticket.pullRequest
  const mergedDevelopment = report.steps.takeover.lines.some((line) => /^MERGED:\s*origin\/development/.test(line))
  const pushed = [mergedDevelopment ? 'the merge of development into it' : null, fixes].filter(Boolean)
  report.wouldHaveDone.push(
    ...(pushed.length ? [`push ${pr.branch} to origin (${pushed.join(' and ')})`] : []),
    `merge PR #${pr.number} into development`,
    `gh issue close ${ticket.number}`,
    'update the working copy and continue with the next ticket',
  )
} else {
  report.wouldHaveDone.push(
    `push ${ticket.branch} to origin${fixes ? ` (with ${fixes})` : ''}`,
    `open a PR from ${ticket.branch} into development that references #${ticket.number}`,
    `merge the PR into development`,
    `gh issue close ${ticket.number}`,
    'update the working copy and continue with the next ticket',
  )
}
log(`#${ticket.number} is green.`)
return report
