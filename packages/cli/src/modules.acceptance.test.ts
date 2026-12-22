/**
 * Plan 050 acceptance: the command line and a company's module switches (AC14).
 *
 * The CLI reads no switches: the server refuses the call, and what is asserted is what the person
 * at the terminal is told and what their script can branch on.
 */
import { describe, expect, it } from 'vitest';

import { issue } from '../../client/src/test/fixtures.js';
import { EXIT } from './main.js';
import { api, mainWith, recorder } from './test/harness.js';

/** The server's sentence, a literal on purpose: the CLI prints it, it does not compose it. */
const sentence = (module: string): string =>
  `${module} is switched off for this company. A company administrator can switch it on under `
  + 'Administration → Modules.';

const switchedOff = (module: string) => ({
  status: 403,
  body: { type: 'module-off', title: 'Switched off', status: 403, detail: sentence(module) },
});

describe('a command of a module that is off', () => {
  it('AC14 TP-026: prints the switched-off sentence and exits as a refusal', async () => {
    const stub = api({
      '/timesheets/periods/current': switchedOff('Time'),
      '/staffing/people': switchedOff('Staffing'),
      '/clients': switchedOff('Clients'),
      '/billing/summary': switchedOff('Billing'),
      '/rate-cards': switchedOff('Billing'),
    });

    const commands = [
      { argv: ['time', 'list'], module: 'Time' },
      { argv: ['staffing', 'directory'], module: 'Staffing' },
      { argv: ['client', 'list'], module: 'Clients' },
      { argv: ['billing', 'summary'], module: 'Billing' },
      { argv: ['rate-card', 'list'], module: 'Billing' },
    ];

    for (const { argv, module } of commands) {
      const out = recorder();
      const code = await mainWith(argv, out, stub.fetch);

      // The whole of stderr: the sentence, and no permission sentence beside it.
      expect(out.stderr, argv.join(' ')).toBe(sentence(module));
      expect(code, argv.join(' ')).toBe(EXIT.denied);
      expect(out.stdout, argv.join(' ')).toBe('');
    }
  });
});

describe('a command of a module that is on', () => {
  it('AC14 TP-027: is unaffected by the modules that are off', async () => {
    // Time, Clients and Billing off; Staffing on.
    const stub = api({
      '/timesheets/periods/current': switchedOff('Time'),
      '/staffing/people': { status: 200, body: [] },
      'GET /issues/ACME-124': { status: 200, body: issue({ title: 'Sign-out keeps the session' }) },
      'GET /issues/ACME-124/comments': { status: 200, body: [] },
      'GET /issues/ACME-124/doc-links': { status: 200, body: [] },
    });

    const directory = recorder();
    expect(await mainWith(['staffing', 'directory'], directory, stub.fetch)).toBe(EXIT.ok);
    expect(directory.stdout).toContain('Nobody in this company matches those terms.');
    expect(directory.stderr).toBe('');

    const shown = recorder();
    expect(await mainWith(['issue', 'show', 'ACME-124'], shown, stub.fetch)).toBe(EXIT.ok);
    expect(shown.stdout).toContain('Sign-out keeps the session');
    expect(shown.stderr).toBe('');
  });
});
