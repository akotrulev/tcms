/**
 * The branches of the two finding tools — plan 046 T1. The three views, a whole report and AC3's
 * upload paths in the ordinary case are `findings.acceptance.test.ts`'s; the report's own rules are
 * driven through the command line too (`cli/src/findings.test.ts`).
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

import {
  attachment,
  finding,
  findingNote,
  findingSummaryPage,
  uploadLink,
} from '../../client/src/test/fixtures.js';
import { agentRoutes, api, sessionWith, withApi, type Answer, type Api } from './test/harness.js';
import { shapedFor, type ToolDefinition } from './tool.js';
import { findTool } from './tools.js';

const RELEASE = 'c4000000-0000-4000-8000-000000000001';
const PAYMENTS = 'a4000000-0000-4000-8000-000000000002';
const FINDING = 'f4600000-0000-4000-8000-000000000001';
const RUN = 'd4600000-0000-4000-8000-000000000001';
const DRAFT = 'd4600000-0000-4000-8000-000000000021';
const RECORDS = `/releases/${RELEASE}/findings`;
const ONE = `${RECORDS}/${FINDING}`;

const READS = 'tcms_read_findings';
const WRITES = 'tcms_write_finding';

const CREATE = { action: 'create', release: RELEASE, runId: RUN, title: 'Total is wrong', kind: 'BUG' };
const UPDATE = {
  action: 'update', release: RELEASE, findingId: FINDING, title: 'Total is wrong', kind: 'BUG', rowVersion: 2,
};
const NOTE = { action: 'note', release: RELEASE, findingId: FINDING, body: 'Seen again.' };

const stubbed = (extra: Record<string, Answer> = {}): Api => api(agentRoutes(extra));

const tool = (name: string): ToolDefinition => {
  const found = findTool(name);
  if (!found) throw new Error(`No tool ${name}.`);
  return found;
};

/** `localFiles` is the transport: stdio reads paths, `--http` never does. */
async function call(stub: Api, name: string, input: Record<string, unknown>, localFiles = true) {
  const session = await sessionWith(stub, undefined, localFiles);
  return await withApi(stub, () => tool(name).run({ ...session, callId: 'mcp-7' }, input)) as Record<string, unknown>;
}

function file(name: string, content: string): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-mcp-finding-')), name);
  writeFileSync(path, content);
  return path;
}

const writes = (stub: Api) => stub.sent.filter((request) => request.method !== 'GET');
const body = (stub: Api, suffix: string) => JSON.parse(stub.write(suffix).body ?? 'null') as unknown;
const query = (stub: Api) => Object.fromEntries(new URLSearchParams(
  stub.sent.findLast((request) => request.path.endsWith('/findings'))?.search,
));

describe('tcms_read_findings', () => {
  const lists = () => stubbed({ 'GET /findings': { status: 200, body: findingSummaryPage() } });

  it('pages a release\'s list by 25 from the first page, with no filter it was not given', async () => {
    const stub = lists();

    await call(stub, READS, { view: 'list', release: RELEASE });

    expect(query(stub)).toEqual({ releaseId: RELEASE, page: '0', size: '25' });
  });

  it('asks for the page and size named, up to the ceiling', async () => {
    const stub = lists();

    await call(stub, READS, { view: 'list', areaId: PAYMENTS, page: 2, size: 900 });

    expect(query(stub)).toEqual({ areaId: PAYMENTS, page: '2', size: '200' });
  });

  it.each([
    ['a view it does not have', { view: 'notes' }, 'view'],
    ['a list of nothing in particular', { view: 'list' }, 'areaId'],
    ['a version where the release id goes', { view: 'list', release: '2.4' }, 'release\'s id'],
    ['an area by name', { view: 'list', areaId: 'Payments' }, '\'areaId\' is an id'],
    ['a state there is none of', { view: 'list', release: RELEASE, status: 'DONE' }, 'status'],
    ['one finding with no release', { view: 'finding', findingId: FINDING }, 'release'],
    ['a finding by its number', { view: 'similar', release: RELEASE, findingId: '1' }, '\'findingId\' is an id'],
  ])('refuses %s', async (_what, input, said) => {
    const stub = stubbed();

    await expect(call(stub, READS, input)).rejects.toThrow(said);
    expect(stub.sent.filter((request) => request.path.includes('findings'))).toHaveLength(0);
  });
});

describe('tcms_write_finding: what is refused before anything is sent', () => {
  it.each([
    ['an argument create does not have', { ...CREATE, repro: 'x' }, 'No argument \'repro\''],
    ['a finding id on create', { ...CREATE, findingId: FINDING }, 'No argument \'findingId\''],
    ['a run id on update', { ...UPDATE, runId: RUN }, 'No argument \'runId\''],
    ['a report member on a note', { ...NOTE, title: 'x' }, 'No argument \'title\''],
    ['create with no run', { ...CREATE, runId: undefined }, '\'runId\' is required'],
    ['a run number for a run id', { ...CREATE, runId: '2' }, '\'runId\' is an id'],
    ['create with no title', { ...CREATE, title: undefined }, '`title`'],
    ['update with no rowVersion', { ...UPDATE, rowVersion: undefined }, '`rowVersion`'],
    ['update with no finding', { ...UPDATE, findingId: undefined }, '\'findingId\' is required'],
    ['a note with no body', { ...NOTE, body: undefined }, '\'body\' is required'],
    ['a note from a run number', { ...NOTE, runId: '2' }, '\'runId\' is an id'],
    ['twenty-one files', { ...CREATE, draftIds: Array.from({ length: 21 }, () => DRAFT) }, 'at most 20 files'],
    ['a path that is not there', { ...CREATE, paths: ['/nowhere/at/all.log'] }, 'all.log'],
    ['a link for a path', { action: 'upload-link', filename: '../a.png' }, 'not a path'],
  ])('refuses %s', async (_what, input, said) => {
    const stub = stubbed();

    await expect(call(stub, WRITES, input)).rejects.toThrow(said);
    expect(writes(stub)).toHaveLength(0);
  });

  it('reads no path on an update where the server is not on the caller\'s machine', async () => {
    const stub = stubbed();

    await expect(call(stub, WRITES, { ...UPDATE, paths: [] }, false)).rejects.toThrow('upload-link');
    expect(writes(stub)).toHaveLength(0);
  });
});

describe('tcms_write_finding: what it sends and answers', () => {
  it('derives the create\'s key from the call, so a retry records one finding', async () => {
    const stub = stubbed({ [`POST ${RECORDS}`]: { status: 201, body: finding() } });

    await call(stub, WRITES, CREATE);

    expect(stub.write(RECORDS).headers.get('idempotency-key')).toBe('mcp-7');
  });

  it('adds new files to the drafts an update names', async () => {
    const stub = stubbed({
      'POST /uploads': { status: 201, body: attachment({ id: FINDING, url: '' }) },
      [`PUT ${ONE}`]: { status: 200, body: finding() },
    });

    await call(stub, WRITES, { ...UPDATE, draftIds: [DRAFT], paths: [file('a.log', 'x')] });

    expect(body(stub, ONE)).toMatchObject({ draftIds: [DRAFT, FINDING], rowVersion: 2 });
  });

  it('adds a note with no run when none is named', async () => {
    const stub = stubbed({ [`POST ${ONE}/notes`]: { status: 201, body: findingNote() } });

    await call(stub, WRITES, NOTE);

    expect(body(stub, '/notes')).toEqual({ body: 'Seen again.' });
  });

  it('says which call claims the draft a link\'s curl line answers', async () => {
    const stub = stubbed({ 'POST /upload-links': { status: 201, body: uploadLink() } });

    const answer = await call(stub, WRITES, { action: 'upload-link' }, false);

    expect(answer['next']).toContain('tcms_write_finding');
    expect(answer['next']).toContain('draftIds');
  });
});

describe('what a model is told', () => {
  it('says one finding per fault, read first and never a secret, in both shapes and in budget', () => {
    for (const localFiles of [true, false]) {
      const shaped = shapedFor(tool(WRITES), localFiles);
      expect(shaped.description).toContain('One finding per fault');
      expect(shaped.description).toContain('`view: list` first');
      expect(shaped.description).toContain('Never write a password, PIN or token');
      expect(Buffer.byteLength(shaped.description, 'utf8')).toBeLessThanOrEqual(2000);
      expect('paths' in shaped.inputSchema.properties).toBe(localFiles);
    }
    expect(Buffer.byteLength(tool(READS).description, 'utf8')).toBeLessThanOrEqual(2000);
  });
});
