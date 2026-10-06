// Flow tests for orchestrator.workflow.js: the script runs against scripted subagent
// results, so the order of steps, the review-fix loop and the dry-run report can be
// checked without Claude, Unity or the network.
//   node --test tools/pipeline/tests/orchestrator-flow.test.mjs
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const source = readFileSync(fileURLToPath(new URL('../orchestrator.workflow.js', import.meta.url)), 'utf8')
const AsyncFunction = Object.getPrototypeOf(async function () {}).constructor
const workflow = new AsyncFunction('args', 'agent', 'phase', 'log', source.replace(/^export const meta\b/m, 'const meta'))

const GREEN = { verdict: 'PASS', lines: ['EditMode: 900 passed', 'PlayMode: 40 passed'], problem: '' }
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

// Runs the workflow in dry-run. `reviews` are the review results in order; `on` overrides
// the result of any step by label prefix. Returns the report and every agent call.
async function run({ selected, reviews = [], on = {} }) {
  const calls = []
  const phases = []
  let reviewIndex = 0
  const respond = (label) => {
    for (const [prefix, result] of Object.entries(on)) {
      if (label.startsWith(prefix)) return typeof result === 'function' ? result(label) : result
    }
    if (label === 'select ticket') return { ok: true, error: '', workingCopy: 'C:\\wc', skipped: [], selected }
    if (label.startsWith('worker ')) return { status: 'done', failedSteps: [], summary: 'Adds a score.', summaryTr: 'Skor ekler.', tests: 'green', openPoints: '' }
    if (label.startsWith('codex ')) return { verdict: 'DONE', lines: [], problem: '', summary: 'Adds a score.', summaryTr: 'Skor ekler.' }
    if (label.startsWith('take over ')) return { verdict: 'DONE', lines: ['PR: #31', 'BRANCH: ticket/42-show-the-score', 'MERGED: none', 'SHA: 1111111'], problem: '', summary: 's', summaryTr: 't' }
    if (label.startsWith('commit fix ')) return { verdict: 'DONE', lines: ['BRANCH: ticket/42-show-the-score', `SHA: fade00${label.slice(-1)}`], problem: '' }
    if (label.startsWith('commit ')) return { verdict: 'DONE', lines: ['SUBJECT: Show the score (#42)', 'BRANCH: ticket/42-show-the-score', 'SHA: abc1234'], problem: '' }
    if (label.startsWith('gates ')) return GREEN
    if (label.startsWith('review ')) {
      const result = reviews[reviewIndex++]
      if (!result) throw new Error(`unexpected review call ${label}`)
      return result
    }
    if (label.startsWith('fix ')) return { status: 'done', failedSteps: [], summary: 'Guards the score.', summaryTr: 'Skoru korur.' }
    throw new Error(`unexpected agent call ${label}`)
  }
  const agent = async (prompt, opts) => {
    calls.push({ prompt, opts, label: opts.label })
    return respond(opts.label)
  }
  const report = await workflow({ dryRun: true }, agent, (p) => phases.push(p), () => {})
  return { report, calls, labels: calls.map((c) => c.label), phases }
}

test('a ticket without needs-claude-review skips the review stage', async () => {
  const { report, labels, phases } = await run({ selected: ticket(['ready-for-claude']) })
  assert.equal(report.outcome, 'green')
  assert.deepEqual(labels, ['select ticket', 'worker #42', 'commit #42', 'gates #42'])
  assert.ok(!phases.includes('Review'))
  assert.equal(report.steps.review, undefined)
})

test('a clean review lets the ticket through without a fix', async () => {
  const { report, labels } = await run({ selected: ticket(['ready-for-claude', 'needs-claude-review']), reviews: [review()] })
  assert.equal(report.outcome, 'green')
  assert.deepEqual(labels, ['select ticket', 'worker #42', 'commit #42', 'gates #42', 'review #42 round 1'])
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
    'select ticket', 'codex #42', 'commit #42', 'gates #42',
    'review #42 round 1', 'fix #42 round 1', 'commit fix #42 round 1', 'gates #42 after fix 1',
    'review #42 round 2',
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
  assert.equal(labels.at(-1), 'review #42 round 3')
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
    on: { 'gates #42 after fix': { verdict: 'FAIL', lines: [], problem: 'ScoreTests.Null failed' } },
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'gates')
  assert.equal(labels.at(-1), 'gates #42 after fix 1')
})

test('a fixer that cannot finish stops the run before any commit', async () => {
  const { report, labels } = await run({
    selected: ticket(['ready-for-claude', 'needs-claude-review']),
    reviews: [review(finding('a'))],
    on: { 'fix ': { status: 'failed', failedSteps: ['the finding contradicts docs/rules.md'], summary: '', summaryTr: '' } },
  })
  assert.equal(report.outcome, 'red')
  assert.equal(report.failedStep, 'review fix')
  assert.equal(labels.at(-1), 'fix #42 round 1')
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
