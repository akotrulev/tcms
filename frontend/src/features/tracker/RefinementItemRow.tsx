/** Plan 048, S1 — one proposed criterion or issue: what it says, its editor and its three decisions. */
import type { IssueTypeRef, RefinementItem, Stack } from '../../api/types';
import { MarkdownText } from '../../components/MarkdownText';
import { PermissionGate } from '../../components/PermissionGate';
import { Badge } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Checkbox, Input, Textarea } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { draftOf, type ItemDraft } from './refinementDraft';

export interface RefinementItemRowProps {
  projectId: string;
  item: RefinementItem;
  /** Present while the row is being edited. */
  draft: ItemDraft | undefined;
  selected: boolean;
  errors: string[] | undefined;
  deciding: boolean;
  /** False when nothing can be accepted any more: only Reject is left. */
  reviewable: boolean;
  /** The types a proposed issue may have here. */
  types: readonly IssueTypeRef[];
  stacks: readonly Stack[];
  /** A story's proposed issues always carry a stack; an epic's stories carry none. */
  alwaysStacked: boolean;
  onSelect: (selected: boolean) => void;
  onDraft: (draft: ItemDraft | undefined) => void;
  onAccept: () => void;
  onReject: () => void;
}

export function RefinementItemRow(props: RefinementItemRowProps) {
  const { item, draft, errors, reviewable } = props;

  return (
    <li
      className="flex flex-wrap items-start gap-2.5 border-t border-line py-2.5 first:border-t-0"
      data-testid="Refinement.ItemRow"
    >
      {reviewable && (
        <Checkbox
          className="mt-0.5"
          checked={props.selected}
          disabled={props.deciding}
          onCheckedChange={(checked) => props.onSelect(checked === true)}
          aria-label={`Select ${item.title}`}
          data-testid="Refinement.SelectCheckbox"
        />
      )}
      <div className="min-w-0 flex-1 basis-60">
        {draft ? <ItemEditor {...props} draft={draft} /> : <ItemSummary item={item} />}
        {errors && (
          <ul
            role="alert"
            className="m-0 mt-1 list-none p-0 text-[12px] text-[color:var(--color-failed)]"
            data-testid="Refinement.ItemError"
          >
            {errors.map((message) => (
              <li key={message}>{message}</li>
            ))}
          </ul>
        )}
      </div>
      <Decisions {...props} />
    </li>
  );
}

function ItemSummary({ item }: { item: RefinementItem }) {
  const detailed = Boolean(item.description) || item.criteria.length > 0;

  return (
    <>
      <p className="m-0 text-[12.5px] break-words text-ink">{item.title}</p>
      {item.kind === 'ISSUE' && (
        <p className="m-0 mt-1 flex flex-wrap items-center gap-1.5 text-[11.5px] text-ink-3">
          {item.type && <span>{item.type.name}</span>}
          {item.stack && <Badge tone="plain">{item.stack.name}</Badge>}
          {item.needs.length > 0 && <span>{`Needs: ${item.needs.map((need) => need.title).join(', ')}`}</span>}
        </p>
      )}
      {detailed && (
        <details className="mt-1">
          <summary
            className="cursor-pointer text-[11.5px] text-steel"
            data-testid="Refinement.DetailsToggle"
          >
            Description and criteria
          </summary>
          <div className="mt-1.5 flex flex-col gap-1.5">
            {item.description && <MarkdownText text={item.description} attachments={[]} />}
            {item.criteria.length > 0 && (
              <ul className="m-0 pl-4 text-[12.5px] text-ink-2">
                {item.criteria.map((criterion) => (
                  <li key={criterion}>{criterion}</li>
                ))}
              </ul>
            )}
          </div>
        </details>
      )}
    </>
  );
}

function ItemEditor({
  item,
  draft,
  types,
  stacks,
  alwaysStacked,
  onDraft,
}: RefinementItemRowProps & { draft: ItemDraft }) {
  const id = (part: string) => `refinement-${item.id}-${part}`;
  const change = (patch: Partial<ItemDraft>) => onDraft({ ...draft, ...patch });
  const retyped = draft.typeId !== draftOf(item).typeId;
  const showStack = (alwaysStacked || item.stack !== null || retyped) && (stacks.length > 0 || item.stack !== null);

  return (
    <div className="flex flex-col gap-2.5">
      <Field label={item.kind === 'CRITERION' ? 'Criterion' : 'Title'} htmlFor={id('title')}>
        <Input
          id={id('title')}
          value={draft.title}
          maxLength={500}
          onChange={(event) => change({ title: event.target.value })}
          data-testid="Refinement.TitleInput"
        />
      </Field>
      {item.kind === 'ISSUE' && (
        <>
          <div className="flex flex-wrap gap-2.5">
            {types.length > 1 && (
              <Field label="Type" htmlFor={id('type')} className="flex-1">
                <NativeSelect
                  id={id('type')}
                  value={draft.typeId}
                  onChange={(event) => change({ typeId: event.target.value })}
                  data-testid="Refinement.TypeSelect"
                >
                  {types.map((type) => (
                    <option key={type.id} value={type.id}>
                      {type.name}
                    </option>
                  ))}
                </NativeSelect>
              </Field>
            )}
            {showStack && (
              <Field label="Stack" htmlFor={id('stack')} className="flex-1">
                <NativeSelect
                  id={id('stack')}
                  value={draft.stackId}
                  onChange={(event) => change({ stackId: event.target.value })}
                  data-testid="Refinement.StackSelect"
                >
                  <option value="">— none —</option>
                  {item.stack && !stacks.some((stack) => stack.id === item.stack?.id) && (
                    <option value={item.stack.id}>{item.stack.name}</option>
                  )}
                  {stacks.map((stack) => (
                    <option key={stack.id} value={stack.id}>
                      {stack.name}
                    </option>
                  ))}
                </NativeSelect>
              </Field>
            )}
          </div>
          <Field label="Description" htmlFor={id('description')}>
            <Textarea
              id={id('description')}
              rows={3}
              maxLength={4000}
              value={draft.description}
              onChange={(event) => change({ description: event.target.value })}
              data-testid="Refinement.DescriptionInput"
            />
          </Field>
          <Field label="Acceptance criteria" htmlFor={id('criteria')} help="One per line, at most 8.">
            <Textarea
              id={id('criteria')}
              rows={3}
              value={draft.criteria}
              onChange={(event) => change({ criteria: event.target.value })}
              data-testid="Refinement.CriteriaInput"
            />
          </Field>
          {draft.needs.length > 0 && (
            <ul className="m-0 flex list-none flex-col gap-1 p-0 text-[12.5px] text-ink-2">
              {draft.needs.map((need) => (
                <li key={need.itemId ?? need.issueKey} className="flex items-center gap-2">
                  <span className="min-w-0 break-words">{`Needs: ${need.title}`}</span>
                  <Button
                    size="sm"
                    variant="quiet"
                    aria-label={`Remove the need for ${need.title}`}
                    onClick={() => change({ needs: draft.needs.filter((other) => other !== need) })}
                    data-testid="Refinement.RemoveNeedButton"
                  >
                    Remove
                  </Button>
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </div>
  );
}

function Decisions({
  projectId,
  item,
  draft,
  deciding,
  reviewable,
  onDraft,
  onAccept,
  onReject,
}: RefinementItemRowProps) {
  return (
    <PermissionGate projectId={projectId} permission="issue:write">
      {({ allowed }) => (
        <span className="ml-auto flex flex-wrap gap-1.5">
          {reviewable && (
            <>
              <Button
                size="sm"
                disabled={!allowed || deciding}
                aria-label={`Accept ${item.title}`}
                onClick={onAccept}
                data-testid="Refinement.AcceptButton"
              >
                Accept
              </Button>
              <Button
                size="sm"
                variant="quiet"
                disabled={!allowed || deciding}
                aria-label={draft ? `Discard the edits to ${item.title}` : `Edit ${item.title}`}
                onClick={() => onDraft(draft ? undefined : draftOf(item))}
                data-testid="Refinement.EditButton"
              >
                {draft ? 'Discard edits' : 'Edit'}
              </Button>
            </>
          )}
          <Button
            size="sm"
            variant="quiet"
            disabled={!allowed || deciding}
            aria-label={`Reject ${item.title}`}
            onClick={onReject}
            data-testid="Refinement.RejectButton"
          >
            Reject
          </Button>
        </span>
      )}
    </PermissionGate>
  );
}
