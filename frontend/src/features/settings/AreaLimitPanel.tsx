import { useState } from 'react';
import { useProjectSettings, useUpdateProjectSettings } from '../../api/queries';
import type { ProjectSettings } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Button, Input } from '../../components/ui';
import { Checkbox } from '../../components/ui/checkbox';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { fullSettingsUpdate } from './settingsUpdate';

const TEST_ID = 'Stacks';

/** What a project that never chose reads, and what **Never split** unticked starts from. */
const DEFAULT_LIMIT = 9;

/** Plan 041, S4 — how many issues an area may hold before a cut splits it into parts. */
export function AreaLimitPanel({ projectId }: { projectId: string }) {
  const settings = useProjectSettings(projectId);

  return (
    <Panel title="Large areas" testId={`${TEST_ID}.AreaLimit`}>
      <DataRegion
        testId={`${TEST_ID}.AreaLimit.Region`}
        state={{ ...settings, refetch: () => void settings.refetch() }}
      >
        {(current) => <AreaLimitForm projectId={projectId} current={current} />}
      </DataRegion>
    </Panel>
  );
}

function AreaLimitForm({ projectId, current }: { projectId: string; current: ProjectSettings }) {
  const save = useUpdateProjectSettings(projectId);
  /* Null is "as stored", so a refetch shows through until something is typed. */
  const [typed, setTyped] = useState<string | null>(null);
  const [ticked, setTicked] = useState<boolean | null>(null);

  const never = ticked ?? current.releaseAreaLimit === null;
  const text = typed ?? String(current.releaseAreaLimit ?? DEFAULT_LIMIT);
  const limit = never ? null : Number(text);
  const invalid = limit !== null && !(Number.isInteger(limit) && limit >= 1 && limit <= 100);

  const submit = () =>
    save.mutate(
      /*
        `fullSettingsUpdate` leaves the limit out, and absent keeps the stored value: it is added
        here alone, where it is what changes.
      */
      { ...fullSettingsUpdate(current), releaseAreaLimit: limit },
      {
        onSuccess: () => {
          setTyped(null);
          setTicked(null);
          toast('Limit saved', { variant: 'success' });
        },
      },
    );

  return (
    <form
      noValidate
      className="flex flex-col gap-2 text-[13px] text-ink-2"
      onSubmit={(event) => {
        event.preventDefault();
        submit();
      }}
    >
      <label className="flex flex-wrap items-center gap-2">
        Split an area with more than
        <Input
          type="number"
          min={1}
          max={100}
          value={text}
          disabled={never}
          className="w-20 font-mono"
          aria-invalid={invalid ? true : undefined}
          aria-describedby={invalid ? 'area-limit-error' : undefined}
          onChange={(event) => setTyped(event.target.value)}
          data-testid={`${TEST_ID}.AreaLimitInput`}
        />
        issues
      </label>
      {invalid && (
        <p id="area-limit-error" role="alert" className="m-0 text-[12px] text-[color:var(--color-failed)]">
          Enter a whole number from 1 to 100.
        </p>
      )}
      <label className="flex cursor-pointer items-center gap-2">
        <Checkbox
          checked={never}
          onCheckedChange={(checked) => setTicked(checked === true)}
          data-testid={`${TEST_ID}.NeverSplitCheckbox`}
        />
        Never split
      </label>
      <p className="m-0 text-[12px] text-ink-4">Releases already cut do not change.</p>
      {save.error && (
        <Banner tone="bad" data-testid={`${TEST_ID}.AreaLimit.Error`}>
          <span role="alert">{refusalText(save.error)}</span>
        </Banner>
      )}
      <div>
        <Button
          type="submit"
          size="sm"
          variant="primary"
          disabled={invalid || limit === current.releaseAreaLimit || save.isPending}
          aria-busy={save.isPending}
          data-testid={`${TEST_ID}.AreaLimitSave`}
        >
          Save limit
        </Button>
      </div>
    </form>
  );
}
