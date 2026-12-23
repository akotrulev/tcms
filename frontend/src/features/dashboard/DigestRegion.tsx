import { useState, type ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { UseQueryResult } from '@tanstack/react-query';
import { useAssist } from '../../api/queries';
import type { Digest, HomeActivity, HomePeriod, Project } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { formatDate, formatDateTime } from '../../lib/format';
import { AI_JOB_WAITING_LABELS } from '../../lib/labels';
import { HomeRegion } from './HomeRegion';
import { useRequestDigest } from './useRequestDigest';

interface Card {
  projectId: string;
  projectKey: string;
  digest?: Digest;
}

export function DigestRegion({
  query,
  projects,
  projectId,
  since,
  noProject,
}: {
  query: UseQueryResult<HomeActivity>;
  projects: Project[];
  projectId: string | undefined;
  since: HomePeriod;
  noProject: boolean;
}) {
  const ai = useAssist().data?.enabled === true;
  const picked = ai ? projects.find((project) => project.id === projectId) : undefined;
  /* By project: a changed filter reads again and remounts the cards, and the job must outlive that. */
  const [followed, setFollowed] = useState<Partial<Record<string, string>>>({});

  return (
    <HomeRegion
      testId="Home.Digest"
      title="Digest"
      query={query}
      noProject={noProject}
      isEmpty={({ digests }) => digests.length === 0 && !picked}
      emptyTitle={
        ai && projectId === undefined
          ? 'Pick a project to get a digest'
          : 'No digest in the last 7 days'
      }
    >
      {({ digests }) => (
        <div className="flex flex-col divide-y divide-line">
          {cardsOf(digests, picked).map((card) => (
            <DigestCard key={card.projectId} card={card}>
              {ai && (
                <Summarise
                  projectId={card.projectId}
                  projectKey={card.projectKey}
                  since={since}
                  followedJobId={followed[card.projectId]}
                  onFollow={(jobId) => setFollowed((jobs) => ({ ...jobs, [card.projectId]: jobId }))}
                />
              )}
            </DigestCard>
          ))}
        </div>
      )}
    </HomeRegion>
  );
}

/** A card per digest, and one for the picked project while it has none. */
function cardsOf(digests: Digest[], picked: Project | undefined): Card[] {
  const cards: Card[] = digests.map((digest) => ({
    projectId: digest.projectId,
    projectKey: digest.projectKey,
    digest,
  }));
  if (picked && !cards.some((card) => card.projectId === picked.id)) {
    cards.push({ projectId: picked.id, projectKey: picked.key });
  }
  return cards;
}

/** The digest is somebody else's text: drawn as text, with nothing made a link or markup. */
function DigestCard({ card, children }: { card: Card; children: ReactNode }) {
  const { projectKey, digest } = card;

  return (
    <article className="flex flex-col gap-2 py-3" data-testid="Home.Digest.Card">
      <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
        <h3 className="m-0 text-[12.5px]">
          <Identifier>{projectKey}</Identifier>
        </h3>
        {digest && (
          <p className="m-0 text-[11.5px] text-ink-4">
            {`Written by AI · ${formatDate(digest.periodFrom)} to ${formatDate(digest.periodTo)} · written ${formatDateTime(digest.writtenAt)}`}
          </p>
        )}
      </div>
      <p className="m-0 text-[12.5px] break-words whitespace-pre-wrap text-ink">
        {digest ? digest.body : 'No digest in the last 7 days.'}
      </p>
      {children}
    </article>
  );
}

function Summarise({
  projectId,
  projectKey,
  since,
  followedJobId,
  onFollow,
}: {
  projectId: string;
  projectKey: string;
  since: HomePeriod;
  followedJobId: string | undefined;
  onFollow: (jobId: string) => void;
}) {
  const { request, job, asking, writing, hasKey, problem } = useRequestDigest(
    projectId,
    followedJobId,
    onFollow,
  );
  const waiting = !writing && job?.state === 'WAITING';
  const failed = !writing && job?.state === 'FAILED';

  return (
    <div className="flex flex-wrap items-center gap-2">
      <PermissionGate projectId={projectId} permission="project:contribute">
        {({ allowed }) => (
          <Button
            size="sm"
            disabled={!allowed || asking || writing}
            aria-busy={asking || writing}
            aria-label={`Summarise ${projectKey}`}
            onClick={() => void request(since)}
            data-testid="Home.SummariseButton"
          >
            Summarise
          </Button>
        )}
      </PermissionGate>
      <p role="status" className="m-0 text-[12.5px] text-ink-2">
        {writing && 'The digest is being written.'}
        {waiting &&
          (!hasKey && job.waitingReason === 'NEEDS_A_PERSON'
            ? 'Waiting for a key.'
            : `${job.waitingReason ? AI_JOB_WAITING_LABELS[job.waitingReason] : 'Waiting'}.`)}
        {failed && 'The digest could not be written.'}
      </p>
      {waiting && !hasKey && (
        <RouterLink
          to="/account/ai"
          className="text-[12.5px] text-steel underline"
          data-testid="Home.Digest.AddKeyLink"
        >
          Add your AI key
        </RouterLink>
      )}
      {failed && (
        <RouterLink
          to={`/projects/${projectId}/ai`}
          className="text-[12.5px] text-steel underline"
          data-testid="Home.Digest.AiWorkLink"
        >
          See AI work
        </RouterLink>
      )}
      {problem && (
        <Banner tone="bad" data-testid="Home.Digest.RunFailed" className="w-full">
          <span role="alert">
            <strong>{problem.title}.</strong> {problem.body}{' '}
            {problem.action === 'key' && (
              <RouterLink to="/account/ai" data-testid="Home.Digest.CheckKeyLink">
                Check your key
              </RouterLink>
            )}
          </span>
        </Banner>
      )}
    </div>
  );
}
