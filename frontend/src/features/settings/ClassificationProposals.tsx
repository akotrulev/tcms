import { useState } from 'react';

import { useAcceptAreaProposal, useAreaProposals, useDismissAreaProposal } from '../../api/queries';
import { ApiError } from '../../api/client';
import type { AreaProposal, ClassificationValue } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { Button, Input } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { plural } from '../../lib/format';

const TestId = 'Classification';

/** Area names waiting for a decision. The whole region is absent while there are none. */
export function ClassificationProposals({
  projectId,
  areas,
}: {
  projectId: string;
  /** The live areas a proposal can be mapped to. */
  areas: ClassificationValue[];
}) {
  const proposals = useAreaProposals(projectId);
  const canDecide = useCan(projectId).can('project:settings');

  const nothingToShow = proposals.data ? proposals.data.length === 0 : !proposals.isError;
  if (nothingToShow) return null;

  return (
    <section className="mb-7 max-w-[960px]" aria-labelledby="proposed-areas">
      <h2
        id="proposed-areas"
        className="mb-2 border-b border-line pb-2 font-mono text-[11px] font-semibold uppercase tracking-[.08em] text-ink-3"
      >
        Proposed areas
      </h2>
      <DataRegion
        testId={`${TestId}.Proposals`}
        state={{ ...proposals, refetch: () => void proposals.refetch() }}
      >
        {(rows) => (
          <ul className="m-0 flex list-none flex-col p-0" data-testid={`${TestId}.ProposalList`}>
            {rows.map((proposal) => (
              <ProposalRow
                key={proposal.name}
                projectId={projectId}
                proposal={proposal}
                areas={areas}
                canDecide={canDecide}
              />
            ))}
          </ul>
        )}
      </DataRegion>
    </section>
  );
}

function ProposalRow({
  projectId,
  proposal,
  areas,
  canDecide,
}: {
  projectId: string;
  proposal: AreaProposal;
  areas: ClassificationValue[];
  canDecide: boolean;
}) {
  const [name, setName] = useState(proposal.name);
  const accept = useAcceptAreaProposal(projectId);
  const dismiss = useDismissAreaProposal(projectId);
  const deciding = accept.isPending || dismiss.isPending;

  const refusal =
    accept.error instanceof ApiError && accept.error.fieldErrors
      ? Object.values(accept.error.fieldErrors).flat().join(' ')
      : undefined;

  const add = () => {
    const corrected = name.trim();
    accept.mutate(
      corrected && corrected !== proposal.name
        ? { name: proposal.name, newName: corrected }
        : { name: proposal.name },
    );
  };

  return (
    <li className="flex flex-wrap items-center gap-2 py-1.5 text-[13px]" data-testid={`${TestId}.Proposal`}>
      {canDecide ? (
        <Input
          value={name}
          onChange={(event) => setName(event.target.value)}
          aria-label={`Name for proposed area ${proposal.name}`}
          aria-invalid={!!refusal}
          aria-describedby={refusal ? `proposal-error-${proposal.name}` : undefined}
          data-testid={`${TestId}.ProposalName`}
          className="h-8 w-[240px]"
        />
      ) : (
        <span className="text-ink-2">{proposal.name}</span>
      )}
      <span className="min-w-0 flex-1 text-ink-4">{plural(proposal.issueCount, 'issue')}</span>
      {canDecide && (
        <>
          <Button
            size="sm"
            variant="primary"
            disabled={deciding}
            onClick={add}
            aria-label={`Add ${proposal.name}`}
            data-testid={`${TestId}.ProposalAcceptButton`}
          >
            Add
          </Button>
          {areas.length > 0 && (
            <NativeSelect
              value=""
              disabled={deciding}
              onChange={(event) =>
                accept.mutate({ name: proposal.name, areaId: event.target.value })
              }
              aria-label={`Use an existing area for ${proposal.name}`}
              data-testid={`${TestId}.ProposalMapSelect`}
              className="h-8 w-[180px]"
            >
              <option value="" disabled>
                Use existing…
              </option>
              {areas.map((area) => (
                <option key={area.id} value={area.id}>
                  {area.name}
                </option>
              ))}
            </NativeSelect>
          )}
          <Button
            size="sm"
            variant="quiet"
            disabled={deciding}
            onClick={() => dismiss.mutate(proposal.name)}
            aria-label={`Dismiss ${proposal.name}`}
            data-testid={`${TestId}.ProposalDismissButton`}
          >
            Dismiss
          </Button>
        </>
      )}
      {refusal && (
        <p
          id={`proposal-error-${proposal.name}`}
          role="alert"
          className="m-0 w-full text-[12px] text-[color:var(--color-failed)]"
        >
          {refusal}
        </p>
      )}
    </li>
  );
}
