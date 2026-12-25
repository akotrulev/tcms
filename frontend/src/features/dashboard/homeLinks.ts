import type { DoneItem, NeedsYouItem } from '../../api/types';

export const issuePath = (key: string) => `/issues/${encodeURIComponent(key)}`;

const projectPath = (projectId: string) => `/projects/${projectId}`;

/** A release's page, or the project's releases where the item names none. */
export const releasePath = (projectId: string, releaseId: string | null) =>
  releaseId === null
    ? `${projectPath(projectId)}/releases`
    : `${projectPath(projectId)}/releases/${releaseId}`;

export const runPath = (projectId: string, releaseId: string, runId: string) =>
  `${releasePath(projectId, releaseId)}/runs/${runId}`;

/** The screen where a waiting item is resolved. */
export function needsYouHref(item: NeedsYouItem): string {
  const { kind, projectId, releaseId, issueKey, runId, findingId } = item;
  const project = projectPath(projectId);
  const issue = issueKey === null ? `${project}/today` : issuePath(issueKey);

  switch (kind) {
    case 'VERDICT_FAILED':
    case 'ISSUE_BLOCKED':
    case 'MERGE_WAITING':
    case 'REFINEMENT_ITEMS':
    case 'REFINEMENT_QUESTION':
    case 'CASE_REVIEW':
      return issue;
    case 'RETEST':
    case 'AREA_UNOWNED':
    case 'CLOSE_BLOCKED':
      return releasePath(projectId, releaseId);
    case 'RUN_CHECK':
    case 'RUN_ASSUMPTION':
      return releaseId === null || runId === null
        ? releasePath(projectId, releaseId)
        : runPath(projectId, releaseId, runId);
    case 'FINDING':
    case 'FINDING_QUESTION':
      return releaseId === null || findingId === null
        ? releasePath(projectId, releaseId)
        : `${releasePath(projectId, releaseId)}/findings/${findingId}`;
    case 'AREA_PROPOSED':
      return `${project}/settings/classification`;
    case 'CASE_PROPOSAL':
      return `${project}/generated-cases`;
    /* A review has no address of its own; My work lists it beside what is reviewed. */
    case 'REVIEW_REQUESTED':
      return '/my-work';
    case 'AI_WAITING':
    case 'AI_FAILED':
      return `${project}/ai`;
  }
}

/** The screen of something finished, or null where the line does not say enough to open one. */
export function doneHref(item: DoneItem): string | null {
  const { kind, projectId, releaseId, issueKey, runId, testRunId, findingId } = item;

  switch (kind) {
    case 'ISSUE_DONE':
      return issueKey === null ? null : issuePath(issueKey);
    case 'RELEASE_CUT':
    case 'RELEASE_CLOSED':
      return releaseId === null ? null : releasePath(projectId, releaseId);
    case 'RUNBOOK_RUN':
      return releaseId === null || runId === null ? null : runPath(projectId, releaseId, runId);
    case 'TEST_RUN':
      return testRunId === null ? null : `${projectPath(projectId)}/runs/${testRunId}`;
    case 'FINDING_LOGGED':
      return releaseId === null || findingId === null
        ? null
        : `${releasePath(projectId, releaseId)}/findings/${findingId}`;
  }
}
