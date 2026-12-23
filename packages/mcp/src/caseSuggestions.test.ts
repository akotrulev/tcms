/**
 * The branches of `tcms_read_case_suggestions` and `tcms_write_case_suggestions` — plan 047 T1, row
 * TP-069 of `docs/test-plans/047-test-cases-by-area.md`. The three views and both writes in the
 * ordinary case are `caseSuggestions.acceptance.test.ts`'s.
 */
import { describe, expect, it } from 'vitest';

import {
  page,
  proposalSummary,
  releaseCase,
  releaseIssueCases,
  releaseSummary,
  stack,
} from '../../client/src/test/fixtures.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';
import { annotationsFor, isListed, type ToolDefinition } from './tool.js';
import { findTool } from './tools.js';

const PROPOSAL = 'e1000000-0000-4000-8000-000000000001';
const SUGGESTIONS = '/issues/ACME-124/case-suggestions';

const TEST_CASE = {
  title: 'Refund list is read only for support',
  stepFormat: 'STRUCTURED',
  priority: 'MEDIUM',
  automationStatus: 'MANUAL',
  steps: [{ action: 'Open the refund list as support.', expectedResult: 'No row can be edited.' }],
};

function stubbed(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes(extra));
}

const tool = (name: string): ToolDefinition => {
  const found = findTool(name);
  if (!found) throw new Error(`No tool ${name}.`);
  return found;
};

async function run(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  return withApi(stub, () => tool(name).run({ ...session, callId: 'mcp-7' }, input));
}

/** What the call sent past the session's own three probes. */
const calls = (stub: Api) => stub.sent.filter((request) => !/\/(me|me\/permissions|projects)$/.test(request.path));

const read = (stub: Api, input: Record<string, unknown>) =>
  run(stub, 'tcms_read_case_suggestions', { issue: 'ACME-124', ...input });
const write = (stub: Api, input: Record<string, unknown>) =>
  run(stub, 'tcms_write_case_suggestions', { issue: 'ACME-124', ...input });

describe('tcms_read_case_suggestions: its branches', () => {
  it('lists the new cases proposed for the issue, asking for that issue\'s alone', async () => {
    const stub = stubbed({
      'GET /issues/ACME-124/test-cases': { status: 200, body: [] },
      [`GET ${SUGGESTIONS}`]: { status: 200, body: [] },
      'GET /ai-proposals': {
        status: 200,
        body: page([proposalSummary({ id: PROPOSAL, title: 'Support cannot edit', reason: 'Nothing covers it.' })]),
      },
    });

    const answer = await read(stub, { view: 'waiting' });

    expect(answer).toMatchObject({
      issue: 'ACME-124',
      linked: [],
      waiting: [],
      proposed: [{ proposalId: PROPOSAL, title: 'Support cannot edit', reason: 'Nothing covers it.' }],
    });
    const sent = stub.sent.find((request) => request.path.endsWith('/ai-proposals'));
    expect(new URLSearchParams(sent?.search).get('issueKey')).toBe('ACME-124');
  });

  it('answers nulls for a release with no result, no open run and no suggested verdict', async () => {
    const stub = stubbed({
      'GET /stacks': { status: 200, body: [stack()] },
      'GET /releases': { status: 200, body: [releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT' })] },
      'GET /releases/rl-1/issues/ACME-124/cases': {
        status: 200,
        body: releaseIssueCases({ cases: [releaseCase()] }),
      },
    });

    const answer = await read(stub, { view: 'release', stack: 'backend', release: '2.4' });

    expect(answer).toMatchObject({
      stack: 'Backend',
      release: '2.4',
      suggestedResult: null,
      openRun: null,
      cases: [{ outcome: 'NOT_RUN', statusKind: null, run: null, executedBy: null }],
    });
  });

  it.each([
    [{ view: 'sheet' }, "'view' must be one of: waiting, material, release."],
    [{}, "'view' is required."],
    [{ view: 'release', release: '2.4' }, "'stack' is required."],
    [{ view: 'release', stack: 'Backend' }, "'release' is required."],
    [{ view: 'waiting', stack: 'Backend' }, 'go with `view: release` only'],
    [{ view: 'material', release: '2.4' }, 'go with `view: release` only'],
    [{ issue: '..', view: 'waiting' }, "'issue' takes an issue key"],
  ])('refuses %j without asking the server', async (input, message) => {
    const stub = stubbed();

    await expect(read(stub, input)).rejects.toThrow(message);
    expect(calls(stub)).toHaveLength(0);
  });

  it('is a read, listed to the agent and not to a credential without project:contribute', () => {
    const found = tool('tcms_read_case_suggestions');

    expect(annotationsFor(found)).toMatchObject({ readOnlyHint: true });
    expect(isListed(found, new Set(['project:contribute']))).toBe(true);
    expect(isListed(found, new Set(['project:read', 'issue:write', 'case:create']))).toBe(false);
  });
});

describe('tcms_write_case_suggestions: its branches', () => {
  const one = { caseKey: 'TC-42', reason: 'Checks the refund.' };

  it.each([
    [undefined, "'suggestions' is 1 to 20"],
    [[], "'suggestions' is 1 to 20"],
    [Array.from({ length: 21 }, () => one), "'suggestions' is 1 to 20"],
    [[null], "'suggestions[0].caseKey' is required"],
    [[one, { caseKey: '  ', reason: 'x' }], "'suggestions[1].caseKey' is required"],
    [[{ caseKey: 'TC-42' }], "'suggestions[0].reason' is 1 to 500"],
    [[{ caseKey: 'TC-42', reason: '   ' }], "'suggestions[0].reason' is 1 to 500"],
    [[{ caseKey: 'TC-42', reason: 'x'.repeat(501) }], "'suggestions[0].reason' is 1 to 500"],
  ])('refuses the suggestions %j', async (suggestions, message) => {
    const stub = stubbed();

    await expect(write(stub, { action: 'suggest', suggestions })).rejects.toThrow(message);
    expect(calls(stub)).toHaveLength(0);
  });

  it('sends a case\'s key and reason and nothing else of the entry', async () => {
    const stub = stubbed({
      [`POST ${SUGGESTIONS}`]: { status: 200, body: { items: [{ caseKey: 'TC-42', added: true, skipped: null }] } },
    });

    await write(stub, { action: 'suggest', suggestions: [{ ...one, accept: true }] });

    expect(JSON.parse(stub.write(SUGGESTIONS).body ?? '')).toEqual({ suggestions: [one] });
  });

  it.each([
    [{ action: 'suggest', suggestions: [one], testCase: TEST_CASE }, "does not take 'testCase'"],
    [{ action: 'suggest', suggestions: [one], reason: 'x' }, "does not take 'reason'"],
    [{ action: 'propose', testCase: TEST_CASE, reason: 'x', suggestions: [one] }, "does not take 'suggestions'"],
    [{ action: 'propose', reason: 'x' }, "'testCase' is required"],
    [{ action: 'propose', reason: 'x', testCase: 'a title' }, "'testCase' is required"],
    [{ action: 'propose', reason: 'x', testCase: [TEST_CASE] }, "'testCase' is required"],
    [{ action: 'propose', reason: 'x', testCase: { title: 'Only a title' } }, 'testCase'],
    [{ action: 'propose', testCase: TEST_CASE }, "'reason' is 1 to 500"],
    [{ action: 'accept' }, "Unknown action 'accept'."],
    [{ action: 'suggest', issue: 'ACME-124/..', suggestions: [one] }, "'issue' takes an issue key"],
  ])('refuses %j without filing anything', async (input, message) => {
    const stub = stubbed();

    await expect(write(stub, input)).rejects.toThrow(message);
    expect(calls(stub)).toHaveLength(0);
  });

  it('files a proposal with a key the server can replay', async () => {
    const stub = stubbed({
      'POST /ai-proposals': {
        status: 409,
        body: {
          type: 'https://tcms.dev/problems/already-proposed',
          title: 'Already proposed',
          status: 409,
          detail: 'A proposal of that title is already waiting or rejected for the issue.',
        },
      },
    });

    await expect(write(stub, { action: 'propose', testCase: TEST_CASE, reason: 'Nothing covers it.' }))
      .rejects.toMatchObject({ status: 409 });
    expect(stub.write('/ai-proposals').headers.get('idempotency-key')).not.toBeNull();
  });

  it('writes and never removes, so no host is told to ask before it', () => {
    const found = tool('tcms_write_case_suggestions');

    expect(annotationsFor(found)).toMatchObject({ readOnlyHint: false, destructiveHint: false });
    expect(found.arms?.map((arm) => arm.action)).toEqual(['suggest', 'propose']);
  });
});
