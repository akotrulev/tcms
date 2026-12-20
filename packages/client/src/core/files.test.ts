/**
 * The failures of a file transfer (plan 035), and the small rules both adapters inherit. The verbs
 * themselves are driven through `@tcms/cli` and `@tcms/mcp`, where a person or a model meets them.
 */
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

import { describe, expect, it } from 'vitest';

import { createTcmsClient } from '../client.js';
import { TcmsApiError, TcmsTimeoutError } from '../errors.js';
import { issue } from '../test/fixtures.js';
import { drivingTheTransport } from '../test/contractExchange.js';
import { stubFetch } from '../test/stubFetch.js';
import {
  attachFiles,
  claimDrafts,
  contentTypeOf,
  referenceTo,
  transferFailure,
} from './files.js';

const ID = '0b7c5d9e-4f1a-4c2b-9d3e-8a6f2c1b4e70';

function client(stub: ReturnType<typeof stubFetch>) {
  return createTcmsClient({
    baseUrl: 'https://tcms.example.com', token: 'tcms_abc', userAgent: 'test', fetch: stub.fetch,
  });
}

function file(): string {
  const path = join(mkdtempSync(join(tmpdir(), 'tcms-client-')), 'shot.png');
  writeFileSync(path, 'picture bytes');
  return path;
}

describe('a transfer that does not finish', () => {
  it('says what a connection closed during an upload may mean', async () => {
    const stub = stubFetch(
      { status: 200, body: issue() },
      { throws: new TypeError('fetch failed') },
    );

    await expect(attachFiles(client(stub), 'ACME-124', [file()], {}))
      .rejects.toThrow(/connection closed while sending 'shot.png'.*100 MB.*disk/);
  });

  it('says a file answered with no draft was not stored, as when a proxy cuts a slow upload', async () => {
    drivingTheTransport(); // An empty 200 is Caddy's answer, not one the contract declares.
    const stub = stubFetch(
      { status: 200, body: issue() },
      { status: 200, text: '', headers: { 'content-length': '0' } },
    );

    await expect(attachFiles(client(stub), 'ACME-124', [file()], {}))
      .rejects.toThrow(/'shot.png' was not attached.*without storing it/);
    expect(stub.calls).toHaveLength(2);
  });

  it('passes on any other failure of an upload as it is', async () => {
    const stub = stubFetch(
      { status: 200, body: issue() },
      { status: 403, body: { title: 'Forbidden', status: 403, detail: 'No.' } },
    );

    await expect(attachFiles(client(stub), 'ACME-124', [file()], {}))
      .rejects.toBeInstanceOf(TcmsApiError);
  });

  it('reads a deadline that fell during the body as the timeout it is', () => {
    const cut = new DOMException('The operation timed out.', 'TimeoutError');

    expect(transferFailure(cut, 'ACME-124', ID, {})).toBeInstanceOf(TcmsTimeoutError);
    expect(transferFailure(cut, 'ACME-124', ID, { timeoutMs: 2000 }))
      .toMatchObject({ timeoutMs: 2000 });
    const other = new Error('connection reset');
    expect(transferFailure(other, 'ACME-124', ID, {})).toBe(other);
    expect(transferFailure('text', 'ACME-124', ID, {})).toBe('text');
  });
});

describe('the small rules', () => {
  it.each([0, 21])('claims 1 to 20 drafts, not %i', async (count) => {
    const stub = stubFetch();

    await expect(claimDrafts(client(stub), 'ACME-124', Array<string>(count).fill(ID), {}))
      .rejects.toThrow('1 to 20');
    expect(stub.calls).toEqual([]);
  });

  it.each(['..', 'at-1', ''])('refuses %j as a draft id', async (id) => {
    await expect(claimDrafts(client(stubFetch()), 'ACME-124', [id], {})).rejects.toThrow('UUID');
  });

  it('types a file by its extension, whatever its case', () => {
    expect(contentTypeOf('A.JPEG')).toBe('image/jpeg');
    expect(contentTypeOf('dump')).toBe('application/octet-stream');
  });

  it('keeps a name from breaking the reference it is written into', () => {
    expect(referenceTo({ id: ID, filename: 'a]\nb[' })).toBe(`![a\\] b\\[](attachment:${ID})`);
  });
});
