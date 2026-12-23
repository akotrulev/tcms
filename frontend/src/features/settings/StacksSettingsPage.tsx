import {
  DndContext,
  DragOverlay,
  PointerSensor,
  pointerWithin,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
  type DragEndEvent,
} from '@dnd-kit/core';
import { ChevronDown, ChevronUp, GripVertical, Layers, MoreHorizontal } from 'lucide-react';
import { useState } from 'react';
import { useParams } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import { useProject, useReorderStacks, useStacks, useUnarchiveStack } from '../../api/queries';
import type { Stack } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Badge, Banner } from '../../components/kit';
import {
  Button,
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '../../components/ui';
import { cn } from '../../lib/cn';
import { plural } from '../../lib/format';
import { refusalText } from '../../lib/refusalText';
import { AreaLimitPanel } from './AreaLimitPanel';
import { AddStackDialog, ArchiveStackDialog, DeleteStackDialog, RenameStackDialog } from './StackDialogs';
import { SettingsSubnav } from './SettingsSubnav';
import { TestProcedurePanel } from './TestProcedurePanel';

const TEST_ID = 'Stacks';

/** Which dialog is open, and for which stack. */
type Dialog =
  | { kind: 'add' }
  | { kind: 'rename' | 'archive' | 'delete'; stack: Stack }
  | null;

/**
 * Settings → Stacks (plan 036, S1) — the project's product lines, in the order the release list
 * groups them.
 *
 * ## Manager-only, and the page says so rather than going blank
 *
 * Every control here is a `project:settings` write, so the subnav hides the entry from a caller
 * without it. A pasted link still lands on the page, which then names who can manage stacks and
 * fetches nothing (`enabled` is the verdict) — the Notifications page's rule, for its reason: a
 * Member must not be shown a refusal toast for a screen working as designed.
 *
 * ## Reorder is by drag and by ↑ / ↓, never drag alone
 *
 * The same two routes as the backlog: a handle for the pointer and two buttons that end in the same
 * mutation, so the keyboard path is not a second implementation. Only **active** stacks reorder —
 * the server's `PUT …/order` takes every active stack once — and archived ones sit below, fixed.
 *
 * ## Delete is offered only when it could work
 *
 * A stack with issues on it can never be deleted, so the menu item is absent for it. History can
 * still refuse an empty one (`stack-has-history`), and the dialog shows that sentence.
 */
export function StacksSettingsPage() {
  const { projectId = '' } = useParams();
  const project = useProject(projectId);
  const gate = useCan(projectId);
  const mayManage = !gate.pending && gate.can('project:settings');
  const stacks = useStacks(projectId, { includeArchived: true, enabled: mayManage });
  const [dialog, setDialog] = useState<Dialog>(null);

  return (
    <div>
      <PageHeader
        views={<SettingsSubnav projectId={projectId} />}
        testId={`${TEST_ID}.Header`}
        title="Stacks"
        documentTitle={project.data ? `Stacks · ${project.data.name}` : 'Stacks'}
        subtitle="The product lines of this project — each has exactly one open release at a time, and the release list groups by them in this order."
        actions={
          mayManage ?
            <Button variant="primary" onClick={() => setDialog({ kind: 'add' })} data-testid={`${TEST_ID}.Add`}>
              Add stack
            </Button>
          : undefined
        }
      />

      {!gate.pending && !mayManage ?
        <Banner tone="neutral" data-testid={`${TEST_ID}.Refused`}>
          <span>
            <strong>Only a Manager can change the stacks.</strong> Everyone on the project picks one
            from an issue&rsquo;s Stack field.
          </span>
        </Banner>
      : <div className="flex max-w-[960px] flex-col gap-4">
          <DataRegion
            testId={`${TEST_ID}.Region`}
            state={{ ...stacks, refetch: () => void stacks.refetch() }}
            isEmpty={(rows) => rows.length === 0}
            empty={{
              icon: Layers,
              title: 'No stacks yet',
              body: 'Add the first stack — Backend, Frontend, Mobile. An issue needs a stack to be planned into a release.',
              action: (
                <Button size="sm" onClick={() => setDialog({ kind: 'add' })}>
                  Add one
                </Button>
              ),
              testId: `${TEST_ID}.Empty`,
            }}
          >
            {(rows) => (
              <div className="flex flex-col gap-4">
                <StackLists projectId={projectId} rows={rows} onDialog={setDialog} />
                <TestProcedurePanel
                  projectId={projectId}
                  stacks={rows.filter((row) => !row.archivedAt)}
                />
              </div>
            )}
          </DataRegion>
          {mayManage && <AreaLimitPanel projectId={projectId} />}
        </div>
      }

      {dialog?.kind === 'add' && (
        <AddStackDialog projectId={projectId} onClose={() => setDialog(null)} />
      )}
      {dialog?.kind === 'rename' && (
        <RenameStackDialog projectId={projectId} stack={dialog.stack} onClose={() => setDialog(null)} />
      )}
      {dialog?.kind === 'archive' && (
        <ArchiveStackDialog projectId={projectId} stack={dialog.stack} onClose={() => setDialog(null)} />
      )}
      {dialog?.kind === 'delete' && (
        <DeleteStackDialog projectId={projectId} stack={dialog.stack} onClose={() => setDialog(null)} />
      )}
    </div>
  );
}

function StackLists({
  projectId,
  rows,
  onDialog,
}: {
  projectId: string;
  rows: readonly Stack[];
  onDialog: (dialog: Dialog) => void;
}) {
  const reorder = useReorderStacks(projectId);
  const announce = useAnnounce();
  const active = rows.filter((row) => !row.archivedAt);
  const archived = rows.filter((row) => row.archivedAt);
  const [dragging, setDragging] = useState<Stack | null>(null);
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 5 } }));

  const place = (from: number, to: number) => {
    if (from === to || from < 0 || to < 0 || to >= active.length) return;
    const ids = active.map((row) => row.id);
    const [moved] = ids.splice(from, 1);
    ids.splice(to, 0, moved);
    reorder.mutate({ stackIds: ids });
    announce(`${active[from].name} moved to position ${to + 1} of ${active.length}`);
  };

  return (
    <div className="flex flex-col gap-4">
      {reorder.isError && (
        <Banner tone="bad" data-testid={`${TEST_ID}.Reorder.Error`}>
          <span role="alert">{refusalText(reorder.error)}</span>
        </Banner>
      )}

      <Panel
        title="Active"
        testId={`${TEST_ID}.List`}
        actions={<span className="text-[11.5px] text-ink-4">{active.length}</span>}
      >
        {active.length === 0 ?
          <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.NoneActive`}>
            No active stack. Unarchive one below, or add a new one.
          </p>
        : <DndContext
            sensors={sensors}
            collisionDetection={pointerWithin}
            onDragStart={(event) =>
              setDragging(active.find((row) => row.id === event.active.id) ?? null)
            }
            onDragCancel={() => setDragging(null)}
            onDragEnd={({ active: from, over }: DragEndEvent) => {
              setDragging(null);
              if (!over) return;
              place(
                active.findIndex((row) => row.id === from.id),
                active.findIndex((row) => row.id === over.id),
              );
            }}
          >
            <ol className="m-0 list-none p-0">
              {active.map((stack, index) => (
                <ActiveRow
                  key={stack.id}
                  stack={stack}
                  first={index === 0}
                  last={index === active.length - 1}
                  onUp={() => place(index, index - 1)}
                  onDown={() => place(index, index + 1)}
                  onDialog={onDialog}
                />
              ))}
            </ol>
            <DragOverlay>
              {dragging && (
                <div className="rounded-md border border-line bg-panel px-3 py-2 text-[13px] text-ink shadow">
                  {dragging.name}
                </div>
              )}
            </DragOverlay>
          </DndContext>
        }
      </Panel>

      {archived.length > 0 && (
        <Panel
          title="Archived"
          testId={`${TEST_ID}.Archived`}
          actions={<span className="text-[11.5px] text-ink-4">{archived.length}</span>}
        >
          <ul className="m-0 list-none p-0">
            {archived.map((stack) => (
              <ArchivedRow key={stack.id} projectId={projectId} stack={stack} onDialog={onDialog} />
            ))}
          </ul>
        </Panel>
      )}
    </div>
  );
}

function ActiveRow({
  stack,
  first,
  last,
  onUp,
  onDown,
  onDialog,
}: {
  stack: Stack;
  first: boolean;
  last: boolean;
  onUp: () => void;
  onDown: () => void;
  onDialog: (dialog: Dialog) => void;
}) {
  const { attributes, listeners, setNodeRef: setDragRef, isDragging } = useDraggable({ id: stack.id });
  const { setNodeRef: setDropRef, isOver } = useDroppable({ id: stack.id });

  return (
    <li
      ref={setDropRef}
      data-testid={`${TEST_ID}.Row`}
      className={cn(
        'flex flex-wrap items-center gap-2 border-b border-line px-1 py-2 last:border-b-0',
        isOver && 'border-b-[color:var(--color-given)] bg-wash-1',
        isDragging && 'opacity-40',
      )}
    >
      <button
        ref={setDragRef}
        type="button"
        {...attributes}
        {...listeners}
        aria-label={`Drag ${stack.name}`}
        data-testid={`${TEST_ID}.Row.DragHandle`}
        className={cn(
          'flex size-6 flex-none cursor-grab touch-none items-center justify-center rounded-sm',
          'border-0 bg-transparent p-0 text-ink-4 hover:text-ink-2',
          'focus-visible:outline-2 focus-visible:outline-[color:var(--color-given)]',
        )}
      >
        <GripVertical aria-hidden className="size-3.5" />
      </button>
      <span className="min-w-0 flex-1 truncate text-[13px] font-semibold text-ink" data-testid={`${TEST_ID}.Row.Name`}>
        {stack.name}
      </span>
      <span className="text-[12px] text-ink-3" data-testid={`${TEST_ID}.Row.Release`}>
        {stack.openRelease ?
          <>
            Open release <Identifier variant="muted">{stack.openRelease.version}</Identifier>
          </>
        : 'No open release'}
      </span>
      <span className="text-[12px] text-ink-3" data-testid={`${TEST_ID}.Row.Count`}>
        {plural(stack.issueCount, 'issue')}
      </span>
      <Badge tone="passed" data-testid={`${TEST_ID}.Row.State`}>
        Active
      </Badge>
      <Button
        variant="quiet"
        size="sm"
        disabled={first}
        aria-label={`Move ${stack.name} up`}
        data-testid={`${TEST_ID}.Row.Up`}
        className="size-6 min-h-6 p-0"
        onClick={onUp}
      >
        <ChevronUp aria-hidden className="size-3.5" />
      </Button>
      <Button
        variant="quiet"
        size="sm"
        disabled={last}
        aria-label={`Move ${stack.name} down`}
        data-testid={`${TEST_ID}.Row.Down`}
        className="size-6 min-h-6 p-0"
        onClick={onDown}
      >
        <ChevronDown aria-hidden className="size-3.5" />
      </Button>
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button
            variant="quiet"
            size="sm"
            aria-label={`Actions for ${stack.name}`}
            data-testid={`${TEST_ID}.Row.Menu`}
            className="size-6 min-h-6 p-0"
          >
            <MoreHorizontal aria-hidden className="size-3.5" />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end">
          <DropdownMenuItem
            onSelect={() => onDialog({ kind: 'rename', stack })}
            data-testid={`${TEST_ID}.Row.Rename`}
          >
            Rename
          </DropdownMenuItem>
          <DropdownMenuItem
            onSelect={() => onDialog({ kind: 'archive', stack })}
            data-testid={`${TEST_ID}.Row.Archive`}
          >
            Archive
          </DropdownMenuItem>
          {stack.issueCount === 0 && (
            <DropdownMenuItem
              onSelect={() => onDialog({ kind: 'delete', stack })}
              data-testid={`${TEST_ID}.Row.Delete`}
            >
              Delete
            </DropdownMenuItem>
          )}
        </DropdownMenuContent>
      </DropdownMenu>
    </li>
  );
}

function ArchivedRow({
  projectId,
  stack,
  onDialog,
}: {
  projectId: string;
  stack: Stack;
  onDialog: (dialog: Dialog) => void;
}) {
  const unarchive = useUnarchiveStack(projectId);

  return (
    <li
      data-testid={`${TEST_ID}.ArchivedRow`}
      className="flex flex-wrap items-center gap-2 border-b border-line px-1 py-2 last:border-b-0"
    >
      <span className="min-w-0 flex-1 truncate text-[13px] text-ink-2" data-testid={`${TEST_ID}.ArchivedRow.Name`}>
        {stack.name}
      </span>
      <span className="text-[12px] text-ink-3">{plural(stack.issueCount, 'issue')}</span>
      <Badge tone="plain">Archived</Badge>
      <Button
        size="sm"
        disabled={unarchive.isPending}
        onClick={() => unarchive.mutate(stack.id)}
        data-testid={`${TEST_ID}.ArchivedRow.Unarchive`}
      >
        Unarchive
      </Button>
      {stack.issueCount === 0 && (
        <Button
          size="sm"
          variant="danger"
          onClick={() => onDialog({ kind: 'delete', stack })}
          data-testid={`${TEST_ID}.ArchivedRow.Delete`}
        >
          Delete
        </Button>
      )}
      {unarchive.isError && (
        <Banner tone="bad" className="basis-full" data-testid={`${TEST_ID}.ArchivedRow.Error`}>
          <span role="alert">{refusalText(unarchive.error)}</span>
        </Banner>
      )}
    </li>
  );
}
