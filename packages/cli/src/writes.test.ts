/**
 * The write commands — what each one sends, and what it refuses to send.
 *
 * ~~`header conformance` is the surface spec's §8.3~~ → **it lives in `writeConformance.test.ts`
 * since §205**, which is the name four comments in this package had been giving it since §139 while
 * it sat here among forty behaviour tests. That file walks `COMMANDS`, drives each declared write
 * through a recording `fetch`, and asserts both halves of the rule — the header the `kind` implies,
 * and that the operation it wrote to declares one. The same shape as `RepositoryTransactionTest`
 * deriving its repository list from the live context, and for §108's reason: a check that reads a
 * maintained list is a check on the list.
 *
 * What stays here is the per-command behaviour: which fields a round-trip carries, what an empty
 * body is refused with, what a replay prints. The two are different questions and only one of them
 * is answerable over the registry.
 */
import { mkdtempSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

import { describe, expect, it, vi } from 'vitest';

import {
  attachment,
  board,
  boardColumn,
  boardIssueCard,
  boardSummary,
  cardMoveResult,
  casePage,
  caseDetail,
  label,
  rankResult,
  release as releaseFixture,
  releaseSummary,
  stack as stackFixture,
  stackRef,
  userRef,
  wipBreach,
  caseStatus,
  caseSummary,
  condition,
  docBlock,
  docPage,
  docPageSummary,
  execution,
  executionSummary,
  issue,
  issueComment,
  issueStatus,
  issueTestCase,
  releaseRef,
  plan,
  projectWorkflow,
  proposal,
  review,
  run,
  runDetail,
  step,
  suite,
} from '../../client/src/test/fixtures.js';
import {
  CASE_SHAPE,
  TIMEOUTS,
  fieldsFor,
  flagOf,
  spellableInArgv,
  type FieldSpec,
} from '@tcms/client';

import { save } from './download.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder } from './test/harness.js';

/** One flag at its catalogue-declared spelling, carrying a value the catalogue itself supplies. */
function argvFor(field: FieldSpec): string[] {
  const flag = `--${flagOf(field)}`;
  if (field.type === 'boolean') return [flag];
  return [flag, field.enum?.[0] ?? field.keyExample ?? field.example ?? 'x'];
}

/*
  A WHOLE case detail, not the four fields the assertions read.

  It was the four fields, and that is §143's second defect surviving in its own test: the edit
  arms send a delta, the stub answers 200 to whatever arrives, so a fixture missing everything
  the server requires agreed with a client that sent nothing. The arms now read this and send it
  back (`core/rewrite.ts`), which only proves anything if the fixture is shaped like the resource.
*/
const CASE = caseDetail({
  id: 'c-9',
  key: 'TC-42',
  keySeq: 42,
  title: 'Login works',
  suiteId: 's-1',
  suiteName: 'Smoke',
  lifecycleStatus: 'DRAFT',
  priority: 'HIGH',
  severity: 'MEDIUM',
  stepFormat: 'STRUCTURED',
  automationStatus: 'MANUAL',
  automationTags: ['@smoke'],
  description: 'The happy path.',
  objective: 'Prove a known user gets in.',
  expectedOutcome: 'The dashboard renders.',
  estimatedDurationSec: 90,
  classificationValueIds: ['cv-1'],
  tags: ['smoke'],
  steps: [
    step({
      id: 'st-1',
      action: 'Sign in',
      testData: 'ops@acme.test',
      expectedResult: 'The dashboard renders.',
    }),
  ],
  // A stored decline, so the round-trip assertions below are about a case that HAS one. With
  // both arrays empty, "the projection does not send declines" and "this case has none to send"
  // are the same green.
  declinedPreconditions: [
    condition({
      id: 'sc-2',
      conditionId: 'cond-2',
      title: 'Seed the ledger',
      inline: false,
      inherited: true,
      inheritedFrom: 'Billing',
    }),
  ],
  currentVersionNo: 3,
  lockVersion: 3,
});

/** The whole editable set as `caseInputFrom` projects it — what an unchanged round-trip sends. */
const CASE_ECHO = {
  title: 'Login works',
  suiteId: 's-1',
  description: 'The happy path.',
  objective: 'Prove a known user gets in.',
  expectedOutcome: 'The dashboard renders.',
  stepFormat: 'STRUCTURED',
  priority: 'HIGH',
  severity: 'MEDIUM',
  automationStatus: 'MANUAL',
  automationKey: null,
  notAutomatableReason: null,
  estimatedDurationSec: 90,
  classificationValueIds: ['cv-1'],
  tags: ['smoke'],
  steps: [
    {
      id: 'st-1',
      keyword: null,
      action: 'Sign in',
      testData: 'ops@acme.test',
      expectedResult: 'The dashboard renders.',
      docString: null,
      dataTable: null,
    },
  ],
};

/** The four the server requires unconditionally, plus the step a STRUCTURED case needs. */
const PROPOSABLE = {
  title: 'Login works',
  stepFormat: 'STRUCTURED',
  priority: 'HIGH',
  automationStatus: 'MANUAL',
  steps: [{ action: 'Sign in', expectedResult: 'The dashboard renders.' }],
};

const PROPOSAL = proposal({ createdAt: '2026-08-08T10:00:00Z' });

const SUITE = suite({
  key: 'TS-7',
  description: 'What we check on every build.',
  tagRules: ['smoke'],
  caseIds: ['c-9'],
  lockVersion: 2,
});

/** `suiteInputFrom(SUITE)` — the unchanged round-trip. */
const SUITE_ECHO = {
  name: 'Smoke',
  description: 'What we check on every build.',
  tagRules: ['smoke'],
  caseIds: ['c-9'],
};

const PAGE = docPage({
  id: 'd-1',
  key: 'DOC-3',
  title: 'Payments spec',
  slug: 'payments-spec',
  blocks: [docBlock({ id: 'b-1', text: 'Refunds settle in 3 days.' })],
  lockVersion: 5,
});

const PLAN = plan({
  description: 'The regression pass before GA.',
  milestoneName: 'GA',
  milestoneDate: '2026-09-01',
  // Reachable from no flag and no tool argument, which is what made them the sharpest half of
  // the plan defect: every `plan edit` emptied both and nobody could have avoided it.
  scopeText: 'Checkout, payments, refunds.',
  outOfScopeText: 'Anything behind the beta flag.',
  caseCount: 12,
  currentVersionNo: 2,
  lockVersion: 7,
});

/** `planInputFrom(PLAN)` — every scalar, and none of the lists. */
const PLAN_ECHO = {
  name: 'Release 4.2',
  description: 'The regression pass before GA.',
  milestoneName: 'GA',
  milestoneDate: '2026-09-01',
  scopeText: 'Checkout, payments, refunds.',
  outOfScopeText: 'Anything behind the beta flag.',
};

/*
  Two shapes, because the endpoints answer two. `GET /runs` and the two writes answer `TestRun`;
  only `GET /runs/{id}` answers the detail, and its `executions` are SUMMARIES — no steps, no
  evidence, no lock version. One constant served for all of them made every list look like the
  detail, which is the shape a caller would try to edit from.
*/
const RUN = run({ id: 'tr-5', key: 'TR-5', status: 'IN_PROGRESS' });

const RUN_DETAIL = runDetail({
  ...RUN,
  executions: [executionSummary({ id: 'e-1', caseId: 'c-9' })],
});

/*
  `PASSED` and `FAILED`, not ~~`PASS`/`FAIL`~~. `StatusKind` has never had the shorter spelling and
  this fixture carried it from §137 until §203 found it — the sharpest thing about it is that
  nothing downstream would have noticed either: `reads.ts` prints `entry.kind` verbatim, so the
  column would have read `PASS` in a test and `PASSED` in the field.
*/
const PASSED = caseStatus({ id: 'st-1', name: 'Passed', kind: 'PASSED', color: '#0a0' });
const STATUSES = [
  PASSED,
  caseStatus({ id: 'st-2', name: 'Failed', kind: 'FAILED', color: '#a00', countsAsPass: false }),
];

const EXECUTION = execution({ id: 'e-1', caseId: 'c-9', status: PASSED });

const REVIEW = review({ subjectId: 'c-9', subjectVersionNo: 3 });

/** The reads every command makes on its way to a write: project resolution and key lookup. */
function scaffolding(): Record<string, { status: number; body?: unknown }> {
  return {
    '/projects': { status: 200, body: [PROJECT] },
    'GET /cases': {
      status: 200,
      body: casePage([caseSummary({ id: 'c-9', key: 'TC-42' })], { size: 1 }),
    },
    'GET /cases/c-9': { status: 200, body: CASE },
    'GET /suites': { status: 200, body: [SUITE] },
    'GET /suites/s-1': { status: 200, body: SUITE },
    // The LIST answers `DocPageSummary`, which carries neither blocks nor a lock version — the
    // detail is a different shape and serving it here made the list look richer than it is.
    'GET /doc-pages': { status: 200, body: [docPageSummary({ id: 'd-1', key: 'DOC-3', title: 'Payments spec', slug: 'payments-spec' })] },
    'GET /doc-pages/d-1': { status: 200, body: PAGE },
    'GET /plans': { status: 200, body: [PLAN] },
    'GET /plans/tp-1': { status: 200, body: PLAN },
    'GET /runs': { status: 200, body: [RUN] },
    'GET /runs/tr-5': { status: 200, body: RUN_DETAIL },
    'GET /executions/e-1': { status: 200, body: EXECUTION },
    'GET /statuses': { status: 200, body: STATUSES },
    'GET /reviews': { status: 200, body: [REVIEW] },
    // `issue create` and `issue move` resolve a NAME against this — the point of taking one.
    'GET /workflow': { status: 200, body: projectWorkflow() },
    /*
      Method-keyed, and it has to be: `/projects/p-1/labels` and `/issues/ACME-124/labels` both end
      in `/labels`, so an unkeyed route would answer the issue's PUT with the project's list.
    */
    'GET /boards': { status: 200, body: [boardSummary()] },
    'GET /boards/bd-1': { status: 200, body: board() },
    'GET /labels': { status: 200, body: [label()] },
    'GET /members': { status: 200, body: [userRef()] },
    // The name → id lookup every stack, release and issue-stack write makes.
    'GET /stacks': { status: 200, body: [stackFixture()] },
    // A stack's releases, for the `STACK [VERSION]` resolution. The stub ignores the `stackId`
    // query, so the test that cares reads `stub.urls`.
    'GET /releases': { status: 200, body: [releaseSummary({ version: '2.4' })] },
  };
}

function tempJson(name: string, value: unknown): string {
  return tempText(name, JSON.stringify(value));
}

function tempText(name: string, contents: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-cli-')), name);
  writeFileSync(path, contents);
  return path;
}

describe('case edit', () => {
  /*
    `format.test.ts` pins this command's FLAGS to the catalogue by comparing the spread to itself
    — an assertion that can never fail on its own. This is the half that was missing, and the door §253 cut into
    the defect it was closing: the **body** is still read back by hand, one named key at a time, so
    a field added to `CASE_FIELDS` produces a `--flag` that `parseArgs` accepts in strict mode and
    a builder that silently ignores it. The command then reports success having sent nothing for
    it, and `requireSomethingToDo` does not notice whenever any other flag was also given.

    That is §137/§139's silently-dropped-flag defect exactly. So this drives the command with every
    flag the catalogue declares and asserts each one reaches the wire.
  */
  it('sends every catalogue field it accepts a flag for', async () => {
    const fields = fieldsFor(CASE_SHAPE, 'edit').filter(spellableInArgv);
    expect(fields.length).toBeGreaterThanOrEqual(8);

    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'GET /suites': { status: 200, body: [SUITE] },
      'PATCH /cases/c-9': { status: 200, body: CASE },
    });

    const argv = ['case', 'edit', 'TC-42', ...fields.flatMap(argvFor)];
    expect(await mainWith(argv, out, stub.fetch)).toBe(EXIT.ok);

    const body = JSON.parse(stub.write('/cases/c-9').body ?? '{}') as Record<string, unknown>;
    const missing = fields
      .map((field) => field.contract ?? field.name)
      .filter((key) => !(key in body));

    expect(missing, 'case edit accepts a flag for these and sends nothing').toEqual([]);
  });

  it('reads the case for its lockVersion and sends it as If-Match', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /cases/c-9': { status: 200, body: { ...CASE, lockVersion: 4 } } });

    expect(await mainWith(['case', 'edit', 'TC-42', '--title', 'Login still works'], out, stub.fetch))
      .toBe(EXIT.ok);

    const sent = stub.write('/cases/c-9');
    expect(sent.method).toBe('PATCH');
    expect(sent.headers.get('If-Match')).toBe('3');
    /*
      The WHOLE editable set with one field changed, not `{ title }`. This `PATCH` is partial by
      verb only: `stepFormat`, `priority` and `automationStatus` absent is a 400 about fields the
      user never mentioned, and every nullable scalar absent is *cleared*. §143 drove it against
      a real server — `tcms case edit TC-1 --title x` had never worked once.
    */
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ ...CASE_ECHO, title: 'Login still works' });
    // `ownerId` and `automationTags` are served by the GET and REFUSED by the PATCH, so the
    // round-trip has to drop them. Echoing them back is the one way this fix could be worse
    // than the delta it replaces.
    expect(JSON.parse(sent.body ?? '{}')).not.toHaveProperty('ownerId');
    expect(JSON.parse(sent.body ?? '{}')).not.toHaveProperty('automationTags');
    expect(out.stdout).toContain('Lock version: 4');
  });

  /*
    The absent/null/empty split the contract draws on every one of these fields, and the reason
    the CLI needs a spelling for each: a client that collapsed absent and null would empty fields
    nobody mentioned, and one with no clearing form could never empty a field at all.
  */
  it('leaves unnamed fields alone, clears an empty one, and files by suite key', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'GET /suites': { status: 200, body: [{ id: 's-1', key: 'TS-7', name: 'Smoke', caseCount: 1, filedCount: 1, addedCount: 0, taggedCount: 0, lifecycleStatus: 'DRAFT', tagRules: [], caseIds: [], preconditions: [], postconditions: [], lockVersion: 1 }] },
      'PATCH /cases/c-9': { status: 200, body: CASE },
    });

    await mainWith(
      ['case', 'edit', 'TC-42', '--description', '', '--suite', 'TS-7', '--tag', 'smoke'],
      out,
      stub.fetch,
    );

    expect(JSON.parse(stub.write('/cases/c-9').body ?? '{}')).toEqual({
      ...CASE_ECHO,
      description: null,
      suiteId: 's-1',
      tags: ['smoke'],
    });
  });

  /*
    §189. `case_condition_optout` got its endpoint in §187 and neither machine surface could send
    to it: `--decline` is the flag, and the round-trip is where it could have gone wrong, because
    the base body this delta lands on is composed from the same read that served the declines.
  */
  it('declines the attachments named, and only those', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /cases/c-9': { status: 200, body: CASE } });

    await mainWith(['case', 'edit', 'TC-42', '--decline', 'sc-2', '--decline', 'sc-3'], out, stub.fetch);

    // A COMPLETE set, like `tags`: these two and no others, not "add these two".
    expect(JSON.parse(stub.write('/cases/c-9').body ?? '{}')).toEqual({
      ...CASE_ECHO,
      declinedConditionIds: ['sc-2', 'sc-3'],
    });
  });

  it('re-imposes every declined condition on --decline ""', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /cases/c-9': { status: 200, body: CASE } });

    await mainWith(['case', 'edit', 'TC-42', '--decline', ''], out, stub.fetch);

    // The clearing form every complete-set flag on this surface shares. An empty array is a
    // request; a shell cannot type one, and a flag with no clearing form can never empty a field.
    expect(JSON.parse(stub.write('/cases/c-9').body ?? '{}')).toEqual({
      ...CASE_ECHO,
      declinedConditionIds: [],
    });
  });

  /*
    The projection stays out of it, which is `core/rewrite.ts`'s decision rather than an
    oversight: a list absent leaves it alone, so an edit that says nothing about declines asserts
    nothing about them. Echoing the read's ids back would be the same VALUE and a different
    claim — a `--title` edit stating the complete set of the author's opt-outs.
  */
  it('says nothing about declines when no flag named them, on a case that has one', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /cases/c-9': { status: 200, body: CASE } });

    await mainWith(['case', 'edit', 'TC-42', '--title', 'Login still works'], out, stub.fetch);

    expect(JSON.parse(stub.write('/cases/c-9').body ?? '{}')).not.toHaveProperty('declinedConditionIds');
  });

  it('sends an explicit null for --unfile, which is not the same as omitting the suite', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /cases/c-9': { status: 200, body: CASE } });

    await mainWith(['case', 'edit', 'TC-42', '--unfile'], out, stub.fetch);

    // The null is the point and it survives the merge: the base carries `suiteId: 's-1'` and
    // the delta lays an explicit null over it. A merge that dropped nulls would file the case
    // back where it was and report success.
    expect(JSON.parse(stub.write('/cases/c-9').body ?? '{}')).toEqual({ ...CASE_ECHO, suiteId: null });
  });

  it('exits 2 rather than sending an empty body that reports success', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    // A `PATCH` of `{}` is legal by the contract — every field is optional — so it answers 200
    // having changed nothing, which is "no flags" reported as a save.
    expect(await mainWith(['case', 'edit', 'TC-42'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('Nothing to change');
    expect(stub.sent.some((request) => request.method === 'PATCH')).toBe(false);
  });

  it('refuses a misspelled flag instead of ignoring it', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    // The parser is strict since §139. Before that every undeclared flag parsed as `true` and
    // its argument became a positional, so a typo was a silent no-op on a command that had
    // already reported success.
    expect(await mainWith(['case', 'edit', 'TC-42', '--titel', 'x'], out, stub.fetch)).toBe(EXIT.usage);
    expect(stub.sent.some((request) => request.method === 'PATCH')).toBe(false);
  });

  /*
    THE SLICE'S FINDING. A whole-body edit's body came from an EARLIER read, so a version read
    here would assert a state that body was never based on — the server would accept it and the
    concurrent author's words would be gone. Last-write-wins arriving through the header that
    exists to prevent it, with every party's code looking correct.
  */
  it('refuses a --file edit that names no --lock-version, and makes no request', async () => {
    const out = recorder();
    const stub = api(scaffolding());
    // A complete input, because that is what a person's file is: the `--file` arm sends it
    // verbatim, so a four-field literal here would be a payload the server refuses.
    const file = tempJson('case.json', { ...PROPOSABLE, title: 'From a file' });

    // `usage`, not the old catch-all `1`: the command was driven with an argument it cannot use,
    // and no retry of it fixes that. See `EXIT`.
    expect(await mainWith(['case', 'edit', 'TC-42', '--file', file], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/silently overwrites whoever saved in between/);
    expect(stub.sent.some((request) => request.method === 'PATCH')).toBe(false);
  });

  it('sends the version the caller names, without reading a fresher one', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /cases/c-9': { status: 200, body: CASE } });
    // A complete input, because that is what a person's file is: the `--file` arm sends it
    // verbatim, so a four-field literal here would be a payload the server refuses.
    const file = tempJson('case.json', { ...PROPOSABLE, title: 'From a file' });

    expect(await mainWith(
      ['case', 'edit', 'TC-42', '--file', file, '--lock-version', '2'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(stub.write('/cases/c-9').headers.get('If-Match')).toBe('2');
    // The detail read is not made at all: nothing in this command needs the case's current
    // state, and reading it would only invite somebody to use it.
    expect(stub.sent.filter((request) => request.path.endsWith('/cases/c-9')))
      .toHaveLength(1);
  });

  it('refuses a --lock-version that is not a number, rather than falling back to a fresh read', async () => {
    const out = recorder();
    const stub = api(scaffolding());
    const file = tempJson('case.json', PROPOSABLE);

    expect(await mainWith(
      ['case', 'edit', 'TC-42', '--file', file, '--lock-version', 'latest'],
      out,
      stub.fetch,
    )).toBe(EXIT.usage);
  });
});

describe('case propose', () => {
  it('files a bare TestCaseInput by wrapping it, and carries an idempotency key', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /ai-proposals': { status: 201, body: PROPOSAL } });
    const file = tempJson('case.json', PROPOSABLE);

    expect(await mainWith(['case', 'propose', '--file', file], out, stub.fetch)).toBe(EXIT.ok);

    const sent = stub.write('/ai-proposals');
    expect(sent.headers.get('Idempotency-Key')).toMatch(/^[0-9a-f-]{36}$/);
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ testCase: PROPOSABLE });
  });

  it('takes a body that is already a proposal without wrapping it twice', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /ai-proposals': { status: 201, body: PROPOSAL } });
    const file = tempJson('proposal.json', {
      testCase: PROPOSABLE,
      grounding: { steps: [] },
    });

    await mainWith(['case', 'propose', '--file', file], out, stub.fetch);

    expect(JSON.parse(stub.write('/ai-proposals').body ?? '{}')).toEqual({
      testCase: PROPOSABLE,
      grounding: { steps: [] },
    });
  });

  it('sends no verdict when none was given — absent and UNVERIFIED are different claims', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /ai-proposals': { status: 201, body: PROPOSAL } });
    const file = tempJson('case.json', PROPOSABLE);

    await mainWith(['case', 'propose', '--file', file], out, stub.fetch);

    expect(JSON.parse(stub.write('/ai-proposals').body ?? '{}')).not.toHaveProperty('verdict');
  });

  it('reuses the key the caller supplied, so a scripted retry is the same intent', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /ai-proposals': { status: 200, body: PROPOSAL } });
    const file = tempJson('case.json', PROPOSABLE);

    await mainWith(['case', 'propose', '--file', file, '--idempotency-key', 'batch-7'], out, stub.fetch);

    expect(stub.write('/ai-proposals').headers.get('Idempotency-Key')).toBe('batch-7');
  });

  it('prints the verdict and its source together, never one alone', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /ai-proposals': {
        status: 201,
        body: { ...PROPOSAL, verdict: 'GROUNDED', verdictSource: 'EXTERNAL' },
      },
    });
    const file = tempJson('case.json', PROPOSABLE);

    await mainWith(['case', 'propose', '--file', file, '--verdict', 'GROUNDED'], out, stub.fetch);

    // §138's rule, one client over: a verdict without its provenance reads as a finding rather
    // than as somebody else's critic's claim.
    expect(out.stdout).toContain('GROUNDED (EXTERNAL)');
  });

  it('exits 2 when no body was named', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['case', 'propose'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('--file');
  });

  /*
    Filing it would WORK — 201, PENDING — and the refusal would land weeks later on a reviewer
    who cannot edit the proposal to fix it and whose only move is Reject. So the author is told
    while they are still holding the thing. §143 drove exactly that path end to end.
  */
  it('refuses a case the accept could never take, and makes no request', async () => {
    const out = recorder();
    const stub = api(scaffolding());
    const file = tempJson('case.json', { title: 'Login works' });

    expect(await mainWith(['case', 'propose', '--file', file], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('stepFormat');
    expect(out.stderr).toContain('automationStatus');
    expect(stub.sent.some((request) => request.method === 'POST')).toBe(false);
  });
});

describe('suite writes', () => {
  it('resolves case keys to ids before sending the membership', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /suites': { status: 201, body: SUITE } });

    expect(await mainWith(
      ['suite', 'create', '--name', 'Smoke', '--case', 'TC-42', '--tag-rule', 'smoke'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/suites').body ?? '{}')).toEqual({
      name: 'Smoke',
      caseIds: ['c-9'],
      tagRules: ['smoke'],
    });
    expect(out.stdout).toContain('TS-7');
  });

  /*
    §204. `POST …/suites` declares 200 **and** 201: the 201 created it, the 200 says the
    `Idempotency-Key` had already created it and — the contract's own words — nothing was created by
    this request. Both printed `Created  TS-7 — Smoke`, because `@tcms/client` returned `result.data`
    and dropped the status, so no consumer in this tree could tell them apart. The population that
    meets it is `--idempotency-key`, which is the scripted retry the header exists for.

    Asserted as a pair, in one test, because the interesting claim is that the two differ — a test
    that only pinned the replay would pass just as well if every create had started saying Replayed.
  */
  it('says Replayed rather than Created when the key had already created it', async () => {
    const replay = recorder();
    await mainWith(
      ['suite', 'create', '--name', 'Smoke', '--idempotency-key', 'batch-7'],
      replay,
      api({ ...scaffolding(), 'POST /suites': { status: 200, body: SUITE } }).fetch,
    );

    const created = recorder();
    await mainWith(
      ['suite', 'create', '--name', 'Smoke', '--idempotency-key', 'batch-7'],
      created,
      api({ ...scaffolding(), 'POST /suites': { status: 201, body: SUITE } }).fetch,
    );

    expect(replay.stdout).toContain('Replayed');
    expect(replay.stdout).not.toContain('Created');
    expect(created.stdout).toContain('Created');
    expect(created.stdout).not.toContain('Replayed');
    // The key is what a caller acts on and it is the same either way, which is the whole point of
    // the header — the word is the only thing that says which request allocated it.
    expect(replay.stdout).toContain('TS-7');
  });

  /*
    `--json` prints the resource, and the resource is byte-identical on a replay. That is not an
    oversight to fix later: a machine reader consumes ids, and inventing a `replayed` key in the JSON
    would be this client adding a field to a contract-shaped body (§165's shape from the wrong side).
  */
  it('leaves the --json form alone, because the resource is the same resource', async () => {
    const out = recorder();
    await mainWith(
      ['suite', 'create', '--name', 'Smoke', '--idempotency-key', 'batch-7', '--json'],
      out,
      api({ ...scaffolding(), 'POST /suites': { status: 200, body: SUITE } }).fetch,
    );

    expect(JSON.parse(out.stdout)).toEqual(SUITE);
  });

  /*
    The case arm's defect, one field wide. `SuiteInput` requires `name`, so editing only the tag
    rules was a 400 about a field nobody mentioned; and `description` absent is *cleared*, so a
    rename emptied it. Both invisible to a stub, which answers 200 to whatever arrives.
  */
  it('sends the whole suite with the change applied, not the flags alone', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /suites/s-1': { status: 200, body: SUITE } });

    await mainWith(['suite', 'edit', 'TS-7', '--tag-rule', 'nightly'], out, stub.fetch);

    const sent = stub.write('/suites/s-1');
    expect(sent.headers.get('If-Match')).toBe('2');
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ ...SUITE_ECHO, tagRules: ['nightly'] });
  });

  /*
    §189. §186 gave a suite its two condition arrays and §187 gave a case the decline; neither
    was reachable from this surface. The suite half takes LIBRARY ids — the write's shape is
    `CaseConditionInput`, which carries `conditionId` and nothing else, so the projection cannot
    produce it from the `CaseConditionRef` the read serves and the caller's flag is the only
    source (`core/rewrite.ts`).
  */
  it('attaches conditions by library id, wrapped as the input the write takes', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /suites/s-1': { status: 200, body: SUITE } });

    await mainWith(
      ['suite', 'edit', 'TS-7', '--precondition', 'cond-1', '--postcondition', 'cond-9'],
      out,
      stub.fetch,
    );

    expect(JSON.parse(stub.write('/suites/s-1').body ?? '{}')).toEqual({
      ...SUITE_ECHO,
      // Order is the content and is assigned from the array — never sent, because a
      // client-supplied position can duplicate or skip and no constraint would refuse it.
      preconditions: [{ conditionId: 'cond-1' }],
      postconditions: [{ conditionId: 'cond-9' }],
    });
  });

  it('detaches every condition on --precondition ""', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /suites/s-1': { status: 200, body: SUITE } });

    await mainWith(['suite', 'edit', 'TS-7', '--precondition', ''], out, stub.fetch);

    const sent = JSON.parse(stub.write('/suites/s-1').body ?? '{}');
    expect(sent.preconditions).toEqual([]);
    // The other list is untouched, not emptied alongside it: two flags, two fields, and a
    // suite's cleanup rules are not collateral of a change to its setup ones.
    expect(sent).not.toHaveProperty('postconditions');
  });

  it('attaches them on the create, so no case is filed into a suite whose setup is half applied', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /suites': { status: 201, body: SUITE } });

    await mainWith(
      ['suite', 'create', '--name', 'Smoke', '--precondition', 'cond-1'],
      out,
      stub.fetch,
    );

    expect(JSON.parse(stub.write('/suites').body ?? '{}')).toEqual({
      name: 'Smoke',
      preconditions: [{ conditionId: 'cond-1' }],
    });
  });

  it('sends no If-Match and no key on a status transition', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PUT /suites/s-1/status': { status: 200, body: SUITE } });

    await mainWith(['suite', 'status', 'TS-7', '--status', 'IN_REVIEW'], out, stub.fetch);

    const sent = stub.write('/suites/s-1/status');
    // The contract's own reason: the request names an absolute target state rather than a delta
    // against something the client read, so there is no lost update for a precondition to guard.
    expect(sent.headers.get('If-Match')).toBeNull();
    expect(sent.headers.get('Idempotency-Key')).toBeNull();
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ status: 'IN_REVIEW' });
  });

  it('does not filter the ladder client-side — the server owns which move is legal', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /suites/s-1/status': { status: 403, body: { detail: 'You do not have permission to do this.', status: 403 } },
    });

    // The server answers this one 403. The command sends it anyway: a client-side ladder would be a
    // second copy of §6g's, and which token the person running this CLI holds is not its to guess.
    // `denied`, which is the whole point of the table: a CI step can now tell this from a 429 and
    // stop rather than retrying what will never succeed.
    expect(await mainWith(['suite', 'status', 'TS-7', '--status', 'APPROVED'], out, stub.fetch))
      .toBe(EXIT.denied);
    expect(stub.write('/suites/s-1/status').body).toContain('APPROVED');
  });
});

describe('plan edit', () => {
  it('sends no list it was not given, because absent leaves a list alone', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /plans/tp-1': { status: 200, body: PLAN } });

    await mainWith(['plan', 'edit', 'TP-1', '--name', 'Release 4.3'], out, stub.fetch);

    const body = JSON.parse(stub.write('/plans/tp-1').body ?? '{}') as Record<string, unknown>;
    expect(body['name']).toBe('Release 4.3');
    for (const list of ['suiteIds', 'caseIds', 'tags', 'sections', 'entryCriteria', 'exitCriteria']) {
      expect(body).not.toHaveProperty(list);
    }
  });
});

describe('doc writes', () => {
  /*
    The one command in this slice where forgetting the contract's rule destroys content rather
    than failing: `blocks` is the whole page in order, and a block OMITTED is DELETED. A retitle
    must therefore send no `blocks` key at all.
  */
  it('retitles without sending blocks, which would empty the page', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /doc-pages/d-1': { status: 200, body: PAGE } });

    await mainWith(['doc', 'edit', 'DOC-3', '--title', 'Payments spec v2'], out, stub.fetch);

    const body = JSON.parse(stub.write('/doc-pages/d-1').body ?? '{}') as Record<string, unknown>;
    expect(body).toEqual({ title: 'Payments spec v2' });
    expect(body).not.toHaveProperty('blocks');
  });

  it('links a case to a block by key, and defaults the relationship the contract defaults', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /blocks/b-1/links': {
        status: 201,
        body: {
          id: 'l-1',
          sourceType: 'TEST_CASE',
          sourceId: 'c-9',
          sourceKey: 'TC-42',
          sourceTitle: 'Login works',
          relationship: 'VERIFIES',
        },
      },
    });

    expect(await mainWith(
      ['doc', 'link', 'DOC-3', '--block', 'b-1', '--case', 'TC-42'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/blocks/b-1/links').body ?? '{}')).toEqual({
      sourceType: 'TEST_CASE',
      sourceId: 'c-9',
      relationship: 'VERIFIES',
    });
  });

  it('refuses a link that names both a case and a suite, or neither', async () => {
    const both = recorder();
    const stub = api(scaffolding());
    expect(await mainWith(
      ['doc', 'link', 'DOC-3', '--block', 'b-1', '--case', 'TC-42', '--suite', 'TS-7'],
      both,
      stub.fetch,
    )).toBe(EXIT.usage);

    const neither = recorder();
    expect(await mainWith(['doc', 'link', 'DOC-3', '--block', 'b-1'], neither, stub.fetch))
      .toBe(EXIT.usage);
  });

  it('prints something a jq pipeline can read for a 204', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'DELETE /links/l-1': { status: 204 } });

    // `--yes`: this is the surface's one delete arm and it now asks first. Without a terminal to
    // ask at the command refuses rather than proceeding, which is the MCP gate's rule brought over.
    expect(await mainWith(['doc', 'unlink', 'DOC-3', '--link', 'l-1', '--json', '--yes'], out, stub.fetch))
      .toBe(EXIT.ok);
    expect(JSON.parse(out.stdout)).toEqual({ deleted: 'l-1' });
  });
});

describe('plan writes', () => {
  /*
    ~~`TestPlanUpdateInput` requires `name`, alone among the edit shapes on this surface~~ → it is
    not alone, and threading the name alone was not enough. `PlanEdit.validateUpdate` writes every
    SCALAR straight through and resolves only the LISTS against what is stored, so this edit used
    to empty the milestone and both prose fields while correctly preserving the name. The command
    now sends every scalar back, from the same read that gave it the version.
  */
  it('carries every scalar through an edit that does not mention them', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /plans/tp-1': { status: 200, body: PLAN } });

    expect(await mainWith(
      ['plan', 'edit', 'TP-1', '--description', 'Regression for 4.2'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    const sent = stub.write('/plans/tp-1');
    expect(JSON.parse(sent.body ?? '{}')).toEqual({
      ...PLAN_ECHO,
      description: 'Regression for 4.2',
    });
    expect(sent.headers.get('If-Match')).toBe('7');
  });

  it('resolves suite and case keys into the plan’s scope', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /plans': { status: 201, body: PLAN } });

    await mainWith(
      ['plan', 'create', '--name', 'Release 4.2', '--suite', 'TS-7', '--case', 'TC-42'],
      out,
      stub.fetch,
    );

    expect(JSON.parse(stub.write('/plans').body ?? '{}')).toEqual({
      name: 'Release 4.2',
      suiteIds: ['s-1'],
      caseIds: ['c-9'],
    });
  });
});

describe('result record', () => {
  it('finds the execution by case key and the status by name', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /executions/e-1': { status: 200, body: EXECUTION } });

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-42', '--status', 'passed'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    const sent = stub.write('/executions/e-1');
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ statusId: 'st-1' });
    // The version comes from the execution's own detail, not from the run's list of summaries —
    // `TestExecutionSummary` carries no lockVersion at all.
    expect(sent.headers.get('If-Match')).toBe('1');
  });

  it('says what the project offers when the status name is not one of them', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-42', '--status', 'Green'],
      out,
      stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('Passed, Failed');
  });

  it('refuses a case the run does not cover, rather than sending a guess', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-99', '--status', 'Passed'],
      out,
      stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('is not in');
  });

  it('sends --duration-ms as given, and omits the field when the flag is absent', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /executions/e-1': { status: 200, body: EXECUTION } });

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-42', '--status', 'passed', '--duration-ms', '4500'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/executions/e-1').body ?? '{}'))
      .toEqual({ statusId: 'st-1', durationMs: 4500 });
  });

  it("clears the duration with --duration-ms '', the shape every nullable flag here uses", async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /executions/e-1': { status: 200, body: EXECUTION } });

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-42', '--status', 'passed', '--duration-ms', ''],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    // null, not an absent key: a shell cannot type `null`, and absent means "leave it alone".
    expect(JSON.parse(stub.write('/executions/e-1').body ?? '{}'))
      .toEqual({ statusId: 'st-1', durationMs: null });
  });

  it('refuses a duration that is not a whole number of milliseconds', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-42', '--status', 'passed', '--duration-ms', '-1'],
      out,
      stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('--duration-ms');
  });

  it('sends a zero duration rather than dropping it as falsy', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /executions/e-1': { status: 200, body: EXECUTION } });

    expect(await mainWith(
      ['result', 'record', 'TR-5', 'TC-42', '--status', 'passed', '--duration-ms', '0'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    // `present()` drops undefined and must not drop 0 — "it was instant" is not "not timed".
    expect(JSON.parse(stub.write('/executions/e-1').body ?? '{}'))
      .toEqual({ statusId: 'st-1', durationMs: 0 });
  });
});

describe('review comment', () => {
  it('reads the subject type off the key and joins the open review', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /comments': { status: 201, body: REVIEW } });

    expect(await mainWith(
      ['review', 'comment', 'TC-42', '--body', 'Step 3 does not match the spec.'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    const asked = stub.urls.find((url) => url.includes('/reviews?')) ?? '';
    expect(asked).toContain('subjectType=CASE');
    expect(asked).toContain('subjectId=c-9');
    expect(JSON.parse(stub.write('/comments').body ?? '{}')).toEqual({
      body: 'Step 3 does not match the spec.',
    });
  });

  /*
    A review is history once it closes: the endpoint answers 409, and re-submitting opens a NEW
    record rather than reopening the old one. So "the newest review" and "the one that can still
    be commented on" are different questions, and answering the first would produce a refusal the
    user cannot act on.
  */
  it('refuses a closed review here, rather than earning a 409 from the server', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'GET /reviews': { status: 200, body: [{ ...REVIEW, state: 'APPROVED' }] },
    });

    expect(await mainWith(['review', 'comment', 'TC-42', '--body', 'x'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('has ended (APPROVED)');
    expect(stub.sent.some((request) => request.method === 'POST')).toBe(false);
  });

  it('refuses a key that names something reviews are not kept for', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['review', 'comment', 'DOC-3', '--body', 'x'], out, stub.fetch))
      .toBe(EXIT.usage);
  });
});

describe('the issue commands', () => {
  it('resolves --type to the id the contract takes, and sends what the flags said', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /issues': { status: 201, body: issue() } });

    expect(await mainWith(
      [
        'issue', 'create', '--type', 'Bug', '--title', 'Sign-out leaves the session live',
        '--estimate-hours', '2.5', '--acceptance-criterion', 'The cookie is cleared',
      ],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues').body ?? '{}')).toEqual({
      projectId: PROJECT.id,
      typeId: 'it-2',
      title: 'Sign-out leaves the session live',
      // A fraction, not an integer: an estimate of two and a half hours is the commonest real
      // value, and `--duration-ms`'s whole-number check would have refused it.
      estimateHours: 2.5,
      acceptanceCriteria: ['The cookie is cleared'],
    });
  });

  it('refuses a type this project does not have, naming the ones it does', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['issue', 'create', '--type', 'Initiative', '--title', 'x'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('It offers: Epic, Story, Bug, Task');
    expect(stub.sent.some((request) => request.method === 'POST')).toBe(false);
  });

  it('moves by status NAME, because nobody at a terminal has an issue_status UUID', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /issues/ACME-124/transitions': { status: 200, body: issue() },
    });

    expect(await mainWith(
      ['issue', 'move', 'ACME-124', '--status', 'in progress'], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/transitions').body ?? '{}')).toEqual({ statusId: 'is-2' });
  });

  it('comments, and says that commenting starts a watch', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /issues/ACME-124/comments': { status: 201, body: issueComment() },
    });

    expect(await mainWith(
      ['issue', 'comment', 'ACME-124', '--body', 'Reproduced on staging.'], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/comments').body ?? '{}')).toEqual({ body: 'Reproduced on staging.' });
    // A side effect nobody asked for by name, so the command says it happened (story H8).
    expect(out.stdout).toContain('Watching');
  });

  it('sends --agent-eligible, which optionSpecFor renders and the body has to carry', async () => {
    /*
      The defect this asserts against is the one `case edit`'s header describes: `optionSpecFor`
      renders the flag from the catalogue, so `parseArgs` accepts it in strict mode whether or not
      the builder reads it — and the command then reports success having sent nothing for it.
    */
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /issues': { status: 201, body: issue() } });

    expect(await mainWith(
      ['issue', 'create', '--type', 'Task', '--title', 'Repair it', '--agent-eligible'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues').body ?? '{}')).toMatchObject({ agentEligible: true });
  });

  it('attaches a pull request as the only field on the PATCH', async () => {
    // D25: this product never opens a PR. The URL arriving here is the only thing that puts the
    // work on the issue's history, so the command sends it and nothing else.
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /issues/ACME-124': {
        status: 200,
        body: issue({ prUrl: 'https://github.com/northwind/acme-storefront/pull/482' }),
      },
    });

    expect(await mainWith(
      [
        'issue', 'attach-pr', 'ACME-124',
        '--pr-url', 'https://github.com/northwind/acme-storefront/pull/482',
      ],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124').body ?? '{}'))
      .toEqual({ prUrl: 'https://github.com/northwind/acme-storefront/pull/482' });
    expect(out.stdout).toContain('pull/482');
  });

  it('refuses attach-pr with no --url rather than sending an empty one', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['issue', 'attach-pr', 'ACME-124'], out, stub.fetch)).toBe(EXIT.usage);
    expect(stub.sent.some((request) => request.method === 'PATCH')).toBe(false);
  });
});

describe('the board verbs', () => {
  it('sends the COLUMN and lets the server resolve which status it means', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /cards/ACME-124/move': { status: 200, body: cardMoveResult() },
    });

    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'in flight'], out, stub.fetch,
    )).toBe(EXIT.ok);

    // `In flight` claims two statuses and the card takes the column's default. A client that
    // picked one would need a copy of the mapping this endpoint exists to keep server-side.
    expect(JSON.parse(stub.write('/move').body ?? '{}')).toEqual({ toColumnId: 'bc-2' });
  });

  it('prints the WIP breach and still exits 0, because the move succeeded', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /cards/ACME-124/move': {
        status: 200,
        body: cardMoveResult({ breach: wipBreach() }),
      },
    });

    /*
      Story B3 in its automation spelling. A non-zero exit would make a WIP breach fail somebody's
      script, which is the "limit people route around" the story rejects — so the breach is
      reported and the command reports success, because the card is where it was asked to go.
    */
    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'In flight'], out, stub.fetch,
    )).toBe(EXIT.ok);
    expect(out.stderr).toContain('Over the limit');
  });

  it('refuses a column the board does not have, and sends nothing', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'Blocked'], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('It has: To Do, In flight, Done');
    expect(stub.sent.some((request) => request.path.endsWith('/move'))).toBe(false);
  });

  /*
    021 D-i. Three boards are seeded per project now — PM, Dev and QA — so the moveless spelling
    `board move KEY --column NAME`, which §6 has always shown, would refuse on EVERY project
    rather than on the unusual one. The column rescues it: a status is claimed by at most one
    column per board (021 R7), so a column name found on exactly one board names that board.
  */
  const THREE_BOARDS = {
    'GET /boards': {
      status: 200,
      body: [
        boardSummary({ id: 'bd-1', name: 'Dev board', statusCount: 2 }),
        boardSummary({ id: 'bd-2', name: 'QA board', statusCount: 2 }),
      ],
    },
    'GET /boards/bd-1': {
      status: 200,
      body: board({
        id: 'bd-1',
        name: 'Dev board',
        columns: [
          boardColumn({ id: 'bc-1', name: 'In progress', position: 0 }),
          boardColumn({ id: 'bc-9', name: 'Blocked', position: 1 }),
        ],
      }),
    },
    'GET /boards/bd-2': {
      status: 200,
      body: board({
        id: 'bd-2',
        name: 'QA board',
        columns: [
          boardColumn({ id: 'bc-4', name: 'In test', position: 0 }),
          boardColumn({ id: 'bc-8', name: 'Blocked', position: 1 }),
        ],
      }),
    },
  };

  it('finds the one board whose column is named, when no --board is given', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      ...THREE_BOARDS,
      'POST /cards/ACME-124/move': { status: 200, body: cardMoveResult({ card: boardIssueCard({ columnId: 'bc-4' }) }) },
    });

    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'In test'], out, stub.fetch,
    )).toBe(EXIT.ok);

    // The QA board's column, reached without the caller naming the board — and the id proves
    // which board was chosen, because `In test` exists on exactly one of the two.
    expect(JSON.parse(stub.write('/move').body ?? '{}')).toEqual({ toColumnId: 'bc-4' });
    expect(stub.sent.some((request) => request.path.endsWith('/boards/bd-2/cards/ACME-124/move')))
      .toBe(true);
  });

  it('refuses when two boards share the column name, naming both', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), ...THREE_BOARDS });

    // `Blocked` is on every board by design (021 §2.4), so it is precisely the name that cannot
    // name a board. Silently taking the first would move the card correctly and describe it
    // wrongly, which is the failure that reads as success.
    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'Blocked'], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain("2 boards have a column 'Blocked': Dev board, QA board");
    expect(stub.sent.some((request) => request.path.endsWith('/move'))).toBe(false);
  });

  it('falls back to the board list when no board has the column at all', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), ...THREE_BOARDS });

    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'Nowhere'], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('name one with --board: Dev board, QA board');
  });

  it('refuses --after with --before without sending a request', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['rank', 'ACME-1', '--after', 'ACME-2', '--before', 'ACME-3'], out, stub.fetch,
    )).toBe(EXIT.usage);
    // The message names the FLAGS a person typed, not `afterKey`/`beforeKey` — fields of a JSON
    // body they never composed, which is what the server's own 400 would have named.
    expect(out.stderr).toContain('exactly one of --after or --before');
    expect(stub.sent).toHaveLength(0);
  });

  it('refuses neither of them the same way, because the top is --before the first row', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['rank', 'ACME-1'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('exactly one of --after or --before');
  });

  it('reports a rebalance as a success carrying an instruction, and exits 0', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /issues/ACME-1/rank': { status: 200, body: rankResult({ key: 'ACME-1', rebalanced: true }) },
    });

    expect(await mainWith(['rank', 'ACME-1', '--before', 'ACME-2'], out, stub.fetch)).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/rank').body ?? '{}')).toEqual({ beforeKey: 'ACME-2' });
    expect(out.stderr).toContain('respaced');
  });

  it('replaces the whole label set, resolving each name against the project', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /issues/ACME-124/labels': { status: 200, body: [label()] },
    });

    expect(await mainWith(
      ['label', 'set', 'ACME-124', '--labels', 'Flaky'], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124/labels').body ?? '{}'))
      .toEqual({ labelIds: ['lb-1'] });
  });

  it('clears every label when --labels is empty, because the set is a replacement', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /issues/ACME-124/labels': { status: 200, body: [] },
    });

    expect(await mainWith(['label', 'set', 'ACME-124', '--labels', ''], out, stub.fetch))
      .toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124/labels').body ?? '{}')).toEqual({ labelIds: [] });
  });

  it('refuses a label the project does not have rather than filtering by nothing', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['label', 'set', 'ACME-124', '--labels', 'Regression'], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('It has: Flaky');
  });
});

describe('the stack verbs', () => {
  it('adds a stack with its first version, and carries an idempotency key', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /stacks': {
        status: 201,
        body: stackFixture({ name: 'Mobile', openRelease: releaseRef({ version: '3.0.0' }) }),
      },
    });

    expect(await mainWith(
      ['stack', 'add', 'Mobile', '--first-version', '3.0.0'], out, stub.fetch,
    )).toBe(EXIT.ok);

    const sent = stub.write('/stacks');
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ name: 'Mobile', firstVersion: '3.0.0' });
    expect(sent.headers.get('idempotency-key')).not.toBe(null);
    expect(out.stdout).toContain('3.0.0');
  });

  it('sends no first version when none is named, so the server defaults it', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /stacks': { status: 201, body: stackFixture() } });

    expect(await mainWith(['stack', 'add', 'Backend'], out, stub.fetch)).toBe(EXIT.ok);
    expect(JSON.parse(stub.write('/stacks').body ?? '{}')).toEqual({ name: 'Backend' });
  });

  it('renames by NAME, resolving the stack to its id, with no If-Match', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /stacks/st-1': { status: 200, body: stackFixture({ name: 'Platform' }) },
    });

    // Case-insensitively: a stack's name is unique per project in any case.
    expect(await mainWith(['stack', 'rename', 'backend', 'Platform'], out, stub.fetch)).toBe(EXIT.ok);

    const sent = stub.write('/stacks/st-1');
    expect(JSON.parse(sent.body ?? '{}')).toEqual({ name: 'Platform' });
    expect(sent.headers.get('if-match')).toBe(null);
    expect(out.stdout).toContain('Backend → Platform');
  });

  it('archives and unarchives with no body, and says what an archived stack has', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /stacks/st-1/archive': {
        status: 200, body: stackFixture({ archivedAt: '2026-12-20T10:00:00Z', openRelease: null }),
      },
      'POST /stacks/st-1/unarchive': { status: 200, body: stackFixture() },
    });

    expect(await mainWith(['stack', 'archive', 'Backend'], out, stub.fetch)).toBe(EXIT.ok);
    expect(stub.write('/archive').body).toBe(null);
    expect(out.stdout).toContain('stack unarchive');

    const back = recorder();
    expect(await mainWith(['stack', 'unarchive', 'Backend'], back, stub.fetch)).toBe(EXIT.ok);
    expect(back.stdout).toContain('2.4');
  });

  it('refuses a stack the project does not have, listing the ones it does', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['stack', 'archive', 'Nope'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('It has: Backend');
    expect(stub.sent.some((request) => request.method !== 'GET')).toBe(false);
  });

  it('refuses to delete without --yes, and deletes with it', async () => {
    const stub = api({ ...scaffolding(), 'DELETE /stacks/st-1': { status: 204 } });

    // `delete` kind is the consent gate, and nothing in `writeConformance.test.ts` would notice a
    // `state` in its place (both imply no header).
    const refused = recorder();
    expect(await mainWith(['stack', 'delete', 'Backend'], refused, stub.fetch)).toBe(EXIT.cancelled);
    expect(stub.sent.some((request) => request.method === 'DELETE')).toBe(false);
    expect(refused.stderr).toContain('--yes');

    const out = recorder();
    expect(await mainWith(['stack', 'delete', 'Backend', '--yes'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Deleted');
  });

  it('answers a stack-in-use refusal with its detail and the conflict exit code', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /stacks/st-1/archive': {
        status: 409,
        body: {
          type: 'stack-in-use', title: 'Stack in use', status: 409,
          detail: 'Backend 2.4 holds 3 issues. Move them out first.',
        },
      },
    });

    expect(await mainWith(['stack', 'archive', 'Backend'], out, stub.fetch)).toBe(EXIT.conflict);
    expect(out.stderr).toContain('holds 3 issues');
  });
});

describe('the release verbs', () => {
  it("edits the stack's OPEN release when no version is named", async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /releases/rl-1': { status: 200, body: releaseFixture({ targetDate: '2026-11-21' }) },
    });

    expect(await mainWith(
      ['release', 'edit', 'Backend', '--date', '2026-11-21'], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/releases/rl-1').body ?? '{}')).toEqual({ targetDate: '2026-11-21' });
    // The release list is asked for THIS stack only: a version is unique within one.
    expect(stub.urls.some((url) => url.includes('/releases') && url.includes('stackId=st-1'))).toBe(true);
    expect(out.stdout).toContain('Backend 2.4');
  });

  it('names a frozen release by its version, case-insensitively', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'GET /releases': {
        status: 200,
        body: [
          releaseSummary({ id: 'rl-1', version: '2.4' }),
          releaseSummary({ id: 'rl-0', version: '2.3.0-RC1', status: 'CUT' }),
        ],
      },
      'PATCH /releases/rl-0': { status: 200, body: releaseFixture({ id: 'rl-0', version: '2.3.0-RC1', status: 'CUT' }) },
    });

    expect(await mainWith(
      ['release', 'edit', 'Backend', '2.3.0-rc1', '--description', 'Cut for QA'], out, stub.fetch,
    )).toBe(EXIT.ok);
    expect(JSON.parse(stub.write('/releases/rl-0').body ?? '{}')).toEqual({ description: 'Cut for QA' });
  });

  it('refuses a version the stack does not have, listing its versions, and sends nothing', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['release', 'edit', 'Backend', '9.9', '--date', '2026-11-21'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain("No release '9.9' in stack 'Backend'");
    expect(out.stderr).toContain('It has: 2.4');
    expect(stub.sent.some((request) => request.method !== 'GET')).toBe(false);
  });

  it('refuses an edit that would send an empty body', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    // A PATCH with no fields is legal, answers 200 and changes nothing, so the command would
    // report success having done nothing at all.
    expect(await mainWith(['release', 'edit', 'Backend'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('Nothing to change');
  });

  it('reports release-frozen with the server\'s detail and the validation exit code', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /releases/rl-1': {
        status: 422,
        body: {
          type: 'release-frozen', title: 'Release frozen', status: 422,
          detail: 'Backend 2.4 is cut: its version and date are what testers were told.',
        },
      },
    });

    expect(await mainWith(['release', 'edit', 'Backend', '--version', '2.5'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('is cut');
  });

  it('has no create, publish or delete — a stack opens its release', async () => {
    for (const verb of ['create', 'publish', 'delete']) {
      const out = recorder();
      expect(await mainWith(['release', verb, '2.4'], out, api(scaffolding()).fetch)).toBe(EXIT.usage);
      expect(out.stderr).toContain('Unknown command');
    }
  });
});

describe('the issue stack and release', () => {
  const IN = issue({ stack: stackRef(), release: releaseRef(), releaseState: 'IN' });

  it('sets a stack by NAME and sends its id, never the name', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /issues/ACME-124': { status: 200, body: issue({ stack: stackRef() }) },
    });

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--stack', 'backend'], out, stub.fetch))
      .toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124').body ?? '{}')).toEqual({ stackId: 'st-1' });
    expect(out.stdout).toContain('Backend');
  });

  it('clears the stack with `none`, which is a null and not an omission', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /issues/ACME-124': { status: 200, body: issue() } });

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--stack', 'none'], out, stub.fetch))
      .toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124').body ?? '{}')).toEqual({ stackId: null });
    // `none` is resolved locally: the project's stacks are not even read for it beyond the list.
    expect(out.stdout).toContain('(none)');
  });

  it('refuses an archived stack here, naming the active ones', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'GET /stacks': {
        status: 200,
        body: [
          stackFixture(),
          stackFixture({ id: 'st-2', name: 'Legacy', archivedAt: '2026-01-01T00:00:00Z', openRelease: null }),
        ],
      },
    });

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--stack', 'Legacy'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain("'Legacy' is archived");
    expect(out.stderr).toContain('Backend');
    expect(stub.sent.some((request) => request.method !== 'GET')).toBe(false);
  });

  it('`--release target` is TARGET and then exclude, so an issue already in goes back to targeting', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /issues/ACME-124': { status: 200, body: IN },
      'POST /issues/ACME-124/release/exclude': {
        status: 200, body: issue({ stack: stackRef(), release: releaseRef(), releaseState: 'TARGETING' }),
      },
    });

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--release', 'target'], out, stub.fetch))
      .toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124').body ?? '{}')).toEqual({ release: 'TARGET' });
    expect(stub.sent.map((request) => `${request.method} ${request.path.split('/api/v1')[1]}`))
      .toContain('POST /issues/ACME-124/release/exclude');
    expect(out.stdout).toContain('targeting');
  });

  it('`--release in` is the include call alone, with no PATCH before it', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /issues/ACME-124/release/include': { status: 200, body: IN },
    });

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--release', 'IN'], out, stub.fetch))
      .toBe(EXIT.ok);

    expect(stub.sent.filter((request) => request.method === 'PATCH')).toEqual([]);
    expect(stub.write('/release/include').body).toBe(null);
    expect(out.stdout).toContain('in the release');
  });

  it('`--release none` is NONE; with a stack it is one PATCH carrying both', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /issues/ACME-124': { status: 200, body: issue() } });

    expect(await mainWith(
      ['issue', 'edit', 'ACME-124', '--stack', 'Backend', '--release', 'none'], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues/ACME-124').body ?? '{}'))
      .toEqual({ stackId: 'st-1', release: 'NONE' });
    expect(stub.sent.filter((request) => request.method === 'PATCH')).toHaveLength(1);
  });

  it('writes the stack before it moves the issue in, so `in` lands in the NEW stack\'s release', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PATCH /issues/ACME-124': { status: 200, body: issue({ stack: stackRef() }) },
      'POST /issues/ACME-124/release/include': { status: 200, body: IN },
    });

    expect(await mainWith(
      ['issue', 'edit', 'ACME-124', '--stack', 'Backend', '--release', 'in'], out, stub.fetch,
    )).toBe(EXIT.ok);

    const writes = stub.sent.filter((request) => request.method !== 'GET').map((request) => request.method);
    expect(writes).toEqual(['PATCH', 'POST']);
  });

  it('refuses a version in place of a release word, naming the three', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--release', '2.4'], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('target, in, none');
    expect(stub.sent.some((request) => request.method !== 'GET')).toBe(false);
  });

  it('refuses an edit that names neither flag', async () => {
    const out = recorder();
    expect(await mainWith(['issue', 'edit', 'ACME-124'], out, api(scaffolding()).fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('--stack');
  });

  it('creates an issue with a stack and a target release in one POST', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /issues': { status: 201, body: issue({ stack: stackRef(), release: releaseRef(), releaseState: 'TARGETING' }) },
    });

    expect(await mainWith(
      ['issue', 'create', '--type', 'Story', '--title', 'Sign-out', '--stack', 'Backend', '--release', 'target'],
      out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/issues').body ?? '{}')).toMatchObject({ stackId: 'st-1', release: 'TARGET' });
    expect(out.stdout).toContain('Backend');
  });

  it('creates an issue `--release in` as a create then an include, because `in` is not a create value', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /issues': { status: 201, body: issue({ stack: stackRef() }) },
      'POST /release/include': { status: 200, body: IN },
    });

    expect(await mainWith(
      ['issue', 'create', '--type', 'Story', '--title', 'Sign-out', '--stack', 'Backend', '--release', 'in'],
      out, stub.fetch,
    )).toBe(EXIT.ok);

    const created = JSON.parse(stub.write('/issues').body ?? '{}') as Record<string, unknown>;
    expect(created['stackId']).toBe('st-1');
    // Absent, not `NONE`: the include call is what targets the open release.
    expect(created).not.toHaveProperty('release');
    expect(stub.sent.some((request) => request.path.endsWith('/release/include'))).toBe(true);
  });

  it('posts a run against a stack\'s release with --release and --stack', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /runs': { status: 201, body: run() } });

    expect(await mainWith(
      ['run', 'create', '--name', 'Nightly', '--release', '2.4', '--stack', 'Backend'], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/runs').body ?? '{}'))
      .toMatchObject({ releaseVersion: '2.4', releaseStack: 'Backend' });
  });
});

describe('the story-to-case link', () => {
  it('resolves case KEYS to ids and replaces the whole set', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /issues/ACME-124/test-cases': {
        status: 200,
        body: [issueTestCase({ caseId: 'c-9', caseKey: 'TC-42' })],
      },
    });

    expect(await mainWith(
      ['issue', 'cases', 'set', 'ACME-124', '--case', 'TC-42'], out, stub.fetch,
    )).toBe(EXIT.ok);

    // Keys in, ids out (§4.4): the endpoint takes UUIDs and `TC-42` is what a test plan names.
    expect(JSON.parse(stub.write('/test-cases').body ?? '{}')).toEqual({ caseIds: ['c-9'] });
    expect(out.stdout).toContain('TC-42');
  });

  it('unlinks every case when no --case is given, because the set is a replacement', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /issues/ACME-124/test-cases': { status: 200, body: [] },
    });

    expect(await mainWith(['issue', 'cases', 'set', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/test-cases').body ?? '{}')).toEqual({ caseIds: [] });
    expect(out.stdout).toContain('(nothing)');
  });

  it('dispatches the three-word name to the write, not to the two-word read', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /issues/ACME-124/test-cases': { status: 200, body: [] },
    });

    // `findCommand` tries three words first. Shortest-first would have read this as
    // `issue cases` with `set` as the issue key — a GET to `/issues/set/test-cases`.
    expect(await mainWith(['issue', 'cases', 'set', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    expect(stub.sent.some((request) => request.path.includes('/issues/set/'))).toBe(false);
  });
});

describe('the specification formatter at a terminal (022)', () => {
  const SPEC = '# Charging\n\nThe system charges the card at capture. {#charges}\n';
  const WRITTEN = docPage({
    ...PAGE,
    blocks: [
      docBlock({ id: 'b-h', blockType: 'heading', level: 1, text: 'Charging' }),
      docBlock({ id: 'b-1', text: 'The system charges the card at capture.' }),
    ],
  });

  it('doc create --from converts the file and prints the label → block id table', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /doc-pages': { status: 201, body: WRITTEN } });

    expect(await mainWith(
      ['doc', 'create', '--title', 'Payments spec', '--from', tempText('spec.md', SPEC)],
      out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/doc-pages').body ?? '{}')).toEqual({
      title: 'Payments spec',
      blocks: [
        { blockType: 'heading', text: 'Charging', level: 1 },
        { blockType: 'paragraph', text: 'The system charges the card at capture.' },
      ],
    });
    // The only place the id a `{#charges}` was given can be read — `--verifies` is spelled from
    // this table and from nowhere else.
    expect(out.stdout).toContain('charges');
    expect(out.stdout).toContain('b-1');
  });

  it('refuses --from and --file together rather than picking one', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['doc', 'create', '--title', 'Spec', '--from', tempText('spec.md', SPEC),
        '--file', tempJson('blocks.json', { blocks: [] })],
      out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/not both/);
  });

  it('names the line when the file is not something this format can carry', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['doc', 'create', '--title', 'Spec', '--from', tempText('spec.md', '# Charging\n\n> Quoted.\n')],
      out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/Line 3/);
  });

  it('doc edit --from refuses to drop a block a case claims, and names it', async () => {
    const out = recorder();
    const claimed = docPage({
      ...PAGE,
      blocks: [docBlock({
        id: 'b-1',
        text: 'Refunds settle in 3 days.',
        links: [{
          id: 'l-1', sourceType: 'TEST_CASE', sourceId: 'c-9', sourceKey: 'TC-42',
          sourceTitle: 'Refunds settle', relationship: 'VERIFIES',
        }],
      })],
    });
    const stub = api({ ...scaffolding(), 'GET /doc-pages/d-1': { status: 200, body: claimed } });

    expect(await mainWith(
      ['doc', 'edit', 'DOC-3', '--from', tempText('spec.md', SPEC), '--lock-version', '5'],
      out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/TC-42/);
    // Refused before the request: nothing was sent, so nothing was lost.
    expect(stub.sent.filter((request) => request.method !== 'GET')).toHaveLength(0);
  });

  it('doc edit --from --drop-linked proceeds on the caller\'s own lock version', async () => {
    const out = recorder();
    const claimed = docPage({
      ...PAGE,
      blocks: [docBlock({
        id: 'b-1',
        text: 'Refunds settle in 3 days.',
        links: [{
          id: 'l-1', sourceType: 'TEST_CASE', sourceId: 'c-9', sourceKey: 'TC-42',
          sourceTitle: 'Refunds settle', relationship: 'VERIFIES',
        }],
      })],
    });
    const stub = api({
      ...scaffolding(),
      'GET /doc-pages/d-1': { status: 200, body: claimed },
      'PATCH /doc-pages/d-1': { status: 200, body: WRITTEN },
    });

    expect(await mainWith(
      ['doc', 'edit', 'DOC-3', '--from', tempText('spec.md', SPEC), '--drop-linked', '--lock-version', '5'],
      out, stub.fetch,
    )).toBe(EXIT.ok);
    expect(stub.write('/doc-pages/d-1').headers.get('If-Match')).toBe('5');
  });

  it('doc edit --from demands a lock version, because the text came from an earlier read', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'PATCH /doc-pages/d-1': { status: 200, body: WRITTEN } });

    expect(await mainWith(
      ['doc', 'edit', 'DOC-3', '--from', tempText('spec.md', SPEC)],
      out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/lock-version/);
  });

  it('doc show --markdown prints the text alone, every block carrying its id', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'GET /doc-pages/d-1': { status: 200, body: WRITTEN } });

    expect(await mainWith(['doc', 'show', 'DOC-3', '--markdown'], out, stub.fetch)).toBe(EXIT.ok);

    // Redirectable into the file `doc edit --from` takes, which is the whole point of it — so a
    // heading row above the document would be a heading row in the file.
    expect(out.stdout).toBe(
      '# Charging {#b-h}\n\nThe system charges the card at capture. {#b-1}\n',
    );
  });

  it('doc adopt links the page to a plan and refuses both flags at once', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'PUT /plans/tp-1/document': { status: 200, body: { ...PAGE, subjectType: 'TEST_PLAN', subjectId: 'tp-1' } },
    });

    expect(await mainWith(['doc', 'adopt', 'DOC-3', '--plan', 'TP-1'], out, stub.fetch)).toBe(EXIT.ok);
    expect(JSON.parse(stub.write('/plans/tp-1/document').body ?? '{}')).toEqual({ pageId: 'd-1' });

    const second = recorder();
    expect(await mainWith(
      ['doc', 'adopt', 'DOC-3', '--plan', 'TP-1', '--none'], second, api(scaffolding()).fetch,
    )).toBe(EXIT.usage);
    expect(second.stderr).toMatch(/exactly one/);
  });

  it('case propose --verifies resolves the page key and sends the block id', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /ai-proposals': { status: 201, body: PROPOSAL } });

    expect(await mainWith(
      ['case', 'propose', '--file', tempJson('case.json', PROPOSABLE), '--verifies', 'DOC-3:b-1'],
      out, stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/ai-proposals').body ?? '{}')['verifies'])
      .toEqual([{ pageId: 'd-1', blockId: 'b-1', relationship: 'VERIFIES' }]);
  });

  it('says what --verifies takes rather than sending a target it could not read', async () => {
    const out = recorder();
    const stub = api(scaffolding());

    expect(await mainWith(
      ['case', 'propose', '--file', tempJson('case.json', PROPOSABLE), '--verifies', 'b-1'],
      out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/PAGE:BLOCK/);
  });

  it('plan create carries the three flags argv can spell and the three it cannot', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /plans': { status: 201, body: PLAN } });

    expect(await mainWith([
      'plan', 'create', '--name', 'Payments', '--scope-text', 'Charging and capture.',
      '--out-of-scope-text', 'The beta flag.', '--tag', 'spec:payments',
      // The object arrays travel here, because argv has no object at all.
      '--file', tempJson('plan.json', {
        exitCriteria: [{ metric: 'pass_rate', op: '>=', value: 95 }],
        sections: [{ name: 'Charging', tags: ['spec:payments'] }],
      }),
    ], out, stub.fetch)).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/plans').body ?? '{}')).toEqual({
      name: 'Payments',
      scopeText: 'Charging and capture.',
      outOfScopeText: 'The beta flag.',
      tags: ['spec:payments'],
      exitCriteria: [{ metric: 'pass_rate', op: '>=', value: 95 }],
      sections: [{ name: 'Charging', tags: ['spec:payments'] }],
    });
  });

  it('spec import writes the page, files each case against its label, plans and adopts', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /doc-pages': { status: 201, body: WRITTEN },
      'POST /ai-proposals': { status: 201, body: PROPOSAL },
      'POST /plans': { status: 201, body: PLAN },
      'PUT /plans/tp-1/document': { status: 200, body: WRITTEN },
    });

    expect(await mainWith(['spec', 'import', tempJson('bundle.json', {
      page: { title: 'Payments spec', markdown: SPEC },
      cases: [{ ...PROPOSABLE, verifies: ['charges'] }],
      plan: { name: 'Payments' },
    })], out, stub.fetch)).toBe(EXIT.ok);

    // The label resolved to the id the PAGE WRITE answered with, which is the one step of the
    // import that cannot be reordered: a bundle is composed before the page exists.
    expect(JSON.parse(stub.write('/ai-proposals').body ?? '{}')).toEqual({
      testCase: PROPOSABLE,
      verifies: [{ pageId: 'd-1', blockId: 'b-1', relationship: 'VERIFIES' }],
    });
    expect(JSON.parse(stub.write('/plans/tp-1/document').body ?? '{}')).toEqual({ pageId: 'd-1' });
    expect(out.stdout).toMatch(/Nothing here is a test case/);
  });

  it('derives each create\'s idempotency key from the bundle, so a re-run replays', async () => {
    const bundle = { page: { title: 'Payments spec', markdown: SPEC }, cases: [] };
    const keys: string[] = [];

    for (const _attempt of [1, 2]) {
      const stub = api({ ...scaffolding(), 'POST /doc-pages': { status: 201, body: WRITTEN } });
      await mainWith(['spec', 'import', tempJson('bundle.json', bundle)], recorder(), stub.fetch);
      keys.push(stub.write('/doc-pages').headers.get('Idempotency-Key') ?? '');
    }

    expect(keys[0]).toBe(keys[1]);
    expect(keys[0]).not.toBe('');
  });

  it('stops at the first refusal and prints what landed', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'POST /doc-pages': { status: 201, body: WRITTEN },
      'POST /ai-proposals': { status: 403, body: undefined },
    });

    expect(await mainWith(['spec', 'import', tempJson('bundle.json', {
      page: { title: 'Payments spec', markdown: SPEC },
      cases: [{ ...PROPOSABLE, verifies: ['charges'] }],
    })], out, stub.fetch)).toBe(EXIT.denied);

    /*
      The ledger is what makes a four-gate composite readable rather than merely honest: the caller
      knows the page landed, which step's 403 it was, and that re-running the same bundle will not
      write a second page.
    */
    expect(out.stderr).toMatch(/What landed: page DOC-3/);
    expect(out.stderr).toMatch(/replays/);
  });

  it('names the label a case claims that the page markdown does not have', async () => {
    const out = recorder();
    const stub = api({ ...scaffolding(), 'POST /doc-pages': { status: 201, body: WRITTEN } });

    expect(await mainWith(['spec', 'import', tempJson('bundle.json', {
      page: { title: 'Payments spec', markdown: SPEC },
      cases: [{ ...PROPOSABLE, verifies: ['refunds'] }],
    })], out, stub.fetch)).toBe(EXIT.usage);

    expect(out.stderr).toMatch(/refunds/);
    expect(out.stderr).toMatch(/Labelled blocks: charges/);
  });
});

/* -------------------------------------------------- files and comments (035) ---- */

describe('files and comments at a terminal — AC15', () => {
  const FIRST = '0b7c5d9e-4f1a-4c2b-9d3e-8a6f2c1b4e70';
  const SECOND = '1c8d6eaf-5a2b-4d3c-8e4f-9b7a3d2c5f81';
  const COMMENT = '7e2a9c14-3b6d-4f58-a1c0-5d9e8b2f6a43';

  function folder(files: Record<string, string> = {}): string {
    const path = mkdtempSync(join(tmpdir(), 'tcms-files-'));
    for (const [name, text] of Object.entries(files)) writeFileSync(join(path, name), text);
    return path;
  }

  const holding = (...files: Parameters<typeof attachment>[0][]) =>
    ({ status: 200, body: issue({ attachments: files.map((file) => attachment(file)) }) });

  const draft = (id: string, filename: string) =>
    ({ status: 201, body: attachment({ id, filename, url: '' }) });

  it('TP-008 attaches several paths as drafts and claims them together', async () => {
    const dir = folder({ 'shot.png': 'picture bytes', 'trace.log': 'log bytes' });
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding(),
      'POST /uploads': draft(FIRST, 'shot.png'),
      'POST /issues/ACME-124/attachments': holding({ id: FIRST, filename: 'shot.png' }),
    });

    expect(await mainWith(
      ['issue', 'attach', 'ACME-124', join(dir, 'shot.png'), join(dir, 'trace.log')], out, stub.fetch,
    )).toBe(EXIT.ok);

    const uploads = stub.sent.filter((request) => request.path.endsWith('/uploads'));
    // Into the issue's own project, which is not always the one `--project` or the token names.
    expect(uploads.map((request) => request.path))
      .toEqual(Array(2).fill(`/api/v1/projects/${issue().projectId}/uploads`));
    expect(uploads[0]?.headers.get('content-type')).toMatch(/^multipart\/form-data; boundary=/);
    expect(uploads[0]?.body).toContain('filename="shot.png"');
    // Without a stated type every screenshot would be stored as `application/octet-stream`.
    expect(uploads[0]?.body).toContain('Content-Type: image/png');
    expect(uploads[0]?.body).toContain('picture bytes');
    expect(uploads[1]?.body).toContain('Content-Type: text/plain');
    expect(JSON.parse(stub.write('/attachments').body ?? '{}')).toEqual({ draftIds: [FIRST, FIRST] });
    expect(out.stdout).toContain('shot.png');
  });

  it.each([
    ['is missing', 'absent.png', 'Could not read'],
    ['is a folder', '.', 'is not a file'],
    ['is empty', 'empty.txt', 'is empty'],
  ])('TP-047 sends nothing when a later path %s', async (_case, second, said) => {
    const dir = folder({ 'shot.png': 'picture bytes', 'empty.txt': '' });
    const out = recorder();
    const stub = api({});

    expect(await mainWith(
      ['issue', 'attach', 'ACME-124', join(dir, 'shot.png'), join(dir, second)], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain(said);
    expect(stub.sent).toEqual([]);
  });

  it('refuses more files than one claim takes, before reading any', async () => {
    const out = recorder();
    const stub = api({});
    const paths = Array.from({ length: 21 }, (_, index) => `/nowhere/${index}.png`);

    expect(await mainWith(['issue', 'attach', 'ACME-124', ...paths], out, stub.fetch))
      .toBe(EXIT.usage);
    expect(out.stderr).toContain('1 to 20');
    expect(stub.sent).toEqual([]);
  });

  it('says what a not-your-draft refusal means instead of inviting a resend', async () => {
    const dir = folder({ 'shot.png': 'picture bytes' });
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding(),
      'POST /uploads': draft(FIRST, 'shot.png'),
      'POST /issues/ACME-124/attachments': {
        status: 409,
        body: { type: 'not-your-draft', title: 'Not your draft', status: 409, detail: 'Not yours.' },
      },
    });

    expect(await mainWith(
      ['issue', 'attach', 'ACME-124', join(dir, 'shot.png')], out, stub.fetch,
    )).toBe(EXIT.conflict);
    expect(out.stderr).toContain('Nothing was attached');
    expect(out.stderr).toContain('already on the issue');
  });

  it.each([
    [413, EXIT.usage, 'invalid_input'],
    [507, EXIT.unavailable, 'unavailable'],
  ])('reports a %i upload as one not to repeat', async (status, exit, code) => {
    const dir = folder({ 'shot.png': 'picture bytes' });
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding(),
      'POST /uploads': { status, body: { title: 'Refused', status, detail: 'Files are limited.' } },
    });

    expect(await mainWith(
      ['issue', 'attach', 'ACME-124', join(dir, 'shot.png'), '--json'], out, stub.fetch,
    )).toBe(exit);
    expect(JSON.parse(out.stdout)).toMatchObject({ error: { code, retryable: false } });
  });

  it('TP-063 gives a file transfer its own deadline, not the ordinary one', async () => {
    const dir = folder({ 'shot.png': 'picture bytes' });
    const deadlines = vi.spyOn(AbortSignal, 'timeout');
    const stub = api({
      'GET /issues/ACME-124': holding(),
      'POST /uploads': draft(FIRST, 'shot.png'),
      'POST /issues/ACME-124/attachments': holding({ id: FIRST }),
    });

    try {
      await mainWith(['issue', 'attach', 'ACME-124', join(dir, 'shot.png')], recorder(), stub.fetch);
      expect(deadlines.mock.calls.map(([ms]) => ms))
        .toEqual([TIMEOUTS.interactive, TIMEOUTS.transfer, TIMEOUTS.interactive]);
    } finally {
      deadlines.mockRestore();
    }
    expect(TIMEOUTS.transfer).toBeGreaterThan(TIMEOUTS.long);
  });

  it('TP-008 uploads with `issue comment --file` and names the file in the body', async () => {
    const dir = folder({ 'a [1].png': 'picture bytes' });
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding(),
      'POST /uploads': draft(FIRST, 'a [1].png'),
      'POST /issues/ACME-124/comments': {
        status: 201, body: issueComment({ attachments: [attachment({ id: FIRST })] }),
      },
    });

    expect(await mainWith(
      ['issue', 'comment', 'ACME-124', '--body', 'See this.', '--file', join(dir, 'a [1].png')],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(JSON.parse(stub.write('/comments').body ?? '{}'))
      .toEqual({ body: `See this.\n\n![a \\[1\\].png](attachment:${FIRST})` });
  });

  it('TP-008 downloads the same bytes, to --out', async () => {
    const dir = folder();
    const bytes = new Uint8Array([137, 80, 78, 71, 0, 255]);
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding({ id: FIRST, filename: 'shot.png' }),
      [`GET /attachments/${FIRST}/content`]: { status: 200, bytes },
    });
    const target = join(dir, 'copy.png');

    expect(await mainWith(
      ['issue', 'file-get', 'ACME-124', FIRST, '--out', target], out, stub.fetch,
    )).toBe(EXIT.ok);

    expect([...readFileSync(target)]).toEqual([...bytes]);
    expect(readdirSync(dir)).toEqual(['copy.png']);
    expect(out.stdout).toContain(target);
  });

  it.each([
    ['../../escape.sh', 'escape.sh'],
    ['..\\..\\escape.bat', 'escape.bat'],
    ['.envrc', '_envrc'],
    ['..', FIRST],
  ])('TP-047 keeps the served name %j inside the folder asked for', async (served, saved) => {
    const dir = folder();
    const stub = api({
      'GET /issues/ACME-124': holding({ id: FIRST, filename: served }),
      [`GET /attachments/${FIRST}/content`]: { status: 200, bytes: new Uint8Array([1]) },
    });

    expect(await mainWith(
      ['issue', 'file-get', 'ACME-124', FIRST, '--out', dir], recorder(), stub.fetch,
    )).toBe(EXIT.ok);
    expect(readdirSync(dir)).toEqual([saved]);
  });

  it('leaves nothing behind, and spoils nothing, when a download dies halfway', async () => {
    const dir = folder({ 'kept.png': 'mine' });
    const dying = new ReadableStream<Uint8Array>({
      start: (controller) => { controller.enqueue(new Uint8Array([1, 2, 3])); },
      pull: (controller) => { controller.error(new Error('connection reset')); },
    });

    await expect(save(dying, { path: join(dir, 'kept.png') })).rejects.toThrow('connection reset');
    expect(readdirSync(dir)).toEqual(['kept.png']);
    expect(readFileSync(join(dir, 'kept.png'), 'utf8')).toBe('mine');
  });

  it('refuses an --out in a folder that is not there, before downloading', async () => {
    const out = recorder();
    const stub = api({ 'GET /issues/ACME-124': holding({ id: FIRST }) });

    expect(await mainWith(
      ['issue', 'file-get', 'ACME-124', FIRST, '--out', join(folder(), 'no', 'x.png')], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('There is no folder');
    expect(stub.sent.map((request) => request.method)).toEqual(['GET']);
  });

  it('never overwrites a file with a name the server chose', async () => {
    const dir = folder({ 'package.json': 'mine' });
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding({ id: FIRST, filename: 'package.json' }),
    });

    expect(await mainWith(
      ['issue', 'file-get', 'ACME-124', FIRST, '--out', dir], out, stub.fetch,
    )).toBe(EXIT.usage);
    expect(out.stderr).toContain('already there');
    expect(readFileSync(join(dir, 'package.json'), 'utf8')).toBe('mine');
    // Refused before the download.
    expect(stub.sent.map((request) => request.method)).toEqual(['GET']);
  });

  it('answers not-found for a file the issue does not hold', async () => {
    const out = recorder();
    const stub = api({ 'GET /issues/ACME-124': holding() });

    expect(await mainWith(['issue', 'file-get', 'ACME-124', SECOND], out, stub.fetch))
      .toBe(EXIT.notFound);
  });

  it('TP-047 lists the files with the ids the other verbs take', async () => {
    const out = recorder();
    const stub = api({
      'GET /issues/ACME-124': holding(
        { id: FIRST, filename: 'shot.png' },
        { id: SECOND, filename: 'trace.log', commentId: COMMENT },
      ),
    });

    expect(await mainWith(['issue', 'files', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    for (const shown of [FIRST, SECOND, 'trace.log', COMMENT]) expect(out.stdout).toContain(shown);
  });

  it('TP-047 removes a file, edits a comment and deletes one', async () => {
    const stub = api({
      [`DELETE /attachments/${FIRST}`]: { status: 204 },
      [`PATCH /comments/${COMMENT}`]: { status: 200, body: issueComment({ id: COMMENT }) },
      [`DELETE /comments/${COMMENT}`]: { status: 204 },
    });

    for (const argv of [
      ['issue', 'file-remove', 'ACME-124', FIRST, '--yes'],
      ['comment', 'edit', 'ACME-124', COMMENT, '--body', 'Corrected.'],
      ['comment', 'delete', 'ACME-124', COMMENT, '--yes'],
    ]) {
      expect(await mainWith(argv, recorder(), stub.fetch), argv.join(' ')).toBe(EXIT.ok);
    }

    expect(stub.sent.map((request) => `${request.method} ${request.path}`)).toEqual([
      `DELETE /api/v1/issues/ACME-124/attachments/${FIRST}`,
      `PATCH /api/v1/issues/ACME-124/comments/${COMMENT}`,
      `DELETE /api/v1/issues/ACME-124/comments/${COMMENT}`,
    ]);
    expect(JSON.parse(stub.sent[1]?.body ?? '{}')).toEqual({ body: 'Corrected.' });
  });

  it.each([
    [['issue', 'file-remove', 'ACME-124', FIRST]],
    [['comment', 'delete', 'ACME-124', COMMENT]],
  ])('asks before %j, and sends nothing without an answer', async (argv) => {
    const stub = api({});

    expect(await mainWith(argv, recorder(), stub.fetch)).toBe(EXIT.cancelled);
    expect(stub.sent).toEqual([]);
  });

  it.each([
    [['comment', 'delete', 'ACME-124', '..', '--yes']],
    [['issue', 'file-remove', 'ACME-124', '..', '--yes']],
  ])('refuses %j, where the id would address the issue itself', async (argv) => {
    const out = recorder();
    const stub = api({});

    expect(await mainWith(argv, out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('is a UUID');
    expect(stub.sent).toEqual([]);
  });

  it.each([
    [['comment', 'edit', 'ACME-124', COMMENT, '--body', 'x'], "only the comment's author"],
    [['comment', 'delete', 'ACME-124', COMMENT, '--yes'], "somebody else's needs `project:settings`"],
    [['issue', 'file-remove', 'ACME-124', FIRST, '--yes'], "somebody else's needs `project:settings`"],
  ])('says whose it is, not only which key, when %j is refused', async (argv, said) => {
    const out = recorder();
    const refused = { status: 403, body: { title: 'Forbidden', status: 403, detail: 'No.' } };
    const stub = api({ '/comments/7e2a9c14-3b6d-4f58-a1c0-5d9e8b2f6a43': refused, [`/attachments/${FIRST}`]: refused });

    expect(await mainWith(argv, out, stub.fetch)).toBe(EXIT.denied);
    expect(out.stderr).toContain(said);
    expect(out.stderr).not.toContain('does not hold');
  });
});

/*
  Plan 037 T1 — Blocked is a mark on the card, and a drop on the done column can name a stack.
  Test plan rows TP-104 and TP-131 – TP-140.
*/
describe('Blocked, and the stack on a column move (037)', () => {
  const BLOCKED = {
    reason: 'Waiting on the sandbox keys',
    since: '2026-12-21T09:30:00Z',
    by: userRef({ displayName: 'Dana Ops' }),
  };

  /** The seeded shape: the column whose default status holds the DONE role is "In release". */
  const RELEASE_BOARD = board({
    columns: [
      boardColumn({ id: 'bc-1', name: 'To do', position: 0 }),
      boardColumn({
        id: 'bc-4',
        name: 'In release',
        position: 1,
        statuses: [issueStatus({ id: 'is-4', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' })],
        defaultStatusId: 'is-4',
      }),
    ],
  });

  const DONE_CARD = (overrides: Parameters<typeof boardIssueCard>[0] = {}) => boardIssueCard({
    columnId: 'bc-4',
    status: issueStatus({ id: 'is-4', name: 'Done', kind: 'DONE', position: 3, role: 'DONE' }),
    ...overrides,
  });

  const MOVES = (card: ReturnType<typeof DONE_CARD>) => ({
    ...scaffolding(),
    'GET /boards/bd-1': { status: 200, body: RELEASE_BOARD },
    'POST /cards/ACME-124/move': { status: 200, body: cardMoveResult({ card }) },
  });

  describe('issue block and unblock', () => {
    it('posts the reason, and prints it', async () => {
      const out = recorder();
      const stub = api({
        ...scaffolding(),
        'POST /issues/ACME-124/block': { status: 200, body: issue({ blocked: BLOCKED }) },
      });

      expect(await mainWith(
        ['issue', 'block', 'ACME-124', '--reason', 'Waiting on the sandbox keys'], out, stub.fetch,
      )).toBe(EXIT.ok);

      expect(JSON.parse(stub.write('/issues/ACME-124/block').body ?? '{}'))
        .toEqual({ reason: 'Waiting on the sandbox keys' });
      expect(out.stdout).toContain('Waiting on the sandbox keys');
    });

    it('is a usage error with no --reason, and sends nothing', async () => {
      const out = recorder();
      const stub = api(scaffolding());

      expect(await mainWith(['issue', 'block', 'ACME-124'], out, stub.fetch)).toBe(EXIT.usage);
      expect(out.stderr).toContain('--reason is required');
      expect(stub.sent.some((request) => request.method === 'POST')).toBe(false);
    });

    it.each([
      ['a blank reason', '   '],
      ['501 characters', 'x'.repeat(501)],
    ])('refuses %s before any request', async (_name, reason) => {
      const out = recorder();
      const stub = api(scaffolding());

      expect(await mainWith(['issue', 'block', 'ACME-124', '--reason', reason], out, stub.fetch))
        .not.toBe(EXIT.ok);
      expect(stub.sent.some((request) => request.method === 'POST')).toBe(false);
    });

    it('sends 500 characters, the most a reason takes', async () => {
      const out = recorder();
      const reason = 'x'.repeat(500);
      const stub = api({
        ...scaffolding(),
        'POST /issues/ACME-124/block': {
          status: 200, body: issue({ blocked: { ...BLOCKED, reason } }),
        },
      });

      expect(await mainWith(['issue', 'block', 'ACME-124', '--reason', reason], out, stub.fetch))
        .toBe(EXIT.ok);
      expect(JSON.parse(stub.write('/issues/ACME-124/block').body ?? '{}')).toEqual({ reason });
    });

    it('unblock posts no body, and says what it cleared', async () => {
      const out = recorder();
      const stub = api({
        ...scaffolding(),
        'GET /issues/ACME-124': { status: 200, body: issue({ blocked: BLOCKED }) },
        'POST /issues/ACME-124/unblock': { status: 200, body: issue() },
      });

      expect(await mainWith(['issue', 'unblock', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);

      expect(stub.write('/issues/ACME-124/unblock').body).toBeNull();
      expect(out.stdout).toContain('Unblocked');
      expect(out.stdout).toContain('Waiting on the sandbox keys');
    });

    it('unblock on an issue that is not blocked says nothing changed, and exits 0', async () => {
      const out = recorder();
      const stub = api({
        ...scaffolding(),
        'GET /issues/ACME-124': { status: 200, body: issue() },
        'POST /issues/ACME-124/unblock': { status: 200, body: issue() },
      });

      expect(await mainWith(['issue', 'unblock', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
      expect(out.stdout).toContain('Unchanged');
      expect(out.stdout).toContain('nothing changed');
    });
  });

  describe('board move --stack', () => {
    it('resolves the stack NAME and sends its id with the column', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD({ stack: stackRef(), releaseState: 'IN', releaseVersion: '2.4' })));

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release', '--stack', 'backend'], out, stub.fetch,
      )).toBe(EXIT.ok);

      expect(JSON.parse(stub.write('/move').body ?? '{}'))
        .toEqual({ toColumnId: 'bc-4', stackId: 'st-1' });
      expect(out.stderr).not.toContain('no release');
    });

    it('sends only the column when no stack is named', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD({ stack: stackRef(), releaseState: 'IN', releaseVersion: '2.4' })));

      await mainWith(['board', 'move', 'ACME-124', '--column', 'In release'], out, stub.fetch);
      expect(JSON.parse(stub.write('/move').body ?? '{}')).toEqual({ toColumnId: 'bc-4' });
    });

    it('refuses an unknown stack before the move, naming the project\'s', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD()));

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release', '--stack', 'Mobile'], out, stub.fetch,
      )).not.toBe(EXIT.ok);
      expect(out.stderr).toContain("No stack 'Mobile'");
      expect(out.stderr).toContain('Backend');
      expect(stub.sent.some((request) => request.path.endsWith('/move'))).toBe(false);
    });

    it('refuses an archived stack before the move', async () => {
      const out = recorder();
      const stub = api({
        ...MOVES(DONE_CARD()),
        'GET /stacks': {
          status: 200,
          body: [
            stackFixture(),
            stackFixture({ id: 'st-2', name: 'Legacy', archivedAt: '2026-01-01T00:00:00Z', openRelease: null }),
          ],
        },
      });

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release', '--stack', 'Legacy'], out, stub.fetch,
      )).not.toBe(EXIT.ok);
      expect(out.stderr).toContain("'Legacy' is archived");
      expect(stub.sent.some((request) => request.path.endsWith('/move'))).toBe(false);
    });

    it('refuses --stack on a column that is not the done one, before any move (OQ20)', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD()));

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'To do', '--stack', 'Backend'], out, stub.fetch,
      )).not.toBe(EXIT.ok);
      expect(out.stderr).toContain("'To do' is not that column");
      expect(stub.sent.some((request) => request.path.endsWith('/move'))).toBe(false);
    });

    it('refuses `none`: a move cannot clear a stack', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD()));

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release', '--stack', 'none'], out, stub.fetch,
      )).not.toBe(EXIT.ok);
      expect(out.stderr).toContain('cannot clear a stack');
      expect(stub.sent.some((request) => request.path.endsWith('/move'))).toBe(false);
    });

    it('still moves by column and by status name with the new seed (TP-133)', async () => {
      const out = recorder();
      const stub = api({
        ...MOVES(DONE_CARD()),
        'POST /issues/ACME-124/transitions': { status: 200, body: issue() },
      });

      expect(await mainWith(['issue', 'move', 'ACME-124', '--status', 'in progress'], out, stub.fetch))
        .toBe(EXIT.ok);
      expect(await mainWith(['board', 'move', 'ACME-124', '--column', 'to do'], out, stub.fetch))
        .toBe(EXIT.ok);
    });
  });

  describe('done with no release', () => {
    it('says the card is in no release, and exits 0 (TP-134, OQ2)', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD()));

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release'], out, stub.fetch,
      )).toBe(EXIT.ok);

      expect(out.stderr).toContain('ACME-124 is done but in no release');
      // The remedy is a command that exists, typed as written.
      expect(out.stderr).toContain('tcms issue edit ACME-124 --stack NAME --release in');
      // On stderr, so a `--json | jq` pipeline is not poisoned by it.
      expect(out.stdout).not.toContain('in no release');
    });

    it('keeps stdout clean as JSON', async () => {
      const out = recorder();
      const stub = api(MOVES(DONE_CARD()));

      expect(await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release', '--json'], out, stub.fetch,
      )).toBe(EXIT.ok);
      expect(JSON.parse(out.stdout)).toMatchObject({ card: { key: 'ACME-124' } });
      expect(out.stderr).toContain('in no release');
    });

    it('says nothing for a card that landed in a release, nor for one that is not done', async () => {
      const joined = recorder();
      await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In release'],
        joined,
        api(MOVES(DONE_CARD({ stack: stackRef(), releaseState: 'IN', releaseVersion: '2.4' }))).fetch,
      );
      expect(joined.stderr).not.toContain('no release');

      const working = recorder();
      await mainWith(
        ['board', 'move', 'ACME-124', '--column', 'In flight'],
        working,
        api(MOVES(boardIssueCard({ columnId: 'bc-2' }))).fetch,
      );
      expect(working.stderr).not.toContain('no release');
    });
  });

  it('prints the server\'s refusal of a move and exits non-zero, with no retry (TP-104)', async () => {
    const out = recorder();
    const stub = api({
      ...scaffolding(),
      'GET /boards/bd-1': { status: 200, body: RELEASE_BOARD },
      'POST /cards/ACME-124/move': {
        status: 409,
        body: {
          type: 'transition-not-allowed',
          title: 'Move not allowed',
          status: 409,
          detail: 'ACME-124 cannot go from To do to Done. From To do it can go to In progress.',
        },
      },
    });

    expect(await mainWith(
      ['board', 'move', 'ACME-124', '--column', 'In release'], out, stub.fetch,
    )).toBe(EXIT.conflict);
    expect(out.stderr).toContain('From To do it can go to In progress.');
    expect(stub.sent.filter((request) => request.path.endsWith('/move'))).toHaveLength(1);
  });
});
