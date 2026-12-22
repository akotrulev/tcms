import { randomBytes } from 'node:crypto';
import { z } from 'zod';
import { createAgent } from '@akotrulev/agent';
import { buildOwnPlug, detectProvider, KEY_TEST_TIMEOUT_MS, ModelProvider, runKeyTest } from '@akotrulev/byo';
import type { ModelAllowlistEntry } from '@akotrulev/byo';
import { defineTool, ok } from '@akotrulev/core';
import type { Principal } from '@akotrulev/core';
import { loopbackFetch, startStub } from './stub.js';
import type { StubOptions } from './stub.js';

export const TOOL_NAME = 'get_check_code';
const PROMPT = `Call the ${TOOL_NAME} tool, then reply with the code it returns.`;

export interface LiveConfig {
  provider: ModelProvider;
  model: string;
  key: string;
  dryRun: boolean;
}

export type ConfigResult = { ok: true; config: LiveConfig } | { ok: false; message: string };

const DRY_KEYS: Record<ModelProvider, string> = {
  anthropic: 'sk-ant-dry-run',
  openai: 'sk-dry-run',
  openrouter: 'sk-or-dry-run',
  google: 'AIzaDryRun',
};

/** `--dry-run` fills in what is missing and ignores any real `LIVE_KEY`: a stub never sees a key. */
export function readConfig(env: Readonly<Record<string, string | undefined>>, argv: readonly string[]): ConfigResult {
  const dryRun = argv.includes('--dry-run');
  const unknown = argv.filter((a) => a !== '--dry-run');
  if (unknown.length > 0) return { ok: false, message: `unknown argument: ${unknown[0]}. The only flag is --dry-run.` };
  const get = (name: string) => (env[name] ?? '').trim();
  const missing = dryRun ? [] : ['LIVE_PROVIDER', 'LIVE_MODEL', 'LIVE_KEY'].filter((n) => get(n) === '');
  if (missing.length > 0) {
    return { ok: false, message: `missing ${missing.join(', ')}. Set LIVE_PROVIDER (anthropic, openai, google, openrouter), LIVE_MODEL and LIVE_KEY, or pass --dry-run.` };
  }
  const providerName = get('LIVE_PROVIDER') || 'anthropic';
  const parsed = ModelProvider.safeParse(providerName);
  if (!parsed.success) {
    return { ok: false, message: `LIVE_PROVIDER "${providerName}" is not one of ${ModelProvider.options.join(', ')}.` };
  }
  const provider = parsed.data;
  // byo's pickEntry only weighs the key's shape against entries that share a model id, so a one-entry
  // list would send an Anthropic key to OpenAI. Refuse the mismatch here, before any request.
  if (!dryRun && detectProvider(get('LIVE_KEY')) !== provider) {
    return { ok: false, message: `LIVE_KEY does not look like an ${provider} key (the shape of a key names its vendor); nothing was sent.` };
  }
  return {
    ok: true,
    config: {
      provider,
      model: get('LIVE_MODEL') || 'stub-model',
      key: dryRun ? DRY_KEYS[provider] : get('LIVE_KEY'),
      dryRun,
    },
  };
}

export interface TurnReport {
  passed: boolean;
  reason: string;
  toolCalled: boolean;
  echoed: boolean;
  usage: { in: number; out: number; cacheRead: number; cacheWrite: number };
  code?: string;
}

export interface LiveReport {
  provider: ModelProvider;
  model: string;
  mode: 'live' | 'dry-run';
  keyTest: { passed: boolean; code?: string };
  turn: TurnReport | undefined;
  passed: boolean;
}

/** The single in-process tool the model must call. The code is fresh per run, so a guess cannot pass. */
export function checkCodeTool(code: string) {
  return defineTool({
    name: TOOL_NAME,
    title: 'Get the check code',
    description: 'Returns the one-time check code of this live check. Call it, then repeat the code.',
    input: z.object({}),
    hints: { readOnly: true, destructive: false, idempotent: true, untrustedContent: false, consequential: false },
    async run(_input, ctx) {
      return ok({ code }, { asOf: ctx.clock.nowIso(), source: 'live-check', computed: ['code'] });
    },
  });
}

export interface RunOptions {
  fetch?: typeof fetch;
  /** Replaces the random check code (tests). */
  code?: string;
  keyTestTimeoutMs?: number;
}

/** One key test, then (only if it passed) one agent run with the tool. Never throws for a vendor failure. */
export async function runLiveCheck(config: LiveConfig, options: RunOptions = {}): Promise<LiveReport> {
  const entry: ModelAllowlistEntry = { provider: config.provider, id: config.model, label: config.model, browserDirect: false };
  const plugOptions = { browser: false, ...(options.fetch ? { fetch: options.fetch } : {}) };
  const base = { provider: config.provider, model: config.model, mode: config.dryRun ? ('dry-run' as const) : ('live' as const) };

  const keyPlug = buildOwnPlug(entry, config.key, plugOptions);
  const timeout = AbortSignal.timeout(options.keyTestTimeoutMs ?? KEY_TEST_TIMEOUT_MS);
  const test = await runKeyTest(keyPlug, config.model, timeout);
  if (!test.ok) return { ...base, keyTest: { passed: false, code: test.error.code }, turn: undefined, passed: false };

  const code = options.code ?? `LC-${randomBytes(4).toString('hex').toUpperCase()}`;
  const agent = createAgent({
    plug: buildOwnPlug(entry, config.key, plugOptions),
    tools: [checkCodeTool(code)],
    instructions: 'You are a connectivity check. Use the tool you are given.',
    model: config.model,
    maxSteps: 4,
    params: { maxOutputTokens: 256 },
  });
  const principal: Principal = { kind: 'service', id: 'live-check' };
  const run = agent.run({ principal, input: PROMPT, threadId: 'live-check', signal: AbortSignal.timeout(60_000) });
  let toolCalled = false;
  let toolOk = false;
  for await (const event of run) {
    if (event.type === 'tool-call' && event.call.name === TOOL_NAME) toolCalled = true;
    if (event.type === 'tool-result' && event.name === TOOL_NAME && !event.isError) toolOk = true;
  }
  const result = await run.result();
  const echoed = result.text.includes(code);
  const passed = result.reason === 'completed' && toolCalled && toolOk;
  const reason = passed
    ? 'completed'
    : result.reason !== 'completed'
      ? `${result.reason}${result.code ? ` (${result.code})` : ''}`
      : 'the model answered without calling the tool';
  const turn: TurnReport = { passed, reason, toolCalled, echoed, usage: result.usage };
  return { ...base, keyTest: { passed: true }, turn, passed };
}

/** The report as lines. It is built from codes and numbers only; the key is not an input. */
export function formatReport(report: LiveReport): string[] {
  const lines = [`provider=${report.provider} model=${report.model} mode=${report.mode}`];
  lines.push(report.keyTest.passed ? 'key test: pass' : `key test: FAIL (${report.keyTest.code ?? 'unknown'})`);
  if (report.turn) {
    const u = report.turn.usage;
    lines.push(
      `tool turn: ${report.turn.passed ? 'pass' : `FAIL (${report.turn.reason})`}; tool called=${report.turn.toolCalled}; code echoed=${report.turn.echoed}`,
      `tokens: in=${u.in} out=${u.out} cacheRead=${u.cacheRead} cacheWrite=${u.cacheWrite}`,
    );
  } else {
    lines.push('tool turn: skipped (the key test failed)');
  }
  lines.push(report.passed ? 'RESULT: pass' : 'RESULT: FAIL');
  return lines;
}

/** The CLI body: 0 pass, 1 a check failed, 2 bad usage or configuration. */
export async function main(
  env: Readonly<Record<string, string | undefined>>,
  argv: readonly string[],
  write: (line: string) => void,
  stubOptions: StubOptions = {},
): Promise<number> {
  const read = readConfig(env, argv);
  if (!read.ok) {
    write(`live-check: ${read.message}`);
    return 2;
  }
  const { config } = read;
  const scrub = (line: string) => (config.key === '' ? line : line.replaceAll(config.key, '[key]'));
  const out = (line: string) => write(scrub(line));
  if (!config.dryRun) return finish(await runLiveCheck(config), out);
  const stub = await startStub(stubOptions);
  try {
    return finish(await runLiveCheck(config, { fetch: loopbackFetch(stub.origin) }), out);
  } finally {
    await stub.close();
  }
}

const finish = (report: LiveReport, write: (line: string) => void): number => {
  for (const line of formatReport(report)) write(line);
  return report.passed ? 0 : 1;
};
