export const meta = {
  name: 'star-cartel-pipeline',
  description: 'Star Cartel ticket pipeline: pick the next ticket, build it with a worker, branch, commit and gate it (dry-run only)',
  whenToUse: 'Only when the repo owner explicitly starts the ticket pipeline. Never on your own initiative.',
  phases: [
    { title: 'Select', detail: 'update the working copy and pick the next ticket' },
    { title: 'Build', detail: 'a Claude worker implements the ticket test-first' },
    { title: 'Commit', detail: 'the orchestrator creates the ticket branch and commits' },
    { title: 'Gates', detail: 'EditMode and PlayMode in the working copy' },
  ],
}

// The orchestrator of the autonomous ticket pipeline (spec #177). Every step runs in a
// subagent so this script's own context stays small; the deterministic work lives in
// the PowerShell scripts next to this file, which the subagents only run and report.
// The orchestrator, not the worker, owns git: workers change files, commit-ticket.ps1
// branches and commits.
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
        branch: { type: 'string' },
      },
      required: ['number', 'title', 'labels', 'worker', 'branch'],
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
log(`Selected #${ticket.number} (${ticket.worker}): ${ticket.title}`)

if (ticket.worker !== 'claude') {
  // The Codex path (and taking over an existing PR) arrives with #182.
  report.outcome = 'not-built'
  report.note = `#${ticket.number} is a ready-for-codex ticket; the Codex path is not wired into the orchestrator yet (#182).`
  report.wouldHaveDone.push(`build #${ticket.number} with ${scripts}/run-codex-worker.ps1 -Issue ${ticket.number}`)
  return report
}

// --- Build -------------------------------------------------------------------------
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
phase('Build')
const summaryFile = `Logs\\claude-${ticket.number}.summary.md`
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

// --- Commit ------------------------------------------------------------------------
const STEP_SCHEMA = {
  type: 'object',
  properties: {
    verdict: { type: 'string', description: 'the word after the script\'s final "COMMIT:" or "GATES:" line, e.g. DONE, FAIL, PASS, ERROR' },
    lines: { type: 'array', items: { type: 'string' }, description: 'the result lines the prompt asks for, verbatim' },
    problem: { type: 'string', description: 'the ERROR/PROBLEM lines or failing tests when the verdict is not green, else empty' },
  },
  required: ['verdict', 'lines', 'problem'],
}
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

// --- Gates -------------------------------------------------------------------------
phase('Gates')
const gates = await agent(
  `Run the pipeline gates and report the result. Do nothing else; do not try to fix anything.

  ${ps('run-gates.ps1', `-Path "${wc}"`)}

${LONG_RUN} Its last line is "GATES: PASS", "GATES: FAIL" or "GATES: ERROR". Report that word as verdict, the one-line-per-suite result lines verbatim in lines, and the failing tests (full name and message) or the ERROR line as problem.`,
  { label: `gates #${ticket.number}`, phase: 'Gates', schema: STEP_SCHEMA, effort: 'low' },
)
if (!gates) return stopAsFailure('gates', 'the gates agent did not return')
report.steps.gates = gates
if (gates.verdict !== 'PASS') return stopAsFailure('gates', gates.problem || `GATES: ${gates.verdict}`)

// --- Green: what a real run would do ------------------------------------------------
report.outcome = 'green'
report.wouldHaveDone.push(
  `push ${ticket.branch} to origin`,
  `open a PR from ${ticket.branch} into development that references #${ticket.number}`,
  ...(ticket.labels.includes('needs-claude-review') ? ['run the Claude review stage (#183) before merging'] : []),
  `merge the PR into development`,
  `gh issue close ${ticket.number}`,
  'update the working copy and continue with the next ticket',
)
log(`#${ticket.number} is green.`)
return report
