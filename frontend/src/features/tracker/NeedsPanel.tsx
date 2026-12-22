import { useEffect, useRef, useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useAddIssueNeed, useIssues, useRemoveIssueNeed, type NeedChange } from '../../api/queries';
import type { Issue, IssueSummary, NeedLink } from '../../api/types';
import { BehindMark } from '../../components/BehindMark';
import { Panel } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Badge, Banner } from '../../components/kit';
import { Combobox } from '../../components/kit/Combobox';
import { Field } from '../../components/kit/Field';
import { Button } from '../../components/ui';
import { needWhere } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { StatusBadge } from './StatusBadge';

/** How many matches the picker draws at once; typing narrows the rest. */
const OFFER_LIMIT = 20;

/** `needs`: what this issue needs. `neededBy`: what needs this issue. */
type Side = 'needs' | 'neededBy';

const SIDES = {
  needs: {
    title: 'Needs',
    listTestId: 'Needs.NeedsList',
    addTestId: 'Needs.AddNeedButton',
    addLabel: 'Add an issue this one needs',
    searchLabel: 'Issue that this one needs',
    change: (issueKey: string, otherKey: string): NeedChange => ({ key: issueKey, needsKey: otherKey }),
  },
  neededBy: {
    title: 'Needed by',
    listTestId: 'Needs.NeededByList',
    addTestId: 'Needs.AddNeededByButton',
    addLabel: 'Add an issue that needs this one',
    searchLabel: 'Issue that needs this one',
    change: (issueKey: string, otherKey: string): NeedChange => ({ key: otherKey, needsKey: issueKey }),
  },
} as const;

/**
 * Plan 042, S1: what a non-epic issue needs and what needs it, added and removed from either end.
 * Both lists arrive with the issue, so the page's own data region covers their loading and failure.
 */
export function NeedsPanel({ issue }: { issue: Issue }) {
  return (
    <>
      <NeedSide issue={issue} side="needs" />
      <NeedSide issue={issue} side="neededBy" />
    </>
  );
}

function NeedSide({ issue, side }: { issue: Issue; side: Side }) {
  const { title, listTestId, addTestId, addLabel, change } = SIDES[side];
  const links = issue[side];
  const [adding, setAdding] = useState(false);
  const addButton = useRef<HTMLButtonElement>(null);
  const remove = useRemoveIssueNeed();
  const hasStack = issue.stackId != null;
  const stackHintId = `${addTestId}-hint`;

  const close = () => {
    setAdding(false);
    addButton.current?.focus();
  };

  return (
    <Panel
      title={title}
      actions={
        <PermissionGate projectId={issue.projectId} permission="issue:write">
          {({ allowed }) => (
            <Button
              ref={addButton}
              size="sm"
              disabled={!allowed || !hasStack}
              aria-label={addLabel}
              aria-expanded={adding}
              aria-describedby={hasStack ? undefined : stackHintId}
              onClick={() => setAdding(true)}
              data-testid={addTestId}
            >
              Add
            </Button>
          )}
        </PermissionGate>
      }
    >
      {!hasStack && (
        <p id={stackHintId} className="m-0 mb-2 text-[12.5px] text-ink-3">
          Give this issue a stack first
        </p>
      )}
      {adding && <NeedPicker issue={issue} side={side} onClose={close} />}
      <div data-testid={listTestId}>
        {links.length === 0 ? (
          <p className="m-0 text-[12.5px] text-ink-3">Nothing</p>
        ) : (
          <ul className="m-0 flex list-none flex-col p-0">
            {links.map((link) => {
              const pair = change(issue.key, link.key);
              return (
                <NeedRow
                  key={link.key}
                  link={link}
                  projectId={issue.projectId}
                  removing={
                    remove.isPending
                    && remove.variables.key === pair.key
                    && remove.variables.needsKey === pair.needsKey
                  }
                  onRemove={() =>
                    remove.mutate(pair, { onSuccess: () => addButton.current?.focus() })
                  }
                />
              );
            })}
          </ul>
        )}
      </div>
    </Panel>
  );
}

function NeedRow({
  link,
  projectId,
  removing,
  onRemove,
}: {
  link: NeedLink;
  projectId: string;
  removing: boolean;
  onRemove: () => void;
}) {
  return (
    <li className="flex flex-wrap items-center gap-2 border-t border-line py-2 text-[12.5px] first:border-t-0 first:pt-0">
      <RouterLink
        to={`/issues/${encodeURIComponent(link.key)}`}
        data-testid="Needs.IssueLink"
        className="font-mono text-[12px] text-steel no-underline hover:underline"
      >
        {link.key}
      </RouterLink>
      <span className="min-w-0 text-[13px] text-ink">{link.title}</span>
      <Badge tone="plain">{link.stack?.name ?? 'No stack'}</Badge>
      <StatusBadge status={link.status} />
      <span className="text-ink-3">{needWhere(link)}</span>
      {link.behind && <BehindMark />}
      <PermissionGate projectId={projectId} permission="issue:write">
        {({ allowed }) => (
          <Button
            size="sm"
            variant="quiet"
            className="ml-auto"
            disabled={!allowed || removing}
            aria-label={`Remove ${link.key}`}
            onClick={onRemove}
            data-testid="Needs.RemoveButton"
          >
            {removing ? 'Removing…' : 'Remove'}
          </Button>
        )}
      </PermissionGate>
    </li>
  );
}

/** Only an issue of another stack can be needed: never an epic, this issue or one already listed. */
function offeredFor(issue: Issue, side: Side, candidates: readonly IssueSummary[], query: string) {
  const listed = new Set(issue[side].map((link) => link.key));
  const wanted = query.trim().toLowerCase();
  return candidates
    .filter(
      (candidate) =>
        candidate.type.level !== 'EPIC'
        && candidate.key !== issue.key
        && candidate.stack != null
        && candidate.stack.id !== issue.stackId
        && !listed.has(candidate.key)
        && `${candidate.key} ${candidate.title}`.toLowerCase().includes(wanted),
    )
    .slice(0, OFFER_LIMIT);
}

function NeedPicker({ issue, side, onClose }: { issue: Issue; side: Side; onClose: () => void }) {
  const { searchLabel, change } = SIDES[side];
  const inputId = `Needs-search-${side}`;
  const [query, setQuery] = useState('');
  const issues = useIssues(issue.projectId, {}, 'key');
  const add = useAddIssueNeed();

  useEffect(() => {
    document.getElementById(inputId)?.focus();
  }, [inputId]);

  const addNeed = (other: IssueSummary) => {
    if (!add.isPending) add.mutate(change(issue.key, other.key), { onSuccess: onClose });
  };

  return (
    <div
      className="mb-3 flex flex-col gap-2"
      onKeyDown={(event) => {
        /* The first Escape closes the list; the second closes the picker. */
        const listOpen = (event.target as HTMLElement).getAttribute('aria-expanded') === 'true';
        if (event.key === 'Escape' && !listOpen) onClose();
      }}
    >
      <div className="flex items-end gap-2">
        <Field
          label={searchLabel}
          htmlFor={inputId}
          error={add.isError ? refusalText(add.error) : undefined}
          className="min-w-0 flex-1"
        >
          <Combobox
            id={inputId}
            query={query}
            onQueryChange={(next) => {
              setQuery(next);
              add.reset();
            }}
            options={offeredFor(issue, side, issues.data ?? [], query)}
            optionKey={(candidate) => candidate.key}
            optionLabel={(candidate) => `${candidate.key} ${candidate.title} · ${candidate.stack?.name}`}
            selected={null}
            onSelect={addNeed}
            emptyLabel={issues.isPending ? 'Searching…' : 'No issue of another stack matches.'}
            placeholder="Key or title"
            data-testid="Needs.IssueSearchInput"
          />
        </Field>
        <Button size="sm" variant="quiet" onClick={onClose} data-testid="Needs.CancelButton">
          Cancel
        </Button>
      </div>
      {issues.isError && (
        <Banner tone="bad" data-testid="Needs.IssueSearch.Error">
          <span>The issues did not load, so there is nothing to pick from.</span>
          <Button size="sm" onClick={() => void issues.refetch()} data-testid="Needs.IssueSearch.Retry">
            Retry
          </Button>
        </Banner>
      )}
    </div>
  );
}
