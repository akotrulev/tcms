import { useRef, useState } from 'react';
import { useMyCompanyPermissions, useSetCompanyModules } from '../../api/queries';
import type { CompanyModule, CompanyModules } from '../../api/types';
import { useCanInCompany } from '../../auth/useCan';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { SettingRow } from '../../components/kit/SettingRow';
import { Switch } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { moduleLabels } from '../../lib/labels';
import { listOfRoles } from '../../lib/permissions';

const DESCRIPTIONS: Record<CompanyModule, string> = {
  time: 'Timesheets, approvals and hours logged on issues.',
  staffing: 'Directory, capacity, allocations and absences.',
  clients: "Client companies, their contacts and a project's client.",
  billing: 'Rate cards, budgets and invoices. Needs Time and Clients.',
};

const MODULES = Object.keys(DESCRIPTIONS) as CompanyModule[];

/** `/admin/modules` (050 S1): the parts of the product the company uses, saved on each change. */
export function ModulesPage() {
  const gate = useCanInCompany();
  const permissions = useMyCompanyPermissions();

  return (
    <div data-testid="Modules.Page">
      <PageHeader
        testId="Modules.Header"
        title="Modules"
        documentTitle="Modules"
        subtitle="Switching one off hides it for everyone in the company. Nothing is deleted."
      />

      {!gate.can('company:settings') ? (
        <p data-testid="Modules.Denied" className="max-w-[74ch] text-[13px] leading-[1.6] text-ink-3">
          {gate.pending
            ? 'Checking your permissions…'
            : 'Modules need company:settings. They are available to company administrators — ask one of them.'}
        </p>
      ) : (
        <Panel testId="Modules.Panel">
          <DataRegion
            testId="Modules.Switches"
            state={{ ...permissions, refetch: () => void permissions.refetch() }}
          >
            {(held) => <Switches stored={held.modules} />}
          </DataRegion>
        </Panel>
      )}
    </div>
  );
}

function Switches({ stored }: { stored: CompanyModules }) {
  const save = useSetCompanyModules();
  const [asking, setAsking] = useState<CompanyModule | null>(null);
  const pressed = useRef<HTMLElement | null>(null);
  const shown = save.isPending ? save.variables : stored;

  const set = (module: CompanyModule, on: boolean) => {
    const next = { ...stored, [module]: on };
    save.mutate({ ...next, billing: next.billing && next.time && next.clients });
  };

  const takesBilling = (asking === 'time' || asking === 'clients') && stored.billing;

  return (
    <>
      {save.isError && (
        <Banner tone="bad" className="mb-3" data-testid="Modules.SaveFailed">
          <span role="alert">Your change did not save. {describeError(save.error).body}</span>
        </Banner>
      )}

      {MODULES.map((module) => {
        const missing = module === 'billing' && !(shown.time && shown.clients);
        const descriptionId = `module-${module}-description`;
        return (
          <SettingRow
            key={module}
            label={moduleLabels[module]}
            description={<span id={descriptionId}>{DESCRIPTIONS[module]}</span>}
            control={
              <Switch
                checked={shown[module]}
                disabled={save.isPending || (missing && !shown[module])}
                aria-label={moduleLabels[module]}
                aria-describedby={descriptionId}
                data-testid={`Modules.${moduleLabels[module]}.Switch`}
                onClick={(event) => {
                  pressed.current = event.currentTarget;
                }}
                onCheckedChange={(on) => (on ? set(module, true) : setAsking(module))}
              />
            }
          />
        );
      })}

      <p role="status" className="m-0 text-[12px] text-ink-4">
        {save.isPending ? 'Saving…' : ''}
      </p>

      {asking && (
        <ConfirmDialog
          open
          testId="Modules.Confirm.Dialog"
          confirmTestId="Modules.Confirm.Button"
          title={`Switch ${moduleLabels[asking]} off?`}
          body={switchingOff(asking, takesBilling)}
          confirmLabel={`Switch ${listOfRoles(
            takesBilling ? [moduleLabels[asking], moduleLabels.billing] : [moduleLabels[asking]],
          )} off`}
          busy={save.isPending}
          onCloseAutoFocus={(event) => {
            event.preventDefault();
            pressed.current?.focus();
          }}
          onClose={() => setAsking(null)}
          onConfirm={() => {
            set(asking, false);
            setAsking(null);
          }}
        />
      )}
    </>
  );
}

function switchingOff(module: CompanyModule, takesBilling: boolean): string {
  const name = moduleLabels[module];
  const billing = takesBilling ? ` Billing needs ${name}, so it is switched off too.` : '';
  return `${name} is hidden from everyone in your company. Nothing is deleted: switching it back on shows it again.${billing}`;
}
