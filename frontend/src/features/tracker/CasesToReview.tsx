/**
 * Plan 047, S1 — what waits for a person on an issue: suggested existing cases and proposed new
 * ones. Accepting a suggestion links its case; accepting a proposal creates the case and then adds it
 * to the issue's links.
 */
import { useState } from 'react';
import { Link as RouterLink, useLocation } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import { ApiError } from '../../api/client';
import {
  useAcceptProposal,
  useAddIssueTestCases,
  useAiProposal,
  useCaseSuggestions,
  useDecideCaseSuggestion,
  useIssueProposals,
  useRejectProposal,
} from '../../api/queries';
import type { AiProposalSummary, CaseSuggestion } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { plural } from '../../lib/format';
import { refusalText } from '../../lib/refusalText';

const TEST_ID = 'Story.LinkedCases';

interface RowContext {
  projectId: string;
  issueKey: string;
  /** Called once a row is decided, to put focus somewhere that outlives it. */
  onDecided: () => void;
}

export function CasesToReview(context: RowContext) {
  const suggestions = useCaseSuggestions(context.issueKey);
  const proposals = useIssueProposals(context.projectId, context.issueKey);

  const data =
    suggestions.data && proposals.data
      ? { suggestions: suggestions.data, proposals: proposals.data.items }
      : undefined;
  const isError = suggestions.isError || proposals.isError;
  if (data && !isError && data.suggestions.length + data.proposals.length === 0) return null;

  return (
    <section aria-labelledby={`${TEST_ID}.ReviewHeading`} className="mb-4">
      <h3
        id={`${TEST_ID}.ReviewHeading`}
        className="m-0 mb-2 text-[11px] font-semibold tracking-[.08em] text-ink-3 uppercase"
      >
        To review
      </h3>
      <DataRegion
        testId={`${TEST_ID}.Review`}
        state={{
          data,
          isPending: suggestions.isPending || proposals.isPending,
          isError,
          error: suggestions.error ?? proposals.error,
          isFetching: suggestions.isFetching || proposals.isFetching,
          dataUpdatedAt: Math.min(suggestions.dataUpdatedAt, proposals.dataUpdatedAt),
          refetch: () => {
            void suggestions.refetch();
            void proposals.refetch();
          },
        }}
      >
        {(waiting) => (
          <ul className="m-0 flex list-none flex-col gap-2 p-0">
            {waiting.suggestions.map((suggestion) => (
              <SuggestedRow key={suggestion.id} suggestion={suggestion} {...context} />
            ))}
            {waiting.proposals.map((proposal) => (
              <ProposedRow key={proposal.id} proposal={proposal} {...context} />
            ))}
          </ul>
        )}
      </DataRegion>
    </section>
  );
}

const ROW = 'flex flex-col gap-1.5 rounded-md border border-line p-2.5';
const REASON = 'm-0 text-[12.5px] leading-[1.55] text-ink-3';

function SuggestedRow({
  suggestion,
  projectId,
  issueKey,
  onDecided,
}: RowContext & { suggestion: CaseSuggestion }) {
  const decide = useDecideCaseSuggestion(projectId, issueKey);
  const announce = useAnnounce();

  const press = (decision: 'accept' | 'reject') =>
    decide.mutate(
      { suggestionId: suggestion.id, decision },
      {
        onSuccess: () => {
          announce(
            decision === 'accept' ? `Linked ${suggestion.caseKey}` : `Rejected ${suggestion.caseKey}`,
          );
          onDecided();
        },
      },
    );

  return (
    <li className={ROW} data-testid={`${TEST_ID}.ReviewRow`}>
      <div className="flex flex-wrap items-center gap-2">
        <Identifier variant="muted">{suggestion.caseKey}</Identifier>
        <RouterLink
          to={`/projects/${projectId}/cases/${suggestion.caseId}`}
          data-testid={`${TEST_ID}.ReviewRow.Title`}
          className="min-w-0 flex-1 text-[13px] font-medium text-ink no-underline hover:text-steel hover:underline"
        >
          {suggestion.caseTitle}
        </RouterLink>
      </div>
      <p className={REASON}>{suggestion.reason}</p>
      <PermissionGate projectId={projectId} permission="issue:write">
        {({ allowed, reason }) => (
          <div className="flex gap-2">
            <Button
              size="sm"
              variant="primary"
              disabled={!allowed || decide.isPending}
              title={allowed ? undefined : reason}
              aria-label={`Accept ${suggestion.caseKey}`}
              onClick={() => press('accept')}
              data-testid={`${TEST_ID}.Accept`}
            >
              Accept
            </Button>
            <Button
              size="sm"
              disabled={!allowed || decide.isPending}
              title={allowed ? undefined : reason}
              aria-label={`Reject ${suggestion.caseKey}`}
              onClick={() => press('reject')}
              data-testid={`${TEST_ID}.Reject`}
            >
              Reject
            </Button>
          </div>
        )}
      </PermissionGate>
    </li>
  );
}

function ProposedRow({
  proposal,
  projectId,
  issueKey,
  onDecided,
}: RowContext & { proposal: AiProposalSummary }) {
  const accept = useAcceptProposal(projectId);
  const link = useAddIssueTestCases(projectId);
  const reject = useRejectProposal(projectId);
  const announce = useAnnounce();
  const { pathname, search } = useLocation();
  const [showSteps, setShowSteps] = useState(false);
  const busy = accept.isPending || link.isPending || reject.isPending;
  const stepsId = `${TEST_ID}.Steps.${proposal.id}`;

  const acceptAndLink = async () => {
    try {
      const created = await accept.mutateAsync({ proposalId: proposal.id });
      await link.mutateAsync({ key: issueKey, input: { caseIds: [created.id] } });
      announce(`Created and linked ${created.key}`);
      onDecided();
    } catch {
      /* A refused accept is drawn on the row; a failed link is announced by the query client. */
    }
  };

  return (
    <li className={ROW} data-testid={`${TEST_ID}.ReviewRow`}>
      <span className="text-[13px] font-medium text-ink">New case: {proposal.title}</span>
      {proposal.reason && <p className={REASON}>{proposal.reason}</p>}
      <div className="flex flex-wrap items-center gap-2">
        <PermissionGate projectId={projectId} permission="case:create">
          {({ allowed, reason }) => (
            <>
              <Button
                size="sm"
                variant="primary"
                disabled={!allowed || busy}
                title={allowed ? undefined : reason}
                aria-label={`Accept “${proposal.title}”`}
                onClick={() => void acceptAndLink()}
                data-testid={`${TEST_ID}.Accept`}
              >
                Accept
              </Button>
              {allowed ? (
                <Button size="sm" asChild>
                  <RouterLink
                    to={`/projects/${projectId}/cases/new?proposal=${proposal.id}`}
                    state={{ from: `${pathname}${search}` }}
                    aria-label={`Edit “${proposal.title}”`}
                    data-testid={`${TEST_ID}.Edit`}
                  >
                    Edit
                  </RouterLink>
                </Button>
              ) : (
                <Button size="sm" disabled title={reason} data-testid={`${TEST_ID}.Edit`}>
                  Edit
                </Button>
              )}
              <Button
                size="sm"
                disabled={!allowed || busy}
                title={allowed ? undefined : reason}
                aria-label={`Reject “${proposal.title}”`}
                onClick={() =>
                  reject.mutate(
                    { proposalId: proposal.id, note: null },
                    {
                      onSuccess: () => {
                        announce(`Rejected ${proposal.title}`);
                        onDecided();
                      },
                    },
                  )
                }
                data-testid={`${TEST_ID}.Reject`}
              >
                Reject
              </Button>
            </>
          )}
        </PermissionGate>
        <Button
          size="sm"
          variant="quiet"
          aria-expanded={showSteps}
          aria-controls={stepsId}
          onClick={() => setShowSteps((shown) => !shown)}
          data-testid={`${TEST_ID}.ReviewRow.Steps`}
        >
          {showSteps ? 'Hide steps' : `Show ${plural(proposal.stepCount, 'step')}`}
        </Button>
      </div>
      <div id={stepsId}>
        {showSteps && <ProposedSteps projectId={projectId} proposalId={proposal.id} />}
      </div>
      <Refusal error={accept.error ?? reject.error} />
    </li>
  );
}

function ProposedSteps({ projectId, proposalId }: { projectId: string; proposalId: string }) {
  const proposal = useAiProposal(projectId, proposalId);

  return (
    <DataRegion
      testId={`${TEST_ID}.ProposedSteps`}
      state={{ ...proposal, refetch: () => void proposal.refetch() }}
    >
      {(row) =>
        row.testCase ? (
          <ol className="m-0 pl-5 text-[12.5px] leading-[1.6] text-ink-2">
            {(row.testCase.steps ?? []).map((step, index) => (
              <li key={index}>
                {step.action}
                {step.expectedResult && <span className="text-ink-4"> → {step.expectedResult}</span>}
              </li>
            ))}
          </ol>
        ) : (
          <p className={REASON}>This proposal can no longer be read as a test case. Reject it.</p>
        )
      }
    </DataRegion>
  );
}

/** A decision the server refused: its field errors, when the case no longer validates. */
function Refusal({ error }: { error: Error | null }) {
  if (!error) return null;
  const fields = error instanceof ApiError ? Object.entries(error.fieldErrors ?? {}) : [];

  return (
    <Banner tone="warn" data-testid={`${TEST_ID}.Refused`}>
      <span role="alert">
        {fields.length > 0
          ? `This case cannot be created as it stands. ${fields
              .map(([field, messages]) => `${field}: ${messages.join(' ')}`)
              .join(' ')} Edit it.`
          : refusalText(error)}
      </span>
    </Banner>
  );
}
