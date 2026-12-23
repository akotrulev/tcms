/**
 * Acceptance tests for case suggestions and linked cases over MCP — AC18 and the tool half of AC3 of
 * `docs/specs/2026-12-20-test-cases-by-area-design.md` (and `## API surface`, "Consumers"), the
 * surface spec `docs/specs/2026-08-08-mcp-tool-and-command-surface.md`, rows TP-040 to TP-044 of
 * `docs/test-plans/047-test-cases-by-area.md`.
 *
 * Driven through the server over the SDK's in-memory transport and the contract-checked `fetch`
 * double. Expected bodies are literals. A tool names an issue by `issue` and a release by `stack`
 * and `release`, as the other tools do. An answer is matched by what it holds, not by how it is
 * wrapped.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  caseSuggestion,
  caseSuggestionMaterial,
  caseSuggestionsOutcome,
  issue,
  issueTestCase,
  page,
  proposal,
  release,
  releaseCase,
  releaseIssueCases,
  releaseRef,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { buildServer } from './server.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });

const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';

const CUT_AT = '2026-12-21T10:00:00Z';
const RUN_AT = '2026-12-22T09:00:00Z';

const FULL = 'c1000000-0000-4000-8000-000000000042';
const PARTIAL = 'c1000000-0000-4000-8000-000000000043';
const RECEIPT = 'c1000000-0000-4000-8000-000000000050';

/** Backend with `2.4` cut and `2.5` open. */
function routes(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({
    'GET /issues/ACME-124': { status: 200, body: issue() },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-2', version: '2.5' }),
        releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      ],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA }) },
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

/** A call that succeeded, parsed. */
async function answerOf(stub: Api, name: string, input: Record<string, unknown>): Promise<unknown> {
  const result = await call(stub, name, input);
  expect(result.failed, result.text).toBe(false);
  return JSON.parse(result.text);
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

/** The one object of the answer that holds `held` as a value of its own, and where it sits. */
function entryOf(answer: unknown, held: string): { path: string; value: unknown; text: string } {
  const found = valuesOf(answer).find(
    ({ value }) => value !== null && typeof value === 'object' && !Array.isArray(value)
      && Object.values(value).includes(held),
  );
  expect(found, `no entry for ${held} in ${JSON.stringify(answer)}`).toBeDefined();
  return { path: found?.path ?? '', value: found?.value, text: JSON.stringify(found?.value) };
}

describe('AC18 TP-040: tcms_read_case_suggestions view waiting', () => {
  it('returns the issue\'s linked cases and those waiting for review, told apart', async () => {
    const stub = routes({
      'GET /issues/ACME-124/test-cases': {
        status: 200,
        body: [issueTestCase({ caseId: FULL, caseKey: 'TC-42', title: 'Refund in full' })],
      },
      'GET /issues/ACME-124/case-suggestions': {
        status: 200,
        body: [caseSuggestion({
          id: 'd1000000-0000-4000-8000-000000000001',
          caseId: RECEIPT,
          caseKey: 'TC-50',
          caseTitle: 'Receipt names the refund',
          reason: 'Checks the receipt the issue changes.',
        })],
      },
      'GET /ai-proposals': { status: 200, body: page([]) },
    });

    const answer = await answerOf(stub, 'tcms_read_case_suggestions', { issue: 'ACME-124', view: 'waiting' });

    const linked = entryOf(answer, 'TC-42');
    expect(linked.text).toContain('Refund in full');
    expect(linked.path).toMatch(/linked/i);

    const waiting = entryOf(answer, 'TC-50');
    expect(waiting.text).toContain('Receipt names the refund');
    expect(waiting.text).toContain('Checks the receipt the issue changes.');
    expect(waiting.path).toMatch(/waiting|suggest|review/i);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC3 AC18 TP-041: tcms_read_case_suggestions view material', () => {
  it('returns what suggestions are made from, the candidate cases included', async () => {
    const stub = routes({
      'GET /issues/ACME-124/case-suggestions/material': {
        status: 200,
        body: caseSuggestionMaterial({
          key: 'ACME-124',
          title: 'Staff refunds',
          description: 'Support refunds a card payment in part.',
          acceptanceCriteria: ['A partial refund names its amount.'],
          comments: [{ author: MARA, at: CUT_AT, body: 'Only card payments for now.' }],
          areaId: PAYMENTS,
          areaName: 'Payments',
          candidates: [{
            key: 'TC-42',
            title: 'Refund in full',
            objective: 'The whole amount goes back.',
            priority: 'HIGH',
            lifecycleStatus: 'APPROVED',
            tags: ['refunds'],
          }],
          candidatesTruncated: false,
          linked: ['TC-43'],
          decided: ['TC-44'],
          proposedTitles: ['Refund list is read only for support'],
        }),
      },
    });

    const answer = await answerOf(stub, 'tcms_read_case_suggestions', { issue: 'ACME-124', view: 'material' });

    const candidate = entryOf(answer, 'TC-42');
    expect(candidate.text).toContain('Refund in full');
    expect(candidate.text).toContain('The whole amount goes back.');
    const written = JSON.stringify(answer);
    for (const held of [
      'Support refunds a card payment in part.',
      'A partial refund names its amount.',
      'Only card payments for now.',
      'Payments',
      'TC-43',
      'TC-44',
      'Refund list is read only for support',
    ]) {
      expect(written).toContain(held);
    }
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC18 TP-042: tcms_read_case_suggestions view release', () => {
  it('returns each linked case\'s result for the release the stack and version name', async () => {
    const stub = routes({
      'GET /releases/rl-1/issues/ACME-124/cases': {
        status: 200,
        body: releaseIssueCases({
          suggestedResult: 'FAIL',
          openRun: { runId: 'run-13', runKey: 'TR-13' },
          cases: [
            releaseCase({
              caseId: FULL, caseKey: 'TC-42', title: 'Refund in full',
              outcome: 'FAILED', statusKind: 'FAILED', runId: 'run-12', runKey: 'TR-12', executedBy: MARA, executedAt: RUN_AT,
            }),
            releaseCase({ caseId: PARTIAL, caseKey: 'TC-43', title: 'Partial refund amount' }),
          ],
        }),
      },
    });

    const answer = await answerOf(stub, 'tcms_read_case_suggestions', {
      issue: 'ACME-124', view: 'release', stack: 'Backend', release: '2.4',
    });

    const failed = entryOf(answer, 'TC-42');
    expect(failed.text).toMatch(/fail(ed)?\b/i);
    expect(failed.text).toContain('TR-12');
    expect(entryOf(answer, 'TC-43').text).toMatch(/not[ _]run/i);

    expect(valuesOf(answer).map(({ value }) => value)).toContainEqual(
      expect.objectContaining({ suggestedResult: 'FAIL' }),
    );
    expect(JSON.stringify(answer)).toContain('TR-13');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC3 TP-043: tcms_write_case_suggestions suggest', () => {
  it('sends each case with its reason and reports what happened to each', async () => {
    const stub = routes({
      'POST /issues/ACME-124/case-suggestions': {
        status: 200,
        body: caseSuggestionsOutcome({
          items: [
            { caseKey: 'TC-42', added: true, skipped: null },
            { caseKey: 'TC-46', added: false, skipped: 'DEPRECATED' },
          ],
        }),
      },
    });

    const answer = await answerOf(stub, 'tcms_write_case_suggestions', {
      action: 'suggest',
      issue: 'ACME-124',
      suggestions: [
        { caseKey: 'TC-42', reason: 'Checks the full refund.' },
        { caseKey: 'TC-46', reason: 'Checks the old refund form.' },
      ],
    });

    expect(bodyOf(stub, '/issues/ACME-124/case-suggestions')).toEqual({
      suggestions: [
        { caseKey: 'TC-42', reason: 'Checks the full refund.' },
        { caseKey: 'TC-46', reason: 'Checks the old refund form.' },
      ],
    });
    expect(writes(stub)).toHaveLength(1);
    expect(entryOf(answer, 'TC-42').value).toMatchObject({ added: true });
    expect(entryOf(answer, 'TC-46').value).toMatchObject({ added: false, skipped: 'DEPRECATED' });
  });
});

describe('AC3 TP-044: tcms_write_case_suggestions propose', () => {
  it('files an ai-proposal with the case, the reason and the issue', async () => {
    const testCase = {
      title: 'Refund list is read only for support',
      stepFormat: 'STRUCTURED',
      priority: 'MEDIUM',
      automationStatus: 'MANUAL',
      steps: [{ action: 'Open the refund list as support.', expectedResult: 'No row can be edited.' }],
    };
    const stub = routes({
      'POST /ai-proposals': {
        status: 201,
        body: proposal({
          id: 'e1000000-0000-4000-8000-000000000001',
          title: 'Refund list is read only for support',
          issueKey: 'ACME-124',
          reason: 'No case covers what support may change.',
        }),
      },
    });

    const result = await call(stub, 'tcms_write_case_suggestions', {
      action: 'propose',
      issue: 'ACME-124',
      reason: 'No case covers what support may change.',
      testCase,
    });

    expect(result.failed, result.text).toBe(false);
    expect(bodyOf(stub, '/ai-proposals')).toEqual({
      testCase,
      issueKey: 'ACME-124',
      reason: 'No case covers what support may change.',
    });
    expect(stub.write('/ai-proposals').method).toBe('POST');
    expect(writes(stub)).toHaveLength(1);
    expect(result.text).toContain('e1000000-0000-4000-8000-000000000001');
  });
});
