export const meta = {
  name: 'star-cartel-pipeline',
  description: 'Star Cartel ticket pipeline: work the ticket queue (build, commit, gate, review), then push, merge into development and close each green ticket; stop and hand the ticket to a human on any red',
  whenToUse: 'Only when the repo owner explicitly starts the ticket pipeline. Never on your own initiative.',
  phases: [
    { title: 'Select', detail: 'check the pause, update the working copy and pick the next ticket' },
    { title: 'Take over', detail: 'check out the open PR of a ready-for-codex ticket instead of building it' },
    { title: 'Build', detail: 'a Claude worker or the Codex CLI implements the ticket' },
    { title: 'Commit', detail: 'the orchestrator creates the ticket branch and commits' },
    { title: 'Gates', detail: 'EditMode and PlayMode in the working copy' },
    { title: 'Review', detail: 'needs-claude-review only: /code-review medium, Claude fixes, gates again; at most two fix rounds' },
    { title: 'Finish', detail: 'real runs only: push, PR into development, merge, gh issue close' },
    { title: 'Report', detail: 'hand a red ticket to a human, park a dry-run on a dry-run/ branch, notify the owner, let the computer sleep again' },
  ],
}

// The orchestrator of the autonomous ticket pipeline (spec #177). Every step runs in a
// subagent so this script's own context stays small; the deterministic work lives in
// the PowerShell scripts next to this file, which the subagents only run and report.
// The orchestrator, not the worker, owns git: workers change files, commit-ticket.ps1
// branches and commits, finish-ticket.ps1 pushes, merges and closes.
//
// A run works the queue one ticket at a time: Select, then the ticket's route, Gates,
// Review (needs-claude-review only) and Finish, then the next Select. It stops when no
// ticket is ready, when the owner paused it (pause-pipeline.ps1, checked before every
// Select), after maxTickets tickets, or at the first red step. Red means: the ticket
// is labelled ready-for-human with a comment saying what failed (flag-for-human.ps1),
// and the whole run stops; nothing is retried beyond the bounded review-fix rounds.
// Whatever the outcome, the owner gets a push notification and a Turkish report, and
// keep-awake.ps1 keeps the computer awake from the first step to the last.
//
// Every selected ticket takes one route, which select-ticket.ps1 decides:
//   claude    a Claude worker subagent builds it, then commit and gates
//   codex     run-codex-worker.ps1 builds it with the Codex CLI, then commit and gates
//   takeover  a ready-for-codex ticket that already has an open PR (the owner ran it in
//             the Codex app): takeover-pr.ps1 checks the PR branch out, then gates
// Any other ticket with a branch or PR is skipped by the selection and reported.
// After green gates, a needs-claude-review ticket goes through the review stage (#183).
//
// args:
//   dryRun      required, true or false. true runs one ticket through every step up to
//               the merge and reports what a real run would do, without any push, PR,
//               merge, close, relabel or notification, then parks its result on a local
//               dry-run/ branch so the working copy is back on a clean development.
//               false is the real run.
//   maxTickets  real runs only: stop after this many tickets (default: until the queue
//               is empty). A dry-run always stops after one ticket.
//   issue       only consider this issue number (the selection rules still apply).
//   scriptsDir  the folder with the pipeline scripts, default tools/pipeline (relative
//               to the session's folder, which is meant to be the working copy).
const opts = args || {}
if (typeof opts.dryRun !== 'boolean') {
  throw new Error('Pass args.dryRun explicitly: true for a dry-run, false for a real run that pushes, merges into development and closes issues.')
}
if (opts.issue !== undefined && !(Number.isInteger(opts.issue) && opts.issue > 0)) {
  throw new Error(`args.issue must be a positive issue number, got ${JSON.stringify(opts.issue)}.`)
}
if (opts.maxTickets !== undefined && !(Number.isInteger(opts.maxTickets) && opts.maxTickets > 0)) {
  throw new Error(`args.maxTickets must be a positive number, got ${JSON.stringify(opts.maxTickets)}.`)
}
// Merge rights: whether a real run may push, merge, close and relabel at all. Off until
// the pilot (#186) has dry-run a ready-for-claude and a ready-for-codex ticket and the
// owner approved both reports; the owner switches it on by setting it to true.
const MERGE_RIGHTS = false
if (!opts.dryRun && !MERGE_RIGHTS) {
  throw new Error('Merge rights are off until the pilot (#186) switches them on (MERGE_RIGHTS in .claude/workflows/star-cartel-pipeline.js). Use /run-pipeline --dry-run until then.')
}
const dryRun = opts.dryRun
const maxTickets = dryRun ? 1 : (opts.maxTickets || Infinity)
const scripts = opts.scriptsDir || 'tools/pipeline'
const ps = (file, rest) => `powershell -NoProfile -ExecutionPolicy Bypass -File "${scripts}/${file}"${rest ? ' ' + rest : ''}`
// The Codex worker can run up to an hour, longer than any foreground shell call.
const LONG_RUN = 'It can take longer than the 10-minute limit of a foreground shell call, so start it with run_in_background and wait for its completion notification instead of polling. Do not end your turn before that notification arrives: a background command is stopped when your turn ends. If you never see its last line, report ERROR with the last lines of its output; never guess a result.'
// Gates run in the foreground, one suite per shell call (#195): a background command is
// stopped when the subagent's turn ends, which killed Unity mid-run in the first pilot.
// A suite stops itself after GATE_SUITE_MINUTES, inside the 10-minute shell limit, so the
// call always gets to print its GATES: line.
const GATE_SUITES = ['EditMode', 'PlayMode']
const GATE_SUITE_MINUTES = 9
const gateCommand = (wc, suite) => ps('run-gates.ps1', `-Path "${wc}" -Suites ${suite} -TimeoutMinutes ${GATE_SUITE_MINUTES}`)
const FOREGROUND = `Run it in the foreground with the shell tool's timeout set to 600000 (the maximum, 10 minutes), never with run_in_background: a background command is stopped when your turn ends, and Unity with it. The suite stops itself after ${GATE_SUITE_MINUTES} minutes, so the call ends inside that limit.`
// tickets: one entry per selected ticket, in order. merged: the real merges. A dry-run
// lists the side effects it left out in wouldHaveDone.
const report = { mode: dryRun ? 'dry-run' : 'real', tickets: [], merged: [], outcome: null, wouldHaveDone: [] }

const clip = (text, max) => (text.length > max ? `${text.slice(0, max - 3)}...` : text)

const STEP_SCHEMA = {
  type: 'object',
  properties: {
    verdict: { type: 'string', description: 'the word after the script\'s final "COMMIT:", "GATES:", "CODEX:", "TAKEOVER:", "FINISH:", "FLAG:" or "AWAKE:" line, e.g. DONE, FAIL, PASS, ON, ERROR' },
    lines: { type: 'array', items: { type: 'string' }, description: 'the result lines the prompt asks for, verbatim' },
    problem: { type: 'string', description: 'the ERROR/PROBLEM lines or failing tests when the verdict is not green, else empty' },
  },
  required: ['verdict', 'lines', 'problem'],
}
// One gate suite. The verdict is read from the GATES: line the agent copied, not from the
// agent's own judgement, so an agent that never saw the line cannot report a result.
const GATE_SCHEMA = {
  type: 'object',
  properties: {
    verdictLine: { type: 'string', description: 'the last output line starting with "GATES:", copied exactly; empty when the output has none' },
    lines: { type: 'array', items: { type: 'string' }, description: 'the suite result line, verbatim' },
    problem: { type: 'string', description: 'the failing tests or ERROR line; without a GATES: line, the last lines of the output and the log. Empty when green.' },
  },
  required: ['verdictLine', 'lines', 'problem'],
}
// {verdict, lines, problem} of one suite: PASS only with "GATES: PASS" and the suite's own
// "<suite>: PASS" line, FAIL or ERROR as the line says, and ERROR for anything else.
function gateVerdict(suite, result) {
  if (!result) return { verdict: 'ERROR', lines: [], problem: `the ${suite} gate agent did not return` }
  const lines = result.lines || []
  const match = /^GATES:\s*(PASS|FAIL|ERROR)\s*$/.exec((result.verdictLine || '').trim())
  if (!match) {
    return { verdict: 'ERROR', lines, problem: `no "GATES:" line was seen: the run did not finish or its output was lost. Last lines:\n${result.problem || '(none reported)'}` }
  }
  if (match[1] === 'PASS' && !lines.some((line) => line.startsWith(`${suite}: PASS`))) {
    return { verdict: 'ERROR', lines, problem: `GATES: PASS without a "${suite}: PASS" result line` }
  }
  return { verdict: match[1], lines, problem: match[1] === 'PASS' ? '' : (result.problem || `GATES: ${match[1]}`) }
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
// Runs one script that prints a verdict line and reports it as STEP_SCHEMA.
const runStep = (command, verdicts, lines, label, phaseTitle) => agent(
  `Run this one command and report its result. Do nothing else; do not try to fix anything.

  ${command}

Its last line is ${verdicts}. Report that word as verdict, ${lines} verbatim in lines, and the PROBLEM:/ERROR: lines as problem.`,
  { label, phase: phaseTitle, schema: STEP_SCHEMA, effort: 'low' },
)

// --- Select ------------------------------------------------------------------------
const SELECTION_SCHEMA = {
  type: 'object',
  properties: {
    ok: { type: 'boolean', description: 'false when a script failed or printed an ERROR line' },
    error: { type: 'string', description: 'the error output when ok is false, else empty' },
    paused: { type: 'boolean', description: 'true when pause-pipeline.ps1 printed PAUSE: ON' },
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
  required: ['ok', 'error', 'paused', 'workingCopy', 'skipped'],
}
const selectNext = (round) => agent(
  `You run three read-only pipeline scripts and report their result. Do nothing else: no other git or gh command, no file edits.

1. Run: ${ps('pause-pipeline.ps1', '-Status')}
   Its last line is "PAUSE: ON", "PAUSE: OFF" or "PAUSE: ERROR". On ERROR, stop and report ok=false with the output.
   On ON, stop and report ok=true, paused=true, the working copy path from the error-free output (or empty) and an empty skipped list.
2. Run: ${ps('update-working-copy.ps1')}
   If it fails, stop and report ok=false with its error output.
3. Run: ${ps('select-ticket.ps1', opts.issue ? `-Issue ${opts.issue}` : '')}
   Its last line is "SELECTED: #<n> <worker> <title>", "SELECTED: none" or "SELECTED: ERROR".
   On ERROR, report ok=false with the output.
4. Otherwise read Logs\\pipeline-selection.json inside the working copy folder the script
   printed ("Working copy: <path>") and copy workingCopy, selected (leave it out when it is null)
   and skipped from it exactly as they are. Report ok=true, paused=false and an empty error.`,
  { label: round === 1 ? 'select ticket' : `select ticket ${round}`, phase: 'Select', schema: SELECTION_SCHEMA, effort: 'low' },
)


// --- Finish ------------------------------------------------------------------------
// What a green ticket needs to land: for a new branch the push, a PR and its merge; for
// a takeover the push of what is new (a merge of development, review fixes) and the
// merge of the existing PR. Then the close, since merging into development does not
// close the issue. A dry-run lists these; a real run hands them to finish-ticket.ps1.
function finishPlan(entry) {
  const { ticket } = entry
  const fixes = entry.fixRounds > 0 ? `the ${entry.fixRounds} review fix commit(s)` : null
  if (ticket.route === 'takeover') {
    const pr = ticket.pullRequest
    const mergedDevelopment = entry.steps.takeover.lines.some((line) => /^MERGED:\s*origin\/development/.test(line))
    const pushed = [mergedDevelopment ? 'the merge of development into it' : null, fixes].filter(Boolean)
    return [
      ...(pushed.length ? [`push ${pr.branch} to origin (${pushed.join(' and ')})`] : []),
      `merge PR #${pr.number} into development`,
      `gh issue close ${ticket.number}`,
      'update the working copy and continue with the next ticket',
    ]
  }
  return [
    `push ${ticket.branch} to origin${fixes ? ` (with ${fixes})` : ''}`,
    `open a PR from ${ticket.branch} into development that references #${ticket.number}`,
    'merge the PR into development',
    `gh issue close ${ticket.number}`,
    'update the working copy and continue with the next ticket',
  ]
}
async function finishTicket(entry) {
  const { ticket } = entry
  const takeover = ticket.route === 'takeover'
  const rest = [
    `-Issue ${ticket.number}`,
    `-ExpectedHead ${entry.head}`,
    takeover ? `-PullRequest ${ticket.pullRequest.number}` : `-BodyFile "Logs\\${ticket.worker}-${ticket.number}.summary.md"`,
    `-Path "${entry.workingCopy}"`,
  ].join(' ')
  const finish = await runStep(
    ps('finish-ticket.ps1', rest),
    '"FINISH: DONE", "FINISH: FAIL" or "FINISH: ERROR"',
    'the PUSHED:, PR:, MERGED: and CLOSED: lines',
    `finish #${ticket.number}`, 'Finish',
  )
  if (!finish) return { step: 'finish', what: 'the finish agent did not return; the push, merge or close may be half done' }
  entry.steps.finish = finish
  if (finish.verdict !== 'DONE') {
    const done = finish.lines.length ? `\nDone before it failed:\n${finish.lines.join('\n')}` : ''
    return { step: 'finish', what: `${finish.problem || `FINISH: ${finish.verdict}`}${done}` }
  }
  const prLine = finish.lines.find((line) => /^PR:\s*#\d+/.test(line))
  entry.pullRequest = prLine ? Number(/#(\d+)/.exec(prLine)[1]) : (takeover ? ticket.pullRequest.number : null)
  return null
}

// --- Report ------------------------------------------------------------------------
// Where a red ticket stands, for the issue comment: its branch, the last commit the
// pipeline knows of and the PR, if there is one.
function whereItStands(entry) {
  const { ticket } = entry
  const pr = ticket.pullRequest ? `#${ticket.pullRequest.number} (${ticket.pullRequest.url})` : (entry.pullRequest ? `#${entry.pullRequest}` : 'none yet')
  return [
    `Route: ${ticket.route}`,
    `Branch: ${ticket.branch}${entry.head ? ` at ${entry.head}` : ''}`,
    `PR: ${pr}`,
    `Working copy: ${entry.workingCopy || report.workingCopy || 'unknown'}`,
  ].join('\n')
}
async function stopAsFailure(entry, step, what) {
  report.outcome = 'red'
  report.failedStep = step
  report.failure = { ticket: entry ? entry.ticket.number : null, step, what }
  if (entry) entry.outcome = 'red'
  log(`${step} is red: ${what}`)
  if (!entry) {
    if (dryRun) report.wouldHaveDone.push('notify the owner with a push notification', 'stop the whole run')
    return
  }
  const number = entry.ticket.number
  if (dryRun) {
    report.wouldHaveDone.push(
      `label #${number} ready-for-human`,
      `comment on #${number}: ${step} failed: ${what}`,
      'notify the owner with a push notification',
      'stop the whole run',
    )
    return
  }
  phase('Report')
  // The reason goes through a file the agent writes: several lines of tests and
  // findings survive no command line quoting, and a slip in copying them is harmless.
  const reason = clip(`${what}\n\n${whereItStands(entry)}`, 6000)
  const reasonFile = `${entry.workingCopy}\\Logs\\flag-${number}.reason.md`
  const flag = await agent(
    `Hand a red ticket of the pipeline to a human. Do nothing else; do not try to fix anything.

1. Write the text between the <<<REASON and REASON>>> lines (not those lines themselves), exactly as it is, as UTF-8 to the file
   ${reasonFile}
<<<REASON
${reason}
REASON>>>
2. Run this one command:

  ${ps('flag-for-human.ps1', `-Issue ${number} -Step "${step}" -ReasonFile "${reasonFile}"`)}

Its last line is "FLAG: DONE", "FLAG: FAIL" or "FLAG: ERROR". Report that word as verdict, the LABELLED: and COMMENTED: lines verbatim in lines, and the PROBLEM:/ERROR: lines as problem.`,
    { label: `flag #${number}`, phase: 'Report', schema: STEP_SCHEMA, effort: 'low' },
  )
  entry.steps.flag = flag || { verdict: 'ERROR', lines: [], problem: 'the flag agent did not return' }
  if (entry.steps.flag.verdict !== 'DONE') log(`Could not hand #${number} to a human: ${entry.steps.flag.problem}`)
}

// The final report for the owner, in Turkish: one short summary per merged ticket and
// why the run stopped. Glossary terms and code names stay English.
function turkishSummary() {
  const out = [dryRun ? 'Pipeline dry-run raporu (hiçbir şey push, merge veya close edilmedi).' : 'Pipeline raporu.']
  const lineFor = (entry) => {
    const review = entry.steps.review ? ` Review: ${entry.fixRounds} fix round.` : ''
    const pr = entry.pullRequest ? `, PR #${entry.pullRequest}` : ''
    return `- #${entry.ticket.number} ${entry.ticket.title}${pr}: ${entry.summaryTr || '(özet yok)'}${review}`
  }
  if (report.merged.length) {
    out.push(`${report.merged.length} ticket development'a merge edildi ve issue'su kapatıldı:`)
    for (const entry of report.tickets.filter((t) => t.outcome === 'merged')) out.push(lineFor(entry))
  } else if (!dryRun) {
    out.push('Bu run\'da merge edilen ticket yok.')
  }
  for (const entry of report.tickets.filter((t) => t.outcome === 'green')) {
    out.push('Dry-run\'da yeşil olan ticket (gerçek run merge edip kapatırdı):', lineFor(entry))
  }
  const failure = report.failure
  const stop = {
    'nothing-to-do': 'Hazır ticket kalmadı; run bitti.',
    paused: 'Pause açık olduğu için run ticket\'lar arasında durdu. Devam etmek için: pause-pipeline.ps1 -Resume, sonra pipeline\'ı yeniden başlat.',
    green: dryRun ? 'Dry-run tek ticket çalıştırır; run burada bitti.' : `maxTickets sınırına (${opts.maxTickets}) ulaşıldı; run durdu.`,
    red: failure && (failure.ticket
      ? `Run durdu: #${failure.ticket} ${failure.step} adımında kırmızı: ${clip(failure.what, 400)}${dryRun ? ' (Dry-run: etiket ve yorum yapılmadı.)' : ' Ticket ready-for-human olarak işaretlendi ve issue\'ya ne olduğu yazıldı.'}`
      : `Run durdu: ${failure.step} adımı kırmızı: ${clip(failure.what, 400)}`),
  }[report.outcome]
  if (stop) out.push(stop)
  const parked = report.parked
  if (parked) {
    const wc = report.tickets.at(-1).workingCopy
    const branches = parked.lines.filter((line) => /^PARKED:\s*dry-run\//.test(line)).map((line) => line.replace(/^PARKED:\s*/, ''))
    out.push(parked.verdict !== 'DONE'
      ? `Working copy temizlenemedi (${wc}), olduğu gibi bırakıldı; sonraki run update-working-copy adımında durur: ${clip(parked.problem || `PARK: ${parked.verdict}`, 300)}`
      : branches.length
        ? `Working copy temiz development'a döndü. Dry-run sonucu push edilmedi; incelemek için ${wc} içindeki yerel dal(lar): ${branches.join(', ')}.`
        : `Working copy temiz development'a döndü; dry-run'dan saklanacak commit kalmadı.`)
  }
  return out.join('\n')
}
// The push notification: under 200 characters, one line, Turkish.
function notificationText() {
  const merged = report.merged.length ? `${report.merged.length} ticket merge edildi (${report.merged.map((n) => `#${n}`).join(', ')}).` : 'Merge edilen ticket yok.'
  const failure = report.failure
  const head = {
    'nothing-to-do': 'Pipeline bitti, hazır ticket kalmadı.',
    paused: 'Pipeline pause ile durdu.',
    green: 'Pipeline maxTickets sınırında durdu.',
    red: failure && (failure.ticket ? `Pipeline durdu: #${failure.ticket} ${failure.step} kırmızı, ready-for-human.` : `Pipeline durdu: ${failure.step} kırmızı.`),
  }[report.outcome] || 'Pipeline durdu.'
  return clip(`${head} ${merged}`, 200)
}

// --- One ticket ------------------------------------------------------------------------
async function runTicket(entry) {
  const ticket = entry.ticket
  const wc = entry.workingCopy
  const steps = entry.steps
  const failed = (step, what) => ({ step, what })
  if (ticket.route === 'takeover' && !ticket.pullRequest) {
    return failed('select', `#${ticket.number} has the takeover route but no pull request`)
  }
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
    if (!takeover) return failed('takeover', 'the takeover agent did not return')
    steps.takeover = takeover
    if (takeover.verdict !== 'DONE') return failed('takeover', takeover.problem || `TAKEOVER: ${takeover.verdict}`)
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
      if (!codex) return failed('worker', 'the Codex worker agent did not return')
      steps.worker = codex
      if (codex.verdict !== 'DONE') return failed('worker', codex.problem || `CODEX: ${codex.verdict}`)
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
          ${gateCommand(wc, 'EditMode')}
        (or -Suites PlayMode). ${FOREGROUND} Its last line is GATES: PASS, FAIL or ERROR. Leave the full gate run to the orchestrator, but make sure the suites your change touches are green before you finish.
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
      if (!worker) return failed('worker', 'the Claude worker did not return')
      steps.worker = worker
      if (worker.status !== 'done') return failed('worker', worker.failedSteps.join('; ') || 'the worker reported failed')
    }

    // --- Commit ------------------------------------------------------------------
    phase('Commit')
    const commit = await agent(
      `Run this one command and report its result. Do nothing else; do not try to fix anything.

      ${ps('commit-ticket.ps1', `-Issue ${ticket.number} -Path "${wc}" -BodyFile "${summaryFile}"`)}

    Its last line is "COMMIT: DONE", "COMMIT: FAIL" or "COMMIT: ERROR". Report that word as verdict, the SUBJECT:, BRANCH: and SHA: lines verbatim in lines, and the PROBLEM:/ERROR: lines as problem.`,
      { label: `commit #${ticket.number}`, phase: 'Commit', schema: STEP_SCHEMA, effort: 'low' },
    )
    if (!commit) return failed('commit', 'the commit agent did not return')
    steps.commit = commit
    if (commit.verdict !== 'DONE') return failed('commit', commit.problem || `COMMIT: ${commit.verdict}`)
  }

  // --- Gates -------------------------------------------------------------------------
  // Runs both suites on the working copy as it is, one agent and one foreground call per
  // suite; the second suite runs even when the first is red, so the list of failing
  // tests is complete. Returns {gates} when they are green, else {gates, failure} with the
  // failure report to return.
  async function runGates(label, phaseTitle) {
    const suites = {}
    for (const suite of GATE_SUITES) {
      const result = await agent(
        `Run the ${suite} gate of the pipeline and report the result. Do nothing else; do not try to fix anything.

    ${gateCommand(wc, suite)}

  ${FOREGROUND} Its last line is "GATES: PASS", "GATES: FAIL" or "GATES: ERROR". Copy that line exactly as verdictLine, the "${suite}: ..." result line verbatim in lines, and the failing tests (full name and message) or the ERROR line as problem.
  If the output has no line starting with "GATES:" (the call timed out, was stopped, or its output is cut off), leave verdictLine empty and put the last 20 lines of the output and of ${wc}\\Logs\\gates-${suite.toLowerCase()}.log in problem. Never guess a result, a duration or a cause you did not see.`,
        { label: `${label} ${suite}`, phase: phaseTitle, schema: GATE_SCHEMA, effort: 'low' },
      )
      suites[suite] = gateVerdict(suite, result)
    }
    const all = Object.values(suites)
    const verdict = ['ERROR', 'FAIL'].find((v) => all.some((s) => s.verdict === v)) || 'PASS'
    const gates = {
      verdict,
      lines: all.flatMap((s) => s.lines),
      problem: GATE_SUITES.filter((s) => suites[s].verdict !== 'PASS').map((s) => `${s}: ${suites[s].problem || `GATES: ${suites[s].verdict}`}`).join('\n'),
      suites,
    }
    if (verdict !== 'PASS') return { gates, failure: failed('gates', gates.problem) }
    return { gates }
  }
  phase('Gates')
  const firstGates = await runGates(`gates #${ticket.number}`, 'Gates')
  if (firstGates.gates) steps.gates = firstGates.gates
  if (firstGates.failure) return firstGates.failure

  // The commit the last step left the branch at, from its "SHA:" line.
  const shaOf = (step) => (step.lines.map((line) => /^SHA:\s*([0-9a-f]{7,40})\b/i.exec(line)).find(Boolean) || [])[1]
  let head = shaOf(ticket.route === 'takeover' ? steps.takeover : steps.commit)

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
    if (!head) return failed('review', 'the previous step reported no SHA: line, so the review has no commit to start from')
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
    steps.review = { rounds, fixRounds: 0 }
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
      if (!review) return failed('review', `the review agent of round ${round} did not return`)
      const roundEntry = { round, head, review }
      rounds.push(roundEntry)
      if (!review.ran) return failed('review', review.problem || `the review of round ${round} did not run`)
      if (review.level !== REVIEW_LEVEL) return failed('review', `the review of round ${round} ran at level "${review.level}", not ${REVIEW_LEVEL}`)
      if (review.findings.length === 0) break
      const list = review.findings.map((f, i) => `${i + 1}. ${f.file}:${f.line}: ${f.summary} (${f.failureScenario})`).join('\n')
      if (fixRounds >= MAX_FIX_ROUNDS) {
        return failed('review', `${review.findings.length} findings left after ${MAX_FIX_ROUNDS} review-fix rounds:\n${list}`)
      }

      // --- Fix ---------------------------------------------------------------------
      fixRounds = round
      steps.review.fixRounds = fixRounds
      const summaryFile = `Logs\\review-fix-${ticket.number}-${round}.summary.md`
      const fix = await agent(
        `You are the review fixer of the Star Cartel ticket pipeline. The code review of ticket #${ticket.number} ("${ticket.title}") found the problems below on the branch ${ticket.branch}, in the pipeline working copy:

        ${wc}

      Every file you read or change is inside that folder; the working copy's CLAUDE.md, CONTEXT.md and docs are the project rules. It is on ${ticket.branch} at ${head}. Read the ticket for context: gh issue view ${ticket.number} --repo tuna-d/project-star-cartel

      Findings of review round ${round}:
  ${list}

      Fix every finding, test-first where it is a behaviour bug (a test that fails for the finding, then the fix), following the architecture rules. Change nothing the findings do not need.
      - Run tests only through the gate script: ${gateCommand(wc, 'EditMode')} (or -Suites PlayMode). ${FOREGROUND} The orchestrator runs both suites afterwards.
      - Nobody is watching. Do not ask questions. If a finding cannot be fixed responsibly (it is wrong, it contradicts docs/rules.md or the ticket, or the fix needs a design decision), stop and report status "failed" naming that finding in failedSteps.
      - No git command that writes (no add, commit, branch, checkout, switch, stash, reset, restore, merge, rebase, push): leave the fix as uncommitted changes on ${ticket.branch}. No gh command that writes. Do not run /code-review. No stray files outside Logs.

      When you finish, write your English summary of the fix (what changed and where, 1-5 sentences, plain text, no AI attribution) to:
        ${wc}\\${summaryFile}
      It becomes the body of the fix commit. Then return your report.`,
        { label: `fix #${ticket.number} round ${round}`, phase: 'Review', schema: FIX_SCHEMA },
      )
      if (!fix) return failed('review fix', `the fixer of round ${round} did not return`)
      roundEntry.fix = fix
      if (fix.status !== 'done') return failed('review fix', fix.failedSteps.join('; ') || `the fixer of round ${round} reported failed`)

      const commit = await agent(
        `Run this one command and report its result. Do nothing else; do not try to fix anything.

      ${ps('commit-fix.ps1', `-Issue ${ticket.number} -Round ${round} -ExpectedHead ${head} -Path "${wc}" -BodyFile "${summaryFile}"`)}

    Its last line is "COMMIT: DONE", "COMMIT: FAIL" or "COMMIT: ERROR". Report that word as verdict, the SUBJECT:, BRANCH: and SHA: lines verbatim in lines, and the PROBLEM:/ERROR: lines as problem.`,
        { label: `commit fix #${ticket.number} round ${round}`, phase: 'Review', schema: STEP_SCHEMA, effort: 'low' },
      )
      if (!commit) return failed('review fix', `the commit agent of round ${round} did not return`)
      roundEntry.commit = commit
      if (commit.verdict !== 'DONE') return failed('review fix', commit.problem || `COMMIT: ${commit.verdict}`)
      head = shaOf(commit)
      if (!head) return failed('review fix', `the fix commit of round ${round} reported no SHA: line`)

      const again = await runGates(`gates #${ticket.number} after fix ${round}`, 'Review')
      roundEntry.gates = again.gates
      if (again.failure) return again.failure
    }
    log(`#${ticket.number} passed the review after ${fixRounds} fix round(s).`)
  }
  entry.head = head
  entry.fixRounds = fixRounds
  const built = steps.takeover || steps.worker
  entry.summaryTr = built && built.summaryTr
  return null
}

// --- The run ---------------------------------------------------------------------------
phase('Select')
const awake = await runStep(ps('keep-awake.ps1', '-Action Start'), '"AWAKE: ON", "AWAKE: OFF" or "AWAKE: ERROR"', 'no lines (an empty list)', 'keep awake', 'Select')
report.keepAwake = awake ? awake.verdict : 'ERROR'
if (report.keepAwake !== 'ON') log('Could not keep the computer awake; the run goes on, but it may stop when the computer sleeps.')
try {
  for (let round = 1; ; round++) {
    if (report.tickets.length >= maxTickets) {
      report.outcome = 'green'
      break
    }
    phase('Select')
    const selection = await selectNext(round)
    if (!selection) { await stopAsFailure(null, 'select', 'the selection agent did not return'); break }
    report.workingCopy = selection.workingCopy || report.workingCopy
    if (selection.skipped) report.skipped = selection.skipped
    if (!selection.ok) { await stopAsFailure(null, 'select', selection.error); break }
    if (selection.paused) {
      report.outcome = 'paused'
      log('The pipeline is paused (pause-pipeline.ps1); stopping before the next ticket.')
      break
    }
    if (!selection.selected) {
      report.outcome = 'nothing-to-do'
      log('No ticket is ready.')
      break
    }
    const ticket = selection.selected
    const entry = { ticket, route: ticket.route, workingCopy: selection.workingCopy, steps: { select: selection }, outcome: null }
    report.tickets.push(entry)
    log(`Selected #${ticket.number} (${ticket.worker}, route ${ticket.route}${ticket.pullRequest ? ` PR #${ticket.pullRequest.number}` : ''}): ${ticket.title}`)

    const failure = await runTicket(entry)
    if (failure) { await stopAsFailure(entry, failure.step, failure.what); break }

    if (dryRun) {
      entry.outcome = 'green'
      entry.wouldHaveDone = finishPlan(entry)
      report.wouldHaveDone.push(...entry.wouldHaveDone)
      log(`#${ticket.number} is green.`)
      continue
    }
    phase('Finish')
    const finishFailure = await finishTicket(entry)
    if (finishFailure) { await stopAsFailure(entry, finishFailure.step, finishFailure.what); break }
    entry.outcome = 'merged'
    report.merged.push(ticket.number)
    log(`#${ticket.number} is merged into development and closed.`)
  }
} catch (error) {
  // A bug in this script or an agent call that threw: an unexpected state like any other.
  const open = report.tickets.find((t) => t.outcome === null)
  await stopAsFailure(open || null, 'orchestrator', `the orchestrator script failed: ${error && error.message ? error.message : error}`)
}

phase('Report')
// Compatibility with the one-ticket report: the dry-run's ticket and steps at the top.
const last = report.tickets.at(-1)
// A dry-run never pushes, so its commits live only in the working copy. park-dry-run.ps1
// keeps them on a dry-run/ branch and puts the working copy back on a clean development,
// so the next run can update it and select the ticket again (#195). A real run leaves
// a red ticket's working copy as it is for a look, as the issue comment says.
if (dryRun && last) {
  try {
    report.parked = await runStep(
      ps('park-dry-run.ps1', `-Issue ${last.ticket.number} -Branch "${last.ticket.branch}" -Path "${last.workingCopy}"`),
      '"PARK: DONE", "PARK: FAIL" or "PARK: ERROR"',
      'the PARKED: and WORKING COPY: lines',
      `park #${last.ticket.number}`, 'Report',
    )
  } catch (error) {
    report.parked = { verdict: 'ERROR', lines: [], problem: `the park agent failed: ${error && error.message ? error.message : error}` }
  }
  if (!report.parked) report.parked = { verdict: 'ERROR', lines: [], problem: 'the park agent did not return' }
  if (report.parked.verdict !== 'DONE') log(`Could not park the dry-run: ${report.parked.problem}`)
}
if (last) {
  report.ticket = last.ticket
  report.route = last.route
  report.steps = last.steps
}
report.summaryTr = turkishSummary()
report.notification = notificationText()
if (dryRun) {
  if (report.outcome === 'nothing-to-do') report.wouldHaveDone.push('notify the owner that the queue is empty', 'finish the run')
} else {
  const NOTIFY_SCHEMA = {
    type: 'object',
    properties: {
      sent: { type: 'boolean', description: 'true when PushNotification reported the notification as sent' },
      detail: { type: 'string', description: 'what PushNotification answered' },
    },
    required: ['sent', 'detail'],
  }
  report.notified = await agent(
    `Send the repo owner one push notification and do nothing else. Load the PushNotification tool (ToolSearch with "select:PushNotification") and call it once with status "proactive" and exactly this message:

${report.notification}

Report whether it was sent and what the tool answered. A "not sent" answer (the owner is at the terminal, or notifications are off) is fine: report it as it is and do not retry.`,
    { label: 'notify the owner', phase: 'Report', schema: NOTIFY_SCHEMA, effort: 'low' },
  )
}
const asleep = await runStep(ps('keep-awake.ps1', '-Action Stop'), '"AWAKE: ON", "AWAKE: OFF" or "AWAKE: ERROR"', 'no lines (an empty list)', 'let the computer sleep', 'Report')
if (!asleep || asleep.verdict !== 'OFF') log('Could not stop keep-awake; it lets go by itself after 12 hours, or run keep-awake.ps1 -Action Stop.')
return report
