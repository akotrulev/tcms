/** Plan 046, S6 — on a logged issue, the findings logged to it: their release, found-in issue and report. */
import { Link as RouterLink } from 'react-router-dom';
import type { Issue } from '../../api/types';
import { Panel } from '../../components/PageHeader';
import { IssueFindings } from '../releases/IssueFindings';

const TEST_ID = 'IssueDetail.FoundByTesting';

export function FoundByTesting({ issue }: { issue: Issue }) {
  if (issue.loggedFrom.length === 0) return null;

  return (
    <Panel title="Found by testing" testId={TEST_ID}>
      <IssueFindings
        projectId={issue.projectId}
        findings={issue.loggedFrom}
        testId={`${TEST_ID}.Findings`}
        detail={(finding) => (
          <>
            {`${finding.stackName} ${finding.version}`}
            {finding.foundInKey && (
              <>
                {' · found in '}
                <RouterLink
                  to={`/issues/${encodeURIComponent(finding.foundInKey)}`}
                  data-testid={`${TEST_ID}.FoundInLink`}
                  className="font-mono text-steel no-underline hover:underline"
                >
                  {finding.foundInKey}
                </RouterLink>
              </>
            )}
          </>
        )}
      />
    </Panel>
  );
}
