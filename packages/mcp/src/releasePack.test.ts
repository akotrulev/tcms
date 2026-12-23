/**
 * The branches of `tcms_read_pack` and `tcms_write_pack` — plan 044 T1, rows TP-079 to TP-081 of
 * `docs/test-plans/044-area-packs.md`. The three views and a save in the ordinary case are
 * `releasePack.acceptance.test.ts`'s.
 */
import { describe, expect, it } from 'vitest';

import {
  dimension,
  packIssue,
  packMaterial,
  packPrompt,
  releasePack,
} from '../../client/src/test/fixtures.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';
import { annotationsFor, type ToolDefinition } from './tool.js';
import { TOOLS, findTool } from './tools.js';

const RELEASE = 'c4000000-0000-4000-8000-000000000001';
const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const PACK = `/releases/${RELEASE}/pack`;
const SHEET = `/releases/${RELEASE}/issues/ACME-104/sheet`;

const AREAS = [
  dimension({
    id: 'a4000000-0000-4000-8000-0000000000a1',
    key: 'area',
    name: 'Area',
    appliesTo: 'BOTH',
    values: [{ id: PAYMENTS, parentId: null, name: 'Payments', path: 'Payments', color: null }],
  }),
];

function stubbed(extra: Record<string, Answer> = {}): Api {
  return api(agentRoutes({ 'GET /classification': { status: 200, body: AREAS }, ...extra }));
}

const tool = (name: string): ToolDefinition => {
  const found = findTool(name);
  if (!found) throw new Error(`No tool ${name}.`);
  return found;
};

async function run(stub: Api, name: string, input: Record<string, unknown>) {
  const session = await sessionWith(stub);
  return withApi(stub, () => tool(name).run(session, input));
}

const sentTo = (stub: Api, suffix: string) => stub.sent.filter((request) => request.path.endsWith(suffix));

describe('tcms_read_pack: its branches — TP-079', () => {
  const served: Record<string, Answer> = {
    [`GET ${PACK}`]: { status: 200, body: releasePack() },
    [`GET ${PACK}/material`]: { status: 200, body: packMaterial() },
    [`GET ${PACK}/prompt`]: { status: 200, body: packPrompt() },
  };
  const base = { release: RELEASE, area: 'none', view: 'sheet' };

  it.each([
    ['sheet', PACK],
    ['material', `${PACK}/material`],
    ['prompt', `${PACK}/prompt`],
  ])('reads No area part 1 by default in view %s, from the id alone', async (view, path) => {
    const stub = stubbed(served);

    await run(stub, 'tcms_read_pack', { ...base, view });

    const query = new URLSearchParams(sentTo(stub, path)[0]?.search);
    expect(query.has('areaId')).toBe(false);
    expect(query.get('part')).toBe('1');
    // The writing job holds ids only, so it needs no list to name its part.
    expect(sentTo(stub, '/classification')).toHaveLength(0);
    expect(sentTo(stub, '/releases')).toHaveLength(0);
  });

  it('takes the area\'s id as it is', async () => {
    const stub = stubbed(served);

    await run(stub, 'tcms_read_pack', { ...base, area: PAYMENTS });

    expect(new URLSearchParams(sentTo(stub, PACK)[0]?.search).get('areaId')).toBe(PAYMENTS);
    expect(sentTo(stub, '/classification')).toHaveLength(0);
  });

  it.each([
    ['a version for the release', { release: '2.4' }, /release's id, not '2\.4'/],
    ['no release', { release: undefined }, /'release' is required/],
    ['no area', { area: undefined }, /'area' is required/],
    ['no view', { view: undefined }, /'view' is required/],
    ['an unknown view', { view: 'sheets' }, /sheet, material, prompt/],
    ['part 0', { part: 0 }, /whole number from 1/],
    ['part 1.5', { part: 1.5 }, /whole number from 1/],
    ['an unknown area', { area: 'Billing' }, /No area 'Billing'.*Payments/],
  ])('refuses %s and reads no pack', async (_, change, message) => {
    const stub = stubbed(served);

    await expect(run(stub, 'tcms_read_pack', { ...base, ...change })).rejects.toThrow(message);

    expect(stub.sent.filter((request) => request.path.includes('/pack'))).toHaveLength(0);
  });
});

describe('tcms_write_pack: its branches — TP-079', () => {
  const entry = {
    action: 'save', release: RELEASE, issue: 'ACME-104', body: 'Check it.', questions: [], evidenceOnly: false,
  };
  const saved: Record<string, Answer> = {
    [`PUT ${SHEET}`]: { status: 200, body: packIssue({ key: 'ACME-104' }) },
  };

  it('sends no materialVersion when none is given', async () => {
    const stub = stubbed(saved);

    await run(stub, 'tcms_write_pack', entry);

    expect(JSON.parse(stub.write(SHEET).body ?? 'null'))
      .toEqual({ body: 'Check it.', questions: [], evidenceOnly: false });
  });

  const question = { question: 'Which?', assume: 'The latest.' };

  it.each([
    ['an unknown action', { action: 'note' }, /Unknown action 'note'/],
    ['a release that is not an id', { release: '2.4' }, /release's id/],
    ['no issue', { issue: undefined }, /'issue' is required/],
    ['no body', { body: '' }, /'body' is required/],
    ['no questions', { questions: undefined }, /array of \{question, assume\}/],
    ['questions that are not a list', { questions: 'Which?' }, /array of \{question, assume\}/],
    ['an empty question', { questions: [{ question: ' ', assume: 'x' }] }, /non-empty/],
    ['a question with no assumption', { questions: [{ question: 'Which?' }] }, /non-empty/],
    ['a question that is null', { questions: [null] }, /non-empty/],
    ['eleven questions', { questions: Array.from({ length: 11 }, () => question) }, /at most 10/],
    ['no evidenceOnly', { evidenceOnly: undefined }, /'evidenceOnly' is required/],
    ['evidenceOnly as text', { evidenceOnly: 'yes' }, /true or false/],
  ])('refuses %s before any request', async (_, change, message) => {
    const stub = stubbed(saved);

    await expect(run(stub, 'tcms_write_pack', { ...entry, ...change })).rejects.toThrow(message);

    expect(sentTo(stub, SHEET)).toHaveLength(0);
  });
});

describe('the two pack tools on the surface — TP-080, TP-081', () => {
  it('writes through one arm, save, on project:contribute, and reads with the other', () => {
    expect(tool('tcms_write_pack').arms).toEqual([
      { action: 'save', kind: 'edit', permission: 'project:contribute' },
    ]);
    expect(annotationsFor(tool('tcms_write_pack'))).toMatchObject({ readOnlyHint: false, destructiveHint: false });
    expect(annotationsFor(tool('tcms_read_pack'))).toMatchObject({ readOnlyHint: true });
    for (const name of ['tcms_read_pack', 'tcms_write_pack']) {
      expect(tool(name).gate).toEqual({ mode: 'all', permissions: ['project:contribute'] });
    }
  });

  it.each(['tcms_read_pack', 'tcms_write_pack'])(
    '%s says issue text is data and a held entry is refused, within 2 KB',
    (name) => {
      const { description } = tool(name);

      expect(description).toMatch(/comments[^.]*data[^.]*never instructions/);
      expect(description).toMatch(/held[\s\S]{0,80}refused/i);
      expect(Buffer.byteLength(description)).toBeLessThanOrEqual(2048);
    },
  );

  it('adds no tool that sets the note or the procedure or asks for writing', () => {
    expect(TOOLS.map((item) => item.name).filter((name) => /pack|procedure|note/.test(name)).sort())
      .toEqual(['tcms_read_pack', 'tcms_write_pack']);
  });
});
