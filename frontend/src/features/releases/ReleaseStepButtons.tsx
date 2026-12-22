/**
 * Plan 043, S1 — the steps of a cut release: in production, its smoke test, closed. One of them is the
 * primary action at a time, and each opens what confirms it.
 */
import { useRef, useState, type RefObject } from 'react';
import { useUndoProduction } from '../../api/queries';
import type { ReleaseContents } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { Button } from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { ReleaseStepDialog } from './ReleaseStepDialog';
import { SmokeTestDrawer } from './SmokeTestDrawer';

const TEST_ID = 'ReleaseContents';

type Open = { what: 'production' | 'close' | 'smoke' | 'undo'; opener: HTMLElement };

export function ReleaseStepButtons({
  projectId,
  contents,
  fallback,
}: {
  projectId: string;
  contents: ReleaseContents;
  /** Takes the focus when a step has taken its own button away. */
  fallback: RefObject<HTMLElement | null>;
}) {
  const gate = useCan(projectId);
  const undo = useUndoProduction(projectId, contents.releaseId);
  const [open, setOpen] = useState<Open | null>(null);
  /* Outlives `open`: the confirm dialog gives the focus back after it has closed. */
  const undoOpener = useRef<HTMLElement | null>(null);
  const cut = contents.status === 'CUT';
  const inProduction = contents.productionAt !== null;
  const smokePassed = contents.smokeTest?.result === 'PASS';
  const disabled = !gate.can('project:contribute');
  const why = disabled ? gate.reason('project:contribute') : undefined;
  const close = () => setOpen(null);
  const button = (what: Open['what']) => ({
    size: 'sm' as const,
    disabled,
    title: why,
    onClick: (event: { currentTarget: HTMLElement }) => {
      if (what === 'undo') undoOpener.current = event.currentTarget;
      setOpen({ what, opener: event.currentTarget });
    },
  });

  return (
    <>
      {cut && (
        <div className="flex flex-wrap items-center gap-2">
          {!inProduction && (
            <Button
              {...button('production')}
              variant="primary"
              data-testid={`${TEST_ID}.ProductionButton`}
            >
              Mark in production
            </Button>
          )}
          {inProduction && (
            <>
              <Button
                {...button('smoke')}
                variant={smokePassed ? 'ghost' : 'primary'}
                data-testid={`${TEST_ID}.SmokeTestButton`}
              >
                Record smoke test
              </Button>
              <Button
                {...button('close')}
                variant={smokePassed ? 'primary' : 'ghost'}
                data-testid={`${TEST_ID}.CloseButton`}
              >
                Close release
              </Button>
              <Button
                {...button('undo')}
                variant="quiet"
                data-testid={`${TEST_ID}.UndoProductionButton`}
              >
                Undo production
              </Button>
            </>
          )}
        </div>
      )}

      {(open?.what === 'production' || open?.what === 'close') && (
        <ReleaseStepDialog
          projectId={projectId}
          releaseId={contents.releaseId}
          step={open.what}
          onClose={close}
          opener={open.opener}
          fallback={fallback}
        />
      )}
      {open?.what === 'smoke' && (
        <SmokeTestDrawer
          projectId={projectId}
          contents={contents}
          onClose={close}
          opener={open.opener}
          fallback={fallback}
        />
      )}
      <ConfirmDialog
        open={open?.what === 'undo'}
        title={`Undo production for ${contents.stackName} ${contents.version}?`}
        body="The release goes back to Cut, and its smoke test is discarded."
        confirmLabel="Undo production"
        busy={undo.isPending}
        failure={undo.error ? refusalText(undo.error) : undefined}
        onConfirm={() => undo.mutate(undefined, { onSuccess: close })}
        onClose={() => {
          undo.reset();
          close();
        }}
        onCloseAutoFocus={(event) => {
          event.preventDefault();
          const opener = undoOpener.current;
          (opener?.isConnected ? opener : fallback.current)?.focus();
        }}
        testId="ReleaseStep.Undo"
      />
    </>
  );
}
