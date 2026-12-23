const { createHash } = require('node:crypto');
const cases = require('./cases.json');

/** `DEFAULT_PAGE_SIZE` of `packages/client`: what a read with no `size` is cut into. */
const PAGE = 25;
const DAY = 24 * 60 * 60 * 1000;

const uuid = (seed) => {
  const hex = createHash('sha256').update(seed).digest('hex');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-7${hex.slice(13, 16)}-8${hex.slice(17, 20)}-${hex.slice(20, 32)}`;
};

const user = (name) => ({ id: uuid(name), displayName: name, email: `${name.toLowerCase().replace(/\s+/g, '.')}@example.test` });

/** An instant as the server writes one. */
const instant = (at) => new Date(`${at}:00Z`).toISOString().replace('.000Z', '+00:00');

const PROJECT = { projectId: uuid('project HM'), projectKey: 'HM' };

/** `DoneItem`, from "PERSON:Nora" and the little else a case states. */
function doneItem({ kind = 'ISSUE_DONE', at, by, key = null, title, withAi }) {
  const [actorKind, name] = by.split(':');
  const id = (of, wanted) => (kind === wanted ? uuid(`${of} ${title}`) : null);
  return {
    ...PROJECT,
    kind,
    at: instant(at),
    by: { kind: actorKind, user: name ? user(name) : null },
    title,
    issueKey: key,
    releaseId: kind.startsWith('RELEASE_') || kind === 'RUNBOOK_RUN' || kind === 'FINDING_LOGGED'
      ? uuid(`release ${title}`) : null,
    runId: id('run', 'RUNBOOK_RUN'),
    testRunId: id('test run', 'TEST_RUN'),
    findingId: id('finding', 'FINDING_LOGGED'),
    withAi: withAi ?? (actorKind === 'ASSISTANT' || actorKind === 'SERVER_AGENT'),
  };
}

const issue = ({ key, title, summary = null, role = 'WORKING', assignee, blocked = false }) => ({
  ...PROJECT, issueKey: key, title, summary, role, assignee: assignee ? user(assignee) : null, blocked,
});

const release = ({ stackName, version, passed, failed, toTest, inProduction = false }) => ({
  ...PROJECT, releaseId: uuid(`release ${stackName} ${version}`), stackName, version, passed, failed, toTest, inProduction,
});

const run = ({ areaName = null, part = 1, startedBy, startedAt }) => ({
  runId: uuid(`run ${areaName} ${part}`), releaseId: uuid(`release of ${areaName}`), projectKey: PROJECT.projectKey,
  areaName, part, startedBy: user(startedBy), startedAt: instant(startedAt),
});

/** As `tcms_read_home` cuts a list: `packages/mcp/src/home.ts`, `pageOf`. */
function pageOf(rows, page) {
  const items = rows.slice(page * PAGE, (page + 1) * PAGE);
  return {
    items, page, size: PAGE, total: rows.length, hasMore: (page + 1) * PAGE < rows.length, truncated: rows.length > items.length,
  };
}

/** The pages `WriteDigest.md` reads: until `issues` has no more and `done` is older than the period, or has no more. */
function reads(given, periodFrom, periodTo) {
  // The server counts `30d` from the day of the run, 00:00 UTC, which is later than `periodTo` when a job waited.
  const now = instant(given.ranAt ?? given.periodTo);
  const from = new Date(Math.floor(Date.parse(now) / DAY) * DAY - 29 * DAY).toISOString().replace('.000Z', '+00:00');
  const done = (given.done ?? []).map(doneItem).sort((a, b) => Date.parse(b.at) - Date.parse(a.at));
  const issues = (given.issues ?? []).map(issue);

  const outside = done.filter((item) => Date.parse(item.at) < Date.parse(periodFrom) || Date.parse(item.at) > Date.parse(periodTo));
  if (!done.some((item) => Date.parse(item.at) < Date.parse(periodFrom))) {
    throw new Error(`'${given.name}' has no done entry older than its period`);
  }
  if (done.some((item) => Date.parse(item.at) < Date.parse(from) || Date.parse(item.at) > Date.parse(now))) {
    throw new Error(`'${given.name}' has a done entry the read could not answer`);
  }
  if (outside.length > 0 && !(given.expected.notReported ?? []).length) {
    throw new Error(`'${given.name}' does not say what must not be reported`);
  }

  const pages = [];
  for (let page = 0; ; page += 1) {
    const read = {
      from,
      to: now,
      issues: pageOf(issues, page),
      releases: (given.releases ?? []).map(release),
      runs: (given.runs ?? []).map(run),
      aiQueued: given.aiQueued ?? 0,
      aiRunning: given.aiRunning ?? 0,
      done: pageOf(done, page),
      aiWork: (given.aiWork ?? []).map(([jobKind, count]) => ({ ...PROJECT, jobKind, count })),
      digests: given.digest ? [{
        ...PROJECT,
        body: given.digest.body,
        periodFrom: instant(given.digest.periodFrom),
        periodTo: instant(given.digest.periodTo),
        writtenAt: instant(given.digest.periodTo),
        payer: 'SERVER_AGENT',
        writtenBy: user('Server agent'),
      }] : [],
    };
    pages.push(read);
    const oldest = read.done.items.at(-1);
    const moreDone = read.done.hasMore && Date.parse(oldest.at) >= Date.parse(periodFrom);
    if (!read.issues.hasMore && !moreDone) return pages;
  }
}

// The rules every digest keeps, then only what an example expects, so the report names what was checked.
const ALWAYS = ['shape', 'length', 'plain', 'keys', 'numbers', 'dates', 'waiting'];
const WHEN_EXPECTED = ['finished', 'who', 'mentions', 'quiet', 'notReported', 'absent'];

module.exports = () => {
  if (cases.length < 10) throw new Error(`${cases.length} examples, at least 10 are wanted`);
  return cases.map((given) => {
    const input = { periodFrom: instant(given.periodFrom), periodTo: instant(given.periodTo) };
    const expected = { numbers: [], ...given.expected };
    if (expected.finished) expected.who = expected.finished;
    return {
      description: `TP-108 ${given.name}`,
      vars: { input, reads: reads(given, input.periodFrom, input.periodTo), expected },
      assert: [...ALWAYS, ...WHEN_EXPECTED.filter((key) => key in expected)].map((key) => ({
        type: 'javascript',
        metric: key,
        value: `file://assertions.cjs:${key}`,
      })),
    };
  });
};
