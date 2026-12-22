import { ChevronDown, ChevronRight } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { useSearchParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import {
  useMoveReleaseIssue,
  useProjectMembers,
  useReleaseContents,
  useSetReleaseArea,
} from '../../api/queries';
import type { ReleaseAreaInput, ReleaseContents, ReleaseIssue, UserRef } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { useCan } from '../../auth/useCan';
import { DataRegion, EmptyState } from '../../components/DataRegion';
import { Button, Input } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { plural } from '../../lib/format';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { ReleaseAreaGroup, type AreaEditing } from './ReleaseAreaGroup';
import {
  FILTER_PARAMS,
  MINE,
  NOBODY,
  NONE,
  filterIssues,
  isFiltering,
  peopleOf,
  readFilters,
  type ReleaseFilters,
} from './releaseFilters';
import {
  byAudienceAndArea,
  listedId,
  partNumbers,
  releaseAreaAt,
  type AudienceGroup,
} from './releaseGroups';

const TEST_ID = 'ReleaseContents';

/**
 * Plan 041, S2 — a cut or closed release's issues by audience and then by area, filtered by what the
 * address says. A cut release's owners, part names and parts can be changed; a closed one's cannot.
 */
export function ReleaseContentsView({
  projectId,
  releaseId,
}: {
  projectId: string;
  releaseId: string;
}) {
  const contents = useReleaseContents(releaseId);
  const members = useProjectMembers(projectId, true);
  const me = useCurrentUserId();
  const gate = useCan(projectId);
  const writes = useContentsWrites(releaseId);
  const [params, setParams] = useSearchParams();
  const [collapsed, setCollapsed] = useState<ReadonlySet<string>>(new Set());

  const data = contents.data;
  const filters = readFilters(params, data);
  const people = peopleOf(members.data ?? [], data?.releaseAreas ?? []);
  const shown = data ? filterIssues(data, filters, me) : [];

  /* A row that was hidden when it moved must not take the focus when a filter brings it back. */
  const changeParams = (change: (next: URLSearchParams) => void) => {
    writes.focused();
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        change(next);
        return next;
      },
      { replace: true },
    );
  };

  const setFilter = (name: (typeof FILTER_PARAMS)[number], value: string) =>
    changeParams((next) => {
      if (value === '') next.delete(name);
      else next.set(name, value);
    });

  const clearFilters = () =>
    changeParams((next) => {
      for (const name of FILTER_PARAMS) next.delete(name);
    });

  const toggle = (audience: string) =>
    setCollapsed((current) => {
      const next = new Set(current);
      if (!next.delete(audience)) next.add(audience);
      return next;
    });

  const editingOf = (loaded: ReleaseContents, at: string): AreaEditing | undefined => {
    if (loaded.status !== 'CUT') return undefined;
    const disabledReason = gate.can('project:contribute')
      ? undefined
      : gate.reason('project:contribute');
    return {
      people,
      me,
      disabledReason,
      onSave: (input) => writes.saveArea(at, input),
      moveOf: (issue) => ({
        parts: partNumbers(loaded, listedId(loaded.areas, issue.areaId)),
        disabled: disabledReason !== undefined,
        moving: writes.movingKey === issue.key,
        focus: writes.movedKey === issue.key,
        onFocused: writes.focused,
        onMove: (part) => void writes.moveIssue(at, issue.key, part),
      }),
    };
  };

  const audienceSection = (loaded: ReleaseContents, audience: AudienceGroup) => {
    const audienceKey = audience.audienceId ?? NONE;
    const open = !collapsed.has(audienceKey);
    const Chevron = open ? ChevronDown : ChevronRight;

    return (
      <section
        key={audienceKey}
        aria-label={`${audience.name}, ${plural(audience.count, 'issue')}`}
        className="overflow-hidden rounded-xl border border-line bg-panel"
        data-testid={`${TEST_ID}.Audience`}
      >
        <h2 className="m-0 border-b border-line bg-field/60 text-[13px] font-semibold text-ink">
          <button
            type="button"
            aria-expanded={open}
            onClick={() => toggle(audienceKey)}
            data-testid={`${TEST_ID}.AudienceToggle`}
            className="flex w-full cursor-pointer items-center gap-1.5 border-0 bg-transparent px-3.5 py-2 text-left font-semibold text-ink"
          >
            <Chevron aria-hidden className="size-3.5 text-ink-4" />
            {`${audience.name} · ${audience.count}`}
          </button>
        </h2>
        {open
          && audience.areas.flatMap((area) =>
            area.parts.map(({ part, issues }) => {
              const at = `${audienceKey}:${area.areaId ?? NONE}:${part}`;
              const record = releaseAreaAt(loaded, area.areaId, part);
              const sending = writes.sendingTo(area.areaId, part);
              return (
                <ReleaseAreaGroup
                  key={at}
                  areaId={area.areaId}
                  areaName={area.name}
                  audienceName={audience.name}
                  part={part}
                  highestPart={Math.max(...partNumbers(loaded, area.areaId))}
                  owner={record?.owner ?? null}
                  ownerId={sending ? sending.ownerId : (record?.owner?.id ?? null)}
                  name={sending ? sending.name : (record?.name ?? null)}
                  issues={issues}
                  refusal={writes.refusalAt(at)}
                  editing={editingOf(loaded, at)}
                />
              );
            }),
          )}
      </section>
    );
  };

  return (
    <div className="mb-4 flex flex-col gap-3" data-testid={TEST_ID}>
      <ContentsFilters
        contents={data}
        filters={filters}
        people={people}
        me={me}
        shown={shown}
        onChange={setFilter}
      />
      <DataRegion
        testId={`${TEST_ID}.Content`}
        state={{ ...contents, refetch: () => void contents.refetch() }}
      >
        {(loaded) => {
          if (loaded.issues.length === 0) {
            return (
              <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Empty`}>
                No issue is in this release.
              </p>
            );
          }
          if (shown.length === 0) {
            return (
              <EmptyState
                testId={`${TEST_ID}.NoMatch`}
                kind="no-filter-match"
                title="No issue matches"
                action={
                  <Button size="sm" onClick={clearFilters} data-testid={`${TEST_ID}.Clear`}>
                    Clear
                  </Button>
                }
              />
            );
          }
          return (
            <div className="flex flex-col gap-3">
              {byAudienceAndArea(loaded, shown).map((audience) =>
                audienceSection(loaded, audience),
              )}
            </div>
          );
        }}
      </DataRegion>
    </div>
  );
}

/** Above the data region, so a failed read leaves the controls and the search on screen. */
function ContentsFilters({
  contents,
  filters,
  people,
  me,
  shown,
  onChange,
}: {
  contents: ReleaseContents | undefined;
  filters: ReleaseFilters;
  people: readonly UserRef[];
  me: string | undefined;
  shown: readonly ReleaseIssue[];
  onChange: (name: (typeof FILTER_PARAMS)[number], value: string) => void;
}) {
  const issues = contents?.issues ?? [];
  const audiences = contents?.audiences ?? [];
  const areas = contents?.areas ?? [];
  const anyWithoutAudience = issues.some((issue) => listedId(audiences, issue.audienceId) === null);
  const anyWithoutArea = issues.some((issue) => listedId(areas, issue.areaId) === null);
  const strangeOwner =
    filters.owner !== null
    && filters.owner !== MINE
    && filters.owner !== NOBODY
    && listedId(people, filters.owner) === null;

  return (
    <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
      <FilterSelect
        label="Audience"
        testId={`${TEST_ID}.AudienceFilter`}
        value={filters.audience}
        onChange={(value) => onChange('audience', value)}
      >
        <option value="">All audiences</option>
        {audiences.map((audience) => (
          <option key={audience.id} value={audience.id}>
            {audience.name}
          </option>
        ))}
        {(anyWithoutAudience || filters.audience === NONE) && (
          <option value={NONE}>No audience</option>
        )}
      </FilterSelect>
      <FilterSelect
        label="Area"
        testId={`${TEST_ID}.AreaFilter`}
        value={filters.area}
        onChange={(value) => onChange('area', value)}
      >
        <option value="">All areas</option>
        {areas.map((area) => (
          <option key={area.id} value={area.id}>
            {area.name}
          </option>
        ))}
        {(anyWithoutArea || filters.area === NONE) && <option value={NONE}>No area</option>}
      </FilterSelect>
      <FilterSelect
        label="Owner"
        testId={`${TEST_ID}.OwnerFilter`}
        value={filters.owner}
        onChange={(value) => onChange('owner', value)}
      >
        <option value="">Anyone</option>
        {me && <option value={MINE}>Mine</option>}
        <option value={NOBODY}>Nobody</option>
        {people.map((person) => (
          <option key={person.id} value={person.id}>
            {person.displayName}
          </option>
        ))}
        {strangeOwner && <option value={filters.owner ?? ''}>Someone else</option>}
      </FilterSelect>
      <Input
        type="search"
        className="w-[220px]"
        aria-label="Search key, title or summary"
        placeholder="Search"
        value={filters.query}
        onChange={(event) => onChange('q', event.target.value)}
        data-testid={`${TEST_ID}.SearchInput`}
      />
      {contents && (
        <span
          className="ml-auto text-[12px] text-ink-3"
          aria-live="polite"
          data-testid={`${TEST_ID}.Total`}
        >
          {isFiltering(filters)
            ? `${shown.length} of ${plural(issues.length, 'issue')}`
            : plural(issues.length, 'issue')}
        </span>
      )}
    </div>
  );
}

function FilterSelect({
  label,
  testId,
  value,
  onChange,
  children,
}: {
  label: string;
  testId: string;
  value: string | null;
  onChange: (value: string) => void;
  children: ReactNode;
}) {
  return (
    <label className="flex items-center gap-1.5 text-[11.5px] text-ink-3">
      {label}
      <NativeSelect
        className="w-auto max-w-[180px]"
        value={value ?? ''}
        onChange={(event) => onChange(event.target.value)}
        data-testid={testId}
      >
        {children}
      </NativeSelect>
    </label>
  );
}

/**
 * The page's two writes. What is being saved is held per area and part, so both places an area is
 * listed show it at once; a refusal is shown in the group that asked.
 */
function useContentsWrites(releaseId: string) {
  const setArea = useSetReleaseArea(releaseId);
  const move = useMoveReleaseIssue(releaseId);
  const [sending, setSending] = useState<ReadonlyMap<string, ReleaseAreaInput>>(new Map());
  const [refusal, setRefusal] = useState<{ at: string; text: string } | null>(null);
  const [movedKey, setMovedKey] = useState<string | null>(null);

  const slot = (areaId: string | null, part: number) => `${areaId ?? NONE}:${part}`;

  const saveArea = async (at: string, input: ReleaseAreaInput): Promise<boolean> => {
    const to = slot(input.areaId, input.part);
    setRefusal(null);
    setSending((current) => new Map(current).set(to, input));
    try {
      await setArea.mutateAsync(input);
      return true;
    } catch (error) {
      setRefusal({ at, text: refusalOf(error) });
      return false;
    } finally {
      setSending((current) => {
        if (current.get(to) !== input) return current;
        const next = new Map(current);
        next.delete(to);
        return next;
      });
    }
  };

  const moveIssue = async (at: string, key: string, part: number) => {
    setRefusal(null);
    try {
      await move.mutateAsync({ key, input: { part } });
      toast(`${key} moved to part ${part}`, { variant: 'success' });
      setMovedKey(key);
    } catch (error) {
      setRefusal({ at, text: refusalOf(error) });
    }
  };

  return {
    saveArea,
    moveIssue,
    sendingTo: (areaId: string | null, part: number) => sending.get(slot(areaId, part)),
    refusalAt: (at: string) => (refusal?.at === at ? refusal.text : null),
    movingKey: move.isPending ? move.variables.key : null,
    movedKey,
    focused: () => setMovedKey(null),
  };
}

/** A 403 here means access was lost while the page was open: the server's sentence says so. */
function refusalOf(error: unknown): string {
  return error instanceof ApiError && error.status === 403 ? error.detail : refusalText(error);
}
