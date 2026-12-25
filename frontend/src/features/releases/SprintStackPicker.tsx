import { NativeSelect } from '../../components/ui/native-select';
import type { Sprint } from './useSprint';

/** Shown only where there is a choice: a project with several stacks. */
export function SprintStackPicker({ sprint, testId }: { sprint: Sprint; testId: string }) {
  if (sprint.stacks.length < 2) return null;

  return (
    <NativeSelect
      aria-label="Stack"
      data-testid={testId}
      className="w-auto"
      value={sprint.stack?.id ?? ''}
      onChange={(event) => sprint.selectStack(event.target.value || undefined)}
    >
      {sprint.allStacks && <option value="">All stacks</option>}
      {sprint.stacks.map((stack) => (
        <option key={stack.id} value={stack.id}>
          {stack.name}
        </option>
      ))}
    </NativeSelect>
  );
}
