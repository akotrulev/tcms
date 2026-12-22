/**
 * Plan 050 acceptance: the MCP server and a company's module switches (AC15).
 *
 * Driven through a real client over the SDK's in-memory transport. The credential holds every
 * key any tool is gated on, so what is missing from a list is missing because of a switch.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { describe, expect, it } from 'vitest';

import { buildServer } from './server.js';
import { TOOLS } from './tools.js';
import { agentRoutes, allModules, api, permissions, sessionWith, withApi, type Api } from './test/harness.js';

type Modules = ReturnType<typeof allModules>;

const TOOLS_OF = {
  time: ['tcms_read_timesheet', 'tcms_write_timesheet', 'tcms_approve_timesheet', 'tcms_read_time_rollup'],
  staffing: ['tcms_read_staffing', 'tcms_write_allocation', 'tcms_write_absence'],
  clients: ['tcms_read_client', 'tcms_write_client'],
  billing: ['tcms_read_billing', 'tcms_write_billing', 'tcms_read_rate_card', 'tcms_write_rate_card'],
} as const satisfies Record<keyof Modules, readonly string[]>;

const MODULE_TOOLS: readonly string[] = Object.values(TOOLS_OF).flat();

const EVERY_KEY = [...new Set(TOOLS.flatMap((tool) => tool.gate.permissions))];

const ALL_OFF: Modules = allModules({ time: false, staffing: false, clients: false, billing: false });

/** The server's sentence, a literal on purpose. */
const sentence = (module: string): string =>
  `${module} is switched off for this company. A company administrator can switch it on under `
  + 'Administration → Modules.';

const switchedOff = (module: string) => ({
  status: 403,
  body: { type: 'module-off', title: 'Switched off', status: 403, detail: sentence(module) },
});

function stubFor(modules: Modules, extra: Parameters<typeof agentRoutes>[0] = {}): Api {
  return api(agentRoutes({
    '/me/permissions': { status: 200, body: { ...permissions(EVERY_KEY), modules } },
    ...extra,
  }));
}

async function connect(stub: Api): Promise<Client> {
  const session = await sessionWith(stub);
  const server = buildServer(session);
  const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();

  const client = new Client({ name: 'test-host', version: '0.0.0' });
  await Promise.all([
    server.connect(serverSide as Parameters<typeof server.connect>[0]),
    client.connect(clientSide as Parameters<typeof client.connect>[0]),
  ]);
  return client;
}

async function listedNames(modules: Modules): Promise<string[]> {
  const client = await connect(stubFor(modules));
  const { tools } = await client.listTools();
  return tools.map((tool) => tool.name).sort();
}

describe('with a module off', () => {
  it('AC15 TP-028: the tool list leaves out every tool of an off module', async () => {
    const rows: Modules[] = [
      // Billing needs Time and Clients, so it is off in every row where either of them is.
      allModules({ time: false, billing: false }),
      allModules({ staffing: false }),
      allModules({ clients: false, billing: false }),
      allModules({ billing: false }),
      ALL_OFF,
    ];

    for (const modules of rows) {
      const hidden: string[] = (Object.keys(TOOLS_OF) as (keyof Modules)[])
        .filter((module) => !modules[module])
        .flatMap((module) => TOOLS_OF[module]);
      const expected = TOOLS.map((tool) => tool.name as string)
        .filter((name) => !hidden.includes(name))
        .sort();

      expect(await listedNames(modules), JSON.stringify(modules)).toEqual(expected);
    }
  });

  it('AC15 TP-029: a call by name answers the switched-off sentence as forbidden', async () => {
    const stub = stubFor(ALL_OFF, {
      '/timesheets/periods/current': switchedOff('Time'),
      '/staffing/people': switchedOff('Staffing'),
      '/clients': switchedOff('Clients'),
      '/billing/summary': switchedOff('Billing'),
    });
    const client = await connect(stub);

    const calls = [
      { name: 'tcms_read_timesheet', module: 'Time' },
      { name: 'tcms_read_staffing', module: 'Staffing' },
      { name: 'tcms_read_client', module: 'Clients' },
      { name: 'tcms_read_billing', module: 'Billing' },
    ];

    for (const { name, module } of calls) {
      const result = await withApi(stub, () => client.callTool({ name, arguments: {} }));
      const text = JSON.stringify(result.content);

      expect(result.isError, name).toBe(true);
      expect(result.structuredContent, name).toMatchObject({ ok: false, error: { code: 'forbidden' } });
      expect(text, name).toContain(sentence(module));
      expect(text, name).not.toContain('No tool named');
    }
  });

  it('AC15 TP-030: a tool of a module that is on is still listed', async () => {
    const modules = allModules({ time: false, clients: false, billing: false });
    const stub = stubFor(modules, { '/staffing/people': { status: 200, body: [] } });
    const client = await connect(stub);

    const { tools } = await client.listTools();
    const names = tools.map((tool) => tool.name);

    expect(names).toEqual(expect.arrayContaining([...TOOLS_OF.staffing]));
    expect(names).toEqual(expect.arrayContaining(
      TOOLS.map((tool) => tool.name).filter((name) => !MODULE_TOOLS.includes(name)),
    ));

    const result = await withApi(stub, () => client.callTool({ name: 'tcms_read_staffing', arguments: {} }));

    expect(result.isError).not.toBe(true);
    expect(stub.sent.map((request) => request.path)).toContain('/api/v1/staffing/people');
  });
});
