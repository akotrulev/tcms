import { Link as RouterLink } from 'react-router-dom';

import type { ProofCase, ProofIssue, ReleaseProof } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { OutcomeMark } from './OutcomeMark';
import { caseName, passedOf, type PickedCase } from './proofCases';
import { storyPath } from './shipPaths';

/**
 * Plan 051, S7: one row per story and one mark per linked case, in the order the read serves them,
 * which is failing stories first.
 */
export function ProofGrid({
  proof,
  picked,
  onPick,
}: {
  proof: ReleaseProof;
  picked: PickedCase | undefined;
  onPick: (issue: ProofIssue, linked: ProofCase) => void;
}) {
  return (
    <ul data-testid="ProofMap.Grid" className="m-0 list-none border-t border-line p-0">
      {proof.issues.map((issue) => (
        <li
          key={issue.key}
          data-testid="ProofMap.Row"
          className="flex flex-wrap items-center gap-x-4 gap-y-2 border-b border-line px-1 py-2.5"
        >
          <div className="max-w-[320px] min-w-0 flex-[1_1_240px]">
            <Identifier variant="muted">{issue.key}</Identifier>
            <p className="m-0 truncate text-[13px] text-ink" title={issue.title}>
              {issue.title}
            </p>
          </div>
          <div className="flex min-w-0 flex-[999_1_220px] flex-wrap items-center gap-1.5">
            {issue.cases.map((linked) => {
              const selected =
                picked?.issue.key === issue.key && picked.linked.caseId === linked.caseId;
              return (
                <button
                  key={linked.caseId}
                  type="button"
                  aria-pressed={selected}
                  aria-label={caseName(linked)}
                  title={caseName(linked)}
                  onClick={() => onPick(issue, linked)}
                  data-testid="ProofMap.Case"
                  className="cursor-pointer rounded-md p-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)] aria-pressed:outline-2 aria-pressed:outline-offset-2 aria-pressed:outline-ink"
                >
                  <OutcomeMark outcome={linked.outcome} />
                </button>
              );
            })}
            {issue.cases.length === 0 && (
              <>
                <span className="text-[12px] font-medium text-[color:var(--color-warning)]">
                  No test case yet
                </span>
                <RouterLink
                  to={storyPath(proof.projectId, proof.stackId, issue.key)}
                  aria-label={`Write one for ${issue.key}`}
                  className="text-[12px] text-steel no-underline hover:underline"
                >
                  Write one
                </RouterLink>
              </>
            )}
          </div>
          {issue.cases.length > 0 && (
            <span className="w-16 text-right font-mono text-[12px] font-medium text-ink-2">
              {passedOf(issue)}
              <span className="sr-only"> passed</span>
            </span>
          )}
        </li>
      ))}
    </ul>
  );
}
