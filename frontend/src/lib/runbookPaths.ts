/** Plan 045 — the addresses of a run and of a runbook, spelled once. */

export const runPath = (projectId: string, releaseId: string, runId: string) =>
  `/projects/${projectId}/releases/${releaseId}/runs/${runId}`;

export const runbooksPath = (projectId: string) => `/projects/${projectId}/runbooks`;

/** A null `areaId` is "No area". `testId` opens that test. */
export function runbookPath(projectId: string, areaId: string | null, testId?: string): string {
  const query = testId ? `?${new URLSearchParams({ test: testId })}` : '';
  return `/projects/${projectId}/runbooks/${areaId ?? 'none'}${query}`;
}
