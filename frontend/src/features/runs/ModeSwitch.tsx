import { Segmented } from '../../components/kit';
import { EXECUTION_MODES, type ExecutionMode } from './executionMode';

/** Which layout, in the URL. Three segments rather than a menu: small, fixed and often switched. */
export function ModeSwitch({
  mode,
  onChange,
  testId,
}: {
  mode: ExecutionMode;
  onChange: (next: ExecutionMode) => void;
  testId: string;
}) {
  return (
    <Segmented
      label="Execution layout"
      testId={testId}
      value={mode}
      onChange={onChange}
      options={EXECUTION_MODES.map((option) => ({
        value: option,
        label: option.charAt(0).toUpperCase() + option.slice(1),
      }))}
    />
  );
}
