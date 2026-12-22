/**
 * Acceptance tests for testing a cut release over MCP — AC21 and the surface spec
 * (`docs/specs/2026-12-20-test-and-close-a-release-design.md`, `## API surface`, "Consumers";
 * `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`), rows TP-066 to TP-070 of
 * `docs/test-plans/043-test-and-close-a-release.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals. A state or a result is matched as the contract's code or as
 * the spec's words, and a key list by what it holds, so no result field name is fixed here.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  agentTaskContext,
  attachment,
  dimension,
  issue,
  issueStatus,
  release,
  releaseArea,
  releaseContents,
  releaseIssue,
  releaseReadiness,
  releaseRef,
  releaseSummary,
  releaseTesting,
  stack,
  testVerdict,
  testVerdictSummary,
  userRef,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import {
  AGENT_KEYS,
  agentRoutes,
  api,
  permissions,
  sessionWith,
  withApi,
  type Answer,
  type Api,
} from './test/harness.js';

const CHECKOUT = 'a4000000-0000-4000-8000-000000000001';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const MILO = userRef({ id: 'b1000000-0000-4000-8000-000000000002', displayName: 'Milo Tester', email: 'milo@acme.test' });

const CUT_AT = '2026-12-21T10:00:00Z';

const DONE = issueStatus({ id: 'is-3', name: 'Done', kind: 'DONE', position: 2, role: 'DONE' });
const WORKING = issueStatus({ id: 'is-2', name: 'Working', kind: 'IN_PROGRESS', position: 1, role: 'WORKING' });

/** Served in an order that is neither number order nor alphabetical. */
const CUT_CONTENTS = releaseContents({
  status: 'CUT',
  cutAt: CUT_AT,
  cutBy: MARA,
  areas: [{ id: CHECKOUT, name: 'Checkout' }],
  releaseAreas: [releaseArea({ areaId: CHECKOUT, part: 1, name: 'Card flows', owner: MILO })],
  testing: releaseTesting({ toTest: 1, passed: 3, failed: 1, retest: 1, notTested: 1 }),
  issues: [
    releaseIssue({
      key: 'ACME-10', title: 'Saved cards', status: DONE, testState: 'PASSED', verdict: testVerdictSummary({ id: 'ck-1' }),
    }),
    releaseIssue({
      key: 'ACME-11',
      title: 'Partial refunds',
      status: WORKING,
      testState: 'FAILED',
      verdict: testVerdictSummary({ id: 'ck-2', result: 'FAIL', note: 'The total is wrong.' }),
    }),
    releaseIssue({
      key: 'ACME-9', title: 'Gift wrap', status: DONE, testState: 'PASSED', verdict: testVerdictSummary({ id: 'ck-3' }),
    }),
    releaseIssue({
      key: 'ACME-4',
      title: 'Quieter emails',
      status: DONE,
      testState: 'RETEST',
      verdict: testVerdictSummary({ id: 'ck-4', result: 'FAIL', note: 'Two emails arrived.' }),
    }),
    releaseIssue({
      key: 'ACME-5',
      title: 'Faster basket',
      status: DONE,
      testState: 'NOT_TESTED',
      verdict: testVerdictSummary({ id: 'ck-5', result: 'NOT_TESTED', checked: null, note: 'No sandbox card.' }),
    }),
    releaseIssue({
      key: 'ACME-2', title: 'Order history', status: DONE, testState: 'PASSED', verdict: testVerdictSummary({ id: 'ck-6' }),
    }),
    releaseIssue({ key: 'ACME-6', title: 'Dark mode', status: DONE }),
  ],
});

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: CHECKOUT, parentId: null, name: 'Checkout', path: 'Checkout', color: null }],
  }),
];

/** Backend with `2.4` cut and `2.5` open. */
function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-2', version: '2.5' }),
        releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      ],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA }) },
    'GET /releases/rl-1/readiness': { status: 200, body: releaseReadiness({ status: 'CUT' }) },
    'GET /releases/rl-1/contents': { status: 200, body: CUT_CONTENTS },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    'GET /members': { status: 200, body: [MARA, MILO] },
    ...extra,
  }));
}

async function connect(stub: Api): Promise<Client> {
  const session = await sessionWith(stub);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  return client;
}

async function call(stub: Api, name: string, input: Record<string, unknown>) {
  const client = await connect(stub);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  const content = result.content as { type: string; text?: string }[];
  return { failed: result.isError === true, text: content[0]?.text ?? '' };
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function bodyOf(stub: Api, suffix: string): unknown {
  return JSON.parse(stub.write(suffix).body ?? 'null');
}

/** Every value of a tool's answer with the property names that lead to it. */
function valuesOf(value: unknown, path = ''): { path: string; value: unknown }[] {
  const below = value !== null && typeof value === 'object'
    ? Object.entries(value).flatMap(([name, inner]) => valuesOf(inner, `${path}.${name}`))
    : [];
  return [{ path, value }, ...below];
}

/** The answer's entry for the issue `key`, as text. */
function entryOf(answer: unknown, key: string): string {
  const found = valuesOf(answer).find(
    ({ value }) => value !== null && typeof value === 'object' && (value as { key?: unknown }).key === key,
  );
  expect(found, `no entry for ${key}`).toBeDefined();
  return JSON.stringify(found?.value);
}

/** The property names under which the answer lists exactly `keys`, as an array or comma-separated. */
function listsOf(answer: unknown, keys: readonly string[]): string[] {
  return valuesOf(answer)
    .filter(({ value }) => {
      const listed = typeof value === 'string' ? value.split(/, */) : value;
      return Array.isArray(listed) && JSON.stringify(listed) === JSON.stringify(keys);
    })
    .map(({ path }) => path);
}

describe('AC21 TP-066: tcms_read_release shows states, verdicts and keys', () => {
  it('gives each issue its state and result, and the passed and failed keys in number order', async () => {
    const stub = routes();

    const result = await call(stub, 'tcms_read_release', { stack: 'Backend', version: '2.4', contents: true });

    expect(result.failed, result.text).toBe(false);
    const answer: unknown = JSON.parse(result.text);

    expect(entryOf(answer, 'ACME-10')).toMatch(/\bpass(ed)?\b/i);
    expect(entryOf(answer, 'ACME-11')).toMatch(/\bfail(ed)?\b/i);
    // Its state and its verdict differ, so both are there.
    expect(entryOf(answer, 'ACME-4')).toMatch(/re-?test/i);
    expect(entryOf(answer, 'ACME-4')).toMatch(/\bfail(ed)?\b/i);
    expect(entryOf(answer, 'ACME-5')).toMatch(/not[ _]tested/i);
    expect(entryOf(answer, 'ACME-6')).toMatch(/to[ _]test/i);
    expect(entryOf(answer, 'ACME-6')).not.toMatch(/\b(pass|fail)(ed)?\b/i);

    expect(listsOf(answer, ['ACME-2', 'ACME-9', 'ACME-10']), result.text)
      .toEqual(expect.arrayContaining([expect.stringMatching(/pass/i)]));
    // Ready to re-test is listed with the failed.
    expect(listsOf(answer, ['ACME-4', 'ACME-11']), result.text)
      .toEqual(expect.arrayContaining([expect.stringMatching(/fail/i)]));
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC21 TP-067: tcms_write_release set-area takes started', () => {
  it('sends started with the area\'s owner and name as they are', async () => {
    const stub = routes({
      'PUT /releases/rl-1/areas': {
        status: 200,
        body: releaseArea({
          areaId: CHECKOUT, part: 1, name: 'Card flows', owner: MILO, startedAt: CUT_AT, testState: 'IN_TEST',
        }),
      },
    });

    const result = await call(stub, 'tcms_write_release', {
      action: 'set-area',
      stack: 'Backend',
      release: '2.4',
      area: 'Checkout',
      part: 1,
      started: true,
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/releases/rl-1/areas')).toEqual({
      areaId: CHECKOUT,
      part: 1,
      ownerId: 'b1000000-0000-4000-8000-000000000002',
      name: 'Card flows',
      started: true,
    });
    expect(stub.write('/releases/rl-1/areas').method).toBe('PUT');
    expect(writes(stub)).toHaveLength(1);
  });
});

describe('AC21 TP-068: tcms_write_issue takes mustTest', () => {
  it('sends mustTest true, and false to remove the mark', async () => {
    for (const mustTest of [true, false]) {
      const stub = routes({
        'PATCH /issues/ACME-124': { status: 200, body: issue({ mustTest }) },
      });

      const result = await call(stub, 'tcms_write_issue', { action: 'update', issue: 'ACME-124', mustTest });

      expect(result.failed, result.text).toBe(false);
      expect(bodyOf(stub, '/issues/ACME-124')).toEqual({ mustTest });
      expect(stub.write('/issues/ACME-124').method).toBe('PATCH');
      expect(writes(stub)).toHaveLength(1);
    }
  });
});

describe('AC21 TP-069: the agent context shows a failed verdict', () => {
  it('carries the result, the release, the note and the files that can be read', async () => {
    const stub = routes({
      'GET /issues/ACME-124/agent-context': {
        status: 200,
        body: agentTaskContext({
          issue: issue({ agentEligible: true, mustTest: true }),
          failedVerdict: testVerdict({
            id: 'ck-2',
            result: 'FAIL',
            note: 'Signed out after a reload.',
            attachments: [attachment()],
          }),
        }),
      },
    });

    const result = await call(stub, 'tcms_read_issue', { issue: 'ACME-124', context: true });

    expect(result.failed, result.text).toBe(false);
    expect(JSON.parse(result.text)).toMatchObject({
      failedVerdict: {
        result: 'FAIL',
        version: '2.4',
        note: 'Signed out after a reload.',
        // The id is what tcms_issue_file_read takes.
        attachments: [{ id: attachment().id, filename: attachment().filename }],
      },
    });
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC21 TP-070: MCP records no verdict, marks no production, records no smoke test and closes nothing', () => {
  it('offers no such tool or action, and refuses one that is asked for', async () => {
    const stub = routes({
      '/me/permissions': { status: 200, body: permissions([...AGENT_KEYS, 'release:cut']) },
    });
    const { tools } = await (await connect(stub)).listTools();
    const actionsOf = (tool: (typeof tools)[number]): string[] =>
      (tool.inputSchema.properties?.['action'] as { enum?: string[] } | undefined)?.enum ?? [];

    const releaseWrites = tools.find((tool) => tool.name === 'tcms_write_release');
    // The release writes are these three and no more (`tcms_review_verdict` is about AI proposals).
    expect(releaseWrites && [...actionsOf(releaseWrites)].sort()).toEqual(['move-part', 'set-area', 'update']);
    expect(Object.keys(releaseWrites?.inputSchema.properties ?? {}))
      .not.toEqual(expect.arrayContaining([expect.stringMatching(/verdict|result|production|smoke|close/i)]));
    expect(tools.map((tool) => tool.name).filter((name) => /smoke|production|close/i.test(name))).toEqual([]);
    expect(tools.flatMap(actionsOf).filter((action) => /smoke|production/i.test(action))).toEqual([]);

    for (const action of ['record-verdict', 'mark-in-production', 'record-smoke-test', 'close']) {
      const result = await call(stub, 'tcms_write_release', { action, stack: 'Backend', release: '2.4' });

      expect(result.failed, `${action}: ${result.text}`).toBe(true);
    }
    expect(writes(stub)).toHaveLength(0);
  });
});
