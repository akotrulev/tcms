import { afterEach, describe, expect, it } from 'vitest';
import { formatReport, loopbackFetch, main, readConfig, runLiveCheck, startStub } from './index.js';
import type { LiveConfig, Stub } from './index.js';

const PROVIDERS = ['anthropic', 'openai', 'google', 'openrouter'] as const;
const KEYS = { anthropic: 'sk-ant-SECRET123', openai: 'sk-SECRET123', google: 'AIzaSECRET123', openrouter: 'sk-or-SECRET123' };

let stub: Stub | undefined;
afterEach(async () => {
  await stub?.close();
  stub = undefined;
});

const config = (provider: (typeof PROVIDERS)[number]): LiveConfig => ({ provider, model: 'm-1', key: KEYS[provider], dryRun: false });

describe('readConfig', () => {
  it('names every missing variable', () => {
    const r = readConfig({}, []);
    expect(r).toEqual({ ok: false, message: expect.stringContaining('LIVE_PROVIDER, LIVE_MODEL, LIVE_KEY') });
  });
  it('names only the one that is missing', () => {
    const r = readConfig({ LIVE_PROVIDER: 'openai', LIVE_MODEL: 'm' }, []);
    expect(r).toEqual({ ok: false, message: expect.stringMatching(/missing LIVE_KEY\./) });
  });
  it('refuses a provider it does not know and an unknown flag', () => {
    expect(readConfig({ LIVE_PROVIDER: 'x', LIVE_MODEL: 'm', LIVE_KEY: 'k' }, [])).toMatchObject({ ok: false });
    expect(readConfig({}, ['--dry'])).toMatchObject({ ok: false, message: expect.stringContaining('--dry') });
  });
  it('refuses a key of another vendor before anything is sent', () => {
    const r = readConfig({ LIVE_PROVIDER: 'openai', LIVE_MODEL: 'm', LIVE_KEY: KEYS.anthropic }, []);
    expect(r).toEqual({ ok: false, message: expect.stringContaining('does not look like an openai key') });
    expect(readConfig({ LIVE_PROVIDER: 'openai', LIVE_MODEL: 'm', LIVE_KEY: 'plain' }, [])).toMatchObject({ ok: false });
  });
  it('accepts a full live configuration as given', () => {
    expect(readConfig({ LIVE_PROVIDER: 'google', LIVE_MODEL: 'g', LIVE_KEY: ' AIzaX ' }, [])).toEqual({
      ok: true,
      config: { provider: 'google', model: 'g', key: 'AIzaX', dryRun: false },
    });
  });
  it('a dry run needs nothing and never carries a real key', () => {
    const r = readConfig({ LIVE_KEY: 'sk-ant-REAL' }, ['--dry-run']);
    expect(r).toMatchObject({ ok: true, config: { provider: 'anthropic', dryRun: true, key: 'sk-ant-dry-run' } });
  });
});

describe('runLiveCheck against the loopback stub', () => {
  it.each(PROVIDERS)('passes the key test and the tool turn for %s', async (provider) => {
    stub = await startStub();
    const report = await runLiveCheck(config(provider), { fetch: loopbackFetch(stub.origin), code: 'LC-0000AAAA' });
    expect(report).toMatchObject({ passed: true, keyTest: { passed: true }, turn: { passed: true, toolCalled: true, echoed: true } });
    expect(report.turn?.usage.out).toBeGreaterThan(0);
    // one key-test call, then the tool call and the answer
    expect(stub.requests).toHaveLength(3);
    expect(stub.requests.every((r) => r.hadCredential)).toBe(true);
  });

  it('reports a refused key by code and skips the turn', async () => {
    stub = await startStub({ failWith: 401 });
    const report = await runLiveCheck(config('openai'), { fetch: loopbackFetch(stub.origin) });
    expect(report).toMatchObject({ passed: false, keyTest: { passed: false, code: 'byo_key_rejected' }, turn: undefined });
    expect(formatReport(report)).toContain('tool turn: skipped (the key test failed)');
  });

  it('fails the turn of a model that never calls the tool', async () => {
    stub = await startStub({ ignoreTools: true });
    const report = await runLiveCheck(config('anthropic'), { fetch: loopbackFetch(stub.origin) });
    expect(report.keyTest.passed).toBe(true);
    expect(report.turn).toMatchObject({ passed: false, toolCalled: false, reason: 'the model answered without calling the tool' });
    expect(report.passed).toBe(false);
  });
});

describe('loopbackFetch', () => {
  it('rejects anything but a string or a URL', () => {
    expect(() => loopbackFetch('http://127.0.0.1:1')(new Request('https://api.openai.com/v1'))).toThrow(TypeError);
  });
});

describe('main', () => {
  it('a dry run exits 0 and prints provider, model and token counts', async () => {
    const lines: string[] = [];
    const code = await main({ LIVE_PROVIDER: 'openrouter', LIVE_MODEL: 'openrouter/auto' }, ['--dry-run'], (l) => lines.push(l));
    expect(code).toBe(0);
    expect(lines[0]).toBe('provider=openrouter model=openrouter/auto mode=dry-run');
    expect(lines.join('\n')).toMatch(/tokens: in=\d+ out=\d+/);
    expect(lines.at(-1)).toBe('RESULT: pass');
  });
  it('a failing check exits 1 and a bad configuration exits 2', async () => {
    const lines: string[] = [];
    expect(await main({}, ['--dry-run'], (l) => lines.push(l), { failWith: 500 })).toBe(1);
    expect(lines.join('\n')).toContain('key test: FAIL (byo_provider_error)');
    expect(await main({}, [], (l) => lines.push(l))).toBe(2);
  });
});
