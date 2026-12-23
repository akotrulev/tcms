/**
 * Plan 045, S5 — one area's runbook: the notes and tests a tester's assistant runs, which a person reads
 * and corrects here. Retired tests are kept and shown on request.
 *
 * Reading a runbook costs the same permission as every save on it, so no control here is gated.
 */
import { useRef, useState } from 'react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';
import { useRunbook, useStacks } from '../../api/queries';
import type { Runbook, Stack } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { runbooksPath } from '../../lib/runbookPaths';
import { useFocusOnClose } from '../releases/useFocusOnClose';
import { NotesPanel } from './NotesPanel';
import { TestEditor } from './TestEditor';
import { TestItem } from './TestItem';

const TEST_ID = 'Runbook';
const EMPTY = 'No runbook yet: copy an area’s prompt, or add a test';

export function RunbookPage() {
  const { projectId = '', areaId = '' } = useParams();
  const area = areaId === 'none' ? null : areaId;

  /* Another area is another page: nothing typed on this one follows it. */
  return <AreaRunbook key={areaId} projectId={projectId} areaId={area} />;
}

function AreaRunbook({ projectId, areaId }: { projectId: string; areaId: string | null }) {
  const book = useRunbook(projectId, areaId);
  const stacks = useStacks(projectId, { includeArchived: true });
  const title = book.data ? `Runbook: ${book.data.areaName ?? 'No area'}` : 'Runbook';

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title={title}
        documentTitle={title}
        subtitle="What a tester’s assistant runs for this area, release after release"
        actions={
          <Button size="sm" asChild>
            <RouterLink to={runbooksPath(projectId)} data-testid={`${TEST_ID}.AllLink`}>
              All runbooks
            </RouterLink>
          </Button>
        }
      />
      <DataRegion
        testId={`${TEST_ID}.Content`}
        state={{ ...book, refetch: () => void book.refetch() }}
      >
        {(loaded) => (
          <RunbookBody
            projectId={projectId}
            areaId={areaId}
            book={loaded}
            stacks={stacks.data ?? []}
          />
        )}
      </DataRegion>
    </div>
  );
}

function RunbookBody({
  projectId,
  areaId,
  book,
  stacks,
}: {
  projectId: string;
  areaId: string | null;
  book: Runbook;
  stacks: readonly Stack[];
}) {
  const [params, setParams] = useSearchParams();
  const [adding, setAdding] = useState(false);
  const addButton = useFocusOnClose(adding);
  const list = useRef<HTMLDivElement>(null);
  const opened = params.get('test');
  const showRetired = params.get('retired') === '1';
  const shown = book.tests.filter((test) => showRetired || !test.retired || test.id === opened);
  const retiredCount = book.tests.filter((test) => test.retired).length;

  const setParam = (name: string, value: string | null) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (value === null) next.delete(name);
        else next.set(name, value);
        return next;
      },
      { replace: true },
    );

  return (
    <div className="mt-3 mb-4 flex flex-col gap-3">
      {!book.notes && book.tests.length === 0 && (
        <p className="m-0 text-[13px] text-ink-2" data-testid={`${TEST_ID}.Empty`}>
          {EMPTY}
        </p>
      )}
      <NotesPanel projectId={projectId} areaId={areaId} notes={book.notes} />
      <Panel
        title="Tests"
        actions={
          <>
            {retiredCount > 0 && (
              <label className="mr-2 flex min-h-6 cursor-pointer items-center gap-1.5 text-[11.5px] text-ink-3">
                <input
                  type="checkbox"
                  className="size-4 accent-steel"
                  checked={showRetired}
                  onChange={(event) => setParam('retired', event.target.checked ? '1' : null)}
                  data-testid={`${TEST_ID}.RetiredFilter`}
                />
                {`Show retired (${retiredCount})`}
              </label>
            )}
            <Button
              ref={addButton}
              size="sm"
              disabled={adding}
              onClick={() => setAdding(true)}
              data-testid={`${TEST_ID}.AddTestButton`}
            >
              Add test
            </Button>
          </>
        }
      >
        <div ref={list} tabIndex={-1} className="flex flex-col gap-3">
          {adding && (
            <TestEditor
              projectId={projectId}
              areaId={areaId}
              stacks={stacks}
              onClose={() => setAdding(false)}
              onAdded={(added) => setParam('test', added.id)}
            />
          )}
          {shown.length === 0 ? (
            <p className="m-0 text-[12.5px] text-ink-3">
              {book.tests.length === 0 ? 'No test yet.' : 'Every test is retired.'}
            </p>
          ) : (
            <ul className="m-0 list-none p-0" data-testid={`${TEST_ID}.TestList`}>
              {shown.map((test) => (
                <TestItem
                  key={test.id}
                  projectId={projectId}
                  areaId={areaId}
                  test={test}
                  stacks={stacks}
                  open={opened === test.id}
                  onToggle={() => setParam('test', opened === test.id ? null : test.id)}
                  onRetired={() => {
                    setParam('test', null);
                    list.current?.focus();
                  }}
                />
              ))}
            </ul>
          )}
        </div>
      </Panel>
    </div>
  );
}
