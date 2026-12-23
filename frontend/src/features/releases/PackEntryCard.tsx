/** Plan 044, S2 — one issue of a part: what it is, what to check, and what a tester does with it. */
import { Link as RouterLink } from 'react-router-dom';
import type { PackEntry, PackIssue } from '../../api/types';
import { MarkdownText } from '../../components/MarkdownText';
import { Badge } from '../../components/kit';
import { Button } from '../../components/ui';
import { Switch } from '../../components/ui/switch';
import { formatDateTime } from '../../lib/format';
import { packMarkLabels, testStateLabels, verdictResultLabels } from '../../lib/labels';
import { PackEntryEditor } from './PackEntryEditor';
import { entryMarks, type EntryDraft } from './packView';
import { NeedMarks } from './ReleaseContentsRow';
import { useFocusOnClose } from './useFocusOnClose';

const TEST_ID = 'Pack';

/** What may be done to an entry of a cut release. */
export interface EntryActions {
  onRecord: (opener: HTMLElement) => void;
  recording: boolean;
  onEdit: () => void;
  onChange: (next: EntryDraft) => void;
  onSave: () => void;
  onCancel: () => void;
  /** Absent with AI off. */
  onRedraft?: (opener: HTMLElement) => void;
  redrafting: boolean;
  onToggleEvidence: () => void;
}

export function PackEntryCard({
  issue,
  draft,
  saving,
  refusal,
  actions,
}: {
  issue: PackIssue;
  draft?: EntryDraft;
  saving: boolean;
  /** A save that was made without the editor and was refused. */
  refusal?: string;
  /** Absent on a closed release, which is read-only. */
  actions?: EntryActions;
}) {
  const { entry, key } = issue;
  const editButton = useFocusOnClose(draft !== undefined);

  return (
    <li className="rounded-xl border border-line bg-panel px-4 py-3" data-testid={`${TEST_ID}.Entry`}>
      <div className="flex flex-wrap items-center gap-2">
        <h3 className="m-0 min-w-0 flex-1 text-[13px] font-semibold text-ink">
          <RouterLink
            to={`/issues/${encodeURIComponent(key)}`}
            data-testid={`${TEST_ID}.IssueLink`}
            className="mr-2 font-mono text-[12px] font-normal text-steel no-underline hover:underline"
          >
            {key}
          </RouterLink>
          {issue.title}
        </h3>
        <Badge tone="plain">{testStateLabels[issue.testState]}</Badge>
        {issue.mustTest && <Badge tone="plain">Must test</Badge>}
      </div>

      <NeedMarks needs={issue.needs} testId={TEST_ID} />
      {issue.failed && <FailedVerdict verdict={issue.failed} />}
      {entry && <Marks entry={entry} />}

      <div className="mt-2">
        {draft && actions ? (
          <PackEntryEditor
            issueKey={key}
            draft={draft}
            saving={saving}
            onChange={actions.onChange}
            onSave={actions.onSave}
            onCancel={actions.onCancel}
          />
        ) : entry ? (
          <MarkdownText text={entry.body} attachments={[]} />
        ) : (
          <p className="m-0 text-[12.5px] text-ink-3">Nothing written yet.</p>
        )}
      </div>

      {actions && !draft && (
        <div className="mt-3 flex flex-wrap items-center gap-2">
          <Button
            size="sm"
            aria-label={`Record verdict: ${key}`}
            disabled={actions.recording}
            onClick={(event) => actions.onRecord(event.currentTarget)}
            data-testid={`${TEST_ID}.RecordButton`}
          >
            Record
          </Button>
          <Button
            ref={editButton}
            size="sm"
            aria-label={entry ? `Edit: ${key}` : `Write by hand: ${key}`}
            disabled={saving}
            onClick={actions.onEdit}
            data-testid={`${TEST_ID}.EditButton`}
          >
            {entry ? 'Edit' : 'Write by hand'}
          </Button>
          {entry && actions.onRedraft && (
            <Button
              size="sm"
              variant="quiet"
              aria-label={`Redraft: ${key}`}
              disabled={actions.redrafting || saving}
              onClick={(event) => actions.onRedraft?.(event.currentTarget)}
              data-testid={`${TEST_ID}.RedraftButton`}
            >
              Redraft
            </Button>
          )}
          {entry && (
            <label className="ml-auto flex min-h-6 cursor-pointer items-center gap-2 text-[11.5px] text-ink-3">
              <Switch
                aria-label={`Close by evidence: ${key}`}
                checked={saving ? !entry.evidenceOnly : entry.evidenceOnly}
                aria-disabled={saving}
                onCheckedChange={() => {
                  if (!saving) actions.onToggleEvidence();
                }}
                data-testid={`${TEST_ID}.EvidenceSwitch`}
              />
              Close by evidence
            </label>
          )}
          {saving && (
            <span role="status" className="text-[11.5px] text-ink-3">
              Saving…
            </span>
          )}
        </div>
      )}
      {refusal && (
        <p role="alert" className="m-0 mt-2 text-[12.5px] text-[color:var(--color-failed)]">
          {refusal}
        </p>
      )}
    </li>
  );
}

/** Who wrote the entry and when, and what has happened to the issue since. */
function Marks({ entry }: { entry: PackEntry }) {
  return (
    <p className="m-0 mt-1 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
      <span>{entry.editedBy ? `Edited by ${entry.editedBy.displayName}` : 'Drafted'}</span>
      <span>{formatDateTime(entry.writtenAt)}</span>
      {entryMarks(entry).map((mark) => (
        <Badge key={mark} tone="plain">
          {packMarkLabels[mark]}
        </Badge>
      ))}
    </p>
  );
}

function FailedVerdict({ verdict }: { verdict: NonNullable<PackIssue['failed']> }) {
  return (
    <div className="mt-1 text-[12px] text-ink-2" data-testid={`${TEST_ID}.FailedVerdict`}>
      <p className="m-0 text-[color:var(--color-failed)]">
        {`${verdictResultLabels[verdict.result]}, recorded by ${verdict.recordedBy.displayName} ${formatDateTime(verdict.recordedAt)}`}
      </p>
      {verdict.note && <MarkdownText text={verdict.note} attachments={[]} />}
    </div>
  );
}
