import { ChevronDown, ChevronRight, Clock } from 'lucide-react';
import { useRef, useState, type ReactNode } from 'react';
import { Link as RouterLink, useSearchParams } from 'react-router-dom';
import { ApiError } from '../../api/client';
import {
  useAssist,
  useClearVerdict,
  useMoveReleaseIssue,
  useProjectMembers,
  useRecordVerdict,
  useReleaseContents,
  useSetMustTest,
  useSetReleaseArea,
} from '../../api/queries';
import type { ReleaseAreaInput, ReleaseContents, ReleaseIssue, UserRef } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { useCan } from '../../auth/useCan';
import { DataRegion, EmptyState } from '../../components/DataRegion';
import { Button, Checkbox, Input } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { findingsPath } from '../../lib/findingPaths';
import { plural } from '../../lib/format';
import { areaTestStateLabels, runWaitingFilterLabels, testStateLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { runbookPath } from '../../lib/runbookPaths';
import { toast } from '../../notifications/toast';
import { SuggestKeyNotices } from '../tracker/SuggestCasesNotices';
import { useSuggestCases } from '../tracker/useSuggestCases';
import { CarriedList } from './CarriedList';
import { packPath } from './packView';
import { ReleaseAreaGroup, type AreaEditing } from './ReleaseAreaGroup';
import { AreaCaseActions } from './ReleaseCases';
import {
  FILTER_PARAMS,
  MINE,
  NOBODY,
  NONE,
  WAITING,
  filterIssues,
  isFiltering,
  isWaiting,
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
import { ReleaseStepButtons } from './ReleaseStepButtons';
import { CountList, TestingSummary } from './ReleaseTestingPanel';
import { AreaSheet } from './SheetStatus';
import { countStates, hasTesting } from './testingSummary';
import { useWritePacks } from './useWritePacks';
import { VerdictDrawer } from './VerdictDrawer';
import { WriteAll } from './WriteAll';

const TEST_ID = 'ReleaseContents';

/**
 * Plans 041 S2 and 043 S1 — a cut or closed release's issues by audience and then by area, filtered by
 * what the address says. A cut release is tested here and its owners, part names and parts changed; a
 * closed one is read-only. Each part has its sheet (plan 044), written from here on the person's key.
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
  const recordVerdict = useRecordVerdict(projectId, releaseId);
  const clearVerdict = useClearVerdict(projectId, releaseId);
  const mustTest = useSetMustTest(releaseId);
  const [recording, setRecording] = useState<{ key: string; opener: HTMLElement } | null>(null);
  const page = useRef<HTMLDivElement>(null);
  const [params, setParams] = useSearchParams();
  const [collapsed, setCollapsed] = useState<ReadonlySet<string>>(new Set());

  const data = contents.data;
  const ai = useAssist().data?.enabled === true;
  /* Every read and write of a sheet costs `project:contribute`: without it none is offered. */
  const sheets = gate.can('project:contribute');
  const writing = useWritePacks(projectId, releaseId, {
    enabled: ai && sheets && data?.status === 'CUT',
  });
  const suggesting = useSuggestCases(projectId, {
    enabled: ai && sheets && data?.status === 'CUT',
  });
  const looking = (key: string) => suggesting.runOf(key)?.state === 'looking';
  const filters = readFilters(params, data);
  const people = peopleOf(members.data ?? [], data?.releaseAreas ?? []);
  const shown = data ? filterIssues(data, filters, me) : [];
  const showTesting = data !== undefined && hasTesting(data);
  const recordingIssue = data?.issues.find((issue) => issue.key === recording?.key);
  const savingKeys = [
    recordVerdict.isPending ? recordVerdict.variables.key : null,
    clearVerdict.isPending ? clearVerdict.variables.key : null,
  ];

  /* The person the owner filter names, for By person to show as pressed. */
  const ownerChosen =
    filters.owner === NOBODY ? null : filters.owner === MINE ? me : (filters.owner ?? undefined);
  const chooseOwner = (ownerId: string | null) => {
    const value = ownerId === null ? NOBODY : ownerId === me ? MINE : ownerId;
    setFilter('owner', value === filters.owner ? '' : value);
  };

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
      actionsOf: (issue) => ({
        saving: savingKeys.includes(issue.key),
        recordDisabled: disabledReason !== undefined,
        onRecord: (opener) => setRecording({ key: issue.key, opener }),
        mustTestDisabled:
          !gate.can('issue:write') || (mustTest.isPending && mustTest.variables.key === issue.key),
        onToggleMustTest: () => mustTest.mutate({ key: issue.key, mustTest: !issue.mustTest }),
      }),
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
        <div className="flex flex-wrap items-center border-b border-line bg-field/60">
          <h2 className="m-0 flex-1 text-[13px] font-semibold text-ink">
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
          {showTesting && (
            <p className="m-0 flex flex-wrap gap-x-2 px-3.5 text-[11.5px] text-ink-3">
              <CountList counts={countStates(audience.areas.flatMap((area) => area.issues))} />
            </p>
          )}
        </div>
        {open
          && audience.areas.flatMap((area) =>
            area.parts.map(({ part, issues }) => {
              const at = `${audienceKey}:${area.areaId ?? NONE}:${part}`;
              const record = releaseAreaAt(loaded, area.areaId, part);
              const sending = writes.sendingTo(area.areaId, part);
              const label =
                partNumbers(loaded, area.areaId).length > 1 ? `${area.name}, part ${part}` : area.name;
              return (
                <ReleaseAreaGroup
                  key={at}
                  projectId={projectId}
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
                  showTesting={showTesting}
                  testState={record?.testState}
                  starting={sending?.started === true}
                  editing={editingOf(loaded, at)}
                  looking={looking}
                  onShowCases={(key, opener) => setRecording({ key, opener })}
                  caseActions={
                    sheets && loaded.status === 'CUT' && (
                      <AreaCaseActions
                        projectId={projectId}
                        release={loaded}
                        label={label}
                        audienceName={audience.name}
                        issues={loaded.issues.filter(
                          (issue) =>
                            listedId(loaded.areas, issue.areaId) === area.areaId
                            && issue.part === part,
                        )}
                        suggest={ai ? { looking, onSuggest: suggesting.suggest } : undefined}
                      />
                    )
                  }
                  runCount={record?.runCount}
                  running={record?.running}
                  links={{
                    runbook: runbookPath(projectId, area.areaId),
                    runs: packPath(projectId, releaseId, { areaId: area.areaId, part }),
                  }}
                  sheet={
                    sheets && (
                      <AreaSheet
                        projectId={projectId}
                        releaseId={releaseId}
                        areaId={area.areaId}
                        part={part}
                        label={label}
                        written={record?.sheetWritten ?? 0}
                        total={record?.sheetTotal ?? 0}
                        closed={loaded.status !== 'CUT'}
                        ai={ai}
                        jobs={writing.jobs.data}
                        asking={writing.asking}
                        onWrite={writing.write}
                      />
                    )
                  }
                />
              );
            }),
          )}
      </section>
    );
  };

  const issuesOf = (loaded: ReleaseContents) => {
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
    return byAudienceAndArea(loaded, shown).map((audience) => audienceSection(loaded, audience));
  };

  return (
    <div ref={page} tabIndex={-1} className="mb-4 flex flex-col gap-3" data-testid={TEST_ID}>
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
          const summary = showTesting && (
            <TestingSummary
              contents={loaded}
              chosenOwner={ownerChosen}
              onChooseOwner={chooseOwner}
              steps={<ReleaseStepButtons projectId={projectId} contents={loaded} fallback={page} />}
            />
          );
          return (
            <div className="flex flex-col gap-3">
              {summary}
              <FindingsBar
                projectId={projectId}
                releaseId={releaseId}
                open={loaded.openFindingCount}
              />
              <WaitingCount
                count={loaded.issues.filter(isWaiting).length}
                chosen={filters.result === WAITING}
                onToggle={() => setFilter('result', filters.result === WAITING ? '' : WAITING)}
              />
              {ai && sheets && loaded.status === 'CUT' && (
                <WriteAll writing={writing} fallback={page} />
              )}
              <SuggestKeyNotices
                needsKey={suggesting.needsKey}
                onClose={suggesting.closeKeyPrompt}
                problem={suggesting.problem}
              />
              {issuesOf(loaded)}
              <CarriedList projectId={projectId} carried={loaded.carried} />
            </div>
          );
        }}
      </DataRegion>
      {data && recording && recordingIssue && (
        <VerdictDrawer
          key={recordingIssue.key}
          projectId={projectId}
          releaseId={releaseId}
          issue={recordingIssue}
          release={data}
          saving={savingKeys.includes(recordingIssue.key)}
          onRecord={(input) => recordVerdict.mutateAsync({ key: recordingIssue.key, input })}
          onClear={(replaces) => clearVerdict.mutateAsync({ key: recordingIssue.key, replaces })}
          onClose={() => setRecording(null)}
          opener={recording.opener}
          fallback={page}
        />
      )}
    </div>
  );
}

/** Plan 046: how many findings are still to verify, and every finding of the release. */
function FindingsBar({
  projectId,
  releaseId,
  open,
}: {
  projectId: string;
  releaseId: string;
  open: number;
}) {
  return (
    <div className="flex flex-wrap items-center gap-x-3 text-[12.5px] text-ink-2">
      {open > 0 && (
        <span data-testid={`${TEST_ID}.OpenFindingCount`}>{`${plural(open, 'finding')} to verify`}</span>
      )}
      <RouterLink
        to={findingsPath(projectId, releaseId)}
        className="min-h-6 text-steel no-underline hover:underline"
        data-testid={`${TEST_ID}.FindingsLink`}
      >
        Findings
      </RouterLink>
    </div>
  );
}

/**
 * Plan 045: how many issues wait for somebody's check, and the filter that shows them. Counted over
 * the rows, so it moves with a saved verdict before the page is read again.
 */
function WaitingCount({
  count,
  chosen,
  onToggle,
}: {
  count: number;
  chosen: boolean;
  onToggle: () => void;
}) {
  if (count === 0) return null;
  return (
    <Button
      size="sm"
      className="self-start"
      aria-pressed={chosen}
      onClick={onToggle}
      data-testid={`${TEST_ID}.WaitingCount`}
    >
      <Clock aria-hidden className="size-3 text-[color:var(--color-retest)]" />
      {`${count} waiting for your check`}
    </Button>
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
      {(contents === undefined || hasTesting(contents)) && (
        <TestingFilters filters={filters} onChange={onChange} />
      )}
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

/** Plan 043: by the area's state, the issue's result, and must-test. */
function TestingFilters({
  filters,
  onChange,
}: {
  filters: ReleaseFilters;
  onChange: (name: (typeof FILTER_PARAMS)[number], value: string) => void;
}) {
  return (
    <>
      <FilterSelect
        label="Area state"
        testId={`${TEST_ID}.StateFilter`}
        value={filters.areaState}
        onChange={(value) => onChange('state', value)}
      >
        <option value="">Any state</option>
        {Object.entries(areaTestStateLabels).map(([value, label]) => (
          <option key={value} value={value}>
            {label}
          </option>
        ))}
      </FilterSelect>
      <FilterSelect
        label="Result"
        testId={`${TEST_ID}.ResultFilter`}
        value={filters.result}
        onChange={(value) => onChange('result', value)}
      >
        <option value="">Any result</option>
        {Object.entries({ ...testStateLabels, ...runWaitingFilterLabels }).map(([value, label]) => (
          <option key={value} value={value}>
            {label}
          </option>
        ))}
      </FilterSelect>
      <label className="flex min-h-6 cursor-pointer items-center gap-1.5 text-[11.5px] text-ink-3">
        <Checkbox
          checked={filters.mustTest}
          onCheckedChange={(checked) => onChange('mustTest', checked === true ? 'true' : '')}
          data-testid={`${TEST_ID}.MustTestFilter`}
        />
        Must test only
      </label>
    </>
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
