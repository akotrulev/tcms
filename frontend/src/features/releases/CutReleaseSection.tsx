import { useEffect, useRef, type ReactNode, type Ref } from 'react';
import type { CutPreview } from '../../api/types';
import { Banner, Chip } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Input } from '../../components/ui';
import { CutIssueList } from './CutIssueList';
import { CutWaitingList } from './CutWaitingList';
import type { ReleaseChoice } from './cutChoice';
import { cutLooks } from './releaseGroups';

const TEST_ID = 'CutRelease';

/**
 * One release of the cut. Its title shows once there are two or more (plan 042, S3); an added one
 * takes the focus, since the button that added it is gone.
 */
export function ReleaseFrame({
  name,
  titled,
  focusOnMount = false,
  removeDisabled = false,
  onRemove,
  children,
}: {
  name: string;
  titled: boolean;
  focusOnMount?: boolean;
  removeDisabled?: boolean;
  /** Absent for the release whose page this is. */
  onRemove?: () => void;
  children: ReactNode;
}) {
  const frame = useRef<HTMLElement>(null);
  useEffect(() => {
    if (focusOnMount) frame.current?.focus();
  }, [focusOnMount]);

  return (
    <section
      ref={frame}
      tabIndex={-1}
      aria-label={name}
      data-testid={`${TEST_ID}.ReleaseSection`}
      className="flex flex-col gap-4"
    >
      {titled && (
        <div className="flex flex-wrap items-center gap-2 border-b border-line pb-1">
          <h2 className="m-0 min-w-0 flex-1 text-[15px] font-semibold text-ink">{name}</h2>
          {onRemove && (
            <Button
              size="sm"
              variant="quiet"
              disabled={removeDisabled}
              aria-label={`Remove ${name} from this cut`}
              onClick={onRemove}
              data-testid={`${TEST_ID}.RemoveReleaseButton`}
            >
              Remove from this cut
            </Button>
          )}
        </div>
      )}
      {children}
    </section>
  );
}

/** Plan 041, S1 for one release: the next one, what waits outside, what needs a look and what goes. */
export function CutReleaseSection({
  projectId,
  preview,
  choice,
  onChange,
  look: lookKey,
  onLook,
  versionError,
  versionRef,
}: {
  projectId: string;
  preview: CutPreview;
  choice: ReleaseChoice;
  onChange: (change: Partial<ReleaseChoice>) => void;
  /** The "needs a look" filter in the address; it narrows every release on the page. */
  look: string | null;
  onLook: (key: string | null) => void;
  versionError?: string;
  versionRef?: Ref<HTMLInputElement>;
}) {
  const { contents } = preview;
  const versionId = `cut-next-version-${contents.releaseId}`;
  const dateId = `cut-target-date-${contents.releaseId}`;

  const look = cutLooks.find((entry) => entry.key === lookKey);
  const shown = look ? contents.issues.filter(look.matches) : contents.issues;
  const toLookAt = cutLooks
    .map((entry) => ({ ...entry, count: contents.issues.filter(entry.matches).length }))
    .filter((entry) => entry.count > 0 || entry.key === look?.key);

  const toggle = (key: string) => {
    const ticked = new Set(choice.ticked);
    if (!ticked.delete(key)) ticked.add(key);
    onChange({ ticked });
  };

  return (
    <>
      {preview.inTesting.map((release) => (
        <Banner key={release.releaseId} tone="steel" data-testid={`${TEST_ID}.InTesting`}>
          <span>{`${contents.stackName} ${release.version} is still in testing`}</span>
        </Banner>
      ))}

      <div className="grid gap-3 rounded-xl border border-line bg-panel p-3.5 sm:grid-cols-2">
        <Field
          label="Next version"
          htmlFor={versionId}
          help={`Proposed: ${preview.nextVersion}. Left empty, the proposal is used.`}
          error={versionError}
        >
          <Input
            id={versionId}
            ref={versionRef}
            value={choice.version ?? preview.nextVersion}
            maxLength={40}
            className="font-mono"
            aria-invalid={versionError ? true : undefined}
            onChange={(event) => onChange({ version: event.target.value })}
            data-testid={`${TEST_ID}.NextVersionInput`}
          />
        </Field>
        <Field label="Target date" htmlFor={dateId} help="Optional, for the next release.">
          <Input
            id={dateId}
            type="date"
            value={choice.targetDate}
            onChange={(event) => onChange({ targetDate: event.target.value })}
            data-testid={`${TEST_ID}.TargetDateInput`}
          />
        </Field>
      </div>

      {preview.waiting.length > 0 && (
        <CutWaitingList
          projectId={projectId}
          stack={{ id: contents.stackId, name: contents.stackName }}
          waiting={preview.waiting}
        />
      )}

      <section
        aria-label="Needs a look"
        data-testid={`${TEST_ID}.WarningList`}
        className="flex flex-wrap items-center gap-2"
      >
        <h2 className="m-0 text-[13px] font-semibold text-ink">Needs a look</h2>
        {toLookAt.length === 0 ? (
          <span className="text-[12px] text-ink-3">Nothing.</span>
        ) : (
          toLookAt.map((entry) => (
            <Chip
              key={entry.key}
              selected={entry.key === look?.key}
              aria-pressed={entry.key === look?.key}
              onClick={() => onLook(entry.key === look?.key ? null : entry.key)}
              data-testid={`${TEST_ID}.Warning.${entry.testId}`}
            >
              {`${entry.label} · ${entry.count}`}
            </Chip>
          ))
        )}
        {look && (
          <span className="text-[12px] text-ink-3" data-testid={`${TEST_ID}.Filtered`}>
            {`Showing ${shown.length} of ${contents.issues.length}`}
          </span>
        )}
      </section>

      {contents.issues.length === 0 ? (
        <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Empty`}>
          Nothing to cut: no issue is in this release.
        </p>
      ) : (
        <CutIssueList contents={contents} shown={shown} held={choice.ticked} onToggle={toggle} />
      )}
    </>
  );
}
