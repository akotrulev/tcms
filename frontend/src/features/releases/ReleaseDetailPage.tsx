import { useState } from 'react';
import { Link as RouterLink, useParams } from 'react-router-dom';
import { useReadiness, useRelease } from '../../api/queries';
import type { Release, ReleaseReadiness } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Badge, Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { formatDate, formatDueIn } from '../../lib/format';
import { inProductionLabel, releaseStatusLabels } from '../../lib/labels';
import { ReleaseContentsView } from './ReleaseContentsView';
import { ReleaseEditDialog } from './ReleaseEditDialog';
import { ReleaseIssueLists } from './ReleaseIssueLists';
import { BlockersPanel, EpicsPanel, ReadinessTiles, TestEvidencePanel } from './ReadinessPanels';
import { doneButFailing, releaseBadge } from './releaseBadge';

/**
 * `release.html` — the one screen that answers *can we ship 2.4?*
 *
 * <h2>Three reads, and the header is drawn from the first</h2>
 *
 * `GET /releases/{id}` carries the release, `GET /issues?releaseId=` the two lists of an open one
 * (`GET /releases/{id}/contents` the grouped list of a cut or closed one), and
 * `GET /releases/{id}/readiness` the open one's answer: once a release is cut its testing answers
 * instead, and the readiness panels are not drawn (plan 043). The header, the target date and the edit control need
 * only the first, so they render while the others are still in flight — which is the ordinary case,
 * because readiness is a query over the project's issues, its links and its executions and the
 * release is one row.
 *
 * The open release's badge is the exception and waits for readiness: it is `(status, verdict)`, and a
 * badge drawn from the status alone would read as a different verdict for a moment and then change
 * its mind — on the one element of this page a reader is looking at to make a decision.
 *
 * <h2>The header is editable while the release is open, and nothing else is</h2>
 *
 * Version, target date and description are `project:contribute`; once the release is cut or closed
 * the header is read-only and the two lists give way to {@link ReleaseContentsView}. There is no "Mark released": a release leaves `OPEN`
 * only through the cut (plan 041), and **Cut release** is drawn for a holder of `release:cut` alone —
 * a link to the cut page, absent for everybody else.
 */

const TEST_ID = 'Release';

export function ReleaseDetailPage() {
  const { projectId = '', releaseId = '' } = useParams();
  /*
    ~~`useProject`, for the project's name in this screen's own breadcrumb.~~ →
    **superseded (021 R2): the shell names the project**, from the read it already makes
    for the rail's switcher — so this page's copy of that read went with its trail.
  */
  const release = useRelease(releaseId);
  /* Readiness is the open release's: once it is cut, its testing answers instead (plan 043). */
  const frozen = release.data !== undefined && release.data.status !== 'OPEN';
  const readiness = useReadiness(frozen ? '' : releaseId);
  const [editing, setEditing] = useState(false);
  const gate = useCan(projectId);
  const mayCut = !gate.pending && gate.can('release:cut');

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title={release.data ? `Release ${release.data.version}` : 'Release'}
        documentTitle={release.data ? `Release ${release.data.version}` : 'Release'}
        subtitle={release.data?.description ?? undefined}
        meta={
          release.data && (
            <span className="flex flex-wrap items-center gap-2">
              <Badge
                tone={release.data.status === 'OPEN' ? 'steel' : 'plain'}
                data-testid={`${TEST_ID}.State`}
              >
                {release.data.status === 'CUT' && release.data.productionAt !== null
                  ? inProductionLabel
                  : releaseStatusLabels[release.data.status]}
              </Badge>
              <span className="text-[11.5px] text-ink-3" data-testid={`${TEST_ID}.Stack`}>
                {release.data.stackName}
              </span>
              <ReadinessBadge
                readiness={frozen ? undefined : readiness.data}
                release={release.data}
              />
              <TargetMeta release={release.data} />
            </span>
          )
        }
        actions={
          <>
            <Button size="sm" asChild>
              <RouterLink to={`/projects/${projectId}/plans`} data-testid={`${TEST_ID}.Plans`}>
                Test plan
              </RouterLink>
            </Button>
            <Button size="sm" asChild>
              <RouterLink
                to={`/projects/${projectId}/analytics?release=${encodeURIComponent(releaseId)}`}
                data-testid={`${TEST_ID}.Reports`}
              >
                Burn-up
              </RouterLink>
            </Button>
            {release.data?.status === 'OPEN' && mayCut && (
              <Button size="sm" asChild>
                <RouterLink
                  to={`/projects/${projectId}/releases/${releaseId}/cut`}
                  data-testid={`${TEST_ID}.Cut`}
                >
                  Cut release
                </RouterLink>
              </Button>
            )}
            {release.data?.status === 'OPEN' && (
              <PermissionGate projectId={projectId} permission="project:contribute">
                {({ allowed }) => (
                  <Button
                    size="sm"
                    variant="primary"
                    disabled={!allowed}
                    onClick={() => setEditing(true)}
                    data-testid={`${TEST_ID}.Edit`}
                  >
                    Edit
                  </Button>
                )}
              </PermissionGate>
            )}
          </>
        }
      />

      {editing && release.data && (
        <ReleaseEditDialog
          projectId={projectId}
          release={release.data}
          onClose={() => setEditing(false)}
        />
      )}

      {release.data?.status === 'OPEN' && (
        <ReleaseIssueLists projectId={projectId} release={release.data} />
      )}
      {release.data && release.data.status !== 'OPEN' && (
        <ReleaseContentsView projectId={projectId} releaseId={releaseId} />
      )}

      {!frozen && (
        <DataRegion
          testId={`${TEST_ID}.Content`}
          state={{ ...readiness, refetch: () => void readiness.refetch() }}
        >
          {(data) => (
            <>
              <HeadlineBanner readiness={data} />

              <ReadinessTiles readiness={data} projectId={projectId} testId={`${TEST_ID}.Tile`} />

              <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_320px]">
                <div className="flex min-w-0 flex-col gap-4">
                  <BlockersPanel blockers={data.blockers} testId={`${TEST_ID}.Blockers`} />
                  <EpicsPanel
                    version={data.version}
                    epics={data.epics}
                    testId={`${TEST_ID}.Epics`}
                  />
                </div>
                <div className="flex min-w-0 flex-col gap-4">
                  <TestEvidencePanel
                    tests={data.tests}
                    version={data.version}
                    projectId={projectId}
                    failedCaseKeys={data.blockers.flatMap((blocker) => blocker.failedCaseKeys)}
                    testId={`${TEST_ID}.Evidence`}
                  />
                </div>
              </div>
            </>
          )}
        </DataRegion>
      )}
    </div>
  );
}

/**
 * The badge, which needs **both** reads.
 *
 * Until readiness lands there is no verdict, so a closed release can still be badged from its
 * status alone and an open one shows nothing rather than guessing. The alternative — badging a
 * verdict while waiting — is a badge that changes its mind on the element the reader is deciding
 * from. A cut release is never given one: readiness left it with plan 043.
 */
function ReadinessBadge({
  release,
  readiness,
}: {
  release: Release;
  readiness: ReleaseReadiness | undefined;
}) {
  if (readiness === undefined) {
    return release.status === 'CLOSED' ? (
      <Badge tone="passed" data-testid={`${TEST_ID}.Badge`}>
        {releaseStatusLabels.CLOSED}
      </Badge>
    ) : null;
  }
  const badge = releaseBadge(release.status, readiness.verdict);
  return (
    <Badge tone={badge.tone} data-testid={`${TEST_ID}.Badge`}>
      {badge.label}
    </Badge>
  );
}

/**
 * `target 18 Sep 2026 · in 17 days` — the mockup's chip, and the relative half is dropped once the
 * release is cut: a countdown beside a frozen version is counting to a date that has stopped
 * mattering, so it says when it was cut, and by whom, or closed instead.
 *
 * The relative phrase is `formatDueIn` and **not `formatAge`**: `formatAge` reads a negative
 * interval as *"just now"*, so every future target rendered as `target 18 Sep 2026 · just now`.
 */
function TargetMeta({ release }: { release: Release }) {
  if (release.status !== 'OPEN') {
    /*
      A plain span, not a `Chip`. `Chip`'s `onClick` is required because a chip is a value the
      *reader* owns and one with nothing behind it is a badge wearing the wrong component — and this
      is a date the system recorded.
    */
    const day = (at: string | null) => formatDate(at?.slice(0, 10) ?? null);
    const cut = release.cutBy
      ? `cut by ${release.cutBy.displayName} on ${day(release.cutAt)}`
      : `cut ${day(release.cutAt)}`;
    const by = release.closedBy ? `by ${release.closedBy.displayName} on ` : '';
    const closed = `closed ${by}${day(release.closedAt)}`;
    const production =
      release.productionAt === null
        ? null
        : `in production since ${day(release.productionAt)}${
            release.productionBy ? ` · marked by ${release.productionBy.displayName}` : ''
          }`;
    const line =
      release.status === 'CLOSED'
        ? [closed, release.cutAt && cut]
        : [production, cut];
    return (
      <span data-testid={`${TEST_ID}.Frozen`} className="text-[11.5px] text-ink-3">
        {line.filter(Boolean).join(' · ')}
      </span>
    );
  }
  if (!release.targetDate) {
    return (
      // Not omitted: a release with no target is a real and ordinary state, and an absent chip
      // would read as a date that failed to load.
      <span data-testid={`${TEST_ID}.NoTarget`} className="text-[11.5px] text-ink-4">
        no target date
      </span>
    );
  }
  return (
    <span data-testid={`${TEST_ID}.Target`} className="text-[11.5px] text-ink-3">
      {`target ${formatDate(release.targetDate)} · ${formatDueIn(release.targetDate)}`}
    </span>
  );
}

/**
 * The red banner — **done, and its test says otherwise**, which is the sentence this whole module
 * exists to be able to write.
 *
 * Derived by `doneButFailing` rather than sent as prose, because both the story key and the case key
 * are links here and a server-assembled sentence cannot carry them.
 *
 * When no blocker is in that state the banner is absent rather than replaced by a green one: the
 * badge and the three tiles already say where the release stands, and a banner on every visit is
 * chrome the reader learns to skip past the one time it matters.
 */
function HeadlineBanner({ readiness }: { readiness: ReleaseReadiness }) {
  const failing = doneButFailing(readiness.blockers);
  if (!failing) return null;

  return (
    <div className="mb-4">
      <Banner tone="bad" data-testid={`${TEST_ID}.Headline`}>
        <div className="min-w-0">
          <p className="m-0 text-[13px] font-semibold text-ink">
            {`${readiness.version} is not ready.`}
          </p>
          <p className="mt-1 mb-0">
            <RouterLink
              to={`/issues/${encodeURIComponent(failing.key)}`}
              data-testid={`${TEST_ID}.Headline.Issue`}
              className="text-steel no-underline hover:underline"
            >
              <strong>{`${failing.key} · ${failing.title}`}</strong>
            </RouterLink>
            {' is marked done while '}
            {failing.failedCaseKeys.length === 1 ? 'its linked case ' : 'its linked cases '}
            <span className="identifier">{failing.failedCaseKeys.join(', ')}</span>
            {failing.failedCaseKeys.length === 1 ? ' failed' : ' failed'}
            {' in the latest run. Done and proven have to be the same answer.'}
          </p>
        </div>
      </Banner>
    </div>
  );
}
