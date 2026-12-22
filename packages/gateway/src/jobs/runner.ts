/**
 * The server agent's poll loop, and the report of every run.
 *
 * `concurrency` bounds the server agent's runs. A run a person starts is not queued behind them: its
 * lease and its deadline began when it was claimed.
 */
import { detectProvider, type ModelAllowlistEntry, type OwnPlug } from '@akotrulev/byo';
import { resolveOwnModel } from '@akotrulev/byo/node';

import { ApiError, type AiJobClaimed, type AiJobResult, type AiJobRun, type TcmsApi } from '../api.js';
import { runJob, type RunDeps } from './run.js';

export const POLL_MS = 5_000;
/** The waits before the second and third try of a report; after that the lease recovers the job. */
export const REPORT_RETRY_MS: readonly number[] = [1_000, 5_000];

export interface RunnerDeps extends RunDeps {
  api: TcmsApi;
  secret: string;
  concurrency: number;
  allowlist: readonly ModelAllowlistEntry[];
  vendorFetch?: typeof fetch | undefined;
}

export interface JobRunner {
  /** Starts asking for the server agent's jobs. */
  start(): void;
  /** Ends every run without reporting it, and stops asking. */
  stop(): Promise<void>;
  /** A job the person has already claimed, run on their plug. Returns at once. */
  runClaimed(job: AiJobRun, plug: OwnPlug, model: string, key: string): void;
}

export function createJobRunner(deps: RunnerDeps): JobRunner {
  const stopping = new AbortController();
  const running = new Set<Promise<void>>();
  let serverRuns = 0;
  let cancelPoll: (() => void) | undefined;
  let polling: Promise<void> | undefined;
  // Cleared by `poll` itself, in the same step that decides not to set a timer: a run ending then
  // must not find the loop still marked as asking, or nothing would ever ask again.
  let asking = false;
  let started = false;

  const track = (work: Promise<void>) => {
    running.add(work);
    void work.finally(() => running.delete(work));
  };

  async function report(leaseId: string, result: AiJobResult): Promise<void> {
    for (let attempt = 0; !stopping.signal.aborted; attempt += 1) {
      try {
        await deps.api.reportResult(deps.secret, leaseId, result);
        deps.logger?.info({ event: 'gateway.job.reported', leaseId, outcome: result.outcome });
        return;
      } catch (error) {
        const status = error instanceof ApiError ? error.status : 0;
        const wait = REPORT_RETRY_MS[attempt];
        // A 409 is a cancelled job and a 404 an unknown or expired lease: asking again changes nothing.
        if (wait === undefined || (status >= 400 && status < 500 && status !== 429)) {
          deps.logger?.warn({ event: 'gateway.job.report_dropped', leaseId, outcome: result.outcome, status });
          return;
        }
        await new Promise<void>((resolve) => {
          const done = () => {
            cancel();
            stopping.signal.removeEventListener('abort', done);
            resolve();
          };
          const cancel = deps.timers.after(wait, done);
          stopping.signal.addEventListener('abort', done, { once: true });
        });
      }
    }
  }

  async function perform(job: AiJobRun, plug: OwnPlug, model: string, key: string, payer: 'PERSON' | 'SERVER_AGENT') {
    const result = await runJob(deps, { job, plug, model, key, payer, stop: stopping.signal });
    if (result) await report(job.leaseId, result);
  }

  /** The claim's key on the claim's model, or the outcome that says why it cannot be used. */
  async function performClaimed(claim: AiJobClaimed): Promise<void> {
    const refuse = (outcome: AiJobResult['outcome'], errorCode: string) =>
      report(claim.leaseId, { outcome, errorCode, model: claim.model, inputTokens: 0, outputTokens: 0 });
    const listed = deps.allowlist.some((entry) => entry.id === claim.model && entry.provider === claim.provider);
    if (!listed) return refuse('FAILED', 'byo_model_not_allowed');
    // A key of another vendor is never sent to this one.
    if (detectProvider(claim.apiKey) !== claim.provider) return refuse('KEY_REFUSED', 'byo_key_rejected');
    const own = resolveOwnModel(
      new Request('http://jobs.invalid', { headers: { 'x-model-key': claim.apiKey, 'x-model-id': claim.model } }),
      { enabled: true, allowlist: deps.allowlist, ...(deps.vendorFetch ? { fetch: deps.vendorFetch } : {}) },
    );
    if (!own.ok || !own.value) return refuse('KEY_REFUSED', 'byo_key_rejected');
    await perform(claim, own.value, claim.model, claim.apiKey, 'SERVER_AGENT');
  }

  /** Claims while there is a free slot and a job; then waits. */
  async function poll(): Promise<void> {
    asking = true;
    cancelPoll?.();
    cancelPoll = undefined;
    while (!stopping.signal.aborted && serverRuns < deps.concurrency) {
      let claim: AiJobClaimed | null;
      try {
        claim = await deps.api.claimNextJob(deps.secret);
      } catch (error) {
        deps.logger?.warn({ event: 'gateway.job.claim_failed', status: error instanceof ApiError ? error.status : 0 });
        break;
      }
      if (!claim) break;
      serverRuns += 1;
      track(
        performClaimed(claim)
          .catch(() => {
            deps.logger?.error({ event: 'gateway.job.failed' });
          })
          .finally(() => {
            serverRuns -= 1;
            wake();
          }),
      );
    }
    // With every slot taken, the end of a run asks next.
    if (!stopping.signal.aborted && serverRuns < deps.concurrency) cancelPoll = deps.timers.after(POLL_MS, wake);
    asking = false;
  }

  function wake(): void {
    if (!started || asking || stopping.signal.aborted) return;
    polling = poll();
  }

  return {
    start() {
      started = true;
      wake();
    },
    async stop() {
      stopping.abort();
      cancelPoll?.();
      await polling;
      await Promise.all(running);
    },
    runClaimed(job, plug, model, key) {
      track(
        perform(job, plug, model, key, 'PERSON').catch(() => {
          deps.logger?.error({ event: 'gateway.job.failed' });
        }),
      );
    },
  };
}
