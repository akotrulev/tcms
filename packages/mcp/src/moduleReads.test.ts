/**
 * The arms of the read tools that belong to a switchable module, asserted on the request each sends:
 * a filter read and not put in the query answers the unfiltered list and looks like a success.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import {
  billingSummary,
  burnUpReport,
  clientDetail,
  cumulativeFlowReport,
  cycleTimeReport,
  epicTimeRollup,
  invoiceDetail,
  personCapacity,
  projectStaffingView,
  rateCard,
  skill,
  timeRollup,
  timesheetPeriod,
} from '../../client/src/test/fixtures.js';
import { READ_TOOLS } from './reads.js';
import { buildServer } from './server.js';
import { ME, PROJECT, agentRoutes, api, permissions, sessionWith, withApi, type Answer } from './test/harness.js';

const ID = '7b1d6f0e-3c2a-4d5b-9e8f-1a2b3c4d5e6f';

async function send(name: string, input: Record<string, unknown>, routes: Record<string, Answer>) {
  const found = READ_TOOLS.find((candidate) => candidate.name === name);
  if (!found) throw new Error(`No read tool ${name}`);
  const stub = api(agentRoutes(routes));
  const session = await sessionWith(stub);
  const probes = stub.sent.length;
  const answer = await withApi(stub, async () => found.run(session, input));
  const sent = stub.sent.slice(probes);
  const last = sent.at(-1);
  if (!last) throw new Error(`${name} sent nothing`);
  return { answer, path: last.path.replace('/api/v1', ''), query: Object.fromEntries(new URLSearchParams(last.search)) };
}

const ok = (body: unknown): Answer => ({ status: 200, body });

describe('tcms_read_timesheet', () => {
  it.each([
    ['the approvals queue', { queue: true, on: '2026-12-01' }, '/timesheets/approvals', { on: '2026-12-01' }],
    ['the history', { history: true }, '/timesheets/periods', {}],
    ['the current period', {}, '/timesheets/periods/current', {}],
  ])('reads %s', async (_label, input, path, query) => {
    const sent = await send('tcms_read_timesheet', input, {
      '/timesheets/approvals': ok([]),
      '/timesheets/periods': ok([]),
      '/timesheets/periods/current': ok(timesheetPeriod()),
    });

    expect({ path: sent.path, query: sent.query }).toEqual({ path, query });
  });
});

describe('tcms_read_time_rollup', () => {
  it.each([
    ['an issue', {}, '/time/rollup/issues/ACME-118'],
    ['an epic', { epic: true }, '/time/rollup/epics/ACME-118'],
  ])('reads %s', async (_label, extra, path) => {
    const sent = await send('tcms_read_time_rollup', { issue: 'ACME-118', ...extra }, {
      '/time/rollup/issues/ACME-118': ok(timeRollup()),
      '/time/rollup/epics/ACME-118': ok(epicTimeRollup()),
    });

    expect(sent.path).toBe(path);
  });
});

describe('tcms_read_staffing', () => {
  const routes = {
    [`/projects/${PROJECT.id}/staffing`]: ok(projectStaffingView()),
    [`/staffing/people/${ME.id}`]: ok(personCapacity()),
    '/staffing/skills': ok([skill()]),
    '/staffing/people': ok([]),
  };
  const window = { from: '2026-12-01', to: '2026-12-31' };

  it.each([
    ['this project’s allocations', { project: true, ...window }, `/projects/${PROJECT.id}/staffing`, window],
    ['one person', { person: ME.id, ...window }, `/staffing/people/${ME.id}`, window],
    ['the directory', {}, '/staffing/people', {}],
    ['the directory by skill and free date', { skill: ['playwright'], freeFrom: '2026-12-05' },
      '/staffing/people', { skill: skill().id, freeFrom: '2026-12-05' }],
  ])('reads %s', async (_label, input, path, query) => {
    const sent = await send('tcms_read_staffing', input, routes);

    expect({ path: sent.path, query: sent.query }).toEqual({ path, query });
  });

  it('refuses a skill the company has not recorded, naming the ones it has', async () => {
    await expect(send('tcms_read_staffing', { skill: ['Cobol'] }, routes)).rejects.toThrow('Playwright');
  });
});

describe('tcms_read_client', () => {
  it.each([
    ['one client', { client: ID }, `/clients/${ID}`, {}],
    ['every client', {}, '/clients', {}],
    ['clients of a status', { status: 'ACTIVE' }, '/clients', { status: 'ACTIVE' }],
    ['every client for a status outside the contract', { status: 'GONE' }, '/clients', {}],
  ])('reads %s', async (_label, input, path, query) => {
    const sent = await send('tcms_read_client', input, {
      [`/clients/${ID}`]: ok(clientDetail()),
      '/clients': ok([]),
    });

    expect({ path: sent.path, query: sent.query }).toEqual({ path, query });
  });
});

describe('tcms_read_billing', () => {
  const routes = {
    [`/invoices/${ID}`]: ok(invoiceDetail()),
    '/budgets': ok([]),
    '/invoices': ok([]),
    '/expenses': ok([]),
    '/billing/summary': ok(billingSummary()),
  };

  it.each([
    ['one invoice', { invoice: ID }, `/invoices/${ID}`, {}],
    ['every budget', { view: 'budgets' }, '/budgets', {}],
    ['one client’s budgets', { view: 'budgets', client: ID }, '/budgets', { clientId: ID }],
    ['every invoice', { view: 'invoices' }, '/invoices', {}],
    ['one client’s drafts', { view: 'invoices', status: 'DRAFT', client: ID },
      '/invoices', { status: 'DRAFT', clientId: ID }],
    ['a project’s expenses', { view: 'expenses', project: PROJECT.id }, '/expenses', { projectId: PROJECT.id }],
    ['the summary', {}, '/billing/summary', {}],
    ['the summary on a day', { on: '2026-12-01' }, '/billing/summary', { on: '2026-12-01' }],
  ])('reads %s', async (_label, input, path, query) => {
    const sent = await send('tcms_read_billing', input, routes);

    expect({ path: sent.path, query: sent.query }).toEqual({ path, query });
  });

  it('refuses expenses without a project', async () => {
    await expect(send('tcms_read_billing', { view: 'expenses' }, routes)).rejects.toThrow('`project` is required');
  });
});

describe('tcms_read_rate_card', () => {
  it.each([
    ['one card', { card: ID }, `/rate-cards/${ID}`],
    ['every card', {}, '/rate-cards'],
  ])('reads %s', async (_label, input, path) => {
    const sent = await send('tcms_read_rate_card', input, {
      [`/rate-cards/${ID}`]: ok(rateCard()),
      '/rate-cards': ok([]),
    });

    expect(sent.path).toBe(path);
  });
});

describe('tcms_read_analytics', () => {
  const base = `/projects/${PROJECT.id}/analytics`;
  const routes = {
    '/analytics/burn-up': ok(burnUpReport()),
    '/analytics/flow': ok(cumulativeFlowReport()),
    '/analytics/cycle-time': ok(cycleTimeReport()),
  };

  it.each([
    ['the burn-up of a release', { view: 'burn-up', release: ID }, `${base}/burn-up`, { releaseId: ID }],
    ['the flow', { view: 'flow' }, `${base}/flow`, {}],
    ['the flow over a window', { view: 'flow', weeks: 8 }, `${base}/flow`, { weeks: '8' }],
    ['the cycle time', {}, `${base}/cycle-time`, {}],
    ['the cycle time over a window', { days: 30 }, `${base}/cycle-time`, { days: '30' }],
  ])('reads %s', async (_label, input, path, query) => {
    const sent = await send('tcms_read_analytics', input, routes);

    expect({ path: sent.path, query: sent.query }).toEqual({ path, query });
  });

  it.each([
    [{ view: 'burn-up' }, '`release` is required'],
    [{ view: 'flow', weeks: 9 }, '`weeks` must be one of'],
  ])('refuses %o', async (input, message) => {
    await expect(send('tcms_read_analytics', input, routes)).rejects.toThrow(message);
  });
});

describe('a module switched off after the tools were listed', () => {
  it('answers the call with the sentence the API refused it with', async () => {
    const detail = 'Clients is switched off for this company.';
    const stub = api(agentRoutes({
      '/me/permissions': ok(permissions(['client:read'])),
      '/clients': { status: 403, body: { type: 'module-off', title: 'Switched off', status: 403, detail } },
    }));
    const server = buildServer(await sessionWith(stub));
    const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();
    const client = new Client({ name: 'test-host', version: '0.0.0' });
    await Promise.all([
      server.connect(serverSide as Parameters<typeof server.connect>[0]),
      client.connect(clientSide as Parameters<typeof client.connect>[0]),
    ]);

    const result = await withApi(stub, () => client.callTool({ name: 'tcms_read_client', arguments: {} }));

    expect(result.isError).toBe(true);
    expect(JSON.stringify(result.content)).toContain(detail);
  });
});
