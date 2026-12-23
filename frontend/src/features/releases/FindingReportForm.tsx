/** Plan 046, S3 — the report's parts as fields, for a new finding and for editing one. */
import { useId, type ReactNode } from 'react';
import type { ReleaseIssue, Stack } from '../../api/types';
import { MarkdownEditor } from '../../components/MarkdownEditor';
import { Checkbox, Input } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { Textarea } from '../../components/ui/textarea';
import { findingKindLabels, priorityLabels } from '../../lib/labels';
import { reportPartLabels, type ReportValues } from './findingReport';

const TEST_ID = 'Finding';

export type ChangeReport = <Part extends keyof ReportValues>(
  part: Part,
  value: ReportValues[Part],
) => void;

export function FindingReportForm({
  projectId,
  values,
  onChange,
  issues,
  stacks,
  errors,
  onStepsBusy,
  onActualBusy,
  focusTitle,
}: {
  projectId: string;
  values: ReportValues;
  onChange: ChangeReport;
  /** The release's issues, which "found in" is picked from, their tasks among them. */
  issues: readonly ReleaseIssue[];
  stacks: readonly Stack[];
  /** The server's field errors, by member name. */
  errors: Record<string, string[]> | null;
  onStepsBusy: (busy: boolean) => void;
  onActualBusy: (busy: boolean) => void;
  focusTitle?: boolean;
}) {
  const found = issues.flatMap((issue) => [issue, ...issue.tasks]);
  const unlisted = values.foundInKey && !found.some((issue) => issue.key === values.foundInKey);
  const live = stacks.filter((stack) => stack.archivedAt === null || stack.id === values.stackId);

  const testId = (part: keyof ReportValues) =>
    `${TEST_ID}.${part.charAt(0).toUpperCase()}${part.slice(1)}Input`;
  const text = (part: TextPart, maxLength: number, hint?: string, autoFocus?: boolean) => (
    <Field label={reportPartLabels[part]} error={errors?.[part]} hint={hint}>
      {(control) => (
        <Input
          {...control}
          autoFocus={autoFocus}
          data-testid={testId(part)}
          maxLength={maxLength}
          value={values[part]}
          onChange={(event) => onChange(part, event.target.value)}
        />
      )}
    </Field>
  );
  const long = (part: 'expected' | 'decidedBy', maxLength: number, hint: string) => (
    <Field label={reportPartLabels[part]} error={errors?.[part]} hint={hint}>
      {(control) => (
        <Textarea
          {...control}
          data-testid={testId(part)}
          maxLength={maxLength}
          className="field-sizing-content min-h-16"
          value={values[part]}
          onChange={(event) => onChange(part, event.target.value)}
        />
      )}
    </Field>
  );
  const editor = (part: 'steps' | 'actual', onBusy: (busy: boolean) => void, hint: string) => (
    <Field label={reportPartLabels[part]} error={errors?.[part]} hint={hint}>
      {(control) => (
        <MarkdownEditor
          id={control.id}
          value={values[part]}
          onChange={(value) => onChange(part, value)}
          onBusyChange={onBusy}
          projectId={projectId}
          testId={`${TEST_ID}.${part === 'steps' ? 'Steps' : 'Actual'}`}
        />
      )}
    </Field>
  );

  return (
    <div className="flex flex-col gap-3">
      {text('title', 200, undefined, focusTitle)}
      <div className="grid gap-3 sm:grid-cols-3">
        <Field
          label={reportPartLabels.kind}
          error={errors?.kind}
          hint="A question when nothing written decides what was expected."
        >
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={testId('kind')}
              value={values.kind}
              onChange={(event) =>
                onChange('kind', event.target.value === 'QUESTION' ? 'QUESTION' : 'BUG')
              }
            >
              {Object.entries(findingKindLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </NativeSelect>
          )}
        </Field>
        <Field label={reportPartLabels.severity} error={errors?.severity}>
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={testId('severity')}
              value={values.severity}
              onChange={(event) =>
                onChange('severity', event.target.value as ReportValues['severity'])
              }
            >
              {Object.entries(priorityLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </NativeSelect>
          )}
        </Field>
        <Field label={reportPartLabels.foundInKey} error={errors?.foundInKey}>
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={testId('foundInKey')}
              value={values.foundInKey}
              onChange={(event) => onChange('foundInKey', event.target.value)}
            >
              <option value="">No issue</option>
              {found.map((issue) => (
                <option key={issue.key} value={issue.key}>
                  {`${issue.key} ${issue.title}`}
                </option>
              ))}
              {unlisted && <option value={values.foundInKey}>{values.foundInKey}</option>}
            </NativeSelect>
          )}
        </Field>
      </div>

      {editor('steps', onStepsBusy, 'Numbered, with what has to be there first and the record ids.')}
      {long('expected', 4000, 'What should have happened.')}
      {long('decidedBy', 2000, 'The criterion, comment, page or ruling that says so.')}
      {editor('actual', onActualBusy, 'What was seen instead.')}

      <div className="grid gap-3 sm:grid-cols-2">
        {text('environment', 60)}
        {text('build', 100)}
      </div>
      {text('account', 500, 'The test user and record ids, or “no sign-in”. Never a password, PIN or token.')}
      {text('noFileReason', 500, 'Only when there is no file to attach.')}

      <div className="grid gap-3 sm:grid-cols-2">
        <Field label={reportPartLabels.stackId} error={errors?.stackId}>
          {(control) => (
            <NativeSelect
              {...control}
              data-testid={testId('stackId')}
              value={values.stackId}
              onChange={(event) => onChange('stackId', event.target.value)}
            >
              <option value="">Not sure</option>
              {live.map((stack) => (
                <option key={stack.id} value={stack.id}>
                  {stack.name}
                </option>
              ))}
            </NativeSelect>
          )}
        </Field>
        {text('sameAsKey', 40, 'The key of an issue that may already describe this.')}
      </div>
      <label className="flex min-h-6 cursor-pointer items-center gap-1.5 text-[12.5px] text-ink-2">
        <Checkbox
          checked={values.stillFails}
          onCheckedChange={(checked) => onChange('stillFails', checked === true)}
          data-testid={`${TEST_ID}.StillFails`}
        />
        {reportPartLabels.stillFails}
      </label>
    </div>
  );
}

type TextPart =
  | 'title'
  | 'environment'
  | 'build'
  | 'account'
  | 'noFileReason'
  | 'sameAsKey';

interface ControlProps {
  id: string;
  'aria-invalid': boolean | undefined;
  'aria-describedby': string | undefined;
}

export function Field({
  label,
  hint,
  error,
  children,
}: {
  label: string;
  hint?: string;
  error?: string[];
  children: (control: ControlProps) => ReactNode;
}) {
  const id = useId();
  const described = [hint ? `${id}-hint` : null, error ? `${id}-error` : null]
    .filter(Boolean)
    .join(' ');

  return (
    <div className="flex min-w-0 flex-col gap-1">
      <label htmlFor={id} className="text-[11.5px] text-ink-3">
        {label}
      </label>
      {children({
        id,
        'aria-invalid': error ? true : undefined,
        'aria-describedby': described || undefined,
      })}
      {hint && (
        <p id={`${id}-hint`} className="m-0 text-[11.5px] text-ink-4">
          {hint}
        </p>
      )}
      {error && (
        <p id={`${id}-error`} role="alert" className="m-0 text-[12px] text-[color:var(--color-failed)]">
          {error.join(' ')}
        </p>
      )}
    </div>
  );
}
