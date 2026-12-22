/**
 * `POST /api/assist/jobs/{jobId}/run`: a person runs a waiting job on their own key (spec `## Data flow`).
 * The answer is `202` once the job is theirs; the run goes on without the request.
 */
import { detectProvider, type ModelAllowlistEntry } from '@akotrulev/byo';
import { resolveOwnModel } from '@akotrulev/byo/node';

import { ApiError, type AiJobRun, type TcmsApi } from '../api.js';
import { sessionBearer } from '../identity.js';
import { problem, UUID } from '../problem.js';
import type { JobRunner } from './runner.js';

export const RUN_ROUTE = /^\/api\/assist\/jobs\/([^/]+)\/run$/;

export interface RunRouteDeps {
  publicUrl: string;
  api: TcmsApi;
  jobs: JobRunner;
  allowlist: readonly ModelAllowlistEntry[];
  vendorFetch?: typeof fetch | undefined;
}

export async function runRoute(deps: RunRouteDeps, request: Request, jobId: string): Promise<Response> {
  const origin = request.headers.get('origin');
  if (origin !== null && origin !== deps.publicUrl) return problem(403, 'forbidden_origin', 'Not allowed from this origin.');
  const session = sessionBearer(request);
  if (!session) return problem(401, 'unauthorized', 'Sign in first.');

  const body = (await request.json().catch(() => null)) as { projectId?: unknown } | null;
  const projectId = body?.projectId;
  if (!UUID.test(jobId) || typeof projectId !== 'string' || !UUID.test(projectId)) {
    return problem(400, 'invalid_body', 'The route takes a job id, and the body a `projectId`.');
  }

  // Everything about the key is weighed before the job is claimed: a claimed job nobody runs would
  // stay locked for the length of its lease.
  const key = request.headers.get('x-model-key')?.trim();
  if (!key) return problem(422, 'byo_key_rejected', 'Add your own model key first.');
  const own = resolveOwnModel(request, {
    enabled: true,
    allowlist: deps.allowlist,
    ...(deps.vendorFetch ? { fetch: deps.vendorFetch } : {}),
  });
  if (!own.ok || !own.value) {
    return own.ok || own.error.code !== 'byo_model_not_allowed'
      ? problem(422, 'byo_key_rejected', 'That key cannot be used.')
      : problem(403, 'byo_model_not_allowed', 'This model is not available here.');
  }
  const model = request.headers.get('x-model-id')!.trim();
  const entry = deps.allowlist.find((candidate) => candidate.id === model)!;
  // Anvil weighs the key's shape only against entries sharing a model id.
  if (detectProvider(key) !== entry.provider) return problem(422, 'byo_key_rejected', `That key is not a ${entry.provider} key.`);

  let job: AiJobRun;
  try {
    job = await deps.api.claimJob(session, projectId, jobId);
  } catch (error) {
    const status = error instanceof ApiError ? error.status : 0;
    if (status === 401) return problem(401, 'unauthorized', 'Sign in again.');
    if (status === 403) return problem(403, 'forbidden', 'Not allowed.');
    if (status === 404) return problem(404, 'not_found', 'No such job.');
    if (status === 409) return problem(409, 'job-not-claimable', 'This job is not waiting to be run.');
    return problem(503, 'unavailable', 'The job could not be started. Try again shortly.', { 'retry-after': '5' });
  }
  deps.jobs.runClaimed(job, own.value, model, key);
  return new Response(null, { status: 202, headers: { 'cache-control': 'no-store' } });
}
