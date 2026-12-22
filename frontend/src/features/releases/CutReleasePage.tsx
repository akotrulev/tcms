import { useRef, useState } from 'react';
import { Link as RouterLink, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useCutPreview, useCutRelease } from '../../api/queries';
import type { CutPreview } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { Banner, Chip } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Input } from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { CutIssueList } from './CutIssueList';
import { CutWaitingList } from './CutWaitingList';
import { cutLooks } from './releaseGroups';

const TEST_ID = 'CutRelease';

/** Refusals that mean the list on screen is no longer the release's. */
const STALE_PREVIEW = new Set(['release-changed', 'release-not-open', 'release-empty']);

/**
 * Plan 041, S1 — review what a cut would do, then cut. `release:cut` only, and the cut posts at once:
 * this page is the confirmation.
 */
export function CutReleasePage() {
  const { projectId = '', releaseId = '' } = useParams();
  const gate = useCan(projectId);
  const mayCut = !gate.pending && gate.can('release:cut');
  const preview = useCutPreview(releaseId, { enabled: mayCut });
  const contents = preview.data?.contents;

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title={contents ? `Cut ${contents.stackName} ${contents.version}` : 'Cut release'}
      />
      {!gate.pending && !mayCut ? (
        <Banner tone="neutral" data-testid={`${TEST_ID}.Refused`}>
          <span>
            <strong>Only a Manager can cut a release.</strong>{' '}
            <RouterLink
              to={`/projects/${projectId}/releases/${releaseId}`}
              data-testid={`${TEST_ID}.BackToRelease`}
              className="text-steel underline-offset-4 hover:underline"
            >
              Back to the release
            </RouterLink>
          </span>
        </Banner>
      ) : (
        <DataRegion
          testId={`${TEST_ID}.Content`}
          state={{ ...preview, refetch: () => void preview.refetch() }}
        >
          {(data) => (
            <CutForm
              key={releaseId}
              projectId={projectId}
              releaseId={releaseId}
              preview={data}
              refreshing={preview.isFetching}
              onStale={() => void preview.refetch()}
            />
          )}
        </DataRegion>
      )}
    </div>
  );
}

/**
 * The choices live here and outlast a reload of the preview, so a `release-changed` answer keeps the
 * ticks whose keys are still listed. Not a `<form>`: Enter in a field must not cut a release.
 */
function CutForm({
  projectId,
  releaseId,
  preview,
  refreshing,
  onStale,
}: {
  projectId: string;
  releaseId: string;
  preview: CutPreview;
  refreshing: boolean;
  onStale: () => void;
}) {
  const { contents, targetingCount } = preview;
  const releasePath = `/projects/${projectId}/releases/${releaseId}`;
  const navigate = useNavigate();
  const cut = useCutRelease(projectId, releaseId);
  const [ticked, setTicked] = useState<ReadonlySet<string>>(new Set());
  /** Null until typed in: the proposal is shown, and the server is asked to take its own. */
  const [version, setVersion] = useState<string | null>(null);
  const [targetDate, setTargetDate] = useState('');
  const versionInput = useRef<HTMLInputElement>(null);
  const [params, setParams] = useSearchParams();

  const seenKeys = contents.issues.map((issue) => issue.key);
  const holdBack = seenKeys.filter((key) => ticked.has(key));
  const going = seenKeys.length - holdBack.length;

  const look = cutLooks.find((entry) => entry.key === params.get('look'));
  const shown = look ? contents.issues.filter(look.matches) : contents.issues;
  const toLookAt = cutLooks
    .map((entry) => ({ ...entry, count: contents.issues.filter(entry.matches).length }))
    .filter((entry) => entry.count > 0 || entry.key === look?.key);

  const refusal = cut.error instanceof ApiError ? cut.error : null;
  const changed = refusal?.problemType === 'release-changed';
  const versionError =
    refusal?.problemType === 'release-version-taken'
      ? refusal.detail
      : refusal?.fieldErrors?.nextVersion?.[0];
  const failure = cut.error && !changed && !versionError ? refusalText(cut.error) : null;

  const blocked =
    seenKeys.length === 0
      ? 'Nothing to cut.'
      : going === 0
        ? 'Everything is held back, so there is nothing to cut.'
        : null;

  const toggle = (key: string) =>
    setTicked((current) => {
      const next = new Set(current);
      if (!next.delete(key)) next.add(key);
      return next;
    });

  const setLook = (key: string | null) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (key === null) next.delete('look');
        else next.set('look', key);
        return next;
      },
      { replace: true },
    );

  const confirm = () =>
    cut.mutate(
      {
        seenKeys,
        holdBack,
        nextVersion: version?.trim() || null,
        nextTargetDate: targetDate || null,
      },
      {
        onSuccess: () => {
          toast(`${contents.stackName} ${contents.version} cut`, { variant: 'success' });
          void navigate(releasePath);
        },
        onError: (error) => {
          if (!(error instanceof ApiError)) return;
          if (STALE_PREVIEW.has(error.problemType ?? '')) onStale();
          if (error.problemType === 'release-version-taken' || error.fieldErrors?.nextVersion) {
            versionInput.current?.focus();
          }
        },
      },
    );

  return (
    <div className="flex max-w-[960px] flex-col gap-4">
      {preview.inTesting.map((release) => (
        <Banner key={release.releaseId} tone="steel" data-testid={`${TEST_ID}.InTesting`}>
          <span>{`${contents.stackName} ${release.version} is still in testing`}</span>
        </Banner>
      ))}

      <div className="grid gap-3 rounded-xl border border-line bg-panel p-3.5 sm:grid-cols-2">
        <Field
          label="Next version"
          htmlFor="cut-next-version"
          help={`Proposed: ${preview.nextVersion}. Left empty, the proposal is used.`}
          error={versionError}
        >
          <Input
            id="cut-next-version"
            ref={versionInput}
            value={version ?? preview.nextVersion}
            maxLength={40}
            className="font-mono"
            aria-invalid={versionError ? true : undefined}
            onChange={(event) => setVersion(event.target.value)}
            data-testid={`${TEST_ID}.NextVersionInput`}
          />
        </Field>
        <Field
          label="Target date"
          htmlFor="cut-target-date"
          help="Optional, for the next release."
        >
          <Input
            id="cut-target-date"
            type="date"
            value={targetDate}
            onChange={(event) => setTargetDate(event.target.value)}
            data-testid={`${TEST_ID}.TargetDateInput`}
          />
        </Field>
      </div>

      {preview.waiting.length > 0 && (
        <CutWaitingList
          projectId={projectId}
          releaseId={releaseId}
          stack={{ id: contents.stackId, name: contents.stackName }}
          waiting={preview.waiting}
        />
      )}

      <section
        aria-label="Needs a look"
        data-testid={`${TEST_ID}.WarningList`}
        className="flex flex-wrap items-center gap-2"
      >
        <h2 className="m-0 text-[13px] font-semibold text-ink">Needs a look</h2>
        {toLookAt.length === 0 ? (
          <span className="text-[12px] text-ink-3">Nothing.</span>
        ) : (
          toLookAt.map((entry) => (
            <Chip
              key={entry.key}
              selected={entry.key === look?.key}
              aria-pressed={entry.key === look?.key}
              onClick={() => setLook(entry.key === look?.key ? null : entry.key)}
              data-testid={`${TEST_ID}.Warning.${entry.testId}`}
            >
              {`${entry.label} · ${entry.count}`}
            </Chip>
          ))
        )}
        {look && (
          <span className="text-[12px] text-ink-3" data-testid={`${TEST_ID}.Filtered`}>
            {`Showing ${shown.length} of ${seenKeys.length}`}
          </span>
        )}
      </section>

      {seenKeys.length === 0 ? (
        <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Empty`}>
          Nothing to cut: no issue is in this release.
        </p>
      ) : (
        <CutIssueList contents={contents} shown={shown} held={ticked} onToggle={toggle} />
      )}

      {/* The notices are in the bar with the button: a long list leaves the top of the page unseen. */}
      <div className="sticky bottom-0 flex flex-wrap items-center gap-2 border-t border-line bg-panel px-3.5 py-2.5">
        {changed && (
          <Banner tone="warn" className="basis-full" data-testid={`${TEST_ID}.Changed`}>
            <span role="alert">
              The release changed while you were looking. Check the list, then cut again.
            </span>
          </Banner>
        )}
        {failure && (
          <Banner tone="bad" className="basis-full" data-testid={`${TEST_ID}.Error`}>
            <span role="alert">{failure}</span>
          </Banner>
        )}
        <div className="min-w-0 flex-1 text-[12.5px] text-ink-2">
          <p className="m-0" data-testid={`${TEST_ID}.Summary`} aria-live="polite">
            {`This cut: ${going} ${going === 1 ? 'goes' : 'go'} to testing · ${holdBack.length} held back · ${targetingCount} ${targetingCount === 1 ? 'moves' : 'move'} to the next release`}
          </p>
          {blocked && (
            <p id="cut-blocked" className="m-0 text-ink-4">
              {blocked}
            </p>
          )}
        </div>
        <Button variant="quiet" asChild>
          <RouterLink to={releasePath} data-testid={`${TEST_ID}.Cancel`}>
            Cancel
          </RouterLink>
        </Button>
        <Button
          variant="primary"
          disabled={blocked !== null || cut.isPending || refreshing}
          aria-busy={cut.isPending}
          aria-describedby={blocked ? 'cut-blocked' : undefined}
          onClick={confirm}
          data-testid={`${TEST_ID}.ConfirmButton`}
        >
          {cut.isPending ? 'Cutting…' : 'Cut release'}
        </Button>
      </div>
    </div>
  );
}
