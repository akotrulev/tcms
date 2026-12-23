/**
 * Acceptance tests for reading an issue's cases on the command line — AC18 of
 * `docs/specs/2026-12-20-test-cases-by-area-design.md` (and `## API surface`, "Consumers":
 * `issue cases KEY [--stack NAME --release V]`), rows TP-038 and TP-039 of
 * `docs/test-plans/047-test-cases-by-area.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected values are literals.
 * How an entry is laid out is left to the command: a case is read as the line that names its key
 * with the lines indented under it, and what it is (linked or waiting) as the nearest such word at
 * or above that line. An outcome is matched as the spec's words or the contract's code.
 */
import { describe, expect, it } from 'vitest';

import {
  caseSuggestion,
  issue,
  issueTestCase,
  page,
  release,
  releaseCase,
  releaseIssueCases,
  releaseRef,
  releaseSummary,
  stack,
  userRef,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Api } from './test/harness.js';

const MARA = userRef({ id: 'b1000000-0000-4000-8000-000000000001', displayName: 'Mara Manager', email: 'mara@acme.test' });

const CUT_AT = '2026-12-21T10:00:00Z';
const RUN_AT = '2026-12-22T09:00:00Z';

/** No title or reason holds a word an assertion below reads as a state or an outcome. */
const CASES = [
  { id: 'c1000000-0000-4000-8000-000000000042', key: 'TC-42', title: 'Refund in full' },
  { id: 'c1000000-0000-4000-8000-000000000043', key: 'TC-43', title: 'Partial refund amount' },
  { id: 'c1000000-0000-4000-8000-000000000044', key: 'TC-44', title: 'Refund on a gift card' },
  { id: 'c1000000-0000-4000-8000-000000000045', key: 'TC-45', title: 'Refund in another currency' },
] as const;

const WAITING = [
  { id: 'c1000000-0000-4000-8000-000000000050', key: 'TC-50', title: 'Receipt names the refund' },
  { id: 'c1000000-0000-4000-8000-000000000051', key: 'TC-51', title: 'Refund reaches the bank' },
] as const;

/** Backend with `2.4` cut and `2.5` open; `ACME-124` with four linked cases and two waiting. */
function routes(): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /issues/ACME-124': { status: 200, body: issue() },
    'GET /issues/ACME-124/test-cases': {
      status: 200,
      body: CASES.map((each) => issueTestCase({ caseId: each.id, caseKey: each.key, title: each.title })),
    },
    'GET /issues/ACME-124/case-suggestions': {
      status: 200,
      body: WAITING.map((each, index) => caseSuggestion({
        id: `d1000000-0000-4000-8000-00000000000${String(index + 1)}`,
        caseId: each.id,
        caseKey: each.key,
        caseTitle: each.title,
        reason: 'Checks the amount the issue changes.',
      })),
    },
    'GET /ai-proposals': { status: 200, body: page([]) },
    'GET /stacks': { status: 200, body: [stack({ openRelease: releaseRef({ id: 'rl-2', version: '2.5' }) })] },
    'GET /releases': {
      status: 200,
      body: [
        releaseSummary({ id: 'rl-2', version: '2.5' }),
        releaseSummary({ id: 'rl-1', version: '2.4', status: 'CUT', cutAt: CUT_AT, cutBy: MARA }),
      ],
    },
    'GET /releases/rl-1': { status: 200, body: release({ status: 'CUT', cutAt: CUT_AT, cutBy: MARA }) },
    'GET /releases/rl-1/issues/ACME-124/cases': {
      status: 200,
      body: releaseIssueCases({
        suggestedResult: 'FAIL',
        cases: [
          releaseCase({
            caseId: CASES[0].id, caseKey: CASES[0].key, title: CASES[0].title,
            outcome: 'PASSED', statusKind: 'PASSED', runId: 'run-12', runKey: 'TR-12', executedBy: MARA, executedAt: RUN_AT,
          }),
          releaseCase({
            caseId: CASES[1].id, caseKey: CASES[1].key, title: CASES[1].title,
            outcome: 'FAILED', statusKind: 'FAILED', runId: 'run-12', runKey: 'TR-12', executedBy: MARA, executedAt: RUN_AT,
          }),
          releaseCase({ caseId: CASES[2].id, caseKey: CASES[2].key, title: CASES[2].title }),
          releaseCase({
            caseId: CASES[3].id, caseKey: CASES[3].key, title: CASES[3].title,
            outcome: 'STALE', statusKind: 'PASSED', runId: 'run-9', runKey: 'TR-9', executedBy: MARA, executedAt: CUT_AT,
          }),
        ],
      }),
    },
  });
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

const indentOf = (line: string): number => line.length - line.trimStart().length;

/** Every place `key` is printed: the line naming it and the lines indented further under it. */
function printedFor(text: string, key: string): string {
  const lines = text.split('\n');
  const entries = lines.flatMap((line, from) => {
    if (!new RegExp(`\\b${key}\\b`).test(line)) return [];
    let to = from + 1;
    while (to < lines.length && lines[to]?.trim() !== '' && indentOf(lines[to] ?? '') > indentOf(line)) to += 1;
    return [lines.slice(from, to).join('\n')];
  });
  expect(entries, `no line names ${key} in:\n${text}`).not.toHaveLength(0);
  return entries.join('\n');
}

/** Whether `key` is printed as linked or as waiting: its own line's word, or the heading over it. */
function listedAs(text: string, key: string): 'linked' | 'waiting' | undefined {
  const lines = text.split('\n');
  const at = lines.findIndex((line) => new RegExp(`\\b${key}\\b`).test(line));
  expect(at, `no line names ${key} in:\n${text}`).toBeGreaterThanOrEqual(0);
  for (let index = at; index >= 0; index -= 1) {
    const line = lines[index] ?? '';
    // Waiting first: a heading may say a waiting case is not linked yet.
    if (/\b(waiting|to review|suggested|suggestions?)\b/i.test(line)) return 'waiting';
    if (/\blinked\b/i.test(line)) return 'linked';
  }
  return undefined;
}

describe('AC18 TP-038: tcms issue cases KEY', () => {
  it('prints the linked and the waiting cases', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(['issue', 'cases', 'ACME-124'], out, stub.fetch), out.stderr).toBe(EXIT.ok);

    for (const each of CASES) {
      expect(printedFor(out.stdout, each.key)).toContain(each.title);
      expect(listedAs(out.stdout, each.key), `${each.key} in:\n${out.stdout}`).toBe('linked');
    }
    for (const each of WAITING) {
      expect(printedFor(out.stdout, each.key)).toContain(each.title);
      expect(listedAs(out.stdout, each.key), `${each.key} in:\n${out.stdout}`).toBe('waiting');
    }
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC18 TP-039: tcms issue cases KEY --stack NAME --release V', () => {
  it('prints each linked case\'s result for that release', async () => {
    const out = recorder();
    const stub = routes();

    expect(
      await mainWith(['issue', 'cases', 'ACME-124', '--stack', 'Backend', '--release', '2.4'], out, stub.fetch),
      out.stderr,
    ).toBe(EXIT.ok);

    const passed = printedFor(out.stdout, 'TC-42');
    expect(passed).toMatch(/\bpass(ed)?\b/i);
    expect(passed).not.toMatch(/\bfail(ed)?\b/i);
    expect(passed).toContain('TR-12');

    const failed = printedFor(out.stdout, 'TC-43');
    expect(failed).toMatch(/\bfail(ed)?\b/i);
    expect(failed).toContain('TR-12');

    expect(printedFor(out.stdout, 'TC-44')).toMatch(/\bnot[ _]run\b/i);
    // A result from before the issue was last done is shown, and marked.
    expect(printedFor(out.stdout, 'TC-45')).toMatch(/\bstale\b|before the last (change|done)/i);

    for (const each of WAITING) expect(printedFor(out.stdout, each.key)).toContain(each.title);
    expect(writes(stub)).toHaveLength(0);
  });
});
