/** Plan 046, S3 — ruling a question a bug, and closing a finding without logging it. */
import { useState, type FormEvent, type ReactNode } from 'react';
import { useCloseFinding, useFindings, useUpdateFinding } from '../../api/queries';
import type { Finding, FindingCloseReason } from '../../api/types';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { Textarea } from '../../components/ui/textarea';
import { findingCloseReasonLabels } from '../../lib/labels';
import {
  changedParts,
  findingRefusal,
  isFindingChanged,
  reportOf,
  valuesOf,
} from './findingReport';
import { Field } from './FindingReportForm';
import { TheirChanges } from './TheirChanges';

export interface FindingDialogProps {
  projectId: string;
  releaseId: string;
  finding: Finding;
  stackName: (id: string) => string;
  onClose: () => void;
  /** Puts the focus back, the button that opened the dialog being gone once the finding moved. */
  onCloseAutoFocus: (event: Event) => void;
}

export function RuleBugDialog({
  projectId,
  releaseId,
  finding,
  stackName,
  onClose,
  onCloseAutoFocus,
}: FindingDialogProps) {
  const [openedAt] = useState(finding);
  const [expected, setExpected] = useState(finding.expected ?? '');
  const [decidedBy, setDecidedBy] = useState(finding.decidedBy ?? '');
  const [missed, setMissed] = useState(false);
  const rule = useUpdateFinding(projectId, releaseId, finding.id);
  const theirs = changedParts(openedAt, finding, stackName);

  const submit = () => {
    if (!expected.trim() || !decidedBy.trim()) {
      setMissed(true);
      return;
    }
    rule.mutate(
      {
        ...reportOf({ ...valuesOf(finding), kind: 'BUG', expected, decidedBy }, finding.testId),
        rowVersion: finding.rowVersion,
      },
      { onSuccess: onClose },
    );
  };
  const required = (value: string) =>
    missed && !value.trim() ? ['Say this to rule it a bug.'] : undefined;

  return (
    <Shell
      title="It is a bug"
      description="Say what should happen and what now decides it. The ruling is posted on the found-in issue."
      testId="Finding.RuleBugDialog"
      busy={rule.isPending}
      typed={expected !== (openedAt.expected ?? '') || decidedBy !== (openedAt.decidedBy ?? '')}
      submitLabel="Save ruling"
      onSubmit={submit}
      onClose={onClose}
      onCloseAutoFocus={onCloseAutoFocus}
      failure={findingRefusal(rule.error)}
      theirs={(theirs.length > 0 || isFindingChanged(rule.error)) && <TheirChanges parts={theirs} />}
    >
      <Field label="Expected result" error={required(expected)}>
        {(control) => (
          <Textarea
            {...control}
            data-testid="Finding.RuleBugDialog.Expected"
            maxLength={4000}
            value={expected}
            onChange={(event) => setExpected(event.target.value)}
          />
        )}
      </Field>
      <Field label="Decided by" error={required(decidedBy)}>
        {(control) => (
          <Textarea
            {...control}
            data-testid="Finding.RuleBugDialog.DecidedBy"
            maxLength={2000}
            value={decidedBy}
            onChange={(event) => setDecidedBy(event.target.value)}
          />
        )}
      </Field>
    </Shell>
  );
}

/** `notABug` is the question's own button: the reason is chosen already. */
export function CloseFindingDialog({
  projectId,
  releaseId,
  finding,
  stackName,
  notABug,
  onClose,
  onCloseAutoFocus,
}: FindingDialogProps & { notABug: boolean }) {
  const [openedAt] = useState(finding);
  const reasons = Object.entries(findingCloseReasonLabels).filter(
    ([value]) => value !== 'NOT_A_BUG' || finding.kind === 'BUG',
  ) as [FindingCloseReason, string][];
  const [reason, setReason] = useState<FindingCloseReason>(
    notABug ? 'NOT_A_BUG' : (reasons[0]?.[0] ?? 'CANNOT_REPRODUCE'),
  );
  const [note, setNote] = useState('');
  const [duplicateOfId, setDuplicateOfId] = useState('');
  const [missed, setMissed] = useState(false);
  const close = useCloseFinding(projectId, releaseId, finding.id);
  const others = useFindings(projectId, { size: 200 }, { enabled: reason === 'DUPLICATE' });
  const theirs = changedParts(openedAt, finding, stackName);

  const duplicate = reason === 'DUPLICATE';
  const needsNote = !duplicate;
  const submit = () => {
    if ((needsNote && !note.trim()) || (duplicate && !duplicateOfId)) {
      setMissed(true);
      return;
    }
    close.mutate(
      {
        rowVersion: finding.rowVersion,
        reason,
        note: note.trim() || null,
        ...(duplicate ? { duplicateOfId } : {}),
      },
      { onSuccess: onClose },
    );
  };

  return (
    <Shell
      title={notABug ? 'Not a bug' : `Close finding ${finding.number}`}
      description={
        notABug
          ? 'Say why. The ruling is posted on the found-in issue.'
          : 'The finding stays listed and can be reopened.'
      }
      testId="Finding.CloseDialog"
      busy={close.isPending}
      typed={note !== ''}
      submitLabel="Close finding"
      onSubmit={submit}
      onClose={onClose}
      onCloseAutoFocus={onCloseAutoFocus}
      failure={findingRefusal(close.error)}
      theirs={(theirs.length > 0 || isFindingChanged(close.error)) && <TheirChanges parts={theirs} />}
    >
      {!notABug && (
        <Field label="Close as">
          {(control) => (
            <NativeSelect
              {...control}
              data-testid="Finding.CloseDialog.Reason"
              value={reason}
              onChange={(event) => {
                setReason(event.target.value as FindingCloseReason);
                setMissed(false);
              }}
            >
              {reasons.map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </NativeSelect>
          )}
        </Field>
      )}
      {duplicate && (
        <Field
          label="Duplicate of"
          error={missed && !duplicateOfId ? ['Pick the finding it repeats.'] : undefined}
        >
          {(control) => (
            <NativeSelect
              {...control}
              data-testid="Finding.CloseDialog.DuplicateOf"
              value={duplicateOfId}
              onChange={(event) => setDuplicateOfId(event.target.value)}
            >
              <option value="">{others.isPending ? 'Reading the findings…' : 'Pick a finding'}</option>
              {(others.data?.items ?? [])
                .filter((other) => other.id !== finding.id && other.closeReason !== 'DUPLICATE')
                .map((other) => (
                  <option key={other.id} value={other.id}>
                    {`${other.stackName} ${other.version} #${other.number} ${other.title}`}
                  </option>
                ))}
            </NativeSelect>
          )}
        </Field>
      )}
      {duplicate && others.isError && (
        <p role="alert" className="m-0 flex flex-wrap items-center gap-2 text-[12px] text-ink-2">
          The findings could not be read.
          <Button size="sm" onClick={() => void others.refetch()} data-testid="Finding.CloseDialog.Retry">
            Try again
          </Button>
        </p>
      )}
      <Field
        label={notABug ? 'Reason' : needsNote ? 'Note' : 'Note (optional)'}
        error={missed && needsNote && !note.trim() ? ['Say why.'] : undefined}
      >
        {(control) => (
          <Textarea
            {...control}
            data-testid="Finding.CloseDialog.Note"
            maxLength={2000}
            value={note}
            onChange={(event) => setNote(event.target.value)}
          />
        )}
      </Field>
    </Shell>
  );
}

function Shell({
  title,
  description,
  testId,
  busy,
  typed,
  submitLabel,
  onSubmit,
  onClose,
  onCloseAutoFocus,
  failure,
  theirs,
  children,
}: {
  title: string;
  description: string;
  testId: string;
  busy: boolean;
  /** Whether a press outside would lose something. */
  typed: boolean;
  submitLabel: string;
  onSubmit: () => void;
  onClose: () => void;
  onCloseAutoFocus: (event: Event) => void;
  failure: string | null;
  theirs: ReactNode;
  children: ReactNode;
}) {
  const submit = (event: FormEvent) => {
    event.preventDefault();
    onSubmit();
  };

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent
        className="max-h-[90vh] overflow-y-auto"
        data-testid={testId}
        onCloseAutoFocus={onCloseAutoFocus}
        onInteractOutside={(event) => {
          if (typed) event.preventDefault();
        }}
      >
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <form noValidate onSubmit={submit} className="mt-3 flex flex-col gap-3">
          {theirs}
          {children}
          {failure && (
            <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
              {failure}
            </p>
          )}
          <DialogFooter className="mt-2">
            <Button onClick={onClose} data-testid={`${testId}.Cancel`}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              disabled={busy}
              aria-busy={busy}
              data-testid={`${testId}.Submit`}
            >
              {busy ? 'Saving…' : submitLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
