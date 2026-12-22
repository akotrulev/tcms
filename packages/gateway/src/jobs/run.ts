/**
 * One run of one job, the same for both payers: the MCP tools the job's credential lists, narrowed to
 * the job's `tools[]`, on the given plug, inside the claim's step, token and time limits.
 *
 * Consequential tools are offered. The MCP server is what refuses a delete: nobody here can confirm one.
 */
import { createAgent } from '@akotrulev/agent';
import { refusalOfModelError } from '@akotrulev/byo/node';
import type { OwnPlug } from '@akotrulev/byo';
import type { Clock, Logger } from '@akotrulev/core';
import { createGovernor, createInMemoryCounterStore } from '@akotrulev/governance';
import { connectRemote, isRemoteError, mountMcpTools, type McpRequester, type RemoteConnection } from '@akotrulev/mcp';
import { trace, type Tracer } from '@opentelemetry/api';

import type { AiJobResult, AiJobRun, Payer } from '../api.js';
import type { Timers } from './timers.js';

const MCP_TIMEOUT_MS = 10_000;
const SUMMARY_MAX = 2_000;

export interface RunDeps {
  mcpUrl: string;
  clock: Clock;
  timers: Timers;
  logger?: Logger | undefined;
  telemetry?: unknown;
  tracer?: Tracer | undefined;
}

export interface RunJob {
  job: AiJobRun;
  plug: OwnPlug;
  /** The model's id, as reported. */
  model: string;
  payer: Payer;
  /** Scrubbed from the summary: the plug already scrubs what the vendor echoes. */
  key: string;
  /** The process is stopping: the run ends and nothing is reported; the lease recovers the job. */
  stop: AbortSignal;
}

type Ending = Pick<AiJobResult, 'outcome' | 'errorCode' | 'summary'>;
type Tokens = Pick<AiJobResult, 'inputTokens' | 'outputTokens'>;

export async function runJob(deps: RunDeps, run: RunJob): Promise<AiJobResult | null> {
  const span = (deps.tracer ?? trace.getTracer('tcms-gateway')).startSpan('gateway.job.run', {
    attributes: { payer: run.payer },
  });
  try {
    const result = await execute(deps, run);
    span.setAttribute('outcome', result?.outcome ?? 'ABANDONED');
    return result;
  } finally {
    span.end();
  }
}

async function execute(deps: RunDeps, { job, plug, model, key, stop }: RunJob): Promise<AiJobResult | null> {
  const abort = new AbortController();
  let timedOut = false;
  let unreachable = false;
  const onStop = () => abort.abort();
  if (stop.aborted) return null;
  stop.addEventListener('abort', onStop, { once: true });
  const expire = () => {
    timedOut = true;
    abort.abort();
  };
  const left = Date.parse(job.deadline) - deps.clock.now();
  if (left <= 0) expire();
  const cancelDeadline = left > 0 ? deps.timers.after(left, expire) : () => {};

  let tokens: Tokens = { inputTokens: 0, outputTokens: 0 };
  const ended = (ending: Ending): AiJobResult => ({ ...ending, model, ...tokens });
  let connection: RemoteConnection | undefined;
  try {
    connection = await connectRemote(deps.mcpUrl, {
      headers: { authorization: `Bearer ${job.credential.token}` },
      timeoutMs: MCP_TIMEOUT_MS,
    });
    // A server that stops answering mid-run ends the run: the model must not carry on without its
    // tools and have the job read as done.
    const requester: McpRequester = {
      request: async (method, params, context) => {
        try {
          return await connection!.request(method, params, context);
        } catch (error) {
          if (!abort.signal.aborted && isLost(error)) {
            unreachable = true;
            abort.abort();
          }
          throw error;
        }
      },
    };
    const tools = await mountMcpTools(requester, {
      surfaces: ['chat'],
      select: (info) => (job.tools.includes(info.name) ? {} : 'skip'),
    });

    const agent = createAgent({
      plug,
      tools,
      offerConsequential: () => true,
      governor: createGovernor({
        counters: createInMemoryCounterStore(),
        clock: deps.clock,
        limits: { run: { steps: job.maxSteps, tokens: job.maxTokens } },
      }),
      instructions: job.instructions,
      clock: deps.clock,
      payer: 'principal',
      ...(deps.logger ? { logger: deps.logger } : {}),
      ...(deps.telemetry ? { telemetry: deps.telemetry as never } : {}),
    });
    const outcome = await agent
      .run({
        principal: { kind: 'service', id: `job:${job.jobId}` },
        input: JSON.stringify(job.input),
        budget: { maxSteps: job.maxSteps, maxTokens: job.maxTokens },
        signal: abort.signal,
      })
      .result();

    const { usage } = outcome;
    tokens = { inputTokens: usage.in + usage.cacheRead + usage.cacheWrite, outputTokens: usage.out };
    if (stop.aborted) return null;
    if (timedOut) return ended({ outcome: 'FAILED', errorCode: 'run-timeout' });
    if (unreachable) return ended({ outcome: 'RETRY', errorCode: 'tools-unavailable' });

    const overLimit =
      outcome.reason === 'max_steps' ||
      outcome.reason === 'budget_exhausted' ||
      outcome.code === 'run_cap' ||
      tokens.inputTokens + tokens.outputTokens > job.maxTokens;
    if (overLimit) return ended({ outcome: 'FAILED', errorCode: 'run-limit' });

    if (outcome.reason === 'completed') {
      const summary = outcome.text.replaceAll(key, '[redacted]').slice(0, SUMMARY_MAX);
      return ended({ outcome: 'DONE', ...(summary ? { summary } : {}) });
    }
    // The model kept calling its tools wrongly: the vendor did nothing wrong and a retry would repeat it.
    if (outcome.code === 'invalid_input') return ended({ outcome: 'FAILED', errorCode: 'invalid_input' });
    const vendor = plug.refusal() ?? (outcome.reason === 'error' ? refusalOfModelError(outcome.code as never) : null);
    if (vendor === 'byo_key_rejected' || vendor === 'byo_quota_exhausted') {
      return ended({ outcome: 'KEY_REFUSED', errorCode: vendor });
    }
    return ended({ outcome: 'RETRY', errorCode: vendor ?? 'run-error' });
  } catch {
    if (stop.aborted) return null;
    if (timedOut) return ended({ outcome: 'FAILED', errorCode: 'run-timeout' });
    return ended({ outcome: 'RETRY', errorCode: 'tools-unavailable' });
  } finally {
    cancelDeadline();
    stop.removeEventListener('abort', onStop);
    await connection?.close().catch(() => {});
  }
}

/** The server did not answer, failed, or no longer takes the credential; a tool's own refusal is none of these. */
function isLost(error: unknown): boolean {
  if (!isRemoteError(error)) return false;
  const { remote } = error;
  if (remote.kind === 'network' || remote.kind === 'timeout') return true;
  return remote.kind === 'http' && (remote.status >= 500 || remote.status === 401);
}
