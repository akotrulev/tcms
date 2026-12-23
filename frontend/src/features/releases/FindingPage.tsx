/**
 * Plan 046, S3 — one finding: the report read and edited in place, its files, its notes, and what can be
 * done with it while it is open. `findings/new?runId=&testId=` writes one from a run.
 */
import { useRef, useState, type FormEvent, type ReactNode, type RefObject } from 'react';
import { Link as RouterLink, useParams } from 'react-router-dom';
import {
  useAssignFinding,
  useClearVerdict,
  useFinding,
  useProjectMembers,
  useRecordVerdict,
  useReleaseContents,
  useReopenFinding,
  useRunbookRun,
  useStacks,
  useUpdateFinding,
} from '../../api/queries';
import type { Finding, ReleaseContents, ReleaseIssue, UserRef } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { useCan } from '../../auth/useCan';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { findingPath } from '../../lib/findingPaths';
import { formatDateTime } from '../../lib/format';
import {
  findingCloseReasonLabels,
  findingMissingLabels,
  findingOutcomeLabels,
  priorityLabels,
} from '../../lib/labels';
import { runPath } from '../../lib/runbookPaths';
import { CloseFindingDialog, RuleBugDialog, type FindingDialogProps } from './FindingDialogs';
import { DraftFiles, FindingFiles } from './FindingFiles';
import { FindingNotes } from './FindingNotes';
import {
  changedParts,
  findingRefusal,
  isFindingChanged,
  reportOf,
  valuesOf,
  type ReportValues,
} from './findingReport';
import { FindingReportForm, type ChangeReport } from './FindingReportForm';
import { FindingReportView } from './FindingReportView';
import { FindingKindMark, FindingStatusMark, IncompleteMark } from './IssueFindings';
import { TheirChanges } from './TheirChanges';
import { useFocusFirstError } from './useFocusFirstError';
import { useFocusOnClose } from './useFocusOnClose';
import { BackLinks, Failure } from './findingPageParts';
import { TEST_ID, fieldErrorsOf, useDrafts } from './findingPageState';
import { NewFinding } from './NewFinding';
import { VerdictDrawer } from './VerdictDrawer';
import { VerifyFindingDialog } from './VerifyFindingDialog';

export function FindingPage() {
  const { projectId = '', releaseId = '', findingId = '' } = useParams();

  /* Another finding is another page: nothing typed on this one follows it. */
  return findingId === 'new' ? (
    <NewFinding key={releaseId} projectId={projectId} releaseId={releaseId} />
  ) : (
    <OneFinding
      key={`${releaseId}:${findingId}`}
      projectId={projectId}
      releaseId={releaseId}
      findingId={findingId}
    />
  );
}

function OneFinding({
  projectId,
  releaseId,
  findingId,
}: {
  projectId: string;
  releaseId: string;
  findingId: string;
}) {
  const finding = useFinding(releaseId, findingId);
  const contents = useReleaseContents(releaseId);
  const data = finding.data;
  const page = useRef<HTMLDivElement>(null);

  return (
    <div ref={page} tabIndex={-1}>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title={data ? `Finding ${data.number}: ${data.title}` : 'Finding'}
        documentTitle={data ? `Finding ${data.number}` : 'Finding'}
        actions={<BackLinks projectId={projectId} releaseId={releaseId} />}
      />
      <DataRegion
        testId={`${TEST_ID}.Content`}
        state={{
          data: data && contents.data ? { finding: data, contents: contents.data } : undefined,
          isPending: finding.isPending || contents.isPending,
          isError: finding.isError || contents.isError,
          error: finding.error ?? contents.error,
          isFetching: finding.isFetching,
          dataUpdatedAt: finding.dataUpdatedAt,
          refetch: () => {
            void finding.refetch();
            void contents.refetch();
          },
        }}
      >
        {(loaded) => (
          <FindingRecord
            projectId={projectId}
            releaseId={releaseId}
            finding={loaded.finding}
            contents={loaded.contents}
            page={page}
          />
        )}
      </DataRegion>
    </div>
  );
}

type Asked = 'verify' | 'verdict' | 'rule' | 'notABug' | 'close';

function FindingRecord({
  projectId,
  releaseId,
  finding,
  contents,
  page,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  contents: ReleaseContents;
  page: RefObject<HTMLDivElement | null>;
}) {
  const gate = useCan(projectId);
  const stacks = useStacks(projectId, { includeArchived: true });
  const run = useRunbookRun(releaseId, finding.runId);
  const [asked, setAsked] = useState<Asked | null>(null);
  const opener = useRef<HTMLElement | null>(null);
  /* Set as the verify dialog gives way to the verdict drawer, which takes the focus itself. */
  const handingOver = useRef(false);
  const disabledReason = gate.reason('project:contribute');
  const foundIn = contents.issues.find((issue) => issue.key === finding.foundInKey);

  const stackName = (id: string) =>
    stacks.data?.find((stack) => stack.id === id)?.name ?? 'Unknown stack';
  const cited = finding.testId
    ? run.data?.results.find((result) => result.testId === finding.testId)?.attachments
    : [];
  const citedIds =
    finding.testId && !run.data ? undefined : new Set((cited ?? []).map((file) => file.id));

  const ask = (what: Asked, from: HTMLElement) => {
    opener.current = from;
    setAsked(what);
  };
  const dialog: FindingDialogProps = {
    projectId,
    releaseId,
    finding,
    stackName,
    onClose: () => setAsked(null),
    onCloseAutoFocus: (event) => {
      event.preventDefault();
      if (handingOver.current) {
        handingOver.current = false;
        return;
      }
      (opener.current?.isConnected ? opener.current : page.current)?.focus();
    },
  };

  return (
    <div className="mb-4 flex flex-col gap-3">
      {contents.status === 'CLOSED' && (
        <Banner tone="neutral" data-testid={`${TEST_ID}.ClosedBanner`}>
          <span>
            The release is closed. The finding can still be completed, ruled, closed or logged.
          </span>
        </Banner>
      )}

      {!gate.pending && (
        <Actions
          projectId={projectId}
          releaseId={releaseId}
          finding={finding}
          disabledReason={disabledReason}
          onAsk={ask}
        />
      )}

      <Outcome projectId={projectId} finding={finding} />

      {finding.status === 'OPEN' && finding.missing.length > 0 && (
        <div
          className="rounded-xl border border-line bg-panel px-4 py-3 text-[12.5px] text-ink-2"
          data-testid={`${TEST_ID}.MissingList`}
        >
          <p className="m-0 font-semibold text-ink">
            <IncompleteMark />
          </p>
          <ul className="my-1 pl-5">
            {finding.missing.map((part) => (
              <li key={part}>{findingMissingLabels[part]}</li>
            ))}
          </ul>
          <p className="m-0 text-ink-3">It cannot be verified until these are there.</p>
        </div>
      )}

      <Facts
        projectId={projectId}
        releaseId={releaseId}
        finding={finding}
        disabledReason={disabledReason}
      />

      <Report
        projectId={projectId}
        releaseId={releaseId}
        finding={finding}
        contents={contents}
        stacks={stacks.data ?? []}
        stackName={stackName}
        disabledReason={disabledReason}
        permissionKnown={!gate.pending}
      />

      <FindingFiles
        projectId={projectId}
        releaseId={releaseId}
        finding={finding}
        citedIds={citedIds}
        removable={finding.status !== 'LOGGED' && contents.status !== 'CLOSED'}
      />

      <FindingNotes
        projectId={projectId}
        releaseId={releaseId}
        finding={finding}
        run={run.data}
        disabledReason={disabledReason}
      />

      {asked === 'verify' && (
        <VerifyFindingDialog
          {...dialog}
          contents={contents}
          onRecordVerdict={() => {
            handingOver.current = true;
            setAsked('verdict');
          }}
        />
      )}
      {asked === 'verdict' && foundIn && (
        <FoundInVerdict
          projectId={projectId}
          releaseId={releaseId}
          release={contents}
          issue={foundIn}
          fallback={page}
          onClose={() => setAsked(null)}
        />
      )}
      {asked === 'rule' && <RuleBugDialog {...dialog} />}
      {(asked === 'close' || asked === 'notABug') && (
        <CloseFindingDialog {...dialog} notABug={asked === 'notABug'} />
      )}
    </div>
  );
}

/** The release page's verdict drawer, on the found-in issue of a finding just logged as a new bug. */
function FoundInVerdict({
  projectId,
  releaseId,
  release,
  issue,
  fallback,
  onClose,
}: {
  projectId: string;
  releaseId: string;
  release: ReleaseContents;
  issue: ReleaseIssue;
  fallback: RefObject<HTMLDivElement | null>;
  onClose: () => void;
}) {
  const record = useRecordVerdict(projectId, releaseId);
  const clear = useClearVerdict(projectId, releaseId);

  return (
    <VerdictDrawer
      projectId={projectId}
      releaseId={releaseId}
      release={release}
      issue={issue}
      saving={record.isPending || clear.isPending}
      onRecord={(input) => record.mutateAsync({ key: issue.key, input })}
      onClear={(replaces) => clear.mutateAsync({ key: issue.key, replaces })}
      onClose={onClose}
      opener={null}
      fallback={fallback}
    />
  );
}

/** What may be done with it now: decided while open, reopened afterwards where the server allows. */
function Actions({
  projectId,
  releaseId,
  finding,
  disabledReason,
  onAsk,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  disabledReason: string | undefined;
  onAsk: (what: Asked, from: HTMLElement) => void;
}) {
  const reopen = useReopenFinding(projectId, releaseId, finding.id);
  const reopenable =
    finding.status === 'CLOSED'
    || (finding.status === 'LOGGED' && (finding.outcome === 'EXISTING' || !finding.issueKey));
  const disabled = disabledReason !== undefined;
  const action = (what: Asked, label: string, testId: string) => (
    <Button
      size="sm"
      disabled={disabled}
      title={disabledReason}
      onClick={(event) => onAsk(what, event.currentTarget)}
      data-testid={`${TEST_ID}.${testId}`}
    >
      {label}
    </Button>
  );

  if (finding.status !== 'OPEN' && !reopenable) return null;

  return (
    <div className="flex flex-wrap items-center gap-2">
      {finding.status === 'OPEN' && finding.kind === 'BUG' && (
        <Button
          size="sm"
          variant="primary"
          disabled={disabled}
          title={disabledReason}
          onClick={(event) => onAsk('verify', event.currentTarget)}
          data-testid={`${TEST_ID}.VerifyButton`}
        >
          Verify and log
        </Button>
      )}
      {finding.status === 'OPEN' && finding.kind === 'QUESTION' && (
        <>
          {action('rule', 'It is a bug', 'RuleBugButton')}
          {action('notABug', 'Not a bug', 'NotABugButton')}
        </>
      )}
      {finding.status === 'OPEN' && action('close', 'Close', 'CloseButton')}
      {reopenable && (
        <Button
          size="sm"
          disabled={disabled || reopen.isPending}
          title={disabledReason}
          aria-busy={reopen.isPending}
          onClick={() => reopen.mutate(finding.rowVersion)}
          data-testid={`${TEST_ID}.ReopenButton`}
        >
          {reopen.isPending ? 'Reopening…' : 'Reopen'}
        </Button>
      )}
      {reopen.error && (
        <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
          {findingRefusal(reopen.error)}
        </p>
      )}
    </div>
  );
}

/** Who decided what: the ruling, the verification and the close. */
function Outcome({ projectId, finding }: { projectId: string; finding: Finding }) {
  const { ruledBy, ruledAt, verifiedBy, verifiedAt, closedBy, closedAt, outcome, closeReason } =
    finding;
  if (!ruledBy && !verifiedBy && !closedBy) return null;
  const ruledNotABug = finding.kind === 'QUESTION' && closeReason === 'NOT_A_BUG';

  return (
    <div
      className="flex flex-col gap-1 rounded-xl border border-line bg-panel px-4 py-3 text-[12.5px] text-ink-2"
      data-testid={`${TEST_ID}.Outcome`}
    >
      {ruledBy && (
        <p className="m-0">{`Ruled a bug by ${ruledBy.displayName} on ${formatDateTime(ruledAt)}.`}</p>
      )}
      {verifiedBy && (
        <p className="m-0">
          {`Verified by ${verifiedBy.displayName} on ${formatDateTime(verifiedAt)}.`}
          {outcome && ` ${findingOutcomeLabels[outcome]}`}
          {finding.issueKey && (
            <>
              {': '}
              <IssueLink issueKey={finding.issueKey} />
            </>
          )}
        </p>
      )}
      {closedBy && (
        <>
          <p className="m-0">
            {ruledNotABug
              ? 'Ruled not a bug'
              : `Closed as ${closeReason ? findingCloseReasonLabels[closeReason].toLowerCase() : 'done'}`}
            {` by ${closedBy.displayName} on ${formatDateTime(closedAt)}.`}
          </p>
          {finding.closeNote && <p className="m-0 whitespace-pre-wrap">{finding.closeNote}</p>}
          {finding.duplicateOf && (
            <p className="m-0">
              {'Duplicate of '}
              <RouterLink
                to={findingPath(projectId, finding.duplicateOf.releaseId, finding.duplicateOf.id)}
                data-testid={`${TEST_ID}.DuplicateLink`}
                className="text-steel no-underline hover:underline"
              >
                {`#${finding.duplicateOf.number} ${finding.duplicateOf.title}`}
              </RouterLink>
            </p>
          )}
        </>
      )}
    </div>
  );
}

function IssueLink({ issueKey }: { issueKey: string }) {
  return (
    <RouterLink
      to={`/issues/${encodeURIComponent(issueKey)}`}
      data-testid={`${TEST_ID}.IssueLink`}
      className="font-mono text-steel no-underline hover:underline"
    >
      {issueKey}
    </RouterLink>
  );
}

function Facts({
  projectId,
  releaseId,
  finding,
  disabledReason,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  disabledReason: string | undefined;
}) {
  const fact = (term: string, value: ReactNode) => (
    <div>
      <dt className="text-[11.5px] text-ink-3">{term}</dt>
      <dd className="m-0 break-words text-ink">{value}</dd>
    </div>
  );

  return (
    <dl
      className="m-0 grid gap-x-4 gap-y-2 rounded-xl border border-line bg-panel px-4 py-3 text-[12.5px] sm:grid-cols-2 lg:grid-cols-4"
      data-testid={`${TEST_ID}.Facts`}
    >
      {fact('Kind', <FindingKindMark kind={finding.kind} />)}
      {fact('Severity', priorityLabels[finding.severity])}
      {fact('Status', <FindingStatusMark status={finding.status} />)}
      {fact(
        'Owner',
        <OwnerSelect
          projectId={projectId}
          releaseId={releaseId}
          finding={finding}
          disabledReason={disabledReason}
        />,
      )}
      {fact(
        'Release',
        <RouterLink
          to={`/projects/${projectId}/releases/${releaseId}`}
          data-testid={`${TEST_ID}.ReleaseLink`}
          className="text-steel no-underline hover:underline"
        >
          {`${finding.stackName} ${finding.version}`}
        </RouterLink>,
      )}
      {fact(
        'Run',
        <>
          <RouterLink
            to={runPath(projectId, releaseId, finding.runId)}
            data-testid={`${TEST_ID}.RunLink`}
            className="text-steel no-underline hover:underline"
          >
            {`Run ${finding.runNumber}`}
          </RouterLink>
          {finding.testKey && ` · ${finding.testKey}`}
        </>,
      )}
      {fact('Found in', finding.foundInKey ? <IssueLink issueKey={finding.foundInKey} /> : 'No issue')}
      {fact(
        'Recorded by',
        `${finding.createdBy.displayName}${finding.byAssistant ? ' with an assistant' : ''}, ${formatDateTime(finding.createdAt)}`,
      )}
    </dl>
  );
}

function OwnerSelect({
  projectId,
  releaseId,
  finding,
  disabledReason,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  disabledReason: string | undefined;
}) {
  const members = useProjectMembers(projectId, true);
  const me = useCurrentUserId();
  const assign = useAssignFinding(projectId, releaseId, finding.id);
  const owner = assign.isPending ? (assign.variables.ownerId ?? '') : (finding.owner?.id ?? '');
  const people: UserRef[] = [...(members.data ?? [])];
  if (finding.owner && !people.some((person) => person.id === finding.owner?.id)) {
    people.push(finding.owner);
  }

  return (
    <>
      <NativeSelect
        className="w-auto max-w-full"
        aria-label="Owner"
        value={owner}
        disabled={disabledReason !== undefined || assign.isPending}
        title={disabledReason}
        onChange={(event) =>
          assign.mutate({ ownerId: event.target.value || null, rowVersion: finding.rowVersion })
        }
        data-testid={`${TEST_ID}.OwnerSelect`}
      >
        <option value="">Nobody</option>
        {people.map((person) => (
          <option key={person.id} value={person.id}>
            {person.id === me ? `${person.displayName} (me)` : person.displayName}
          </option>
        ))}
      </NativeSelect>
      {assign.error && (
        <span role="alert" className="mt-1 block text-[12px] text-[color:var(--color-failed)]">
          {findingRefusal(assign.error)}
        </span>
      )}
    </>
  );
}

/** Read, or edited in place. Only an open finding's report is edited. */
function Report({
  projectId,
  releaseId,
  finding,
  contents,
  stacks,
  stackName,
  disabledReason,
  permissionKnown,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  contents: ReleaseContents;
  stacks: Parameters<typeof FindingReportForm>[0]['stacks'];
  stackName: (id: string) => string;
  disabledReason: string | undefined;
  permissionKnown: boolean;
}) {
  const [editing, setEditing] = useState(false);
  const opener = useFocusOnClose(editing);

  return (
    <Panel
      title="Report"
      testId={`${TEST_ID}.Report`}
      actions={
        !editing
        && permissionKnown
        && finding.status === 'OPEN' && (
          <Button
            ref={opener}
            size="sm"
            disabled={disabledReason !== undefined}
            title={disabledReason}
            onClick={() => setEditing(true)}
            data-testid={`${TEST_ID}.EditButton`}
          >
            Edit
          </Button>
        )
      }
    >
      {editing ? (
        <EditReport
          projectId={projectId}
          releaseId={releaseId}
          finding={finding}
          contents={contents}
          stacks={stacks}
          stackName={stackName}
          onDone={() => setEditing(false)}
        />
      ) : (
        <FindingReportView finding={finding} stackName={stackName} />
      )}
    </Panel>
  );
}

function EditReport({
  projectId,
  releaseId,
  finding,
  contents,
  stacks,
  stackName,
  onDone,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  contents: ReleaseContents;
  stacks: Parameters<typeof FindingReportForm>[0]['stacks'];
  stackName: (id: string) => string;
  onDone: () => void;
}) {
  /* Only what was typed is held, so a part nobody here touched follows the latest read. */
  const [openedAt] = useState(finding);
  const [changes, setChanges] = useState<Partial<ReportValues>>({});
  const [titleMissing, setTitleMissing] = useState(false);
  const files = useDrafts();
  const update = useUpdateFinding(projectId, releaseId, finding.id);
  const values = { ...valuesOf(finding), ...changes };
  const theirs = changedParts(openedAt, finding, stackName);
  const form = useFocusFirstError(titleMissing, update.error);
  useUnsavedWork(Object.keys(changes).length > 0 || files.drafts.length > 0, 'a finding report');

  const change: ChangeReport = (part, value) =>
    setChanges((current) => ({ ...current, [part]: value }));

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!values.title.trim()) {
      setTitleMissing(true);
      return;
    }
    update.mutate(
      {
        ...reportOf(
          values,
          finding.testId,
          files.drafts.map((draft) => draft.id),
        ),
        rowVersion: finding.rowVersion,
      },
      { onSuccess: onDone },
    );
  };

  return (
    <form ref={form} noValidate onSubmit={submit} className="flex flex-col gap-3">
      {(theirs.length > 0 || isFindingChanged(update.error)) && <TheirChanges parts={theirs} />}
      <FindingReportForm
        projectId={projectId}
        values={values}
        onChange={change}
        issues={contents.issues}
        stacks={stacks}
        errors={
          titleMissing && !values.title.trim()
            ? { title: ['Give it a title.'] }
            : fieldErrorsOf(update.error)
        }
        onStepsBusy={files.setStepsBusy}
        onActualBusy={files.setActualBusy}
        focusTitle
      />
      <DraftFiles
        projectId={projectId}
        drafts={files.drafts}
        onChange={files.setDrafts}
        onBusyChange={files.setFilesBusy}
      />
      <Failure error={update.error} />
      <div className="flex flex-wrap gap-2">
        <Button
          type="submit"
          variant="primary"
          size="sm"
          disabled={files.busy || update.isPending}
          aria-busy={update.isPending}
          data-testid={`${TEST_ID}.SaveButton`}
        >
          {update.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Button size="sm" onClick={onDone} data-testid={`${TEST_ID}.CancelButton`}>
          Cancel
        </Button>
      </div>
    </form>
  );
}
