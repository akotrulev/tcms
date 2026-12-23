/** Plan 046 — the addresses of a release's findings, spelled once. */

export const findingsPath = (projectId: string, releaseId: string) =>
  `/projects/${projectId}/releases/${releaseId}/findings`;

export const findingPath = (projectId: string, releaseId: string, findingId: string) =>
  `${findingsPath(projectId, releaseId)}/${findingId}`;
