import type { ProofCase, ProofIssue, ReleaseProof } from '../../api/types';
import { releaseCaseOutcomeLabels } from '../../lib/labels';

export interface PickedCase {
  issue: ProofIssue;
  linked: ProofCase;
}

/**
 * The case the address names. One case may prove several stories, so `storyKey` says which row it was
 * picked in; without it, or with a story that does not hold the case, the first row is meant.
 */
export function pickedCase(
  proof: ReleaseProof,
  caseId: string | null,
  storyKey: string | null,
): PickedCase | undefined {
  const holding = proof.issues.flatMap((issue) =>
    issue.cases.filter((linked) => linked.caseId === caseId).map((linked) => ({ issue, linked })),
  );
  return holding.find((row) => row.issue.key === storyKey) ?? holding[0];
}

export function isSharedCase(proof: ReleaseProof, caseId: string): boolean {
  return proof.issues.filter((issue) => issue.cases.some((row) => row.caseId === caseId)).length > 1;
}

/** A mark's accessible name: the case and its result. */
export function caseName(linked: ProofCase): string {
  return `${linked.caseKey}, ${releaseCaseOutcomeLabels[linked.outcome]}`;
}

export function passedOf(issue: ProofIssue): string {
  const passed = issue.cases.filter((linked) => linked.outcome === 'PASSED').length;
  return `${passed}/${issue.cases.length}`;
}
