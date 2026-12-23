/** Plan 046, S3 — the report as read: the parts that are filled. */
import type { ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { Finding } from '../../api/types';
import { MarkdownText } from '../../components/MarkdownText';
import { reportPartLabels } from './findingReport';

export function FindingReportView({
  finding,
  stackName,
}: {
  finding: Finding;
  stackName: (id: string) => string;
}) {
  const markdown = (text: string) => <MarkdownText text={text} attachments={finding.attachments} />;
  const parts: Partial<Record<keyof typeof reportPartLabels, ReactNode>> = {
    steps: finding.steps && markdown(finding.steps),
    expected: finding.expected && markdown(finding.expected),
    decidedBy: finding.decidedBy && markdown(finding.decidedBy),
    actual: finding.actual && markdown(finding.actual),
    environment: finding.environment,
    build: finding.build,
    account: finding.account,
    noFileReason: finding.noFileReason,
    stillFails: finding.stillFails && 'Yes',
    stackId: finding.stackId ? stackName(finding.stackId) : 'Not sure',
    sameAsKey: finding.sameAsKey && (
      <RouterLink
        to={`/issues/${encodeURIComponent(finding.sameAsKey)}`}
        data-testid="Finding.SameAsLink"
        className="font-mono text-steel no-underline hover:underline"
      >
        {finding.sameAsKey}
      </RouterLink>
    ),
  };

  return (
    <dl className="m-0 flex flex-col gap-3 text-[13px] text-ink-2">
      {(Object.keys(parts) as (keyof typeof parts)[])
        .filter((part) => Boolean(parts[part]))
        .map((part) => (
          <div key={part}>
            <dt className="text-[11.5px] text-ink-3">{reportPartLabels[part]}</dt>
            <dd className="m-0 break-words">{parts[part]}</dd>
          </div>
        ))}
    </dl>
  );
}
