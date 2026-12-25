import { useRef, useState } from 'react';
import { Link as RouterLink, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import { ApiError } from '../../api/client';
import { useAddedCutPreviews, useCutPreview, useCutRelease } from '../../api/queries';
import type { CutPreview } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { Checkbox } from '../../components/ui/checkbox';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { cutChoiceOf, UNTOUCHED, type ReleaseChoice } from './cutChoice';
import { CutNeedsLists } from './CutNeedsLists';
import { cutNeeds, pairId, pairOf } from './cutNeeds';
import { CutReleaseSection, ReleaseFrame } from './CutReleaseSection';

const TEST_ID = 'CutRelease';

/** Refusals that mean the list on screen is no longer the release's. */
const STALE_PREVIEW = new Set([
  'release-changed',
  'release-needs-unmet',
  'release-not-open',
  'release-empty',
]);

/**
 * Plan 041, S1 — review what a cut would do, then cut. `release:cut` only, and the cut posts at once:
 * this page is the confirmation. Plan 042 S3 warns about needs and cuts further releases with it.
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
              stale={preview.isError}
              onStale={() => void preview.refetch()}
            />
          )}
        </DataRegion>
      )}
    </div>
  );
}

/** A further release of the cut, named by the offer that added it, before its preview arrives. */
interface Added {
  releaseId: string;
  name: string;
}

/**
 * The choices live here and outlast a reload of the preview, so a `release-changed` answer keeps the
 * added releases and the ticks whose keys are still listed. Not a `<form>`: Enter in a field must
 * not cut a release.
 */
function CutForm({
  projectId,
  releaseId,
  preview,
  refreshing,
  stale,
  onStale,
}: {
  projectId: string;
  releaseId: string;
  preview: CutPreview;
  refreshing: boolean;
  /** The last reload of this release's preview failed. */
  stale: boolean;
  onStale: () => void;
}) {
  const releasePath = `/projects/${projectId}/releases/${releaseId}`;
  const navigate = useNavigate();
  const announce = useAnnounce();
  const cut = useCutRelease(projectId, releaseId);
  const [added, setAdded] = useState<readonly Added[]>([]);
  const [choices, setChoices] = useState<Readonly<Record<string, ReleaseChoice>>>({});
  /** The pairs on screen when **Cut without them** was ticked; a new one unticks it. */
  const [acknowledged, setAcknowledged] = useState<ReadonlySet<string> | null>(null);
  const further = useAddedCutPreviews(added.map((release) => release.releaseId));
  const page = useRef<HTMLDivElement>(null);
  const versionInput = useRef<HTMLInputElement>(null);
  const [params, setParams] = useSearchParams();

  const choiceOf = (id: string) => choices[id] ?? UNTOUCHED;
  const change = (id: string, patch: Partial<ReleaseChoice>) =>
    setChoices((current) => ({ ...current, [id]: { ...(current[id] ?? UNTOUCHED), ...patch } }));

  const previews = [preview, ...further.flatMap((query) => (query.data ? [query.data] : []))];
  const needs = cutNeeds(
    previews.map((entry) => ({
      preview: entry,
      held: choiceOf(entry.contents.releaseId).ticked,
    })),
  );
  const pairs = needs.unmet.map(({ need }) => pairOf(need));
  const without =
    acknowledged !== null && pairs.every((pair) => acknowledged.has(pairId(pair)));
  const unanswered = pairs.length > 0 && !without;

  const joint = added.length > 0;
  const releases = previews.map((entry) => ({
    name: `${entry.contents.stackName} ${entry.contents.version}`,
    targeting: entry.targetingCount,
    releaseId: entry.contents.releaseId,
    input: cutChoiceOf(entry, choiceOf(entry.contents.releaseId)),
  }));
  const unready =
    refreshing ||
    stale ||
    further.some((query) => query.data === undefined || query.isError || query.isFetching);

  const empty = releases.find(({ input }) => input.holdBack.length === input.seenKeys.length);
  const nothing =
    empty &&
    (empty.input.seenKeys.length === 0
      ? 'Nothing to cut.'
      : 'Everything is held back, so there is nothing to cut.');
  const blocked = nothing && joint ? `${empty.name}: ${nothing}` : (nothing ?? null);
  const hint =
    blocked ??
    (unanswered
      ? 'Something needed is not in this cut. Change the cut, or tick “Cut without them”.'
      : null);

  const refusal = cut.error instanceof ApiError ? cut.error : null;
  const notice = refusal && staleNotice(refusal, joint);
  const versionError =
    refusal && !joint
      ? refusal.problemType === 'release-version-taken'
        ? refusal.detail
        : refusal.fieldErrors?.nextVersion?.[0]
      : undefined;
  const failure =
    cut.error && !notice && !versionError
      ? ((joint && Object.values(refusal?.fieldErrors ?? {})[0]?.[0]) || refusalText(cut.error))
      : null;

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

  const cutAlso = (id: string, name: string) => {
    cut.reset();
    setAdded((current) => [...current, { releaseId: id, name }]);
    announce(`${name} added to this cut`);
  };

  const remove = ({ releaseId: id, name }: Added) => {
    cut.reset();
    setAdded((current) => current.filter((release) => release.releaseId !== id));
    setChoices((current) => Object.fromEntries(Object.entries(current).filter(([of]) => of !== id)));
    announce(`${name} removed from this cut`);
    page.current?.focus();
  };

  const confirm = () => {
    const [own, ...others] = releases;
    cut.mutate(
      {
        ...own.input,
        ...(others.length > 0 && {
          also: others.map((release) => ({ releaseId: release.releaseId, ...release.input })),
        }),
        ...(pairs.length > 0 && { acknowledgedNeeds: pairs }),
      },
      {
        onSuccess: () => {
          toast(`${releases.map((release) => release.name).join(' and ')} cut`, {
            variant: 'success',
          });
          void navigate(releasePath);
        },
        onError: (error) => {
          if (!(error instanceof ApiError)) return;
          if (STALE_PREVIEW.has(error.problemType ?? '')) {
            setAcknowledged(null);
            onStale();
            for (const query of further) void query.refetch();
          }
          const onVersion =
            error.problemType === 'release-version-taken' || error.fieldErrors?.nextVersion;
          if (onVersion && !joint) versionInput.current?.focus();
        },
      },
    );
  };

  const section = (entry: CutPreview) => (
    <CutReleaseSection
      projectId={projectId}
      preview={entry}
      choice={choiceOf(entry.contents.releaseId)}
      onChange={(patch) => change(entry.contents.releaseId, patch)}
      look={params.get('look')}
      onLook={setLook}
      versionError={entry === preview ? versionError : undefined}
      versionRef={entry === preview ? versionInput : undefined}
    />
  );

  return (
    <div ref={page} tabIndex={-1} className="flex max-w-[960px] flex-col gap-4">
      <CutNeedsLists
        projectId={projectId}
        needs={needs}
        chosen={new Set([releaseId, ...added.map((release) => release.releaseId)])}
        disabled={cut.isPending || refreshing}
        onCutAlso={cutAlso}
      />

      <ReleaseFrame name={releases[0].name} titled={joint}>
        {section(preview)}
      </ReleaseFrame>
      {added.map((release, index) => (
        <ReleaseFrame
          key={release.releaseId}
          name={release.name}
          titled
          focusOnMount
          removeDisabled={cut.isPending}
          onRemove={() => remove(release)}
        >
          <DataRegion
            testId={`${TEST_ID}.AddedRelease`}
            state={{ ...further[index], refetch: () => void further[index].refetch() }}
          >
            {section}
          </DataRegion>
        </ReleaseFrame>
      ))}

      {/* The notices are in the bar with the button: a long list leaves the top of the page unseen. */}
      {/* Below `sm` it stops above the bottom bar, which is fixed there (051). */}
      <div
        data-testid={`${TEST_ID}.Bar`}
        className="sticky bottom-0 flex flex-wrap items-center gap-2 border-t border-line bg-panel px-3.5 py-2.5 max-sm:[body:has([data-bottom-bar])_&]:bottom-[calc(3.5rem+1px+env(safe-area-inset-bottom))]"
      >
        {notice && (
          <Banner tone="warn" className="basis-full" data-testid={`${TEST_ID}.Changed`}>
            <span role="alert">{notice}</span>
          </Banner>
        )}
        {failure && (
          <Banner tone="bad" className="basis-full" data-testid={`${TEST_ID}.Error`}>
            <span role="alert">{failure}</span>
          </Banner>
        )}
        <div className="min-w-0 flex-1 text-[12.5px] text-ink-2">
          <div aria-live="polite">
            {releases.map(({ releaseId: id, name, targeting, input }) => {
              const held = input.holdBack.length;
              const going = input.seenKeys.length - held;
              return (
                <p key={id} className="m-0" data-testid={`${TEST_ID}.Summary`}>
                  {`${joint ? name : 'This cut'}: ${going} ${going === 1 ? 'goes' : 'go'} to testing · ${held} held back · ${targeting} ${targeting === 1 ? 'moves' : 'move'} to the next release`}
                </p>
              );
            })}
          </div>
          {hint && (
            <p id="cut-blocked" className="m-0 text-ink-4">
              {hint}
            </p>
          )}
        </div>
        {pairs.length > 0 && (
          <label className="flex min-h-6 cursor-pointer items-center gap-1.5 text-[12.5px] text-ink">
            <Checkbox
              checked={without}
              disabled={cut.isPending}
              onCheckedChange={(checked) =>
                setAcknowledged(checked === true ? new Set(pairs.map(pairId)) : null)
              }
              data-testid={`${TEST_ID}.WithoutNeedsCheckbox`}
            />
            Cut without them
          </label>
        )}
        <Button variant="quiet" asChild>
          <RouterLink to={releasePath} data-testid={`${TEST_ID}.Cancel`}>
            Cancel
          </RouterLink>
        </Button>
        <Button
          variant="primary"
          disabled={hint !== null || cut.isPending || unready}
          aria-busy={cut.isPending}
          aria-describedby={hint ? 'cut-blocked' : undefined}
          onClick={confirm}
          data-testid={`${TEST_ID}.ConfirmButton`}
        >
          {cut.isPending ? 'Cutting…' : joint ? 'Cut releases' : 'Cut release'}
        </Button>
      </div>
    </div>
  );
}

/** The sentence for a refusal that means a list on screen is out of date, else null. */
function staleNotice({ problemType, detail }: ApiError, joint: boolean): string | null {
  if (problemType === 'release-needs-unmet') {
    return 'Something needed is not in this cut. Check the list, then cut again.';
  }
  if (problemType !== 'release-changed') return null;
  return joint
    ? `${detail} Check the lists, then cut again.`
    : 'The release changed while you were looking. Check the list, then cut again.';
}
