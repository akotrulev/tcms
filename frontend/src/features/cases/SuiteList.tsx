import { cn } from '../../lib/cn';
import { MoreVertical, Plus, X } from 'lucide-react';
import { Banner } from '../../components/kit';
import {
  Button,
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
  Tooltip,
  TooltipContent,
  TooltipTrigger,
} from '../../components/ui';
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useSetSuiteStatus } from '../../api/queries';
import type { LifecycleStatus, Suite } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { PermissionGate } from '../../components/PermissionGate';
import { describeError } from '../../lib/describeError';
import { formatCount } from '../../lib/format';
import { lifecycleLabels } from '../../lib/labels';
import { CreateSuiteDialog, DeleteSuiteDialog, RenameSuiteDialog } from './SuiteDialogs';

/**
 * The suite list — the repository's spine, and the primary way people navigate a thousand cases.
 * Selecting a suite scopes the case list to that suite's **resolved membership**: filed here,
 * added here individually, or carrying one of its tags.
 *
 * **This was a tree until §98, and the tree is the thing that went.** A suite is a named
 * collection, not a folder — the model the product now states — so there is no `parentId`, no
 * `path`, no rollup, no expand state, and no `SimpleTreeView`. What replaced them is a flat
 * `<ul>` of buttons, which is what the data is.
 *
 * Four behaviours died with it and none of them left a hole:
 *
 * - **The descendant-inclusive count.** A count is now exactly what the server sent, so the
 *   display cannot disagree with the click. The old rollup existed because a parent reading "0
 *   cases" over two hundred was useless; a flat suite that says 0 holds 0.
 * - **The orphan-surfacing rule.** §36's characterisation, promoted to real behaviour in phase 5:
 *   a suite whose parent was absent from the payload rendered nowhere, silently. With no parent
 *   there is nothing to be orphaned *from* — every row in the payload is a row on screen, which is
 *   the property that rule was reaching for.
 * - **Cycle guarding.** Same reason. It survives in `lib/classification.ts`, which still walks a
 *   real tree.
 * - **Controlled expansion**, and the MUI warning that came with it.
 *
 * The list still OWNS the suite writes — new, rename, delete — because a suite has no page of its
 * own to put them on: this is where they are visible, so this is where they are edited.
 *
 * **The actions are gated on the caller's permissions**, through `PermissionGate` — create,
 * rename and delete all on `project:contribute` (~~a manage key and a delete key~~ → one, plan 034). They used to render for everyone and be refused by the server,
 * because `CurrentUser` carries no permissions; `GET /me/permissions` answers that question and
 * `useCan` reads it. The menu items are gated individually rather than the kebab as a whole,
 * so a reader without `project:contribute` opens it and sees what exists, greyed with its reason.
 */

/**
 * Deterministic order, by name then key, and it is now the **only** ordering decision this
 * component makes.
 *
 * The endpoint's order is not relied on — `ui-rules` wants a deterministic sort with a unique
 * tiebreaker on every list, and `key` is unique per company. It is done here rather than left to
 * the server because the old tree sorted siblings the same way, so leaving it out would be a
 * visible reshuffle presented as a flattening.
 */
function ordered(suites: Suite[]): Suite[] {
  return [...suites].sort((a, b) => a.name.localeCompare(b.name) || a.key.localeCompare(b.key));
}

/**
 * A folder's ladder: the moves each status offers.
 *
 * **Every edge costs `project:contribute`**, the server's `LifecycleLadder` rule since plan 034, so
 * the table carries targets and labels and the gate is on the menu item. ~~A key per edge, with the
 * sign-off edges costing the approve key~~ → superseded 2026-12-12 (plan 034): a Member approves.
 *
 * `satisfies Record<LifecycleStatus, …>` so a fifth status is a compile error here rather than a
 * folder with no moves at all.
 */
const suiteMoves = {
  DRAFT: [
    { target: 'IN_REVIEW', label: 'Submit for review' },
    { target: 'DEPRECATED', label: 'Deprecate…' },
  ],
  IN_REVIEW: [
    { target: 'APPROVED', label: 'Approve' },
    { target: 'DRAFT', label: 'Return to draft' },
    { target: 'DEPRECATED', label: 'Deprecate…' },
  ],
  APPROVED: [
    { target: 'DRAFT', label: 'Return to draft' },
    { target: 'DEPRECATED', label: 'Deprecate…' },
  ],
  // Only one way back, and it lands on DRAFT: approval attaches to reviewed content by a named
  // person, so a retired folder returning straight to APPROVED would be a sign-off nobody gave.
  DEPRECATED: [{ target: 'DRAFT', label: 'Restore to draft' }],
} as const satisfies Record<
  LifecycleStatus,
  readonly { target: LifecycleStatus; label: string }[]
>;

/** Which dialog is open, and on which suite. One value, so two cannot be open at once. */
type Editing =
  | { kind: 'create' }
  | { kind: 'rename'; suite: Suite }
  | { kind: 'delete'; suite: Suite }
  | null;

export function SuiteList({
  suites,
  selectedSuiteId,
  onSelect,
  projectId,
}: {
  suites: Suite[];
  selectedSuiteId: string | undefined;
  onSelect: (suiteId: string | undefined) => void;
  projectId: string;
}) {
  const rows = ordered(suites);
  const gate = useCan(projectId);
  const [editing, setEditing] = useState<Editing>(null);
  const [menuFor, setMenuFor] = useState<{ suite: Suite } | null>(null);
  const setStatus = useSetSuiteStatus(projectId);
  const [statusError, setStatusError] = useState<string | null>(null);

  /**
   * Moves one folder along the ladder.
   *
   * The refusal renders **in the rail**, not as a toast: the server's refusal is
   * about the folder the menu was just open on — "return this suite to draft first" — and a
   * notification detached from the tree does not name it. Hence
   * `handled` on the hook.
   */
  const move = (suite: Suite, target: LifecycleStatus) => {
    setStatusError(null);
    setStatus.mutate(
      { suiteId: suite.id, status: target },
      {
        onError: (failure: unknown) =>
          setStatusError(`${suite.name}: ${describeError(failure).body}`),
      },
    );
  };

  /*
    No expansion state, and its absence is the §98 change with the most code behind it.

    It was `expandedItems` on a `SimpleTreeView`, seeded once from the ancestors of the selection
    so a deep-linked `?suiteId=` arrived with its context open, and re-expanded by hand on every
    create so a suite made inside a collapsed folder did not land invisible. All of that answered
    one question — *is the selected row on screen?* — and on a flat list the answer is always yes.
  */

  const renderRow = (suite: Suite) => (
    <li className="list-none" key={suite.id}>
      <div className="flex items-center justify-between gap-2 pr-1">
        {/*
          The row IS the select control, and it is a real <button> rather than a div with an
          onClick — the tree item used to be one and the flattening must not lose the keyboard.
          "All cases" above it is built the same way, for the same reason.
        */}
        <button type="button" data-testid="SuiteList.Item" aria-current={suite.id === selectedSuiteId ? 'true' : undefined} onClick={() => onSelect(suite.id)} title={suite.name}>
          {suite.name}
        </button>
        <div className="flex items-center gap-1 shrink-0">
          {/*
            Rendered only when the suite is NOT a draft, and that is a deliberate asymmetry
            rather than a hidden state: DRAFT is where every suite starts and where most stay,
            so a badge on all of them costs the width the name needs in a narrow rail and says
            nothing. The three that mean something — under review, signed off, retired — are
            exactly the ones worth the space, and the menu shows the status either way.
          */}
          {suite.lifecycleStatus !== 'DRAFT' && (
            <span
              data-testid="SuiteList.Item.Status"
              title={lifecycleLabels[suite.lifecycleStatus]}
              className={cn(
                'rounded-sm border border-line px-1 text-[10px] tracking-[.06em] uppercase',
                suite.lifecycleStatus === 'DEPRECATED' ? 'text-ink-4' : 'text-ink-2',
              )}
            >
              {lifecycleLabels[suite.lifecycleStatus]}
            </span>
          )}
          <Tooltip
            // §96: a count is RESOLVED membership — filed, added individually, or carrying one of
            // the suite's tags — so a case can be counted by several suites at once and these
            // numbers do not add up to the project's case count. Saying so on the number itself is
            // the only place a reader meets the discrepancy; leaving it to be found by subtraction
            // is how a correct number reads as a bug.
            //
            // §98 removed "and everything under it" from this sentence, and that is the whole
            // difference: the number is now `Suite.caseCount` verbatim, with nothing added to it
            // on this side. Three arms still overlap, so the caveat stays.
          >
<TooltipTrigger asChild>
            <span className="text-ink-2 identifier" style={{ fontSize: '0.6875rem' }}>
              {formatCount(suite.caseCount)}
            </span>
          </TooltipTrigger>
<TooltipContent>Cases in this suite — filed here, added here, or carrying one of its tags. A case can belong to several suites, so these do not sum to the project total.</TooltipContent>
</Tooltip>
          {/*
            One kebab per row rather than three inline buttons: the rail is narrow, and three
            icons per row would crowd out the name the row exists to show. No `stopPropagation`
            any more — the select target is the sibling <button>, not an ancestor of this one, so
            there is no longer a click to stop from reaching it.

            ~~One `<Menu>` at the list level, anchored to whichever kebab was pressed.~~ →
            superseded in T16: Radix anchors a menu to its own trigger, so the panel moved into
            the row and `menuFor.anchor` — the DOM node MUI needed to position against — is gone.
            The state survives as "which row's menu is open", which is what it always meant.
          */}
          <DropdownMenu
            open={menuFor?.suite.id === suite.id}
            onOpenChange={(next: boolean) => setMenuFor(next ? { suite } : null)}
          >
            <DropdownMenuTrigger asChild>
              <Button
                variant="quiet"
                size="icon"
                aria-label={`Actions for ${suite.name}`}
                data-testid="SuiteList.ItemMenu"
                className="p-0.5"
              >
                <MoreVertical aria-hidden className="size-4" />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" data-testid="SuiteList.Menu">
        {/*
          The way into the suite's execution history — and until §52 there was no way at all: the
          route and the page had existed since Phase 1 with nothing anywhere linking to them, so
          the only way to reach the screen was to type its URL.

          First in the menu and ungated, because it is the only READ here and it is the item most
          people want. A folder's history needs no permission beyond seeing the project, which is
          already true of anyone looking at this tree — wrapping it in a PermissionGate would gate
          it on nothing and imply otherwise.
        */}
        <DropdownMenuItem asChild data-testid="SuiteList.Menu.History">
          <RouterLink to={`/projects/${projectId}/suites/${suite.id}/history`}>
            Execution history
          </RouterLink>
        </DropdownMenuItem>
        {/*
          `New suite inside` is GONE, not disabled (§98). Disable-don't-hide is `ui-rules`' rule
          about an action the *state* forbids — a control the reader could earn by changing
          something. There is no state in which a suite can be created inside another one any more,
          so a greyed row would advertise a capability the product does not have and invite a
          reader to hunt for the permission that unlocks it. The `New` button above creates the
          only kind of suite there is.
        */}
        <PermissionGate projectId={projectId} permission="project:contribute" wrapper="block">
          {({ allowed }) => (
            <DropdownMenuItem
              disabled={!allowed}
              data-testid="SuiteList.Menu.Rename"
              onSelect={() => {
                setEditing({ kind: 'rename', suite });
              }}
            >
              Rename…
            </DropdownMenuItem>
          )}
        </PermissionGate>
        <DropdownMenuSeparator />
        {/*
          The ladder. The moves SWAP rather than accumulate, as on the plan: a folder offers only
          the edges it actually has, because offering one the server refuses with a 409 is what
          §31 exists to stop. All cost `project:contribute`.
        */}
        {suiteMoves[suite.lifecycleStatus].map((option) => (
            <PermissionGate
              key={option.target}
              projectId={projectId}
              permission="project:contribute"
              wrapper="block"
            >
              {({ allowed }) => (
                <DropdownMenuItem
                  disabled={!allowed || setStatus.isPending}
                  data-testid={`SuiteList.Menu.Move.${option.target}`}
                  onSelect={() => {
                    move(suite, option.target);
                  }}
                >
                  {option.label}
                </DropdownMenuItem>
              )}
            </PermissionGate>
          ))}
        <DropdownMenuSeparator />
        <PermissionGate projectId={projectId} permission="project:contribute" wrapper="block">
          {({ allowed }) => (
            <DropdownMenuItem
              disabled={!allowed}
              data-testid="SuiteList.Menu.Delete"
              onSelect={() => setEditing({ kind: 'delete', suite })}
              className={allowed ? 'text-[color:var(--color-failed)]' : undefined}
            >
              {/* Danger-coloured here as well as on the dialog's confirm, so the destructive item
                  is distinguishable before it is chosen and not only after. Muted when the item
                  is disabled, so a greyed row doesn't shout in red about something it won't do. */}
              Delete…
            </DropdownMenuItem>
          )}
        </PermissionGate>
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      </div>
    </li>
  );

  return (
    <div>
      {/*
        Dismissible, and above the list rather than inside the menu, which is closed by the time the
        server answers. Both sentences name a suite, so the suite's name is prefixed — a bare
        "return this suite to draft first" in a rail of thirty names none of them.
      */}
      {statusError && (
        <div className="mx-3 mb-2" data-testid="SuiteList.StatusError">
          <Banner tone="warn" className="py-1 text-[12px]">
            <span className="min-w-0 flex-1">{statusError}</span>
            {/*
              ~~`Alert`'s own `onClose`~~ → an explicit dismiss button, T16. `Banner` has no
              dismiss affordance of its own and should not grow one: most banners in this product
              state a condition that is still true, and a close button on those invites a reader
              to hide a fact rather than fix it. This one is a stale refusal about a click that has
              already happened, which is the case that earns the control — so the caller owns it.
            */}
            <button
              type="button"
              onClick={() => setStatusError(null)}
              aria-label="Dismiss"
              className="shrink-0 cursor-pointer text-ink-4 hover:text-ink focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)]"
            >
              <X aria-hidden className="size-3" />
            </button>
          </Banner>
        </div>
      )}
      {/*
        No heading here. The panel this list lives in is already titled "Suites", and an overline
        repeating the word directly beneath it was the app's clearest case of an accessory that
        earns nothing — two labels for one thing, one of them shouting. The row survives because
        the action does; the label does not.
      */}
      <div className="flex items-center justify-end px-3 pb-1">
        {/*
          One create, with no target to choose. It used to create under the CURRENT selection and
          say so in its label, because a New button that silently picks a parent is how a folder
          ends up three levels from where its author meant it. §98 removes the parent, so the
          hazard and the label that guarded against it both go.
        */}
        <PermissionGate projectId={projectId} permission="project:contribute">
          {({ allowed }) => (
            <Button
              size="sm"
              disabled={!allowed}
              onClick={() => setEditing({ kind: 'create' })}
              data-testid="SuiteList.NewSuite"
            >
              <Plus aria-hidden className="size-3.5" />
              New
            </Button>
          )}
        </PermissionGate>
      </div>

      {/*
        "All cases" is a real selection, not the absence of one — it gives the user an
        explicit way back out of a suite filter without hunting for a Clear button.
      */}
      <button type="button" onClick={() => onSelect(undefined)} data-testid="SuiteList.AllCases" aria-current={selectedSuiteId ? undefined : 'true'}>
        All cases
      </button>

      {/*
        A real <ul>, not a styled <div> stack: a screen reader announces "list, 12 items", which
        is the one affordance the TreeView gave for free and a div would silently drop.
      */}
      <ul className="m-0 mt-1 p-0" data-testid="SuiteList">
        {rows.map(renderRow)}
      </ul>

      {rows.length === 0 && (
        <div className="flex flex-col px-3 py-4 gap-2">
          {/*
            The empty state's copy is gated too, not just its button. "This is the first thing to
            make" beside a button they cannot press is an instruction the reader cannot follow —
            an empty state that names the wrong next step is worse than one that names none.
          */}
          <p className="m-0 text-[13px] text-ink-2">
            {gate.can('project:contribute')
              ? 'No suites yet. A case needs a suite to live in, so this is the first thing to make.'
              : 'No suites yet. A case needs a suite to live in — ask a Member of this project to create the first one.'}
          </p>
          <PermissionGate projectId={projectId} permission="project:contribute">
            {({ allowed }) => (
              <Button
                size="sm"
                variant="primary"
                disabled={!allowed}
                onClick={() => setEditing({ kind: 'create' })}
                data-testid="SuiteList.Empty.NewSuite"
                className="self-start"
              >
                <Plus aria-hidden className="size-3.5" />
                New suite
              </Button>
            )}
          </PermissionGate>
        </div>
      )}


      {editing?.kind === 'create' && (
        <CreateSuiteDialog
          open
          onClose={() => setEditing(null)}
          projectId={projectId}
          // Selecting the new suite is the useful next step: the user made it in order to put
          // something in it, and the case list beside this rail is now scoped to it. Nothing has
          // to be expanded first any more — a new row is a visible row.
          onCreated={(created) => onSelect(created.id)}
        />
      )}
      {editing?.kind === 'rename' && (
        <RenameSuiteDialog
          open
          onClose={() => setEditing(null)}
          projectId={projectId}
          suite={editing.suite}
          onRenamed={() => setEditing(null)}
        />
      )}
      {editing?.kind === 'delete' && (
        <DeleteSuiteDialog
          open
          onClose={() => setEditing(null)}
          projectId={projectId}
          suite={editing.suite}
          // A deleted folder must not stay selected — the case list would filter on a suite that
          // is gone and read as "this project has no cases".
          onDeleted={() => {
            if (selectedSuiteId === editing.suite.id) onSelect(undefined);
          }}
        />
      )}
    </div>
  );
}
