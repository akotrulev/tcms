/** A staged sprint for the Ship room's and the proof map's tests. */
import { render } from '@testing-library/react';
import { createElement, type ComponentProps, type ReactNode } from 'react';
import { createTestQueryClient } from '../../test/queryClient';
import { TestProviders } from '../../test/TestProviders';
import {
  aHomeActor,
  aHomeRelease,
  aProofCase,
  aProofIssue,
  aProofTotals,
  aReleaseChange,
  aReleaseProof,
  aStack,
  aUserRef,
} from '../../test/fixtures';

export const NORA = aUserRef({ id: 'u1', displayName: 'Nora', email: 'nora@acme.test' });

const RAN = {
  runId: 'r1',
  runKey: 'TR-1',
  build: '2.4.0-118',
  executedBy: NORA,
  executedAt: '2026-12-24T16:02:00Z',
};

export const WEB = aStack({
  id: 'st1',
  name: 'Web',
  openRelease: { id: 'rel1', version: '2.4.0', targetDate: '2026-12-30', status: 'OPEN' },
});

export const API = aStack({
  id: 'st2',
  name: 'API',
  position: 1,
  openRelease: { id: 'rel9', version: '1.0', targetDate: null, status: 'OPEN' },
});

export const FAILING = aProofIssue({
  key: 'WEB-1',
  title: 'Pay by card',
  statusRole: 'DONE',
  releaseState: 'IN',
  proof: 'FAILING',
  cases: [
    aProofCase({ caseId: 'c1', caseKey: 'TC-1', title: 'A card is charged', outcome: 'PASSED', executionId: 'ex1', ...RAN }),
    aProofCase({ caseId: 'c2', caseKey: 'TC-2', title: 'A declined card', outcome: 'FAILED', executionId: 'ex2', ...RAN }),
  ],
});

export const BLOCKED = aProofIssue({
  key: 'WEB-2',
  title: 'Save the basket',
  statusRole: 'IN_REVIEW',
  blocked: true,
  proof: 'TO_TEST',
  cases: [
    aProofCase({ caseId: 'c3', caseKey: 'TC-3', title: 'The basket is kept', outcome: 'NOT_RUN' }),
    aProofCase({ caseId: 'c4', caseKey: 'TC-4', title: 'The basket is emptied', outcome: 'STALE' }),
  ],
});

export const NEW = aProofIssue({
  key: 'WEB-5',
  title: 'Gift cards',
  proof: 'TO_TEST',
  cases: [
    aProofCase({ caseId: 'c6', caseKey: 'TC-6', title: 'A gift card pays', outcome: 'BLOCKED_OR_SKIPPED' }),
  ],
});

export const NO_CASE = aProofIssue({
  key: 'WEB-3',
  title: 'Email the receipt',
  statusRole: 'WORKING',
  proof: 'NO_CASES',
});

export const PROVEN = aProofIssue({
  key: 'WEB-4',
  title: 'Show the delivery date',
  statusRole: 'DONE',
  releaseState: 'IN',
  proof: 'PROVEN',
  cases: [aProofCase({ caseId: 'c5', caseKey: 'TC-5', title: 'The date is shown', outcome: 'PASSED' })],
});

/** Served failing first, then to test, no case and proven. */
export const PROOF = aReleaseProof({
  version: '2.4.0',
  stackName: 'Web',
  targetDate: '2026-12-30',
  verdict: 'NOT_READY',
  totals: aProofTotals({
    issues: 5,
    built: 2,
    proven: 1,
    failing: 1,
    toTest: 2,
    noCases: 1,
    blocked: 1,
    cases: { total: 6, passed: 2, failed: 1, blockedOrSkipped: 1, notRun: 1, stale: 1 },
  }),
  issues: [FAILING, BLOCKED, NEW, NO_CASE, PROVEN],
});

export const READY_PROOF = aReleaseProof({
  version: '2.4.0',
  stackName: 'Web',
  verdict: 'READY',
  totals: aProofTotals({
    issues: 1,
    built: 1,
    proven: 1,
    cases: { total: 1, passed: 1, failed: 0, blockedOrSkipped: 0, notRun: 0, stale: 0 },
  }),
  issues: [PROVEN],
});

export const CHANGES = [
  aReleaseChange({
    kind: 'CASE_FAILED',
    at: '2026-12-24T16:02:00Z',
    by: aHomeActor({ user: NORA }),
    issueKey: 'WEB-1',
    caseKey: 'TC-2',
    title: 'A declined card',
  }),
  aReleaseChange({
    kind: 'ISSUE_BUILT',
    at: '2026-12-24T11:00:00Z',
    by: aHomeActor({ kind: 'PULL_REQUEST', user: null }),
    issueKey: 'WEB-4',
    title: 'Show the delivery date',
  }),
];

export const CUT_RELEASES = [
  aHomeRelease({
    releaseId: 'rel0',
    stackName: 'Web',
    version: '2.3.1',
    passed: 14,
    failed: 3,
    toTest: 2,
    inProduction: true,
  }),
  aHomeRelease({ releaseId: 'rel8', stackName: 'API', version: '0.9', toTest: 4 }),
  aHomeRelease({ releaseId: 'rel7', projectId: 'p2', stackName: 'Web', version: '7.7' }),
];

/** A component inside the router and a query client, at `route`. */
export function renderAt(node: ReactNode, route = '/projects/p1/ship-room') {
  const props = { client: createTestQueryClient(), route } as ComponentProps<typeof TestProviders>;
  return render(createElement(TestProviders, props, node));
}
