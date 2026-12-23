/**
 * Plan 046 — a finding's report as a form holds it, as the server takes it, and what differs between two
 * reads of it. An update replaces the whole report, so every part is sent each time.
 */
import { ApiError } from '../../api/client';
import type { Finding, FindingKind, FindingReport, Priority } from '../../api/types';
import { describeError } from '../../lib/describeError';
import { findingKindLabels, findingStatusLabels, priorityLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';

export interface ReportValues {
  title: string;
  kind: FindingKind;
  severity: Priority;
  foundInKey: string;
  steps: string;
  expected: string;
  decidedBy: string;
  actual: string;
  environment: string;
  build: string;
  account: string;
  noFileReason: string;
  stillFails: boolean;
  stackId: string;
  sameAsKey: string;
}

export const EMPTY_REPORT: ReportValues = {
  title: '',
  kind: 'BUG',
  severity: 'MEDIUM',
  foundInKey: '',
  steps: '',
  expected: '',
  decidedBy: '',
  actual: '',
  environment: '',
  build: '',
  account: '',
  noFileReason: '',
  stillFails: false,
  stackId: '',
  sameAsKey: '',
};

export const reportPartLabels = {
  title: 'Title',
  kind: 'Kind',
  severity: 'Severity',
  foundInKey: 'Found in',
  steps: 'Steps',
  expected: 'Expected result',
  decidedBy: 'Decided by',
  actual: 'What happened',
  environment: 'Environment',
  build: 'Build',
  account: 'Account',
  noFileReason: 'Why there is no file',
  stillFails: 'The found-in bug still fails',
  stackId: 'Fix side',
  sameAsKey: 'Looks like',
} as const satisfies Record<keyof ReportValues, string>;

export function valuesOf(finding: Finding): ReportValues {
  return {
    title: finding.title,
    kind: finding.kind,
    severity: finding.severity,
    foundInKey: finding.foundInKey ?? '',
    steps: finding.steps ?? '',
    expected: finding.expected ?? '',
    decidedBy: finding.decidedBy ?? '',
    actual: finding.actual ?? '',
    environment: finding.environment ?? '',
    build: finding.build ?? '',
    account: finding.account ?? '',
    noFileReason: finding.noFileReason ?? '',
    stillFails: finding.stillFails,
    stackId: finding.stackId ?? '',
    sameAsKey: finding.sameAsKey ?? '',
  };
}

/** Texts are trimmed and an empty one is absent. */
export function reportOf(
  values: ReportValues,
  testId: string | null,
  draftIds: readonly string[] = [],
): FindingReport {
  const text = (value: string) => value.trim() || null;
  return {
    title: values.title.trim(),
    kind: values.kind,
    severity: values.severity,
    foundInKey: text(values.foundInKey),
    steps: text(values.steps),
    expected: text(values.expected),
    decidedBy: text(values.decidedBy),
    actual: text(values.actual),
    environment: text(values.environment),
    build: text(values.build),
    account: text(values.account),
    noFileReason: text(values.noFileReason),
    stillFails: values.stillFails,
    stackId: text(values.stackId),
    sameAsKey: text(values.sameAsKey),
    testId,
    ...(draftIds.length > 0 ? { draftIds: [...draftIds] } : {}),
  };
}

export interface ChangedPart {
  label: string;
  theirs: string;
}

/** What somebody else changed between the two reads, in the words the page uses. */
export function changedParts(
  before: Finding,
  after: Finding,
  stackName: (id: string) => string,
): ChangedPart[] {
  const was = valuesOf(before);
  const is = valuesOf(after);
  const changed: ChangedPart[] = (Object.keys(reportPartLabels) as (keyof ReportValues)[])
    .filter((part) => was[part] !== is[part])
    .map((part) => ({ label: reportPartLabels[part], theirs: said(part, is, stackName) }));
  if (before.status !== after.status) {
    changed.unshift({ label: 'Status', theirs: findingStatusLabels[after.status] });
  }
  return changed;
}

function said(
  part: keyof ReportValues,
  values: ReportValues,
  stackName: (id: string) => string,
): string {
  if (part === 'kind') return findingKindLabels[values.kind];
  if (part === 'severity') return priorityLabels[values.severity];
  if (part === 'stillFails') return values.stillFails ? 'Yes' : 'No';
  if (part === 'stackId') return values.stackId ? stackName(values.stackId) : 'Not sure';
  return values[part] || 'Cleared';
}

export function isFindingChanged(error: unknown): boolean {
  return error instanceof ApiError && error.problemType === 'finding-changed';
}

/** The server's sentence for a refusal, the shared words and their reference for a failure. */
export function findingRefusal(error: unknown): string | null {
  if (!error) return null;
  const said = refusalText(error);
  const { correlationId } = describeError(error);
  return correlationId ? `${said} Reference ${correlationId}.` : said;
}
