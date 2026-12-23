/** Plan 045, S2 — what one run saw of one issue, worked out from the run: no React and no requests. */
import type { CarriedCheck, RunIssue, RunResult, RunbookRun } from '../../api/types';
import { runOutcomeLabels } from '../../lib/labels';

/** Checks that the same tests carry, with what those tests saw. */
export interface ReportedChecks {
  /** Stable within one read of the run. */
  id: string;
  lines: { id: string; text: string }[];
  results: RunResult[];
}

/** The issue's own checks and its tasks', grouped so that one test's evidence is drawn once. */
export function reportedChecks(
  results: readonly RunResult[],
  keys: readonly string[],
): ReportedChecks[] {
  const checks = new Map<string, { check: CarriedCheck; results: RunResult[] }>();
  for (const result of results) {
    for (const check of result.carries.filter((carried) => keys.includes(carried.issueKey))) {
      const id = `${check.issueKey}:${check.checkId ?? ''}`;
      const found = checks.get(id) ?? { check, results: [] };
      found.results.push(result);
      checks.set(id, found);
    }
  }

  const groups = new Map<string, ReportedChecks>();
  for (const [checkId, { check, results: seen }] of checks) {
    const id = seen.map((result) => result.testId).join(' ');
    const group = groups.get(id) ?? { id, lines: [], results: seen };
    group.lines.push({ id: checkId, text: check.checkText ?? `${check.issueKey} as a whole` });
    groups.set(id, group);
  }
  return [...groups.values()];
}

/** The note a person's verdict starts from: each test with what it saw, then what the run said. */
export function noteFromRun(
  run: Pick<RunbookRun, 'number' | 'build' | 'environment'>,
  issue: Pick<RunIssue, 'note' | 'notRun'>,
  results: readonly RunResult[],
): string {
  return [
    `From run ${run.number}, build ${run.build} on ${run.environment}:`,
    ...results.map(
      (result) =>
        `- ${result.key} ${result.title}: ${runOutcomeLabels[result.outcome]}. ${result.observed}`,
    ),
    ...(issue.notRun.length > 0 ? [`Not run: ${issue.notRun.join('; ')}`] : []),
    ...(issue.note ? [issue.note] : []),
  ].join('\n');
}

/** Filling a note keeps what was typed, and filling it twice adds nothing. */
export function filledNote(typed: string, filled: string): string {
  if (typed.trim() === '') return filled;
  return typed.includes(filled) ? typed : `${typed}\n\n${filled}`;
}
