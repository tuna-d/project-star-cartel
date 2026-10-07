// Flow tests for the orchestrator (.claude/workflows/star-cartel-pipeline.js): the script
// runs against scripted subagent results, so the order of steps, the review-fix loop and
// the dry-run report can be checked without Claude, Unity or the network.
//   node --test tools/pipeline/tests/orchestrator-flow.test.mjs
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const source = readFileSync(fileURLToPath(new URL('../../../.claude/workflows/star-cartel-pipeline.js', import.meta.url)), 'utf8')
const AsyncFunction = Object.getPrototypeOf(async function () {}).constructor
// The script with MERGE_RIGHTS set either way, so the real-run tests hold before and
// after the pilot (#186) switches merge rights on.
const MERGE_RIGHTS_LINE = /^const MERGE_RIGHTS = (true|false)\r?$/m
assert.match(source, MERGE_RIGHTS_LINE, 'the orchestrator declares MERGE_RIGHTS on a line of its own')
const compile = (mergeRights) => new AsyncFunction('args', 'agent', 'phase', 'log',
  source.replace(/^export const meta\b/m, 'const meta').replace(MERGE_RIGHTS_LINE, `const MERGE_RIGHTS = ${mergeRights}`))
const workflow = compile(true)
const workflowWithoutMergeRights = compile(false)

// One gate agent per suite: label "gates #42 EditMode" and so on.
const suiteOf = (label) => label.split(' ').at(-1)
const GREEN = (label) => ({ verdictLine: 'GATES: PASS', lines: [`${suiteOf(label)}: PASS  900 passed, 0 skipped (120s)`], problem: '' })
const RED = (problem) => ({ verdictLine: 'GATES: FAIL', lines: [], problem })
const GATES = ['gates #42 EditMode', 'gates #42 PlayMode']
const finding = (summary) => ({ file: 'Assets/Score.cs', line: 3, summary, failureScenario: 'a null player throws' })
const review = (...findings) => ({ ran: true, level: 'medium', findings, problem: '' })

function ticket(labels, route = 'claude') {
  return {
    number: 42,
    title: 'Show the score',
    labels,
    worker: route === 'claude' ? 'claude' : 'codex',
    route,
    branch: 'ticket/42-show-the-score',
    ...(route === 'takeover' ? { pullRequest: { number: 31, branch: 'ticket/42-show-the-score', url: 'https://x/31' } } : {}),
  }
}

const KEEP_AWAKE = ['keep awake', 'let the computer sleep']

// Runs the workflow, in dry-run unless `args` says otherwise. `selections` are the
// selected tickets in order (null: the queue is empty; the default is `selected` once,
// then empty); `reviews` the review results in order; `on` overrides the result of any
// step by label prefix. Returns the report, every agent call and the labels without the
// keep-awake steps.
async function run({ selected, selections, reviews = [], on = {}, args = { dryRun: true } }) {
  const calls = []
  const phases = []
  const logs = []
  let reviewIndex = 0
  let selectIndex = 0
  const queue = selections || [selected]
  const respond = (label) => {
    for (const [prefix, result] of Object.entries(on)) {
      if (label.startsWith(prefix)) return typeof result === 'function' ? result(label) : result
    }
    if (label.startsWith('select ticket')) {
      const next = queue[selectIndex++] || undefined
      return { ok: true, error: '', paused: false, workingCopy: 'C:\\wc', skipped: [], ...(next ? { selected: next } : {}) }
    }
    if (label === 'keep awake') return { verdict: 'ON', lines: [], problem: '' }
    if (label === 'let the computer sleep') return { verdict: 'OFF', lines: [], problem: '' }
    if (label.startsWith('worker ')) return { status: 'done', failedSteps: [], summary: 'Adds a score.', summaryTr: 'Skor ekler.', tests: 'green', openPoints: '' }
    if (label.startsWith('codex ')) return { verdict: 'DONE', lines: [], problem: '', summary: 'Adds a score.', summaryTr: 'Skor ekler.' }
    if (label.startsWith('take over ')) return { verdict: 'DONE', lines: ['PR: #31', 'BRANCH: ticket/42-show-the-score', 'MERGED: none', 'SHA: 1111111'], problem: '', summary: 's', summaryTr: 'Codex PR skor ekler.' }
    if (label.startsWith('commit fix ')) return { verdict: 'DONE', lines: ['BRANCH: ticket/42-show-the-score', `SHA: fade00${label.slice(-1)}`], problem: '' }
    if (label.startsWith('commit ')) return { verdict: 'DONE', lines: ['SUBJECT: Show the score (#42)', 'BRANCH: ticket/42-show-the-score', 'SHA: abc1234'], problem: '' }
    if (label.startsWith('gates ')) return GREEN(label)
    if (label.startsWith('review ')) {
      const result = reviews[reviewIndex++]
      if (!result) throw new Error(`unexpected review call ${label}`)
      return result
    }
    if (label.startsWith('fix ')) return { status: 'done', failedSteps: [], summary: 'Guards the score.', summaryTr: 'Skoru korur.' }
    if (label.startsWith('finish ')) {
      const n = label.slice('finish #'.length)
      return { verdict: 'DONE', lines: [`PUSHED: ticket/${n}-x abc1234`, `PR: #5${n.slice(-1)} https://x/5${n.slice(-1)}`, `MERGED: #5${n.slice(-1)} into development m000000`, `CLOSED: #${n}`], problem: '' }
    }
    if (label.startsWith('flag ')) return { verdict: 'DONE', lines: ['LABELLED: #42 ready-for-human', 'COMMENTED: #42'], problem: '' }
    if (label === 'notify the owner') return { sent: true, detail: 'sent' }
    if (label.startsWith('park ')) return { verdict: 'DONE', lines: ['PARKED: dry-run/42-show-the-score-20261007-120000 abc1234', 'WORKING COPY: development d000000, clean'], problem: '' }
    throw new Error(`unexpected agent call ${label}`)
  }
  const agent = async (prompt, opts) => {
    calls.push({ prompt, opts, label: opts.label })
    return respond(opts.label)
  }
  const report = await workflow(args, agent, (p) => phases.push(p), (m) => logs.push(m))
  const labels = calls.map((c) => c.label).filter((l) => !KEEP_AWAKE.includes(l))
  return { report, calls, labels, allLabels: calls.map((c) => c.label), phases, logs }
}
const real = (extra = {}) => ({ dryRun: false, ...extra })
// The reason the flag agent is told to write to the reason file, verbatim.
const decodeReason = (prompt) => /<<<REASON\n([\s\S]*?)\nREASON>>>/.exec(prompt)[1]
const SIDE_EFFECTS = /^(finish|flag|notify)/

test('a ticket without needs-claude-review skips the review stage', async () => {
  const { report, labels, phases } = await run({ selected: ticket(['ready-for-claude']) })
  assert.equal(report.outcome, 'green')
  assert.deepEqual(labels, ['select ticket', 'worker #42', 'commit #42', ...GATES, 'park #42'])
  assert.ok(!phases.includes('Review'))
  assert.equal(report.steps.review, undefined)
})

test('a clean review lets the ticket through without a fix', async () => {
  const { report, labels } = await run({ selected: ticket(['ready-for-claude', 'needs-claude-review']), reviews: [review()] })
  assert.equal(report.outcome, 'green')
  assert.deepEqual(labels, ['select ticket', 'worker #42', 'commit #42', ...GATES, 'review #42 round 1', 'park #42'])
  assert.equal(report.steps.review.rounds.length, 1)
  assert.equal(report.steps.review.fixRounds, 0)
})

test('findings lead to a Claude fix on the same branch, a commit and a new gate run', async () => {
  const { report, labels, calls } = await run({
    selected: ticket(['ready-for-codex', 'needs-claude-review'], 'codex'),
    reviews: [review(finding('null player')), review()],
  })
  assert.equal(report.outcome, 'green')
  assert.deepEqual(labels, [
    'select ticket', 'codex #42', 'commit #42', ...GATES,
    'review #42 round 1', 'fix #42 round 1', 'commit fix #42 round 1', 'gates #42 after fix 1 EditMode', 'gates #42 after fix 1 PlayMode',
    'review #42 round 2', 'park #42',
  ])
  const fix = calls.find((c) => c.label === 'fix #42 round 1')
  assert.match(fix.prompt, /null player/, 'the fixer is not given the finding')
  assert.match(fix.prompt, /ticket\/42-show-the-score/, 'the fixer is not told the branch')
  assert.equal(fix.opts.model, undefined, 'the fixer must be a Claude subagent like the worker')
  const commitFix = calls.find((c) => c.label === 'commit fix #42 round 1')
  assert.match(commitFix.prompt, /commit-fix\.ps1/)
  assert.match(commitFix.prompt, /-Round 1/)
  assert.match(commitFix.prompt, /-ExpectedHead abc1234/, 'the fix is not checked against the ticket commit')
  const secondReview = calls.find((c) => c.label === 'review #42 round 2')
  assert.match(secondReview.prompt, /fade001/, 'the second review does not see the fix commit')
  assert.equal(report.steps.review.fixRounds, 1)
})

test('after two fix rounds with findings left, the ticket is reported as a failure', async () => {
  const { report, labels } = await run({
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a')), review(finding('b')), review(finding('c'), finding('d'))],
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'review')
  assert.equal(labels.filter((l) => l.startsWith('fix ')).length, 2)
  assert.equal(labels.filter((l) => l.startsWith('review ')).length, 3)
  assert.equal(labels.at(-2), 'review #42 round 3')
  assert.ok(report.wouldHaveDone.includes('label #42 ready-for-human'))
  const comment = report.wouldHaveDone.find((w) => w.startsWith('comment on #42'))
  assert.match(comment, /2 findings left after 2 review-fix rounds/)
  assert.ok(!report.wouldHaveDone.some((w) => w.startsWith('merge')), 'a red ticket would still be merged')
})

test('the commit of the second fix round is checked against the first fix commit', async () => {
  const { calls } = await run({
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a')), review(finding('b')), review()],
  })
  const second = calls.find((c) => c.label === 'commit fix #42 round 2')
  assert.match(second.prompt, /-Round 2/)
  assert.match(second.prompt, /-ExpectedHead fade001/)
})

test('red gates after a fix stop the run', async () => {
  const { report, labels } = await run({
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a'))],
    on: { 'gates #42 after fix': RED('ScoreTests.Null failed') },
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'gates')
  assert.equal(labels.at(-2), 'gates #42 after fix 1 PlayMode')
})

test('a fixer that cannot finish stops the run before any commit', async () => {
  const { report, labels } = await run({
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a'))],
    on: { 'fix ': { status: 'failed', failedSteps: ['the finding contradicts docs/rules.md'], summary: '', summaryTr: '' } },
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'review fix')
  assert.equal(labels.at(-2), 'fix #42 round 1')
})

test('a review that did not run, or ran at another level, is a failure', async () => {
  for (const bad of [{ ran: false, level: 'medium', findings: [], problem: 'no code-review skill' }, { ...review(), level: 'high' }]) {
    const { report } = await run({ selected: ticket(['ready-for-claude', 'needs-claude-review']), reviews: [bad] })
    assert.equal(report.outcome, 'red', JSON.stringify(bad))
    assert.equal(report.failedStep, 'review')
  }
})

test('the review always runs code-review at medium and never at a higher level', async () => {
  const { calls } = await run({
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a')), review(finding('b')), review()],
  })
  const reviews = calls.filter((c) => c.label.startsWith('review '))
  assert.equal(reviews.length, 3)
  for (const call of reviews) {
    assert.match(call.prompt, /code-review/)
    assert.match(call.prompt, /args "medium /)
    assert.doesNotMatch(call.prompt, /ultra|\bhigh\b|\bxhigh\b|\bmax\b/i)
  }
})

test('a takeover with review fixes would push the fix commits to the PR', async () => {
  const { report } = await run({
    selected: ticket(['ready-for-codex', 'needs-claude-review'], 'takeover'),
    reviews: [review(finding('a')), review()],
  })
  assert.equal(report.outcome, 'green')
  const push = report.wouldHaveDone.findIndex((w) => w.startsWith('push ticket/42-show-the-score'))
  const merge = report.wouldHaveDone.findIndex((w) => w.startsWith('merge PR #31'))
  assert.ok(push >= 0 && push < merge, report.wouldHaveDone.join(' | '))
  assert.match(report.wouldHaveDone[push], /review fix/)
})

// --- Real runs (#184) ----------------------------------------------------------------
const second = { ...ticket(['ready-for-claude']), number: 43, title: 'Show the round', branch: 'ticket/43-show-the-round' }

test('dryRun has to be passed explicitly', async () => {
  for (const args of [undefined, {}, { dryRun: 'yes' }]) {
    await assert.rejects(workflow(args, async () => null, () => {}, () => {}), /dryRun/, JSON.stringify(args))
  }
})

test('without merge rights a real run is refused before any step, and a dry-run still runs', async () => {
  const labels = []
  const agent = async (prompt, opts) => { labels.push(opts.label); return null }
  await assert.rejects(workflowWithoutMergeRights({ dryRun: false }, agent, () => {}, () => {}), /merge rights.*#186.*dry-run/is)
  assert.deepEqual(labels, [])
  await workflowWithoutMergeRights({ dryRun: true }, agent, () => {}, () => {})
  assert.ok(labels.includes('select ticket'), labels.join(', '))
})

test('a dry-run performs no push, merge, close, relabel or notification, green or red', async () => {
  const green = await run({ selected: ticket(['ready-for-claude']) })
  const red = await run({ selected: ticket(['ready-for-claude']), on: { 'gates ': RED('X failed') } })
  const empty = await run({ selections: [null] })
  for (const { labels, report } of [green, red, empty]) {
    assert.deepEqual(labels.filter((l) => SIDE_EFFECTS.test(l)), [], labels.join(' | '))
    assert.equal(report.mode, 'dry-run')
    assert.equal(report.notified, undefined)
  }
  assert.ok(green.report.wouldHaveDone.some((w) => w.startsWith('merge')))
  assert.ok(red.report.wouldHaveDone.includes('label #42 ready-for-human'))
})

test('a dry-run stops after one ticket, even when more are ready', async () => {
  const { labels, report } = await run({ selections: [ticket(['ready-for-claude']), second] })
  assert.equal(labels.filter((l) => l.startsWith('select ticket')).length, 1)
  assert.equal(report.tickets.length, 1)
})

test('a real run merges each green ticket, closes it and goes on until the queue is empty', async () => {
  const { report, labels, calls } = await run({ args: real(), selections: [ticket(['ready-for-claude']), second, null] })
  assert.equal(report.mode, 'real')
  assert.equal(report.outcome, 'nothing-to-do')
  assert.deepEqual(report.merged, [42, 43])
  assert.deepEqual(labels, [
    'select ticket', 'worker #42', 'commit #42', ...GATES, 'finish #42',
    'select ticket 2', 'worker #43', 'commit #43', 'gates #43 EditMode', 'gates #43 PlayMode', 'finish #43',
    'select ticket 3', 'notify the owner',
  ])
  const finish = calls.find((c) => c.label === 'finish #42')
  assert.match(finish.prompt, /finish-ticket\.ps1/)
  assert.match(finish.prompt, /-ExpectedHead abc1234/, 'the merge is not pinned to the gated commit')
  assert.match(finish.prompt, /-BodyFile "Logs\\claude-42\.summary\.md"/)
  assert.doesNotMatch(finish.prompt, /-PullRequest/)
  assert.deepEqual(report.wouldHaveDone, [], 'a real run has nothing it would have done')
})

test('the final report is Turkish, one short summary per merged ticket', async () => {
  const { report } = await run({ args: real(), selections: [ticket(['ready-for-claude']), second, null] })
  const lines = report.summaryTr.split('\n')
  assert.match(report.summaryTr, /2 ticket development'a merge edildi/)
  assert.ok(lines.some((l) => l.startsWith('- #42 Show the score, PR #52: Skor ekler.')), report.summaryTr)
  assert.ok(lines.some((l) => l.startsWith('- #43 Show the round, PR #53: Skor ekler.')), report.summaryTr)
  assert.match(report.summaryTr, /Hazır ticket kalmadı/)
})

test('the owner is notified once, in under 200 characters, when the run ends', async () => {
  const { calls, report } = await run({ args: real(), selections: [ticket(['ready-for-claude']), null] })
  const notify = calls.filter((c) => c.label === 'notify the owner')
  assert.equal(notify.length, 1)
  assert.match(notify[0].prompt, /PushNotification/)
  assert.ok(notify[0].prompt.includes(report.notification))
  assert.ok(report.notification.length <= 200)
  assert.match(report.notification, /#42/)
})

for (const [name, on, step] of [
  ['a red gate', { 'gates ': RED('ScoreTests.Null failed: expected 0') }, 'gates'],
  ['a worker that cannot finish', { 'worker ': { status: 'failed', failedSteps: ['the spec has a gap'], summary: '', summaryTr: '', tests: '', openPoints: '' } }, 'worker'],
  ['a refused merge', { 'finish ': { verdict: 'FAIL', lines: ['PUSHED: ticket/42-show-the-score abc1234', 'PR: #52 https://x/52'], problem: 'gh pr merge failed' } }, 'finish'],
  ['an agent that died', { 'commit ': null }, 'commit'],
]) {
  test(`${name} labels the ticket ready-for-human, comments, notifies and stops the run`, async () => {
    const { report, labels, calls } = await run({ args: real(), selections: [ticket(['ready-for-claude']), second], on })
    assert.equal(report.outcome, 'red')
    assert.equal(report.failedStep, step)
    assert.deepEqual(report.merged, [])
    const flag = calls.find((c) => c.label === 'flag #42')
    assert.ok(flag, labels.join(' | '))
    assert.match(flag.prompt, new RegExp(`flag-for-human\\.ps1" -Issue 42 -Step "${step}" -ReasonFile "C:\\\\wc\\\\Logs\\\\flag-42\\.reason\\.md"`))
    assert.doesNotMatch(flag.prompt, /base64/i, 'the reason must not have to be copied as base64')
    const reason = decodeReason(flag.prompt)
    assert.match(reason, /Branch: ticket\/42-show-the-score/)
    assert.deepEqual(labels.slice(-2), ['flag #42', 'notify the owner'])
    assert.ok(!labels.includes('select ticket 2'), 'the run went on after a red ticket')
    assert.match(report.notification, /#42/)
    assert.match(report.summaryTr, /Run durdu: #42/)
  })
}

test('the reason in the issue comment carries the failing tests and survives non-ASCII text', async () => {
  const problem = 'ScoreTests.Null failed: expected 0 → got null, ölçü'
  const { calls } = await run({ args: real(), selected: ticket(['ready-for-claude']), on: { 'gates #42 PlayMode': RED(problem) } })
  const reason = decodeReason(calls.find((c) => c.label === 'flag #42').prompt)
  assert.ok(reason.startsWith(`PlayMode: ${problem}`), reason)
})

test('a refused merge tells the issue what was already done', async () => {
  const { calls } = await run({
    args: real(), selected: ticket(['ready-for-claude']),
    on: { 'finish ': { verdict: 'FAIL', lines: ['PUSHED: ticket/42-show-the-score abc1234', 'PR: #52 https://x/52'], problem: 'gh pr merge failed' } },
  })
  const reason = decodeReason(calls.find((c) => c.label === 'flag #42').prompt)
  assert.match(reason, /gh pr merge failed/)
  assert.match(reason, /PR: #52/)
})

test('an unresolved review finding is a failure in a real run too', async () => {
  const { report, labels } = await run({
    args: real(),
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a')), review(finding('b')), review(finding('c'))],
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'review')
  assert.ok(!labels.some((l) => l.startsWith('finish')))
  assert.ok(labels.includes('flag #42'))
})

test('a failed selection notifies the owner without labelling any ticket', async () => {
  const { report, labels } = await run({ args: real(), on: { 'select ticket': { ok: false, error: 'development cannot be fast-forwarded', paused: false, workingCopy: '', skipped: [] } } })
  assert.equal(report.outcome, 'red')
  assert.deepEqual(labels, ['select ticket', 'notify the owner'])
})

test('after review fixes the merge is pinned to the last fix commit', async () => {
  const { calls } = await run({
    args: real(),
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a')), review()],
  })
  assert.match(calls.find((c) => c.label === 'finish #42').prompt, /-ExpectedHead fade001/)
})

test('a takeover merges the existing PR instead of opening one', async () => {
  const { calls, report } = await run({ args: real(), selections: [ticket(['ready-for-codex'], 'takeover'), null] })
  const finish = calls.find((c) => c.label === 'finish #42')
  assert.match(finish.prompt, /-PullRequest 31/)
  assert.match(finish.prompt, /-ExpectedHead 1111111/)
  assert.doesNotMatch(finish.prompt, /-BodyFile/)
  assert.deepEqual(report.merged, [42])
})

test('a pause stops the run before the next ticket and notifies the owner', async () => {
  let selects = 0
  const { report, labels, calls } = await run({
    args: real(),
    on: {
      'select ticket': () => (++selects === 1
        ? { ok: true, error: '', paused: false, workingCopy: 'C:\\wc', skipped: [], selected: ticket(['ready-for-claude']) }
        : { ok: true, error: '', paused: true, workingCopy: '', skipped: [] }),
    },
  })
  assert.equal(report.outcome, 'paused')
  assert.deepEqual(report.merged, [42])
  assert.deepEqual(labels.slice(-2), ['select ticket 2', 'notify the owner'])
  assert.match(calls[1].prompt, /pause-pipeline\.ps1" -Status/, 'the selection does not check the pause')
  assert.match(report.summaryTr, /pause-pipeline\.ps1 -Resume/)
})

test('maxTickets stops a real run after that many tickets', async () => {
  const { report, labels } = await run({ args: real({ maxTickets: 1 }), selections: [ticket(['ready-for-claude']), second] })
  assert.equal(report.outcome, 'green')
  assert.deepEqual(report.merged, [42])
  assert.equal(labels.filter((l) => l.startsWith('select ticket')).length, 1)
})

test('the computer is kept awake from the first step to the last, also on a red run', async () => {
  for (const on of [{}, { 'gates ': RED('red') }, { 'select ticket': null }]) {
    const { allLabels, calls } = await run({ args: real(), selected: ticket(['ready-for-claude']), on })
    assert.equal(allLabels[0], 'keep awake', JSON.stringify(on))
    assert.equal(allLabels.at(-1), 'let the computer sleep', JSON.stringify(on))
    assert.match(calls[0].prompt, /keep-awake\.ps1" -Action Start/)
    assert.match(calls.at(-1).prompt, /keep-awake\.ps1" -Action Stop/)
  }
})

test('an exception in the script is an unexpected state: flagged, notified, and the computer may sleep again', async () => {
  const { report, labels, allLabels } = await run({
    args: real(),
    selected: ticket(['ready-for-claude']),
    on: { 'gates ': () => { throw new Error('boom') } },
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'orchestrator')
  assert.ok(labels.includes('flag #42'))
  assert.ok(labels.includes('notify the owner'))
  assert.equal(allLabels.at(-1), 'let the computer sleep')
})

// --- Gates that finish, and a dry-run that cleans up (#195) -------------------------------
test('the gates run one foreground call per suite, inside the shell timeout, never in the background', async () => {
  const { calls, report } = await run({ selected: ticket(['ready-for-claude']) })
  const gates = calls.filter((c) => c.label.startsWith('gates '))
  assert.deepEqual(gates.map((c) => c.label), GATES)
  for (const call of gates) {
    const suite = suiteOf(call.label)
    assert.match(call.prompt, new RegExp(`run-gates\\.ps1" -Path "C:\\\\wc" -Suites ${suite} -TimeoutMinutes 9\\b`))
    assert.match(call.prompt, /foreground/)
    assert.match(call.prompt, /600000/)
    assert.doesNotMatch(call.prompt, /start it with run_in_background/)
  }
  assert.equal(report.steps.gates.verdict, 'PASS')
  assert.deepEqual(Object.keys(report.steps.gates.suites), ['EditMode', 'PlayMode'])
})

test('the worker and the fixer run their gate checks the same foreground way', async () => {
  const { calls } = await run({ selected: ticket(['ready-for-claude', 'needs-claude-review']), reviews: [review(finding('a')), review()] })
  for (const label of ['worker #42', 'fix #42 round 1']) {
    const prompt = calls.find((c) => c.label === label).prompt
    assert.match(prompt, /-Suites EditMode -TimeoutMinutes 9/, label)
    assert.match(prompt, /foreground/, label)
    assert.match(prompt, /600000/, label)
    assert.doesNotMatch(prompt, /start it with run_in_background/, label)
  }
})

test('a gate agent that saw no GATES: line is an ERROR with the last log lines, not a guessed result', async () => {
  const cut = { verdictLine: '', lines: [], problem: 'Logs\\gates-editmode.log ends with: IPC stream failed (Not connected)' }
  const { report } = await run({ selected: ticket(['ready-for-claude']), on: { 'gates #42 EditMode': cut } })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'gates')
  assert.equal(report.steps.gates.verdict, 'ERROR')
  assert.equal(report.steps.gates.suites.EditMode.verdict, 'ERROR')
  assert.equal(report.steps.gates.suites.PlayMode.verdict, 'PASS', 'the other suite still runs')
  assert.match(report.failure.what, /EditMode: no "GATES:" line/)
  assert.match(report.failure.what, /IPC stream failed \(Not connected\)/)
})

test('a PASS without its suite line, or a gate agent that did not return, is an ERROR', async () => {
  for (const bad of [{ verdictLine: 'GATES: PASS', lines: [], problem: '' }, null, { verdictLine: 'GATES: PASSED', lines: ['EditMode: PASS'], problem: '' }]) {
    const { report } = await run({ selected: ticket(['ready-for-claude']), on: { 'gates #42 EditMode': bad } })
    assert.equal(report.outcome, 'red', JSON.stringify(bad))
    assert.equal(report.steps.gates.suites.EditMode.verdict, 'ERROR', JSON.stringify(bad))
  }
})

test('red tests in one suite are FAIL with that suite named', async () => {
  const { report } = await run({ selected: ticket(['ready-for-claude']), on: { 'gates #42 PlayMode': RED('MainMenuTests.Quit failed') } })
  assert.equal(report.steps.gates.verdict, 'FAIL')
  assert.equal(report.failure.what, 'PlayMode: MainMenuTests.Quit failed')
})

test('a dry-run parks the working copy at the end, green or red, and reports where its result is', async () => {
  const green = await run({ selected: ticket(['ready-for-claude']) })
  const red = await run({ selected: ticket(['ready-for-claude']), on: { 'worker ': { status: 'failed', failedSteps: ['gap'], summary: '', summaryTr: '', tests: '', openPoints: '' } } })
  for (const { labels, calls, report } of [green, red]) {
    assert.equal(labels.at(-1), 'park #42', labels.join(' | '))
    const park = calls.find((c) => c.label === 'park #42')
    assert.match(park.prompt, /park-dry-run\.ps1" -Issue 42 -Branch "ticket\/42-show-the-score" -Path "C:\\wc"/)
    assert.equal(report.parked.verdict, 'DONE')
    assert.match(report.summaryTr, /dry-run\/42-show-the-score-20261007-120000/)
    assert.match(report.summaryTr, /C:\\wc/)
  }
})

test('a takeover dry-run parks the PR branch', async () => {
  const { calls } = await run({ selected: ticket(['ready-for-codex'], 'takeover') })
  assert.match(calls.find((c) => c.label === 'park #42').prompt, /-Branch "ticket\/42-show-the-score"/)
})

test('a failed park is in the report, and the run still ends', async () => {
  const { report, allLabels } = await run({
    selected: ticket(['ready-for-claude']),
    on: { 'park ': { verdict: 'FAIL', lines: [], problem: 'The working copy is on ticket/7-other' } },
  })
  assert.equal(report.outcome, 'green', 'parking does not change the ticket outcome')
  assert.match(report.summaryTr, /ticket\/7-other/)
  assert.equal(allLabels.at(-1), 'let the computer sleep')
})

test('nothing is parked when no ticket was selected, or in a real run', async () => {
  const empty = await run({ selections: [null] })
  const realRed = await run({ args: real(), selected: ticket(['ready-for-claude']), on: { 'gates ': RED('red') } })
  for (const { labels } of [empty, realRed]) assert.ok(!labels.some((l) => l.startsWith('park')), labels.join(' | '))
})
