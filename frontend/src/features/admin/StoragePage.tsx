import { useCompanyStorage, useInstanceStorage } from '../../api/queries';
import type { CompanyStorage, SystemStorage } from '../../api/types';
import { useCanInCompany } from '../../auth/useCan';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Banner, Table, TableBody, TableCell, TableHead, TableHeaderCell, TableRow } from '../../components/kit';
import { formatBytes } from '../../lib/format';

/**
 * Disk use (035). Two reads under two keys: the disk and each company's share under
 * `system:settings`, this company's projects under `company:settings`. Each is asked for only by a
 * caller who holds its key, so a refusal is a sentence on the page and not a failed request.
 *
 * The figures are drawn in the order the server sends them, largest first.
 */
export function StoragePage() {
  const gate = useCanInCompany();
  const seesInstance = gate.can('system:settings');
  const seesCompany = gate.can('company:settings');
  const instance = useInstanceStorage(seesInstance);
  const company = useCompanyStorage(seesCompany);
  const instanceState = { ...instance, refetch: () => void instance.refetch() };

  return (
    <div data-testid="Storage.Page">
      <PageHeader
        testId="Storage.Header"
        title="Storage"
        documentTitle="Storage"
        subtitle="The disk used by attached files."
      />

      {!seesInstance && !seesCompany ? (
        <section data-testid="Storage.Denied">
          <p className="max-w-[74ch] text-[13px] leading-[1.6] text-ink-3">
            {gate.pending
              ? 'Checking your permissions…'
              : 'The storage figures need company:settings. They are available to company administrators — ask one of them.'}
          </p>
        </section>
      ) : (
        <div className="grid gap-4">
          {seesInstance && (
            <>
              <Panel title="Disk" testId="Storage.Disk">
                <DataRegion testId="Storage.Disk" state={instanceState}>
                  {(usage) => <Disk usage={usage} />}
                </DataRegion>
              </Panel>
              <Panel title="Companies" testId="Storage.Companies">
                <DataRegion
                  testId="Storage.Companies"
                  state={instanceState}
                  isEmpty={(usage) => usage.companies.length === 0}
                  empty={{ title: 'No companies yet' }}
                >
                  {(usage) => <Companies usage={usage} />}
                </DataRegion>
              </Panel>
            </>
          )}
          {seesCompany && (
            <Panel title="Projects" testId="Storage.Projects">
              <DataRegion
                testId="Storage.Projects"
                state={{ ...company, refetch: () => void company.refetch() }}
                isEmpty={(usage) => usage.projects.length === 0}
                empty={{
                  title: 'No files yet',
                  body: 'Files attached to issues, test cases, runs and pages are counted here, by project.',
                }}
              >
                {(usage) => <Projects usage={usage} />}
              </DataRegion>
            </Panel>
          )}
        </div>
      )}
    </div>
  );
}

function Disk({ usage }: { usage: SystemStorage }) {
  const used = usage.diskTotalBytes - usage.diskFreeBytes;
  const percent = usage.diskTotalBytes > 0 ? Math.round((used / usage.diskTotalBytes) * 100) : 0;

  return (
    <div className="flex flex-col gap-3">
      {usage.lowSpace && (
        <Banner tone="warn" data-testid="Storage.Disk.Warning">
          <span>
            The disk is running low: {formatBytes(usage.diskFreeBytes)} free. Uploads are refused when
            it gets too full.
          </span>
        </Banner>
      )}
      <dl className="m-0 flex flex-wrap gap-x-8 gap-y-2">
        <Figure label="Total" value={formatBytes(usage.diskTotalBytes)} />
        <Figure label="Used" value={`${formatBytes(used)} · ${percent}%`} />
        <Figure label="Free" value={formatBytes(usage.diskFreeBytes)} />
      </dl>
      {/* The figures above say what the bar draws. */}
      <span aria-hidden className="flex h-[9px] overflow-hidden rounded-full bg-wash-3">
        <span
          className="block h-full"
          style={{
            width: `${Math.min(percent, 100)}%`,
            backgroundColor: usage.lowSpace ? 'var(--color-danger)' : 'var(--color-steel)',
          }}
        />
      </span>
    </div>
  );
}

function Figure({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-[11.5px] text-ink-4">{label}</dt>
      <dd className="m-0 text-[18px] font-semibold text-ink tabular-nums">{value}</dd>
    </div>
  );
}

function Companies({ usage }: { usage: SystemStorage }) {
  return (
    <SizeTable
      heading="Company"
      rowTestId="Storage.Companies.Row"
      rows={usage.companies.map((row) => ({ id: row.companyId, name: row.name, bytes: row.bytes }))}
    />
  );
}

function Projects({ usage }: { usage: CompanyStorage }) {
  return (
    <div className="flex flex-col gap-3">
      <p className="m-0 text-[13px] text-ink-2" data-testid="Storage.Projects.Total">
        This company’s files take{' '}
        <strong className="font-semibold text-ink">{formatBytes(usage.totalBytes)}</strong>.
      </p>
      <SizeTable
        heading="Project"
        rowTestId="Storage.Projects.Row"
        rows={usage.projects.map((row) => ({ id: row.projectId, name: row.name, bytes: row.bytes }))}
      />
    </div>
  );
}

function SizeTable({
  heading,
  rows,
  rowTestId,
}: {
  heading: string;
  rows: { id: string; name: string; bytes: number }[];
  rowTestId: string;
}) {
  return (
    <Table className="min-w-0">
      <TableHead>
        <TableRow>
          <TableHeaderCell>{heading}</TableHeaderCell>
          <TableHeaderCell align="right" className="w-[120px]">
            Files
          </TableHeaderCell>
        </TableRow>
      </TableHead>
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.id} data-testid={rowTestId}>
            <TableCell>{row.name}</TableCell>
            <TableCell align="right">{formatBytes(row.bytes)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
