import { Link } from 'react-router-dom';
import type { CompanyModule } from '../../api/types';
import { useCanInCompany } from '../../auth/useCan';
import { PageHeader } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { moduleLabels } from '../../lib/labels';

/** What every address of a switched-off module shows (050 S2). */
export function ModuleOffPage({ module }: { module: CompanyModule }) {
  const gate = useCanInCompany();
  const manages = gate.can('company:settings');
  const title = `${moduleLabels[module]} is switched off`;

  return (
    <div data-testid="ModuleOff.Page">
      <PageHeader testId="ModuleOff.Header" title={title} documentTitle={title} />

      <div className="flex max-w-[74ch] flex-col items-start gap-3 text-[13px] leading-[1.6] text-ink-3">
        <p className="m-0">
          Nothing was deleted: everything is here again when it is switched back on.
        </p>
        {!gate.pending &&
          (manages ? (
            <Button asChild variant="primary">
              <Link to="/admin/modules" data-testid="ModuleOff.Manage">
                Manage modules
              </Link>
            </Button>
          ) : (
            <p className="m-0">Ask a company administrator.</p>
          ))}
      </div>
    </div>
  );
}
