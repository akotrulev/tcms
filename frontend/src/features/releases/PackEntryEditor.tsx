/**
 * Plan 044, S2 — one sheet entry being edited: the text and its open questions.
 *
 * A plain textarea, not `MarkdownEditor`: an entry has no files of its own in the contract, so an
 * upload named here would be swept and shown as removed.
 */
import { MarkdownText } from '../../components/MarkdownText';
import { Button, Input, Textarea } from '../../components/ui';
import { draftBlocker, QUESTIONS_LIMIT, type DraftQuestion, type EntryDraft } from './packView';

const TEST_ID = 'Pack';

export function PackEntryEditor({
  issueKey,
  draft,
  saving,
  onChange,
  onSave,
  onCancel,
}: {
  issueKey: string;
  draft: EntryDraft;
  saving: boolean;
  onChange: (next: EntryDraft) => void;
  onSave: () => void;
  onCancel: () => void;
}) {
  const blocker = draftBlocker(draft);
  const setQuestion = (id: number, patch: Partial<DraftQuestion>) =>
    onChange({
      ...draft,
      questions: draft.questions.map((row) => (row.id === id ? { ...row, ...patch } : row)),
    });
  const addQuestion = () =>
    onChange({
      ...draft,
      questions: [
        ...draft.questions,
        { id: Math.max(-1, ...draft.questions.map((row) => row.id)) + 1, question: '', assume: '' },
      ],
    });

  return (
    <div className="flex flex-col gap-2">
      {draft.theirs && <Theirs entry={draft.theirs} evidenceOnly={draft.evidenceOnly} />}

      <Textarea
        autoFocus
        aria-label={`What to check: ${issueKey}`}
        className="field-sizing-content max-h-[60vh] min-h-48 font-mono"
        value={draft.body}
        readOnly={saving}
        onChange={(event) => onChange({ ...draft, body: event.target.value })}
        data-testid={`${TEST_ID}.EntryBody`}
      />

      <fieldset className="m-0 flex flex-col gap-2 border-0 p-0">
        <legend className="mb-1 p-0 text-[11.5px] text-ink-3">Open questions</legend>
        {draft.questions.map((row, position) => (
          <div key={row.id} className="flex flex-wrap items-center gap-2">
            <Input
              className="min-w-[200px] flex-1"
              aria-label={`Question ${position + 1}`}
              placeholder="What nothing written decides"
              value={row.question}
              readOnly={saving}
              onChange={(event) => setQuestion(row.id, { question: event.target.value })}
              data-testid={`${TEST_ID}.QuestionInput`}
            />
            <Input
              className="min-w-[200px] flex-1"
              aria-label={`Assumption ${position + 1}`}
              placeholder="Test against this"
              value={row.assume}
              readOnly={saving}
              onChange={(event) => setQuestion(row.id, { assume: event.target.value })}
              data-testid={`${TEST_ID}.AssumeInput`}
            />
            <Button
              size="sm"
              variant="quiet"
              disabled={saving}
              aria-label={`Remove question ${position + 1}`}
              onClick={() =>
                onChange({ ...draft, questions: draft.questions.filter(({ id }) => id !== row.id) })
              }
              data-testid={`${TEST_ID}.RemoveQuestionButton`}
            >
              Remove
            </Button>
          </div>
        ))}
        <div>
          <Button
            size="sm"
            variant="quiet"
            disabled={saving || draft.questions.length >= QUESTIONS_LIMIT}
            onClick={addQuestion}
            data-testid={`${TEST_ID}.AddQuestionButton`}
          >
            Add a question
          </Button>
        </div>
      </fieldset>

      {draft.refusal && (
        <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
          {draft.refusal}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-2">
        <Button
          size="sm"
          variant="primary"
          disabled={saving || blocker !== null}
          aria-busy={saving}
          onClick={onSave}
          data-testid={`${TEST_ID}.SaveButton`}
        >
          {saving ? 'Saving…' : 'Save'}
        </Button>
        <Button size="sm" disabled={saving} onClick={onCancel} data-testid={`${TEST_ID}.CancelButton`}>
          Cancel
        </Button>
        {blocker !== null && <span className="text-[11.5px] text-ink-3">{blocker}</span>}
      </div>
    </div>
  );
}

/** Somebody else saved this entry while it was open here. */
function Theirs({
  entry,
  evidenceOnly,
}: {
  entry: NonNullable<EntryDraft['theirs']>;
  /** The mark this draft will save over theirs. */
  evidenceOnly: boolean;
}) {
  return (
    <div
      role="alert"
      className="rounded-lg border border-line bg-wash-2 px-3 py-2 text-[12.5px] text-ink"
      data-testid={`${TEST_ID}.Changed`}
    >
      <p className="m-0 font-semibold">
        {`${(entry.editedBy ?? entry.writtenBy).displayName} saved this entry while you were here.`}
      </p>
      <MarkdownText text={entry.body} attachments={[]} />
      {entry.questions.length > 0 && (
        <ul className="m-0 mt-1 pl-4">
          {entry.questions.map((asked) => (
            <li key={`${asked.question}\n${asked.assume}`}>
              {`${asked.question} Assume: ${asked.assume}`}
            </li>
          ))}
        </ul>
      )}
      {entry.evidenceOnly !== evidenceOnly && (
        <p className="m-0 mt-1">
          {entry.evidenceOnly ? 'Theirs is marked evidence only.' : 'Theirs is not marked evidence only.'}
        </p>
      )}
      <p className="m-0 mt-1 text-ink-3">What you typed is kept. Saving now replaces theirs.</p>
    </div>
  );
}
