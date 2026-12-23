import { useState, type ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { AreaTestState, ReleaseAreaInput, ReleaseIssue, UserRef } from '../../api/types';
import { Badge } from '../../components/kit';
import { Button, Input } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { areaTestStateLabels } from '../../lib/labels';
import { ReleaseContentsRow, type MoveControl } from './ReleaseContentsRow';
import type { RowActions } from './ReleaseRowTesting';
import { CountList } from './ReleaseTestingPanel';
import { countStates } from './testingSummary';

const TEST_ID = 'ReleaseContents';

/** One area's, or one part's, controls on a cut release. Absent on a closed one, which is read-only. */
export interface AreaEditing {
  /** The people an owner is picked from. */
  people: readonly UserRef[];
  me: string | undefined;
  /** Set when the controls are drawn but the caller may not use them. */
  disabledReason: string | undefined;
  /** Resolves false when the server refused. */
  onSave: (input: ReleaseAreaInput) => Promise<boolean>;
  moveOf: (issue: ReleaseIssue) => MoveControl;
  actionsOf: (issue: ReleaseIssue) => RowActions;
}

/**
 * A release area within one audience: its count, which part it is, its name and owner, and its
 * issues. An area listed under two audiences has one owner and name, so changing either changes both.
 */
export function ReleaseAreaGroup({
  projectId,
  areaId,
  areaName,
  audienceName,
  part,
  highestPart,
  owner,
  ownerId,
  name,
  issues,
  refusal,
  showTesting,
  testState,
  starting,
  editing,
  sheet,
  caseActions,
  looking,
  onShowCases,
  runCount = 0,
  running = false,
  links,
}: {
  projectId: string;
  areaId: string | null;
  areaName: string;
  audienceName: string;
  part: number;
  highestPart: number;
  owner: UserRef | null;
  /** The owner as it should now be: the one being saved, if a save is in flight. */
  ownerId: string | null;
  name: string | null;
  issues: readonly ReleaseIssue[];
  refusal: string | null;
  showTesting: boolean;
  testState: AreaTestState | undefined;
  /** True while this area's "Start testing" is on its way. */
  starting: boolean;
  editing?: AreaEditing;
  /** The part's sheet controls, under its heading. */
  sheet?: ReactNode;
  /** Suggest and Run for the part, on a cut release. */
  caseActions?: ReactNode;
  looking: (issueKey: string) => boolean;
  onShowCases: (issueKey: string, opener: HTMLElement) => void;
  /** The part's runbook runs (plan 045); a running one is number `runCount`. */
  runCount?: number;
  running?: boolean;
  /** The area's runbook, and where the part's runs are listed. */
  links: { runbook: string; runs: string };
}) {
  const split = highestPart > 1;
  const label = split ? `${areaName}, part ${part}` : areaName;
  const save = (change: Partial<Pick<ReleaseAreaInput, 'ownerId' | 'name' | 'started'>>) =>
    editing?.onSave({ areaId, part, ownerId, name, ...change }) ?? Promise.resolve(false);

  return (
    <div className="border-t border-line first:border-t-0" data-testid={`${TEST_ID}.AreaGroup`}>
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5 px-3.5 pt-2 pb-1.5">
        <h3 className="m-0 text-[12.5px] font-semibold text-ink">{`${areaName} · ${issues.length}`}</h3>
        {split && (
          <span className="text-[11.5px] text-ink-3">{`part ${part} of ${highestPart}`}</span>
        )}
        {editing && (split || name !== null) ? (
          <PartName
            name={name}
            label={`Name of ${label} for ${audienceName}`}
            disabled={editing.disabledReason !== undefined}
            title={editing.disabledReason}
            onSave={(next) => save({ name: next })}
          />
        ) : (
          name !== null && <span className="text-[12px] text-ink-2">{name}</span>
        )}
        {showTesting && testState && (
          <Badge tone="plain" data-testid={`${TEST_ID}.AreaStateChip`}>
            {areaTestStateLabels[testState]}
          </Badge>
        )}
        {showTesting && (
          <span className="flex flex-wrap gap-x-2 text-[11.5px] text-ink-3">
            <CountList counts={countStates(issues)} />
          </span>
        )}
        <RouterLink
          to={links.runbook}
          aria-label={`Runbook of ${label} for ${audienceName}`}
          className="text-[11.5px] text-steel no-underline hover:underline"
          data-testid={`${TEST_ID}.RunbookLink`}
        >
          Runbook
        </RouterLink>
        {runCount > 0 && (
          <RouterLink
            to={links.runs}
            aria-label={`Runs (${runCount}) of ${label} for ${audienceName}`}
            className="text-[11.5px] text-steel no-underline hover:underline"
            data-testid={`${TEST_ID}.RunsLink`}
          >
            {`Runs (${runCount})`}
          </RouterLink>
        )}
        {running && <Badge tone="steel">{`Run ${runCount} running`}</Badge>}
        {editing && testState === 'TO_DO' && (
          <Button
            size="sm"
            aria-label={`Start testing ${label} for ${audienceName}`}
            disabled={editing.disabledReason !== undefined || starting}
            title={editing.disabledReason}
            onClick={() => void save({ started: true })}
            data-testid={`${TEST_ID}.StartTestingButton`}
          >
            {starting ? 'Starting…' : 'Start testing'}
          </Button>
        )}
        {editing ? (
          <label className="ml-auto flex items-center gap-1.5 text-[11.5px] text-ink-3">
            Owner
            <NativeSelect
              className="w-auto max-w-[180px]"
              aria-label={`Owner of ${label} for ${audienceName}`}
              disabled={editing.disabledReason !== undefined}
              title={editing.disabledReason}
              value={ownerId ?? ''}
              onChange={(event) => void save({ ownerId: event.target.value || null })}
              data-testid={`${TEST_ID}.OwnerSelect`}
            >
              <option value="">Nobody</option>
              {editing.me && <option value={editing.me}>Me</option>}
              {editing.people
                .filter((person) => person.id !== editing.me)
                .map((person) => (
                  <option key={person.id} value={person.id}>
                    {person.displayName}
                  </option>
                ))}
            </NativeSelect>
          </label>
        ) : (
          <span className="ml-auto text-[11.5px] text-ink-3">
            {`Owner: ${owner?.displayName ?? 'Nobody'}`}
          </span>
        )}
      </div>
      {refusal && (
        <p role="alert" className="m-0 px-3.5 pb-1.5 text-[12px] text-[color:var(--color-failed)]">
          {refusal}
        </p>
      )}
      {caseActions}
      {sheet}
      <ul className="m-0 list-none p-0">
        {issues.map((issue) => (
          <ReleaseContentsRow
            key={issue.key}
            projectId={projectId}
            issue={issue}
            showResult={showTesting}
            actions={editing?.actionsOf(issue)}
            move={editing?.moveOf(issue)}
            looking={looking(issue.key)}
            onShowCases={(opener) => onShowCases(issue.key, opener)}
          />
        ))}
      </ul>
    </div>
  );
}

/** Saved on Enter or on leaving the field; Escape puts the saved name back. A refused name stays typed. */
function PartName({
  name,
  label,
  disabled,
  title,
  onSave,
}: {
  name: string | null;
  label: string;
  disabled: boolean;
  title: string | undefined;
  onSave: (name: string | null) => Promise<boolean>;
}) {
  const [draft, setDraft] = useState<string | null>(null);

  const commit = async () => {
    if (draft === null) return;
    const next = draft.trim() || null;
    setDraft(null);
    if (next !== name && !(await onSave(next))) setDraft((current) => current ?? draft);
  };

  return (
    <Input
      className="w-[180px]"
      aria-label={label}
      placeholder="Name this part"
      maxLength={60}
      disabled={disabled}
      title={title}
      value={draft ?? name ?? ''}
      onChange={(event) => setDraft(event.target.value)}
      onBlur={() => void commit()}
      onKeyDown={(event) => {
        if (event.key === 'Enter') void commit();
        if (event.key === 'Escape') setDraft(null);
      }}
      data-testid={`${TEST_ID}.PartNameInput`}
    />
  );
}
