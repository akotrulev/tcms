/**
 * Acceptance tests for issue sorting on the command line — AC5 of
 * `docs/specs/2026-12-20-issue-sorting-design.md`, rows TP-077, TP-078 and TP-080 of
 * `docs/test-plans/040-issue-sorting.md`.
 *
 * Driven through `main()` over the contract-checked `fetch` double. Expected bodies are literals.
 */
import { describe, expect, it } from 'vitest';

import {
  dimension,
  issue,
  projectWorkflow,
} from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { PROJECT, api, mainWith, recorder, type Answer, type Api } from './test/harness.js';

const PAYMENTS = 'a4000000-0000-4000-8000-000000000001';
const CHECKOUT = 'a4000000-0000-4000-8000-000000000002';
const INTERNAL = 'a4000000-0000-4000-8000-000000000003';
const OPERATOR = 'a4000000-0000-4000-8000-000000000004';

function value(id: string, name: string) {
  return { id, parentId: null, name, path: name, color: null };
}

const CLASSIFICATION = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [value(PAYMENTS, 'Payments'), value(CHECKOUT, 'Checkout')],
  }),
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a2',
    key: 'audience',
    name: 'Audience',
    appliesTo: 'ISSUE',
    values: [value(INTERNAL, 'Internal'), value(OPERATOR, 'Operator facing')],
  }),
];

function routes(extra: Record<string, Answer> = {}): Api {
  return api({
    'GET /projects': { status: 200, body: [PROJECT] },
    'GET /classification': { status: 200, body: CLASSIFICATION },
    'GET /workflow': { status: 200, body: projectWorkflow() },
    'POST /issues': { status: 201, body: issue() },
    'GET /issues/ACME-124': { status: 200, body: issue() },
    'PATCH /issues/ACME-124': { status: 200, body: issue() },
    'GET /issues/ACME-124/comments': { status: 200, body: [] },
    'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    ...extra,
  });
}

function writes(stub: Api) {
  return stub.sent.filter((request) => request.method !== 'GET');
}

function bodyOf(stub: Api, suffix: string): unknown {
  return JSON.parse(stub.write(suffix).body ?? 'null');
}

describe('AC5 TP-077: issue create takes area, audience and summary by name', () => {
  it('sends the ids of the named area and audience, and the summary as typed', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(
      [
        'issue', 'create', '--type', 'Story', '--title', 'Refund twice',
        '--area', 'Payments', '--audience', 'Operator facing',
        '--summary', 'Refunds are no longer paid twice.',
      ],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(bodyOf(stub, '/issues')).toEqual({
      projectId: PROJECT.id,
      typeId: 'it-1',
      title: 'Refund twice',
      areaId: PAYMENTS,
      audienceId: OPERATOR,
      summary: 'Refunds are no longer paid twice.',
    });
  });

  it('matches a name whatever its case', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(
      ['issue', 'create', '--type', 'Story', '--title', 'x', '--area', 'checkout', '--audience', 'INTERNAL'],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(bodyOf(stub, '/issues')).toMatchObject({ areaId: CHECKOUT, audienceId: INTERNAL });
  });

  it.each([
    ['--area', 'Billing', ['Payments', 'Checkout']],
    ['--audience', 'Everyone', ['Internal', 'Operator facing']],
  ])('refuses an unknown %s name with the list, writing nothing', async (flag, wrong, offered) => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(
      ['issue', 'create', '--type', 'Story', '--title', 'x', flag, wrong],
      out,
      stub.fetch,
    )).toBe(EXIT.usage);

    expect(out.stderr).toContain(wrong);
    for (const name of offered) expect(out.stderr).toContain(name);
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('AC5 TP-077: issue edit takes area, audience and summary by name', () => {
  it('PATCHes only what was named', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(
      [
        'issue', 'edit', 'ACME-124', '--area', 'Checkout', '--audience', 'Internal',
        '--summary', 'The basket keeps its items.',
      ],
      out,
      stub.fetch,
    )).toBe(EXIT.ok);

    expect(bodyOf(stub, '/issues/ACME-124')).toEqual({
      areaId: CHECKOUT,
      audienceId: INTERNAL,
      summary: 'The basket keeps its items.',
    });
  });

  it('PATCHes an area alone', async () => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(['issue', 'edit', 'ACME-124', '--area', 'Payments'], out, stub.fetch))
      .toBe(EXIT.ok);

    expect(bodyOf(stub, '/issues/ACME-124')).toEqual({ areaId: PAYMENTS });
  });

  it.each([
    ['--area', 'Billing', ['Payments', 'Checkout']],
    ['--audience', 'Everyone', ['Internal', 'Operator facing']],
  ])('refuses an unknown %s name with the list, writing nothing', async (flag, wrong, offered) => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(['issue', 'edit', 'ACME-124', flag, wrong], out, stub.fetch))
      .toBe(EXIT.usage);

    expect(out.stderr).toContain(wrong);
    for (const name of offered) expect(out.stderr).toContain(name);
    expect(writes(stub)).toHaveLength(0);
  });
});

/**
 * Whether the output marks a field as suggested: on the field's own row, or on a `Suggested` row
 * that names it. Which of the two is the command's choice.
 */
function markedSuggested(stdout: string, label: string): boolean {
  return stdout.split('\n').some((line) =>
    (line.startsWith(label) && /suggested/i.test(line))
    || (/^suggested/i.test(line) && line.toLowerCase().includes(label.toLowerCase())));
}

function row(stdout: string, label: string): string {
  return stdout.split('\n').find((line) => line.startsWith(label)) ?? '';
}

describe('AC5 AC6 TP-078: issue show prints the values and which are suggested', () => {
  const sorted = (suggested: ('AREA' | 'AUDIENCE' | 'SUMMARY')[]) => issue({
    area: { id: PAYMENTS, name: 'Payments' },
    audience: { id: INTERNAL, name: 'Internal' },
    summary: 'Refunds are no longer paid twice.',
    suggested,
  });

  it.each([
    { suggested: ['AREA', 'SUMMARY'] as const, marked: ['Area', 'Summary'], confirmed: ['Audience'] },
    { suggested: ['AUDIENCE'] as const, marked: ['Audience'], confirmed: ['Area', 'Summary'] },
    { suggested: [] as const, marked: [], confirmed: ['Area', 'Audience', 'Summary'] },
  ])('marks $marked and leaves $confirmed unmarked', async ({ suggested, marked, confirmed }) => {
    const out = recorder();
    const stub = routes({ 'GET /issues/ACME-124': { status: 200, body: sorted([...suggested]) } });

    expect(await mainWith(['issue', 'show', 'ACME-124'], out, stub.fetch)).toBe(EXIT.ok);

    expect(row(out.stdout, 'Area')).toContain('Payments');
    expect(row(out.stdout, 'Audience')).toContain('Internal');
    expect(row(out.stdout, 'Summary')).toContain('Refunds are no longer paid twice.');
    for (const label of marked) expect(markedSuggested(out.stdout, label), label).toBe(true);
    for (const label of confirmed) expect(markedSuggested(out.stdout, label), label).toBe(false);
  });
});

describe('AC7 TP-080: the command line offers no confirm', () => {
  it.each([
    [['issue', 'confirm', 'ACME-124']],
    [['issue', 'sorting', 'confirm', 'ACME-124']],
    [['issue', 'edit', 'ACME-124', '--confirm']],
  ])('refuses %j and writes nothing', async (argv) => {
    const out = recorder();
    const stub = routes();

    expect(await mainWith(argv, out, stub.fetch)).toBe(EXIT.usage);

    expect(writes(stub)).toHaveLength(0);
  });
});
