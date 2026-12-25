import { useMatch, useSearchParams } from 'react-router-dom';
import { parseExecutionMode } from '../features/runs/executionMode';

/**
 * Whether this address draws without the shell's navigation: the execution page in focus mode, where
 * the runner keeps its own single way back (051 S5). Every bar the shell draws asks here.
 */
export function useBareShell(): boolean {
  const onExecution = useMatch('/projects/:projectId/runs/:runId/executions/:executionId');
  const [searchParams] = useSearchParams();
  return onExecution !== null && parseExecutionMode(searchParams.get('mode')) === 'focus';
}
