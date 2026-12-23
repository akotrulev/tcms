/**
 * Acceptance tests for findings over MCP — AC15, and AC3's upload paths, of
 * `docs/specs/2026-12-20-findings-design.md` (`## API surface`, "Consumers"), rows TP-066 to TP-070
 * of `docs/test-plans/046-findings.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals. A tool names a release and a finding by its id, and the
 * report's members are the call's arguments, as the contract names them. An answer is matched by what
 * it holds, not by how it is wrapped.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  attachment,
  dimension,
  finding,
  findingNote,
  findingSummary,
  findingSummaryPage,
  release,
  releaseRef,
  releaseSummary,
  similarIssue,
  similarToFinding,
  stack,
  uploadLink,
  userRef,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { PROJECT, agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const RELEASE = 'c4000000-0000-4000-8000-000000000001';
const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const FINDING = 'f4600000-0000-4000-8000-000000000001';
const RUN = 'd4600000-0000-4000-8000-000000000001';
const LATER_RUN = 'd4600000-0000-4000-8000-000000000002';
const TEST = 'd4600000-0000-4000-8000-000000000011';
const DRAFT = 'd4600000-0000-4000-8000-000000000021';
const FILE = 'd4600000-0000-4000-8000-000000000022';
const LINK = 'https://tcms.acme.test/api/v1/upload-links/secret';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });
const CUT = { id: RELEASE, version: '2.4', status: 'CUT', cutAt: '2026-12-21T10:00:00Z', cutBy: MARA } as const;

const TITLE = 'Refund above the limit asks no second approver';

/** A whole report of a bug, as a call gives it. */
const REPORT = {
  title: TITLE,
  kind: 'BUG',
  severity: 'HIGH',
  steps: '1. Open Refunds.\n2. Refund 600.00 EUR on PAY-881.',
  expected: 'A second approver is asked.',
  decidedBy: 'ACME-103, criterion 2',
  actual: 'The refund is sent at once.',
  account: 'tester.anna, payment PAY-881',
  foundInKey: 'ACME-103',
  testId: TEST,
};

const SUMMARY = findingSummary({
  id: FINDING,
  releaseId: RELEASE,
  number: 1,
  title: TITLE,
  severity: 'HIGH',
  foundInKey: 'ACME-103',
  runId: RUN,
});

/** Finding 1 as `getFinding` serves it. */
const READ = finding({
  ...SUMMARY,
  missing: [],
  steps: REPORT.steps,
  expected: REPORT.expected,
  decidedBy: REPORT.decidedBy,
  actual: REPORT.actual,
  account: REPORT.account,
  testId: TEST,
  testKey: 'T4',
  attachments: [attachment({
    id: FILE,
    filename: 'api.log',
    contentType: 'text/plain',
    url: `/api/v1/releases/${RELEASE}/findings/${FINDING}/attachments/${FILE}/content`,
  })],
  notes: [findingNote({ body: 'The second shop does the same.' })],
  rowVersion: 37,
});

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null }],
  }),
];

/** Backend with `2.4` cut and `2.5` open. */
function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [releaseSummary({ id: 'rl-2', version: '2.5' }), releaseSummary(CUT)],
    },
    [`GET /releases/${RELEASE}`]: { status: 200, body: release(CUT) },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    ...extra,
  }));
}

/**
 * A client of the server. `localFiles` is the stdio transport, which reads paths on this machine;
 * `false` is `--http`, which cannot.
 */
async function connected(stub: Api, localFiles: boolean): Promise<Client> {
  const session = await sessionWith(stub, undefined, localFiles);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
  const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: {} });
  await Promise.all([buildServer(session).connect(serverSide), client.connect(clientSide)]);
  return client;
}

async function call(stub: Api, name: string, input: Record<string, unknown>, localFiles = true) {
  const client = await connected(stub, localFiles);
  const result = await withApi(stub, () => client.callTool({ name, arguments: input }));
  const content = result.content as { type: string; text?: string }[];
  return { failed: result.isError === true, text: content[0]?.text ?? '' };
}

/** A call that succeeds, and its answer as JSON. */
async function answered(stub: Api, name: string, input: Record<string, unknown>, localFiles = true): Promise<unknown> {
  const result = await call(stub, name, input, localFiles);
  expect(result.failed, result.text).toBe(false);
  return JSON.parse(result.text);
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function lines(stub: Api): string[] {
  return writes(stub).map((request) => `${request.method} ${request.path}`);
}

/** The query of the one request with `method` whose path ends with `suffix`. */
function queryOf(stub: Api, suffix: string, method = 'GET'): URLSearchParams {
  const found = stub.sent.filter((request) => request.method === method && request.path.endsWith(suffix));
  expect(found.map((request) => request.path), `one ${method} of ${suffix}`).toHaveLength(1);
  return new URLSearchParams(found[0]?.search);
}

/** The JSON body of the last write to a path ending `suffix`, and the method it was sent with. */
function sent(stub: Api, suffix: string): { method: string; body: unknown } {
  const request = stub.write(suffix);
  return { method: request.method, body: JSON.parse(request.body ?? 'null') as unknown };
}

/** Every value of a tool's answer, however deep. */
function valuesOf(value: unknown): unknown[] {
  const below = value !== null && typeof value === 'object' ? Object.values(value).flatMap(valuesOf) : [];
  return [value, ...below];
}

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-mcp-finding-')), name);
  writeFileSync(path, content);
  return path;
}

describe('AC15 TP-066: tcms_read_findings list, finding and similar', () => {
  it('lists a release\'s findings and an area\'s closed ones, reads one, and what looks like it', async () => {
    const list = routes({
      'GET /findings': { status: 200, body: findingSummaryPage({ items: [SUMMARY], total: 1 }) },
    });
    const listed = await answered(list, 'tcms_read_findings', { view: 'list', release: RELEASE });
    for (const held of [FINDING, TITLE, 'ACME-103', 'OPEN']) {
      expect(valuesOf(listed)).toContain(held);
    }
    expect(queryOf(list, `/projects/${PROJECT.id}/findings`).get('releaseId')).toBe(RELEASE);
    expect(writes(list)).toHaveLength(0);

    const past = routes({
      'GET /findings': {
        status: 200,
        body: findingSummaryPage({
          items: [findingSummary({ ...SUMMARY, status: 'CLOSED', closeReason: 'NOT_A_BUG' })],
          total: 1,
        }),
      },
    });
    const closed = await answered(past, 'tcms_read_findings', { view: 'list', areaId: PAYMENTS, status: 'CLOSED' });
    expect(valuesOf(closed)).toContain('NOT_A_BUG');
    const query = queryOf(past, `/projects/${PROJECT.id}/findings`);
    expect(query.get('areaId')).toBe(PAYMENTS);
    expect(query.get('status')).toBe('CLOSED');
    expect(query.get('releaseId')).toBeNull();

    const one = routes({
      [`GET /releases/${RELEASE}/findings/${FINDING}`]: { status: 200, body: READ },
    });
    const read = await answered(one, 'tcms_read_findings', { view: 'finding', release: RELEASE, findingId: FINDING });
    // 37 is what an update names.
    for (const held of [TITLE, REPORT.steps, REPORT.expected, 'api.log', 'The second shop does the same.', 37]) {
      expect(valuesOf(read)).toContain(held);
    }
    expect(writes(one)).toHaveLength(0);

    const alike = routes({
      [`GET /releases/${RELEASE}/findings/${FINDING}/similar`]: {
        status: 200,
        body: similarToFinding({
          issues: [similarIssue({ key: 'ACME-131', title: 'Refund limit is not checked', reason: 'SAME_SOURCE' })],
        }),
      },
    });
    const similar = await answered(alike, 'tcms_read_findings', { view: 'similar', release: RELEASE, findingId: FINDING });
    for (const held of ['ACME-131', 'Refund limit is not checked', 'SAME_SOURCE']) {
      expect(valuesOf(similar)).toContain(held);
    }
    expect(writes(alike)).toHaveLength(0);
  });
});

describe('AC15 TP-067: tcms_write_finding create, update and note', () => {
  it('records a report, replaces it whole and adds a note, each as the call gave it', async () => {
    const stub = routes({
      [`POST /releases/${RELEASE}/findings`]: { status: 201, body: finding({ ...READ, rowVersion: 1 }) },
      [`GET /releases/${RELEASE}/findings/${FINDING}`]: { status: 200, body: READ },
      [`PUT /releases/${RELEASE}/findings/${FINDING}`]: {
        status: 200,
        body: finding({ ...READ, actual: 'The refund is sent, and no approver is told.', rowVersion: 38 }),
      },
      [`POST /releases/${RELEASE}/findings/${FINDING}/notes`]: {
        status: 201,
        body: findingNote({ body: 'Seen again in the next run.', runId: LATER_RUN, runNumber: 2, byAssistant: true }),
      },
    });

    const recorded = await answered(stub, 'tcms_write_finding', {
      action: 'create', release: RELEASE, runId: RUN, ...REPORT,
    });
    // The next two calls name the finding by it.
    expect(valuesOf(recorded)).toContain(FINDING);

    const replacement = { ...REPORT, actual: 'The refund is sent, and no approver is told.', rowVersion: 37 };
    await answered(stub, 'tcms_write_finding', {
      action: 'update', release: RELEASE, findingId: FINDING, ...replacement,
    });
    await answered(stub, 'tcms_write_finding', {
      action: 'note', release: RELEASE, findingId: FINDING, body: 'Seen again in the next run.', runId: LATER_RUN,
    });

    expect(lines(stub)).toEqual([
      `POST /api/v1/releases/${RELEASE}/findings`,
      `PUT /api/v1/releases/${RELEASE}/findings/${FINDING}`,
      `POST /api/v1/releases/${RELEASE}/findings/${FINDING}/notes`,
    ]);
    expect(sent(stub, `/releases/${RELEASE}/findings`).body).toEqual({ ...REPORT, runId: RUN });
    expect(stub.write(`/releases/${RELEASE}/findings`).headers.get('idempotency-key')).toBeTruthy();
    expect(sent(stub, `/findings/${FINDING}`).body).toEqual(replacement);
    expect(sent(stub, '/notes').body).toEqual({ body: 'Seen again in the next run.', runId: LATER_RUN });
  });
});

describe('AC3 TP-068: tcms_write_finding upload-link over --http', () => {
  it('answers a project upload link and its curl line, reads no path, and sends the draft id', async () => {
    const stub = routes({
      'POST /upload-links': { status: 201, body: uploadLink({ url: LINK, expiresAt: '2026-12-22T15:45:00Z' }) },
      [`POST /releases/${RELEASE}/findings`]: { status: 201, body: finding({ ...READ, rowVersion: 1 }) },
    });

    const answer = await answered(stub, 'tcms_write_finding', { action: 'upload-link', filename: 'screen.png' }, false);

    expect(lines(stub)).toEqual([`POST /api/v1/projects/${PROJECT.id}/upload-links`]);
    expect(valuesOf(answer)).toContain(LINK);
    const curl = valuesOf(answer).find((value) => typeof value === 'string' && value.startsWith('curl '));
    expect(curl, JSON.stringify(answer)).toBeDefined();
    for (const part of ['-X PUT', '--data-binary @', 'X-Filename: screen.png', 'Content-Type: image/png', LINK]) {
      expect(curl).toContain(part);
    }

    const refused = await call(stub, 'tcms_write_finding', {
      action: 'create', release: RELEASE, runId: RUN, ...REPORT, paths: [file('screen.png', 'picture bytes')],
    }, false);
    expect(refused.failed, refused.text).toBe(true);
    expect(writes(stub)).toHaveLength(1);

    await answered(stub, 'tcms_write_finding', {
      action: 'create', release: RELEASE, runId: RUN, ...REPORT, draftIds: [DRAFT],
    }, false);
    expect(sent(stub, `/releases/${RELEASE}/findings`).body).toEqual({ ...REPORT, runId: RUN, draftIds: [DRAFT] });
  });
});

describe('AC3 TP-069: tcms_write_finding takes file paths over stdio', () => {
  it('uploads each path as a draft and sends the report with those drafts', async () => {
    const stub = routes({
      'POST /uploads': { status: 201, body: attachment({ id: DRAFT, filename: 'api.log', url: '' }) },
      [`POST /releases/${RELEASE}/findings`]: { status: 201, body: finding({ ...READ, rowVersion: 1 }) },
      [`GET /releases/${RELEASE}/findings/${FINDING}`]: { status: 200, body: READ },
      [`PUT /releases/${RELEASE}/findings/${FINDING}`]: { status: 200, body: finding({ ...READ, rowVersion: 38 }) },
    });

    await answered(stub, 'tcms_write_finding', {
      action: 'create', release: RELEASE, runId: RUN, ...REPORT, paths: [file('api.log', 'POST /refunds 200')],
    });

    // The draft exists before the report claims it.
    expect(lines(stub)).toEqual([
      `POST /api/v1/projects/${PROJECT.id}/uploads`,
      `POST /api/v1/releases/${RELEASE}/findings`,
    ]);
    const upload = stub.write('/uploads').body;
    expect(upload).toContain('filename="api.log"');
    expect(upload).toContain('POST /refunds 200');
    expect(sent(stub, `/releases/${RELEASE}/findings`).body).toEqual({ ...REPORT, runId: RUN, draftIds: [DRAFT] });

    await answered(stub, 'tcms_write_finding', {
      action: 'update', release: RELEASE, findingId: FINDING, ...REPORT, rowVersion: 37,
      paths: [file('api.log', 'POST /refunds 200, again')],
    });

    expect(sent(stub, `/findings/${FINDING}`).body).toEqual({ ...REPORT, rowVersion: 37, draftIds: [DRAFT] });
  });
});

describe('AC15 TP-070: no tool arm decides a finding', () => {
  it('offers to read, record, complete and note, and nothing that logs, closes, reopens or assigns', async () => {
    for (const localFiles of [true, false]) {
      const stub = routes();
      const client = await connected(stub, localFiles);
      const { tools } = await withApi(stub, () => client.listTools());

      const about = tools.filter((tool) => tool.name.includes('finding'));
      expect(about.map((tool) => tool.name).sort()).toEqual(['tcms_read_findings', 'tcms_write_finding']);
      const arms = (name: string, member: string): string[] => {
        const schema = about.find((tool) => tool.name === name)?.inputSchema.properties?.[member];
        return [...((schema as { enum?: string[] } | undefined)?.enum ?? [])].sort();
      };
      expect(arms('tcms_read_findings', 'view')).toEqual(['finding', 'list', 'similar']);
      expect(arms('tcms_write_finding', 'action')).toEqual(['create', 'note', 'update', 'upload-link']);
    }

    const stub = routes();
    for (const action of ['log', 'close', 'reopen', 'assign']) {
      const result = await call(stub, 'tcms_write_finding', {
        action, release: RELEASE, findingId: FINDING, rowVersion: 37,
      });
      expect(result.failed, action).toBe(true);
    }
    expect(writes(stub)).toHaveLength(0);
  });
});
