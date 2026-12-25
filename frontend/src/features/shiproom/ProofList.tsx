import type { ProofCase, ProofIssue, ReleaseProof } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeaderCell,
  TableRow,
} from '../../components/kit';
import { formatDateTime } from '../../lib/format';
import { releaseCaseOutcomeLabels } from '../../lib/labels';
import { caseName, passedOf, type PickedCase } from './proofCases';

/** Plan 051, S7: the map's rows as a table, every fact a mark carries written out. */
export function ProofList({
  proof,
  picked,
  onPick,
}: {
  proof: ReleaseProof;
  picked: PickedCase | undefined;
  onPick: (issue: ProofIssue, linked: ProofCase) => void;
}) {
  return (
    <Table data-testid="ProofMap.List">
      <TableHead>
        <TableRow>
          <TableHeaderCell>Story</TableHeaderCell>
          <TableHeaderCell>Passed</TableHeaderCell>
          <TableHeaderCell>Cases and their results</TableHeaderCell>
        </TableRow>
      </TableHead>
      <TableBody>
        {proof.issues.map((issue) => (
          <TableRow key={issue.key} data-testid="ProofMap.Row">
            <TableCell variant="title">
              <Identifier variant="muted">{issue.key}</Identifier> {issue.title}
            </TableCell>
            <TableCell>{issue.cases.length > 0 ? passedOf(issue) : '0/0'}</TableCell>
            <TableCell variant="title">
              {issue.cases.length === 0 ? (
                'No test case yet'
              ) : (
                <ul className="m-0 flex list-none flex-col gap-1 p-0">
                  {issue.cases.map((linked) => (
                    <li key={linked.caseId}>
                      <button
                        type="button"
                        aria-pressed={
                          picked?.issue.key === issue.key && picked.linked.caseId === linked.caseId
                        }
                        aria-label={caseName(linked)}
                        onClick={() => onPick(issue, linked)}
                        data-testid="ProofMap.Case"
                        className="cursor-pointer text-steel hover:underline focus-visible:outline-2 focus-visible:outline-[color:var(--color-given)] aria-pressed:font-semibold"
                      >
                        <Identifier>{linked.caseKey}</Identifier>
                      </button>{' '}
                      {linked.title} — {factsOf(linked)}
                    </li>
                  ))}
                </ul>
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

function factsOf(linked: ProofCase): string {
  return [
    releaseCaseOutcomeLabels[linked.outcome],
    linked.executedBy?.displayName,
    linked.executedAt && formatDateTime(linked.executedAt),
    linked.build && `build ${linked.build}`,
  ]
    .filter(Boolean)
    .join(' · ');
}
