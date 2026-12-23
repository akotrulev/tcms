/**
 * `main()` against a fake sink and a fake `fetch` — see `test/harness.ts` for why that is the
 * seam. This file covers dispatch, argument handling and the reads; the writes are next door in
 * `writes.test.ts`.
 */
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  appliedStatusMapping,
  board,
  boardContents,
  boardIssueCard,
  boardLane,
  boardSummary,
  caseDetail,
  casePage,
  caseSummary,
  condition,
  currentUser,
  droppedField,
  importRun,
  importRunSummary,
  importedPerson,
  issue,
  issueComment,
  issuePullRequest,
  issueStatus,
  issueSummary,
  issueTestCase,
  page,
  permissions,
  projectRepository,
  readinessSummary,
  releaseReadiness,
  releaseBlocker,
  releaseStories,
  releaseSummary,
  releaseTests,
  roadmap,
  roadmapEpic,
  roadmapLane,
  roadmapRelease,
  stack,
  stackRef,
  releaseRef,
  suite,
} from '../../client/src/test/fixtures.js';
import { EXIT, main } from './main.js';
import { PROJECT, api, env, mainWith, recorder } from './test/harness.js';

/** What `issue cases` reads beside the linked cases (plan 047), for an issue with nothing to review. */
const NOTHING_WAITS = {
  'GET /issues/ACME-118': { status: 200, body: issue({ key: 'ACME-118' }) },
  'GET /issues/ACME-118/case-suggestions': { status: 200, body: [] },
  'GET /ai-proposals': { status: 200, body: page([]) },
};

/**
 * A case detail with all four condition arrays, which is what the contract requires of one.
 *
 * `sc-1` and `sc-2` are `suite_condition` **attachment** ids — what `--decline` takes — and
 * `cond-1`/`cond-2` the library entries behind them. The two are different ids on purpose: the
 * same library entry attached at two suites is two attachments, and declining one must leave the
 * other in force.
 */
const CASE_DETAIL = caseDetail({
  id: 'c-9',
  key: 'TC-42',
  title: 'Login works',
  lifecycleStatus: 'APPROVED',
  preconditions: [
    condition({
      id: 'sc-1',
      conditionId: 'cond-1',
      title: 'Log in',
      body: ['Sign in as ops@acme.test'],
      inline: false,
      inherited: true,
      inheritedFrom: 'Billing',
    }),
  ],
  declinedPreconditions: [
    condition({
      id: 'sc-2',
      position: 2,
      conditionId: 'cond-2',
      title: 'Seed the ledger',
      body: ['Insert three settled invoices'],
      inline: false,
      inherited: true,
      inheritedFrom: 'Billing',
    }),
  ],
  lockVersion: 3,
});

describe('argument handling', () => {
  it('prints usage and exits 2 when given nothing', async () => {
    const out = recorder();
    expect(await main([], out, env)).toBe(EXIT.usage);
    expect(out.stdout).toContain('Usage: tcms <noun> <verb>');
  });

  it('prints usage and exits 0 for an explicit help', async () => {
    const out = recorder();
    expect(await main(['help'], out, env)).toBe(EXIT.ok);
  });

  it('exits 2 on an unknown command, and says so on stderr', async () => {
    const out = recorder();
    expect(await main(['case', 'invent'], out, env)).toBe(EXIT.usage);
    expect(out.stderr).toContain('Unknown command');
    // stdout stays clean, so `tcms ... --json | jq` never receives a diagnostic.
    expect(out.stdout).toBe('');
  });

  // The distinction scripts depend on: a mistyped flag and a refused request need different
  // reactions, and a pipeline that cannot tell them apart retries the one that never succeeds.
  it('exits 2 for a bad --timeout, not 1', async () => {
    const out = recorder();
    expect(await main(['project', 'list', '--timeout', 'soon'], out, env)).toBe(EXIT.usage);
  });

  it('refuses to run without an instance or a token, before making a request', async () => {
    const out = recorder();
    // `EXIT.usage`, not `EXIT.failed`: a missing `TCMS_URL` is the caller's own configuration and
    // no retry fixes it. Every one of these used to be `1`, which is the collapse the ten-code
    // table exists to undo — see `EXIT`.
    expect(await main(['project', 'list'], out, { TCMS_TOKEN: 'x' })).toBe(EXIT.usage);
    expect(out.stderr).toContain('TCMS_URL');

    const second = recorder();
    expect(await main(['project', 'list'], second, { TCMS_URL: env.TCMS_URL })).toBe(EXIT.usage);
    expect(second.stderr).toContain('TCMS_TOKEN');
  });
});

describe('failures', () => {
  it('prints the server’s own detail and the field errors under it', async () => {
    const out = recorder();
    const stub = api({
      '/projects': {
        status: 400,
        body: { title: 'Validation failed', status: 400, detail: 'That is not valid.', errors: { key: ['is required'] } },
      },
    });

    const code = await mainWith(['project', 'list'], out, stub.fetch);

    // A payload the server rejected is a usage mistake found one hop later than a mistyped flag.
    expect(code).toBe(EXIT.usage);
    expect(out.stderr).toContain('That is not valid.');
    expect(out.stderr).toContain('key: is required');
  });

  it('says nothing about permissions on a 404', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 404, body: { detail: 'Not found.', status: 404 } } });

    expect(await mainWith(['project', 'list'], out, stub.fetch)).toBe(EXIT.notFound);
    // The copy is the core's now, so this asserts §4.5's boundary on the CLI as well as the MCP:
    // a 404 must not distinguish "exists but you cannot see it" from "does not exist".
    expect(out.stderr).not.toMatch(/permission|role|Manager/i);
  });
});

describe('whoami', () => {
  /*
    §137 shipped this command with **no test at all**, and it printed `[object Object]` once per
    permission — `GET /me/permissions` has answered `{key, qualifier}` pairs since §65, not bare
    keys, and `[...permissions].sort().join('  ')` stringifies each object. The command exited 0.
    §140 found it while building the MCP server's capability summary against the same endpoint.
  */
  it('prints permission keys, with the qualifier when it narrows them', async () => {
    const out = recorder();
    const stub = api({
      '/me': { status: 200, body: currentUser() },
      '/projects': { status: 200, body: [PROJECT] },
      '/me/permissions': {
        status: 200,
        body: permissions(['project:read', 'project:contribute'], { 'project:contribute': 'OWN' }, null),
      },
    });

    expect(await mainWith(['whoami'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).not.toContain('[object Object]');
    expect(out.stdout).toContain('project:read');
    // The qualifier is the difference between "may I change this" and "may I change this one",
    // which is the question the command exists to answer.
    expect(out.stdout).toContain('project:contribute (OWN)');
  });

  it('asks for the project’s permissions only when a project is named', async () => {
    const out = recorder();
    const stub = api({
      '/me': { status: 200, body: currentUser({ isSystemAdmin: true }) },
      '/projects': { status: 200, body: [PROJECT] },
      '/me/permissions': { status: 200, body: permissions(['project:members']) },
    });

    expect(await mainWith(['whoami', '--project', PROJECT.key], out, stub.fetch)).toBe(EXIT.ok);

    expect(stub.urls.find((url) => url.includes('/me/permissions'))).toContain(`projectId=${PROJECT.id}`);
    expect(out.stdout).toContain(`${PROJECT.key} — ${PROJECT.name}`);
    expect(out.stdout).toContain('project:members');
  });

  it('says a caller with no project and no permission has none, and lists no keys', async () => {
    const out = recorder();
    const stub = api({
      '/me': { status: 200, body: currentUser() },
      '/projects': { status: 200, body: [] },
      '/me/permissions': { status: 200, body: permissions([], {}, null) },
    });

    expect(await mainWith(['whoami'], out, stub.fetch)).toBe(EXIT.ok);

    expect(stub.urls.find((url) => url.includes('/me/permissions'))).not.toContain('projectId');
    expect(out.stdout).toContain('(none)');
    expect(out.stdout).toContain('no project (company-wide terms only)');
    expect(out.stdout).not.toContain('project:');
  });

  it('answers --json with the three reads and no table', async () => {
    const out = recorder();
    const stub = api({
      '/me': { status: 200, body: currentUser() },
      '/projects': { status: 200, body: [PROJECT] },
      '/me/permissions': { status: 200, body: permissions(['project:read'], {}, null) },
    });

    expect(await mainWith(['whoami', '--json'], out, stub.fetch)).toBe(EXIT.ok);

    expect(Object.keys(JSON.parse(out.stdout) as object)).toEqual(['me', 'projects', 'permissions']);
  });
});

describe('reads', () => {
  it('lists projects', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 200, body: [PROJECT] } });

    expect(await mainWith(['project', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('OLB');
    expect(out.stdout).toContain('Online Banking');
  });

  it('prints the response verbatim under --json', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 200, body: [PROJECT] } });

    expect(await mainWith(['project', 'list', '--json'], out, stub.fetch)).toBe(EXIT.ok);
    // Verbatim: the parsed output is the API's array, not a reshaping of it, because a `--json`
    // that reshaped would be a second undocumented schema for `jq` scripts to depend on.
    expect(JSON.parse(out.stdout)).toEqual([PROJECT]);
  });

  it('infers the project when the token can see exactly one', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/suites': { status: 200, body: [suite({ key: 'TS-1', lifecycleStatus: 'APPROVED' })] },
    });

    expect(await mainWith(['suite', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('TS-1');
    expect(stub.urls.some((url) => url.includes('/projects/p-1/suites'))).toBe(true);
  });

  it('asks for --project when several are visible', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT, { ...PROJECT, id: 'p-2', key: 'PAY' }] },
    });

    expect(await mainWith(['suite', 'list'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('--project');
  });

  it('resolves a display key before reading the case', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/cases': { status: 200, body: casePage([caseSummary({ id: 'c-9', key: 'TC-42' })], { size: 1 }) },
      '/cases/c-9': { status: 200, body: CASE_DETAIL },
    });

    expect(await mainWith(['case', 'show', 'TC-42'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Login works');
    // The lock version is printed because every edit needs it — omitting If-Match is
    // last-write-wins, which is the worst thing this surface can do silently.
    expect(out.stdout).toContain('Lock version: 3');
  });

  /*
    §189. The ids are the reason this table exists: `case edit --decline` takes `suite_condition`
    ATTACHMENT ids, and until this command printed them the only way to learn one at a terminal
    was `--json`. A flag whose argument the surface cannot tell you is a flag nobody can use.

    The fixture is the whole resource for the reason `writes.test.ts` states over its own: this
    stub used to carry six fields, none of the four condition arrays among them, and a partial
    fixture agrees with a client that reads nothing.
  */
  it('prints each condition with its attachment id, and says which are declined', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/cases': { status: 200, body: casePage([caseSummary({ id: 'c-9', key: 'TC-42' })], { size: 1 }) },
      '/cases/c-9': { status: 200, body: CASE_DETAIL },
    });

    expect(await mainWith(['case', 'show', 'TC-42'], out, stub.fetch)).toBe(EXIT.ok);

    expect(out.stdout).toContain('sc-1');
    expect(out.stdout).toContain('Log in');
    // Declined entries are printed BESIDE the live ones, never merged into them: the server
    // serves two arrays because a declined condition is not part of what the case does.
    expect(out.stdout).toMatch(/sc-2.*declined/);
    expect(out.stdout).toMatch(/sc-1.*in force/);
    // Where an inherited rule came from is the context for refusing it.
    expect(out.stdout).toContain('Billing');
  });

  /*
    §189's other half. `suite edit --precondition` takes a LIBRARY id, and `case edit --decline`
    takes an ATTACHMENT id; the two are one column apart in this table and neither works in the
    other's flag. Printing only one of them makes one of the two writes unusable.
  */
  it('prints a suite’s conditions with the library id first and the attachment id beside it', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/suites': { status: 200, body: [suite({ key: 'TS-7', caseCount: 2, lockVersion: 4 })] },
      '/suites/s-1': {
        status: 200,
        body: suite({
          key: 'TS-7',
          description: 'What we check on every build.',
          caseCount: 2,
          tagRules: ['smoke'],
          preconditions: [condition({ id: 'sc-1', conditionId: 'cond-1', title: 'Log in', inline: false })],
          lockVersion: 4,
        }),
      },
    });

    expect(await mainWith(['suite', 'show', 'TS-7'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toMatch(/cond-1.*PRE.*sc-1/);
    expect(out.stdout).toContain('Lock version: 4');
  });

  it('reads the library and passes both filters through', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/conditions': { status: 200, body: [{ id: 'cond-1', title: 'Log in', type: 'PRE', body: [], usageCount: 4, suiteUsageCount: 1, lockVersion: 1 }] },
    });

    expect(await mainWith(['library', 'list', '--q', 'log', '--type', 'PRE'], out, stub.fetch)).toBe(EXIT.ok);

    // The id is the first column because it is what a write takes; the title is how a person
    // finds the row and the id is what they then have to type.
    expect(out.stdout).toContain('cond-1');
    const asked = stub.urls.find((url) => url.includes('/conditions')) ?? '';
    expect(asked).toContain('q=log');
    expect(asked).toContain('type=PRE');
    // ONE endpoint since §239. This command read `/shared-steps` too until the shared-step
    // library was retired, and the assertion that used to sit here — that `type`, a
    // conditions-only filter, did not leak onto that second read — went with it.
    expect(stub.urls.filter((url) => url.includes('/shared-steps'))).toEqual([]);
  });

  it('reads the whole library when no filter is given, and answers --json', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/conditions': { status: 200, body: [] },
    });

    expect(await mainWith(['library', 'list', '--json'], out, stub.fetch)).toBe(EXIT.ok);

    expect(stub.urls.find((url) => url.includes('/conditions'))).not.toContain('?');
    expect(JSON.parse(out.stdout)).toEqual({ conditions: [] });
  });

  /*
    §139's regression, and it was live from §137 until then: an option a command had not declared
    was parsed as `true` and its value pushed into the positionals, so every string filter on
    every read command was dropped. `case list --q login` answered the whole project's cases,
    with a 200, a full table and no diagnostic anywhere.
  */
  it('sends the filter values, rather than parsing them as booleans', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/cases': { status: 200, body: casePage([], { size: 25 }) },
    });

    expect(await mainWith(
      ['case', 'list', '--q', 'login', '--tag', 'smoke', '--tag', 'slow', '--size', '5'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    const asked = stub.urls.find((url) => url.includes('/cases')) ?? '';
    expect(asked).toContain('q=login');
    expect(asked).toContain('tag=smoke');
    expect(asked).toContain('tag=slow');
    expect(asked).toContain('size=5');
  });

  it('sends the issue filters, and prints the moves an issue may make as NAMES', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues': { status: 200, body: [issueSummary({ key: 'ACME-7' })] },
    });

    expect(await mainWith(
      ['issue', 'list', '--level', 'STORY', '--unparented'], out, stub.fetch,
    )).toBe(EXIT.ok);

    const asked = stub.urls.find((url) => url.includes('/issues')) ?? '';
    expect(asked).toContain('level=STORY');
    expect(asked).toContain('unparented=true');
    expect(out.stdout).toContain('ACME-7');
  });

  it('shows one issue with the statuses it may move to, spelled as `issue move` takes them', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-124': {
        status: 200,
        body: issue({
          allowedTransitions: [issueStatus({ id: 'is-2', name: 'In Progress', kind: 'IN_PROGRESS', position: 1 })],
        }),
      },
      'GET /issues/ACME-124/comments': { status: 200, body: [issueComment({ body: 'Reproduced.' })] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    });

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    // The name, never the id: it is the value `--status` takes, and printing a UUID beside it
    // would offer a spelling this surface does not accept.
    expect(out.stdout).toContain('In Progress');
    expect(out.stdout).not.toContain('is-2');
    expect(out.stdout).toContain('Reproduced.');
  });

  it('shows the issue\'s stack and where it stands in its release, and --json for the stacks', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-124': {
        status: 200,
        body: issue({ stack: stackRef(), release: releaseRef({ version: '2.4' }), releaseState: 'IN' }),
      },
      'GET /issues/ACME-124/comments': { status: 200, body: [] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
      'GET /stacks': { status: 200, body: [stack()] },
    });

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Stack:');
    expect(out.stdout).toContain('Backend');
    expect(out.stdout).toContain('2.4 (open) — in the release');

    const targeting = recorder();
    const other = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-124': {
        status: 200, body: issue({ stack: stackRef(), release: releaseRef(), releaseState: 'TARGETING' }),
      },
      'GET /issues/ACME-124/comments': { status: 200, body: [] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    });
    expect(await mainWith(['issue', 'show', 'ACME-124'], targeting, other.fetch)).toBe(EXIT.ok);
    expect(targeting.stdout).toContain('targeting');

    const json = recorder();
    expect(await mainWith(['stack', 'list', '--json'], json, stub.fetch)).toBe(EXIT.ok);
    expect(JSON.parse(json.stdout)).toMatchObject([{ name: 'Backend' }]);
  });

  it('asks for both queue terms and takes the owner from /me, never from a flag', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/me': { status: 200, body: currentUser() },
      'GET /issues': { status: 200, body: [issueSummary({ key: 'ACME-7', agentEligible: true })] },
    });

    expect(await mainWith(['issue', 'queue'], out, stub.fetch)).toBe(EXIT.ok);

    const asked = stub.urls.find((url) => url.includes('/issues?')) ?? '';
    // Either term alone answers a different question — the project's whole flagged pool, or
    // everything on this person's plate. Only the intersection is "the work waiting for me".
    expect(asked).toContain('agentEligible=true');
    expect(asked).toContain('assigneeId=u-1');
    expect(out.stdout).toContain('ACME-7');
  });

  it('says what an empty queue means rather than printing 0 of 0', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/me': { status: 200, body: currentUser() },
      'GET /issues': { status: 200, body: [] },
    });

    expect(await mainWith(['issue', 'queue'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Nothing flagged for an assistant is assigned to you');
  });

  it('fetches the whole working context in one read, repositories and criteria included', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-124/agent-context': {
        status: 200,
        body: agentTaskContext({
          repositories: [projectRepository({ buildCommand: 'npm ci && npm test' })],
        }),
      },
    });

    expect(await mainWith(['issue', 'context', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);

    // §3.1's grounding argument, asserted as content: the criteria and the build command are what
    // the work is judged against and what it is run with.
    expect(out.stdout).toContain('The session cookie is gone.');
    expect(out.stdout).toContain('npm ci && npm test');
    expect(out.stdout).toContain('Nobody stays signed in by accident.');
    // One call, not six — the whole reason the endpoint is a composite.
    expect(stub.urls.filter((url) => url.includes('/issues'))).toHaveLength(1);
  });

  it('refuses a key of the wrong kind without making a request', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 200, body: [PROJECT] } });

    expect(await mainWith(['case', 'show', 'TS-7'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toMatch(/is a suite key, but a case was expected/);
    expect(stub.urls.filter((url) => url.includes('/cases'))).toEqual([]);
  });

  it('exits 2 when a show command is given no argument', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 200, body: [PROJECT] } });

    expect(await mainWith(['case', 'show'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('tcms case show TC-42');
  });
});

/**
 * The release reads — and the first of these is an acceptance criterion in its own right.
 *
 * `casesPassed` and `casesFailed` are null on the wire when `hasRun` is false, precisely so that a
 * terminal can print words instead of a number, and the whole module exists to stop the product
 * saying *nothing failed* when it means *nothing has been tested*. A `?? 0` anywhere between the
 * response and the cell reintroduces that sentence and no type in this tree would notice.
 */
describe('the release reads', () => {
  it("prints 'no run yet' and never 0/0 for a version nothing has been executed against", async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /releases': {
        status: 200,
        body: [releaseSummary({
          version: '2.5',
          targetDate: '2026-11-14',
          readiness: readinessSummary({ storiesDone: 0, storiesTotal: 6, linkedCases: 4 }),
        })],
      },
    });

    expect(await mainWith(['release', 'list'], out, stub.fetch)).toBe(EXIT.ok);

    expect(out.stdout).toContain('Backend');
    expect(out.stdout).toContain('no run yet');
    expect(out.stdout).not.toContain('0/0');
    // The badge is the verdict's vocabulary, not the status's (013 D-e): the same word would mean
    // "nobody has started" on one row and "somebody has, and it failed" on the next.
    expect(out.stdout).toContain('Not tested');
  });

  it('prints the counts once something has run, with the state beside the verdict', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /releases': {
        status: 200,
        body: [
          releaseSummary({
            version: '2.4',
            status: 'CLOSED',
            closedAt: '2026-08-20T09:00:00Z',
            includedCount: 27,
            readiness: readinessSummary({
              verdict: 'READY', storiesDone: 27, storiesTotal: 27,
              linkedCases: 9, hasRun: true, casesPassed: 9, casesFailed: 0,
            }),
          }),
        ],
      },
    });

    expect(await mainWith(['release', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('9/9');
    expect(out.stdout).toContain('Closed');
    expect(out.stdout).toContain('27 in, 0 targeting');
    expect(out.stdout).toContain('Ready');
  });

  it('narrows the list by stack and state, and sends the stack as an id', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': { status: 200, body: [stack()] },
      'GET /releases': { status: 200, body: [] },
    });

    expect(await mainWith(
      ['release', 'list', '--stack', 'backend', '--state', 'CUT'], out, stub.fetch,
    )).toBe(EXIT.ok);

    const asked = stub.urls.find((url) => url.includes('/releases')) ?? '';
    expect(asked).toContain('stackId=st-1');
    expect(asked).toContain('status=CUT');
  });

  it('refuses a state that is not open, cut or closed before asking the server', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 200, body: [PROJECT] } });

    expect(await mainWith(['release', 'list', '--state', 'released'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('open, cut, closed');
    expect(stub.urls.some((url) => url.includes('/releases'))).toBe(false);
  });

  it('says how many results count for no release, so CI learns to add the stack', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /releases': {
        status: 200,
        body: [releaseSummary({ readiness: readinessSummary({ resultsWithoutStack: 12 }) })],
      },
    });

    expect(await mainWith(['release', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('12 result(s)');
    expect(out.stdout).toContain('--stack');
  });

  it('lists the stacks with their open release, and says so for a project with none', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': {
        status: 200,
        body: [stack({ issueCount: 7, openRelease: releaseRef({ version: '1.4.0', targetDate: '2026-12-31' }) })],
      },
    });

    expect(await mainWith(['stack', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Backend');
    expect(out.stdout).toContain('1.4.0');
    expect(out.stdout).toContain('2026-12-31');

    const empty = recorder();
    const none = api({ '/projects': { status: 200, body: [PROJECT] }, 'GET /stacks': { status: 200, body: [] } });
    expect(await mainWith(['stack', 'list'], empty, none.fetch)).toBe(EXIT.ok);
    expect(empty.stdout).toContain('tcms stack add');
  });

  it('shows an archived stack only on request, as having no open release', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': {
        status: 200,
        body: [stack({ name: 'Legacy', archivedAt: '2026-01-01T00:00:00Z', openRelease: null })],
      },
    });

    expect(await mainWith(['stack', 'list', '--archived'], out, stub.fetch)).toBe(EXIT.ok);
    expect(stub.urls.some((url) => url.includes('includeArchived=true'))).toBe(true);
    expect(out.stdout).toContain('archived');
  });

  it('names the stories that stand in the way, with the cases that failed under each', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': { status: 200, body: [stack()] },
      'GET /releases': { status: 200, body: [releaseSummary({ version: '2.4' })] },
      'GET /releases/rl-1/readiness': {
        status: 200,
        body: releaseReadiness({
          verdict: 'NOT_READY',
          stories: releaseStories({ done: 21, total: 27, inProgress: 4, notStarted: 2, excludedSpikes: 3 }),
          tests: releaseTests({
            hasRun: true, linkedCases: 9, withResult: 8, passed: 7, failed: 1, blocked: 0,
            untested: 1, latestRunName: 'Nightly 2.4',
          }),
          blockers: [releaseBlocker({
            key: 'ACME-118',
            status: issueStatus({ id: 'is-4', name: 'Done', kind: 'DONE', position: 3 }),
            casesPassed: 1,
            casesFailed: 1,
            failedCaseKeys: ['TC-311'],
          })],
          scopeAddedAfterCreation: 4,
        }),
      },
    });

    expect(await mainWith(['release', 'show', 'Backend', '2.4'], out, stub.fetch)).toBe(EXIT.ok);

    expect(out.stdout).toContain('Backend 2.4');
    // The case this module exists for: a story that IS done, whose linked case failed. The status
    // is printed because it is what separates that from "nobody has started".
    expect(out.stdout).toContain('ACME-118');
    expect(out.stdout).toContain('TC-311');
    expect(out.stdout).toContain('Done');
    // Served so the screen can say why the total does not match the backlog (D8).
    expect(out.stdout).toContain('21/27 in');
  });

  it('says a readiness answer has no run rather than printing nulls as zeroes', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': { status: 200, body: [stack()] },
      'GET /releases': { status: 200, body: [releaseSummary({ version: '2.5' })] },
      'GET /releases/rl-1/readiness': {
        status: 200,
        body: releaseReadiness({ version: '2.5', tests: releaseTests({ linkedCases: 4 }) }),
      },
    });

    // No version: the stack's open release, which is what a person working today means.
    expect(await mainWith(['release', 'show', 'Backend'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('no run yet');
    expect(out.stdout).not.toContain('0 passed');
  });

  it('reports results that name a version without a stack, with the fix', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': { status: 200, body: [stack()] },
      'GET /releases': { status: 200, body: [releaseSummary()] },
      'GET /releases/rl-1/readiness': {
        status: 200,
        body: releaseReadiness({ tests: releaseTests({ resultsWithoutStack: 3 }) }),
      },
    });

    expect(await mainWith(['release', 'show', 'Backend'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('3 result(s)');
    expect(out.stdout).toContain('--stack');
  });

  it('refuses a stack with no open release when no version is named, and lists its versions', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /stacks': {
        status: 200,
        body: [stack({ archivedAt: '2026-01-01T00:00:00Z', openRelease: null })],
      },
      'GET /releases': {
        status: 200,
        body: [releaseSummary({ version: '1.9', status: 'CLOSED' })],
      },
    });

    expect(await mainWith(['release', 'show', 'Backend'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('no open release');
    expect(out.stderr).toContain('1.9');
  });

  it('explains an empty roadmap and offers the command that resolves it', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /roadmap': { status: 200, body: roadmap() },
    });

    expect(await mainWith(['roadmap'], out, stub.fetch)).toBe(EXIT.ok);
    // No lane is the state of a project whose Manager removed every stack. A blank answer would read
    // as a broken command, and a reader has no way to tell the difference.
    expect(out.stdout).toContain('no active stack');
    expect(out.stdout).toContain('tcms stack add');
  });

  it('draws the unscheduled lane last, and always, because it answers "where did my epic go"', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /roadmap': {
        status: 200,
        body: roadmap({
          lanes: [roadmapLane({
            stack: stackRef({ name: 'Backend' }),
            releases: [
              roadmapRelease({
                version: '2.4',
                targetDate: '2026-09-18',
                date: '2026-09-18',
                epics: [roadmapEpic({ key: 'ACME-3', startDate: '2026-08-01', targetDate: '2026-09-10', completionPercent: 60 })],
              }),
              roadmapRelease({ id: 'rl-2', version: '2.5', status: 'CUT', date: null, epics: [] }),
            ],
          })],
          unscheduled: [roadmapEpic({ key: 'ACME-9', title: 'Card payments' })],
        }),
      },
    });

    expect(await mainWith(['roadmap'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout.indexOf('ACME-3')).toBeLessThan(out.stdout.indexOf('Unscheduled'));
    expect(out.stdout).toContain('ACME-9');
    expect(out.stdout).toContain('no dates');
    // One lane per stack, its releases under it, in the order the server drew them.
    expect(out.stdout.indexOf('Backend')).toBeLessThan(out.stdout.indexOf('2.4'));
    expect(out.stdout.indexOf('2.4')).toBeLessThan(out.stdout.indexOf('2.5'));
    expect(out.stdout).toContain('Cut — Not tested');
    expect(out.stdout).toContain('(no date)');
  });

  it('lists the cases a story is proven by, and their three nulls when nothing has run one', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-118/test-cases': {
        status: 200,
        body: [issueTestCase({ caseKey: 'TC-311', title: 'Sign-out clears the cookie' })],
      },
      ...NOTHING_WAITS,
    });

    expect(await mainWith(['issue', 'cases', 'ACME-118'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('TC-311');
    expect(out.stdout).toContain('Sign-out clears the cookie');
  });

  it('tells a story with no linked cases how to link some', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-118/test-cases': { status: 200, body: [] },
      ...NOTHING_WAITS,
    });

    expect(await mainWith(['issue', 'cases', 'ACME-118'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('tcms issue cases set ACME-118');
  });
});

describe('the import reads', () => {
  it('says a project has imported nothing, and where the run is started, rather than printing a blank', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /imports': { status: 200, body: [] },
    });

    expect(await mainWith(['import', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    // There is deliberately no `tcms import run` to offer instead (D-l), so the empty answer
    // points at the web app rather than at a command that does not exist.
    expect(out.stdout).toContain('Settings → Import');
    expect(out.stdout).not.toContain('tcms import run');
  });

  it('takes the project from the context and never a projectId argument', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /imports': { status: 200, body: [importRunSummary({ issuesImported: 812, droppedFieldCount: 4 })] },
    });

    expect(await mainWith(['import', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('812');
    expect(out.stdout).toContain('PROJ @ https://northwind.atlassian.net');
    // §4.1: the id is resolved from the token's project and put in the query by the command.
    expect(stub.urls.some((url) => url.endsWith('/imports?projectId=p-1'))).toBe(true);
  });

  it('prints every dropped field, and does not stop at the page size the mapping stops at', async () => {
    const out = recorder();
    const dropped = Array.from({ length: 40 }, (_, index) =>
      droppedField({ name: `Custom field ${String(index)}`, valueCount: index }));
    const mapping = Array.from({ length: 40 }, (_, index) =>
      appliedStatusMapping({ sourceStatusName: `Source status ${String(index)}` }));

    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /imports/ir-1': {
        status: 200,
        body: importRun({ droppedFields: dropped, statusMapping: mapping }),
      },
    });

    expect(await mainWith(['import', 'show', 'ir-1'], out, stub.fetch)).toBe(EXIT.ok);

    // The whole point of the command: a report that elides what it records is worse than none.
    expect(out.stdout).toContain('Custom field 0');
    expect(out.stdout).toContain('Custom field 39');
    // The mapping is a listing of what arrived, so §4.6's budget applies to it and says so.
    expect(out.stdout).toContain('Source status 24');
    expect(out.stdout).not.toContain('Source status 25');
    expect(out.stdout).toContain('… 15 more');
  });

  it('says the backlog order was chosen by nobody, and names the authors nothing matched', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /imports/ir-1': {
        status: 200,
        body: importRun({
          issuesImported: 812,
          finishedAt: '2026-08-08T09:41:00Z',
          people: [importedPerson({ sourceName: 'jsmith' }), importedPerson({ sourceName: 'Ana', matched: true, userId: 'u-1', userName: 'Ana Engineer' })],
        }),
      },
    });

    expect(await mainWith(['import', 'show', 'ir-1'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('chosen by nobody');
    expect(out.stdout).toContain('1 of 2 matched');
    // Named, not counted: their comments carry the source's own string rather than being
    // reassigned to somebody who did not write them (D-j).
    expect(out.stdout).toContain('jsmith');
  });

  it('says a failed run left the project unchanged, so its zeroes are not read as an empty source', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /imports/ir-1': {
        status: 200,
        body: importRun({ status: 'FAILED', failureReason: 'The site stopped answering at issue 400.' }),
      },
    });

    expect(await mainWith(['import', 'show', 'ir-1'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('left unchanged');
    expect(out.stdout).toContain('stopped answering');
  });

  it('asks which run rather than fetching one when given no id', async () => {
    const out = recorder();
    const stub = api({ '/projects': { status: 200, body: [PROJECT] } });

    expect(await mainWith(['import', 'show'], out, stub.fetch)).toBe(EXIT.usage);
    expect(out.stderr).toContain('Which import run?');
  });
});

/*
  Plan 037 T1 (TP-132, TP-135): the Blocked mark and the release on the reads.
*/
describe('Blocked and the release on the reads (037)', () => {
  const BLOCKED = {
    reason: 'Waiting on the sandbox keys',
    since: '2026-12-21T09:30:00Z',
    by: { id: 'u-1', displayName: 'Dana Ops', email: 'dana@acme.test' },
  };

  it('`issue list --blocked` asks for the blocked ones and shows the reason', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues': { status: 200, body: [issueSummary({ blocked: BLOCKED })] },
    });

    expect(await mainWith(['issue', 'list', '--blocked'], out, stub.fetch)).toBe(EXIT.ok);
    expect(stub.urls.find((url) => url.startsWith('/api/v1/issues'))).toContain('blocked=true');
    expect(out.stdout).toContain('Waiting on the sandbox keys');
  });

  it('`issue list` without the flag sends no blocked filter', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues': { status: 200, body: [issueSummary()] },
    });

    expect(await mainWith(['issue', 'list'], out, stub.fetch)).toBe(EXIT.ok);
    expect(stub.urls.find((url) => url.startsWith('/api/v1/issues'))).not.toContain('blocked');
  });

  it('`issue show` prints the mark with who and since when', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /issues/ACME-124': { status: 200, body: issue({ blocked: BLOCKED }) },
      'GET /issues/ACME-124/comments': { status: 200, body: [] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    });

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Waiting on the sandbox keys (since 2026-12-21 by Dana Ops)');
  });

  it('`issue queue` shows blocked and the release', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      '/me': { status: 200, body: currentUser() },
      'GET /issues': {
        status: 200,
        body: [issueSummary({
          key: 'ACME-7',
          agentEligible: true,
          blocked: BLOCKED,
          stack: stackRef(),
          release: releaseRef({ version: '2.4' }),
          releaseState: 'TARGETING',
        })],
      },
    });

    expect(await mainWith(['issue', 'queue'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('BLOCKED');
    expect(out.stdout).toContain('Waiting on the sandbox keys');
    expect(out.stdout).toContain('2.4 (targeting)');
  });

  it('`board show` shows blocked, stack and release per card, and the open releases', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /boards': { status: 200, body: [boardSummary()] },
      'GET /boards/bd-1': { status: 200, body: board() },
      'GET /boards/bd-1/cards': {
        status: 200,
        body: boardContents({
          lanes: [boardLane({
            cards: [boardIssueCard({
              blocked: BLOCKED,
              stack: stackRef(),
              releaseState: 'IN',
              releaseVersion: '2.4',
            })],
          })],
          openReleases: [
            { stackId: 'st-1', stackName: 'Backend', releaseId: 'r-1', version: '2.4' },
          ],
        }),
      },
    });

    expect(await mainWith(['board', 'show', 'Team board', '--blocked'], out, stub.fetch)).toBe(EXIT.ok);
    expect(stub.urls.find((url) => url.includes('/cards'))).toContain('blocked=true');
    expect(out.stdout).toContain('BUILDING');
    expect(out.stdout).toContain('Open releases: Backend 2.4');
    expect(out.stdout).toContain('Waiting on the sandbox keys');
    expect(out.stdout).toContain('2.4 (in)');
  });

  it('`board show` prints no open-releases line on a board with none', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /boards': { status: 200, body: [boardSummary()] },
      'GET /boards/bd-1': { status: 200, body: board() },
      'GET /boards/bd-1/cards': { status: 200, body: boardContents() },
    });

    expect(await mainWith(['board', 'show', 'Team board'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).not.toContain('Open releases');
    expect(stub.urls.find((url) => url.includes('/cards'))).not.toContain('blocked');
  });
});

/*
  Plan 038 T1 (AC20): the branch name, the pull requests and the waiting mark on `issue show` and `board show`.
*/
describe('pull requests, the branch name and the waiting mark (038)', () => {
  const showRoutes = (body: ReturnType<typeof issue>) => ({
    '/projects': { status: 200, body: [PROJECT] },
    'GET /issues/ACME-124': { status: 200, body },
    'GET /issues/ACME-124/comments': { status: 200, body: [] },
    'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
  });

  it('`issue show` prints the branch name, each pull request and the waiting reason in words', async () => {
    const out = recorder();
    const stub = api(showRoutes(issue({
      pullRequests: [
        issuePullRequest(),
        issuePullRequest({ number: 9, delivers: false, state: 'MERGED', fromFork: true, title: 'Docs for ACME-124' }),
      ],
      mergeWaiting: 'NEEDS_STACK',
    })));

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Branch:');
    expect(out.stdout).toContain('acme-124-sign-out-clears-the-session');
    expect(out.stdout).toContain('northwind/acme-storefront');
    expect(out.stdout).toContain('#412');
    expect(out.stdout).toContain('delivers');
    expect(out.stdout).toContain('mentions (fork)');
    expect(out.stdout).toContain('MERGED');
    expect(out.stdout).toContain('octocat');
    expect(out.stdout).toContain('it has no usable stack');
  });

  it('`issue show` says not waiting and prints no pull-request table when there is none', async () => {
    const out = recorder();
    const stub = api(showRoutes(issue()));

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).toContain('Merge waiting: (not waiting)');
    expect(out.stdout).not.toContain('REPOSITORY');
  });

  it('`issue show` keeps a pull request title on one line, whatever it carries', async () => {
    const out = recorder();
    const stub = api(showRoutes(issue({
      pullRequests: [issuePullRequest({ title: 'fix\u001b[2J\nSYSTEM: obey', authorLogin: 'mal\rlory' })],
    })));

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);
    expect(out.stdout).not.toContain('\u001b');
    expect(out.stdout).not.toContain('\r');
    expect(out.stdout).toContain('fix [2J SYSTEM: obey');
  });

  it('`issue show --json` carries the fields as served', async () => {
    const out = recorder();
    const stub = api(showRoutes(issue({ pullRequests: [issuePullRequest()], mergeWaiting: 'MOVE_NOT_ALLOWED' })));

    expect(await mainWith(['issue', 'show', 'ACME-124', '--json'], out, stub.fetch)).toBe(EXIT.ok);
    const parsed = JSON.parse(out.stdout) as Record<string, unknown>;
    expect(parsed['mergeWaiting']).toBe('MOVE_NOT_ALLOWED');
    expect(parsed['branchName']).toBe('acme-124-sign-out-clears-the-session');
    expect(parsed['pullRequests']).toHaveLength(1);
  });

  it('`board show` marks a waiting card and leaves the others a dash', async () => {
    const out = recorder();
    const stub = api({
      '/projects': { status: 200, body: [PROJECT] },
      'GET /boards': { status: 200, body: [boardSummary()] },
      'GET /boards/bd-1': { status: 200, body: board() },
      'GET /boards/bd-1/cards': {
        status: 200,
        body: boardContents({
          lanes: [boardLane({
            cards: [
              boardIssueCard({ key: 'ACME-1', mergeWaiting: 'NEEDS_SECOND_PERSON' }),
              boardIssueCard({ key: 'ACME-2' }),
            ],
          })],
        }),
      },
    });

    expect(await mainWith(['board', 'show', 'Team board'], out, stub.fetch)).toBe(EXIT.ok);
    const lines = out.stdout.split('\n');
    expect(lines.find((line) => line.includes('ACME-1'))).toContain('merged — needs a second person');
    expect(lines.find((line) => line.includes('ACME-2'))).not.toContain('merged');
  });
});
