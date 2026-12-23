/**
 * The protocol, end to end — a real MCP client on one end of an in-memory transport pair, this
 * server on the other, and a stubbed TCMS underneath.
 *
 * The other test files assert what a tool *did*. This one asserts what an MCP host actually
 * receives, which is a different question and the one nothing else can answer: `tools/list` is
 * filtered, the instructions are carried on `initialize` and never re-sent, and a refusal has to
 * arrive as a **result** rather than as a protocol error or the model never reads its text.
 */
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { InMemoryTransport } from '@modelcontextprotocol/sdk/inMemory.js';
import { ElicitRequestSchema, ToolListChangedNotificationSchema } from '@modelcontextprotocol/sdk/types.js';
import { describe, expect, it } from 'vitest';

import { PROCESSES, TcmsApiError, TcmsTimeoutError, processGuideFor } from '@tcms/client';

import { caseDetail, casePage, caseSummary, docPage, docPageSummary } from '../../client/src/test/fixtures.js';
import { roleMatrix } from '../../client/src/test/roleMatrix.js';
import { failed } from './result.js';
import { buildServer } from './server.js';
import { isListed } from './tool.js';
import { TOOLS } from './tools.js';
import { AGENT_KEYS, agentRoutes, api, permissions, sessionWith, withApi, type Api } from './test/harness.js';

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

// `automationStatus: 'NONE'` and `stepFormat: 'STEPS'` were here too, and neither is a value
// this API has — see `writes.test.ts`. A stub agrees with everything, so nothing noticed.
const CASE_ROW = caseSummary({
  title: 'Login',
  suiteId: null,
  suiteName: null,
  lifecycleStatus: 'APPROVED',
  updatedAt: '2026-08-01T10:00:00Z',
});

/**
 * The detail the edit arm reads before it writes.
 *
 * Separate from the row because it must carry `steps`: `caseInputFrom` projects them and does
 * **not** default a missing array to `[]` — a server that omitted `steps` would otherwise have
 * every step on the case deleted by the next edit, silently.
 */
const CASE_DETAIL = caseDetail({ ...CASE_ROW, severity: null });

describe('initialize', () => {
  it('carries the capability summary in the server instructions', async () => {
    const stub = api(agentRoutes());
    const client = await connect(stub);

    const instructions = client.getInstructions() ?? '';
    expect(instructions).toContain('Ana Engineer');
    expect(instructions).toContain('OLB');
  });

  it('advertises the tool-list-changed capability it actually emits', async () => {
    const client = await connect(api(agentRoutes()));
    expect(client.getServerCapabilities()?.tools).toEqual({ listChanged: true });
  });
});

describe('tools/list', () => {
  it('serves everything the Agent grant reaches, and nothing it does not', async () => {
    const client = await connect(api(agentRoutes()));
    const { tools } = await client.listTools();

    // The interesting filtering case is the reduced credential in the next test.
    /*
      Asserted as the whole registry since §213, which is what this test's name has claimed since
      §140 and what its body did not check: `toContain` one name plus a prefix test passes on any
      subset, so a grant that quietly narrowed would hide tools here and read as green. That stopped
      being hypothetical when `AGENT_KEYS` became a parse of the roles spec rather than a literal —
      the failure moved from "somebody forgot to update the copy" to "the tables changed shape", and
      only an exact comparison can see either.

      ~~The whole registry.~~ → 012 T5 made that false: the Agent is correctly not shown the tools
      whose every arm costs a Manager's key or a COMPANY one. The comparison stays exact and its
      expected side is derived the same way the server derives it, which keeps the property that
      made it worth having: a grant that quietly narrowed still moves both sides apart.
    */
    const listable = TOOLS.filter((tool) => isListed(tool, new Set(AGENT_KEYS)));
    expect(listable.length).toBeLessThan(TOOLS.length);
    expect(tools.map((tool) => tool.name).sort()).toEqual(listable.map((tool) => tool.name).sort());
  });

  /**
   * The read half's first narrowing, driven through a real `tools/list` — surface spec §3.6.
   *
   * Every read tool before `tcms_read_release` is listed to every credential that can reach the
   * project at all, so the release read's `project:contribute` is the first gate an **Automation Service**
   * credential does not hold (roles spec §A3): a CI token posts results and has no business
   * reading a delivery plan. That is correct rather than awkward, and it is asserted by NAME
   * rather than by a tool count — a count is satisfied by any thirty tools, and a narrowing
   * nothing tests is a narrowing that comes back.
   *
   * The credential's keys are read out of §A3 rather than written here, the same instrument
   * `AGENT_KEYS` is, so the day the grant moves this test moves with the spec instead of
   * disagreeing with it.
   */
  it('does not show an Automation Service credential the release reads', async () => {
    const automation = [...roleMatrix().AS];
    expect(automation).not.toContain('project:contribute');
    // The vacuity guard: a parse that answered nothing would satisfy the assertion below by
    // hiding every tool, which reads exactly like the narrowing under test.
    expect(automation).toContain('result:submit');

    const client = await connect(api(agentRoutes({
      '/me/permissions': { status: 200, body: permissions(automation) },
    })));
    const names = (await client.listTools()).tools.map((tool) => tool.name);

    expect(names).not.toContain('tcms_read_release');
    // And it still reaches the reads a CI credential is meant to: the narrowing is one gate, not
    // a credential that lost the surface.
    expect(names).toContain('tcms_search_cases');
  });

  it('hides what this credential cannot use, and says nothing about why', async () => {
    const client = await connect(api(agentRoutes({
      '/me/permissions': { status: 200, body: permissions(['project:read']) },
    })));
    const { tools } = await client.listTools();
    const names = tools.map((tool) => tool.name);

    expect(names).toContain('tcms_search_cases');
    expect(names).not.toContain('tcms_write_case');
    expect(names).not.toContain('tcms_doc_tree');
    // Always present, whatever else is: it is how the user finds out what is missing.
    expect(names).toContain('tcms_whoami');
  });

  it('carries the two _meta keys this surface uses, and only on the tools that earn them', async () => {
    const client = await connect(api(agentRoutes()));
    const { tools } = await client.listTools();

    const whoami = tools.find((tool) => tool.name === 'tcms_whoami');
    expect(whoami?._meta?.['anthropic/alwaysLoad']).toBe(true);

    /*
      ~~Two~~ → three since §253. `tcms_shape` earns the raised ceiling for the same reason the
      other two do (§4.6): it returns ONE authored document, and a truncated one is worse than
      none — a model that reads the first half of `declinedConditions` learns that it takes ids
      and not that they are ATTACHMENT ids, which is exactly the mistake the field exists to warn
      about. The other two are a case and a doc page; this one is the format itself.

      ~~Three.~~ → **four since 022 T3b**, and `tcms_process` is the same argument a second time:
      a process guide is one authored document whose TRAPS are at the end of each step, so a
      truncation drops exactly the half a model could not have worked out for itself.

      Five since plan 040: a `tcms_write_sorting` `take` is up to 20 issues with their descriptions,
      and every one handed out has had an attempt counted, so a cut answer loses work.

      Six since plan 044: `tcms_read_pack`'s material is the description and comments of a whole part,
      and a cut answer leaves issues without a sheet.

      Seven since plan 047: `tcms_read_case_suggestions`'s material is up to 200 candidate cases and 30
      comments, and a cut answer loses candidates.

      Nine since plan 045: `tcms_read_runbook` answers an area's whole runbook, and a cut one loses
      tests.

      Eight since plan 048: `tcms_read_refinement`'s material is a description and 30 comments, and a
      cut answer proposes again what a person already decided.
    */
    const raised = tools.filter((tool) => tool._meta?.['anthropic/maxResultSizeChars']);
    expect(raised.map((tool) => tool.name).sort())
      .toEqual([
        'tcms_open_case', 'tcms_open_doc_page', 'tcms_process', 'tcms_read_case_suggestions',
        'tcms_read_pack', 'tcms_read_refinement', 'tcms_read_runbook', 'tcms_shape', 'tcms_write_sorting',
      ]);
  });

  it('marks the tools that remove something, because that is what makes a host prompt', async () => {
    const client = await connect(api(agentRoutes()));
    const { tools } = await client.listTools();

    /*
      The declaration half of the gate §210 moved here from the catalogue. Asserted as an exact set
      rather than "the doc-page tool is destructive", because the failure that matters is a delete
      arm added to some other tool and NOT annotated — which is invisible from the tool it was added
      to and shows up here as a name this list does not have.

      ~~One name today, and that is not a measure of the change: the five delete keys V52 gave the
      credential have no MCP tools yet.~~ ~~→ **four names since §211**, over three of the five.~~
      → **five since audit C10**, over four of the five. The evidence delete is the one still absent
      by decision — `writes.ts`'s module header carries the reason, and it is the sharpest of them:
      that delete is HARD and this surface cannot attach evidence at all, so the only evidence an
      agent could remove is a person's. This list is where a slice that changes its mind shows up.

      → **seven since plan 034**: the backlog and release tools are listed to a Member now, each for
      the arms they reach, and the hint is per tool.

      → **eight since plan 036**: `tcms_write_release` is gone from this list. Its `delete` arm went
      with the operation (a stack opens its release), so `update` is the tool's only arm and edits.

      → **nine since plan 042**: `tcms_write_issue` has `unneed`, which removes a need. Its other
      arms go on without asking.

      Note what the artifact tool being here does NOT mean. Its delete is hard for a `FILE` too,
      and it is offered anyway — the difference is that this surface can also register the row it
      removes, and archiving sits beside the delete as the reversible act.
    */
    expect(tools.filter((tool) => tool.annotations?.destructiveHint).map((tool) => tool.name).sort())
      .toEqual([
        // Plan 035: a file and a comment are deleted for good, each by a tool of its own.
        'tcms_comment_delete', 'tcms_issue_file_remove',
        'tcms_write_artifact', 'tcms_write_backlog', 'tcms_write_case', 'tcms_write_doc_page',
        'tcms_write_issue', 'tcms_write_plan', 'tcms_write_suite',
      ]);

    const search = tools.find((tool) => tool.name === 'tcms_search_cases');
    expect(search?.annotations?.readOnlyHint).toBe(true);
    expect(search?.annotations?.destructiveHint).toBe(false);

    // A create arm allocates, so re-sending is not a no-op — which is why those arms carry
    // `Idempotency-Key`. The annotation must agree with the header the arm sends.
    expect(tools.find((tool) => tool.name === 'tcms_write_case')?.annotations?.idempotentHint)
      .toBe(false);
  });
});

describe('resources and prompts — the carriers a tool list is not (022)', () => {
  it('advertises prompts without listChanged, because nothing here ever changes them', async () => {
    const client = await connect(api(agentRoutes()));
    // The set is compiled into the build, so claiming the notification would be a claim about
    // behaviour that will never occur — the rule the `resources` capability already states.
    expect(client.getServerCapabilities()?.prompts).toEqual({});
  });

  it('serves a process resource beside every shape resource', async () => {
    const client = await connect(api(agentRoutes()));
    const { resources } = await client.listResources();
    const uris = resources.map((resource) => resource.uri);

    expect(uris).toContain('tcms://shape/case');
    expect(uris.filter((uri) => uri.startsWith('tcms://process/'))).toHaveLength(PROCESSES.length);

    const read = await client.readResource({ uri: 'tcms://process/ingest-spec' });
    const first = read.contents[0];
    expect(first && 'text' in first ? first.text : '').toContain('tcms_write_doc_page');
  });

  it('refuses a uri it does not serve rather than answering an empty document', async () => {
    const client = await connect(api(agentRoutes()));
    await expect(client.readResource({ uri: 'tcms://process/invent-spec' })).rejects.toThrow();
  });

  it('lists the five processes as prompts, with the arguments a person fills in', async () => {
    const client = await connect(api(agentRoutes()));
    const { prompts } = await client.listPrompts();

    expect(prompts.map((prompt) => prompt.name))
      .toEqual(PROCESSES.map((candidate) => candidate.name));
    const ingest = prompts.find((prompt) => prompt.name === 'ingest-spec');
    expect(ingest?.arguments?.filter((argument) => argument.required).map((argument) => argument.name))
      .toEqual(['spec', 'title']);
  });

  it('renders one prompt with what the person pasted, and the guide unchanged', async () => {
    const client = await connect(api(agentRoutes()));
    const answer = await client.getPrompt({
      name: 'ingest-spec',
      arguments: { spec: 'Interest accrues daily.', title: 'Margin interest' },
    });

    const text = answer.messages[0]?.content.type === 'text' ? answer.messages[0].content.text : '';
    /*
      The guide is served verbatim and the arguments are appended, rather than interpolated into
      prose: it is the same text the resource and `tcms_process` answer with, and a fourth
      rendering of it is a fourth thing to keep in step.
    */
    expect(text).toContain('Interest accrues daily.');
    expect(text).toContain('## title');
    expect(text).toContain(processGuideFor(PROCESSES[0]!));
  });

  it('names what is still needed rather than starting without it', async () => {
    const client = await connect(api(agentRoutes()));
    const answer = await client.getPrompt({ name: 'ingest-spec', arguments: { title: 'Margin interest' } });

    const text = answer.messages[0]?.content.type === 'text' ? answer.messages[0].content.text : '';
    expect(text).toContain('Still needed');
    expect(text).toContain('- spec');
  });
});

describe('consent before a delete — §210', () => {
  /** A host that can be asked, answering however the test says. */
  async function hostThatAnswers(stub: Api, answer: 'accept' | 'decline'): Promise<Client> {
    const session = await sessionWith(stub);
    const server = buildServer(session);
    const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();

    const client = new Client(
      { name: 'test-host', version: '0.0.0' },
      { capabilities: { elicitation: {} } },
    );
    client.setRequestHandler(ElicitRequestSchema, () =>
      answer === 'accept'
        ? { action: 'accept' as const, content: { confirm: true } }
        : { action: 'decline' as const });

    await Promise.all([
      server.connect(serverSide as Parameters<typeof server.connect>[0]),
      client.connect(clientSide as Parameters<typeof client.connect>[0]),
    ]);
    return client;
  }

  const UNLINK = {
    name: 'tcms_write_doc_page',
    arguments: { action: 'unlink', page: 'DOC-1', link: 'l-1' },
  };

  const ROUTES = agentRoutes({
    'GET /doc-pages': { status: 200, body: [docPageSummary({ key: 'DOC-1', title: 'Spec' })] },
    'DELETE /links/l-1': { status: 204 },
  });

  it('names the row in the prompt, which is the difference between a question and a formality — §211', async () => {
    const stub = api(ROUTES);
    const session = await sessionWith(stub);
    const server = buildServer(session);
    const [clientSide, serverSide] = InMemoryTransport.createLinkedPair();

    let asked = '';
    const client = new Client({ name: 'test-host', version: '0.0.0' }, { capabilities: { elicitation: {} } });
    client.setRequestHandler(ElicitRequestSchema, (request) => {
      asked = request.params.message;
      return { action: 'decline' as const };
    });
    await Promise.all([
      server.connect(serverSide as Parameters<typeof server.connect>[0]),
      client.connect(clientSide as Parameters<typeof client.connect>[0]),
    ]);

    await withApi(stub, () => client.callTool(UNLINK));

    /*
      Asserted on the arguments and not merely on "the prompt is non-empty". Until §211 the message
      read `Confirm deletion — write documentation, and link cases to it (unlink)` and stopped
      there: `identifying` matched against eight field names this surface has never used, so the
      one question the gate exists to ask was one a person had no way to answer.
    */
    expect(asked).toContain('page: DOC-1');
    expect(asked).toContain('link: l-1');
  });

  it('deletes once a person has said yes', async () => {
    const stub = api(ROUTES);
    const client = await hostThatAnswers(stub, 'accept');

    const result = await withApi(stub, () => client.callTool(UNLINK));

    expect(result.isError).toBeFalsy();
    expect(stub.sent.some((request) => request.method === 'DELETE')).toBe(true);
  });

  it('sends nothing when the person declines, and does not report it as an error', async () => {
    const stub = api(ROUTES);
    const client = await hostThatAnswers(stub, 'decline');

    const result = await withApi(stub, () => client.callTool(UNLINK));

    /*
      Two assertions and the second is the one with teeth. A decline is a NORMAL outcome — the model
      asked, a person said no — so flagging `isError` would read to the model as a fault to work
      around, and the obvious way around a failed delete is to try it again.
    */
    expect(stub.sent.some((request) => request.method === 'DELETE')).toBe(false);
    expect(result.isError).toBeFalsy();
    expect((result.content as { text: string }[])[0]?.text).toContain('Not confirmed');
  });

  it('refuses outright when the client cannot ask — it does not fall through to the delete', async () => {
    const stub = api(ROUTES);
    // `connect` builds a client declaring no elicitation capability, which is the default.
    const client = await connect(stub);

    const result = await withApi(stub, () => client.callTool(UNLINK));

    /*
      THE decision in this gate, and the one to read before relaxing it. A consent gate that
      degrades to "no prompt available, carry on" is not a gate — and it would fail open on exactly
      the minimal client an unattended agent is most likely to be running. Refusing costs an
      integrator one capability declaration; falling through costs the client their data.

      This is also the honest limit of §210's design. The gate binds the MCP transport and nothing
      else: the same `tcms_` bearer deletes over `curl` with nobody to ask. See roles spec §A6a,
      where the objection is recorded as superseded rather than as wrong.
    */
    expect(stub.sent.some((request) => request.method === 'DELETE')).toBe(false);
    expect(result.isError).toBe(true);
    expect((result.content as { text: string }[])[0]?.text).toContain('cannot ask for confirmation');
  });

  it('covers the arms §211 added without the gate having been touched', async () => {
    /*
      The point of keying on `ToolArm.kind` rather than on a list of tool names, driven rather than
      argued: three delete arms arrived on three tools that were not destructive before, and not a
      line of `withheldConsent` changed. Driven through `tcms_write_case` because it is the tool
      whose other three arms are NOT gated — so a gate that had leaked up to the tool would refuse
      an edit here, and one that had stayed on the doc-page tool would let this delete through.
    */
    const stub = api(agentRoutes({
      '/cases': { status: 200, body: casePage([CASE_ROW], { size: 1 }) },
      'DELETE /cases/c-1': { status: 204 },
    }));
    const client = await connect(stub);

    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_write_case', arguments: { action: 'delete', case: 'TC-42' } }));

    expect(stub.sent.some((request) => request.method === 'DELETE')).toBe(false);
    expect(result.isError).toBe(true);
    expect((result.content as { text: string }[])[0]?.text).toContain('case: TC-42');
  });

  it('asks for nothing on a write that is not a delete', async () => {
    const stub = api(agentRoutes({
      'POST /doc-pages': { status: 201, body: docPage({ key: 'DOC-2', title: 'New' }) },
    }));
    // No elicitation handler is installed, so a prompt raised here would fail the call rather than
    // hang — which is the point: the gate must key on the ARM, not on the tool.
    const client = await connect(stub);

    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_write_doc_page', arguments: { action: 'create', title: 'New' } }));

    expect(result.isError).toBeFalsy();
  });
});

describe('tools/call', () => {
  it('answers a read as JSON text the model can quote into the next call', async () => {
    const stub = api(agentRoutes({
      '/cases': { status: 200, body: casePage([CASE_ROW], { size: 25 }) },
    }));
    const client = await connect(stub);

    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_search_cases', arguments: { q: 'login' } }));

    expect(result.isError).toBeFalsy();
    const text = (result.content as { type: string; text: string }[])[0]?.text ?? '';
    expect(JSON.parse(text).items[0].key).toBe('TC-42');
  });

  it('returns a refusal as a result, not as a protocol error', async () => {
    const stub = api(agentRoutes({
      '/cases': { status: 403, body: { title: 'Forbidden', status: 403, detail: 'You do not have permission to do this.' } },
    }));
    const client = await connect(stub);

    /*
      The distinction is the whole reason `result.ts` exists: a JSON-RPC error means *the call
      could not be made*, and the model never reads its text as something to reason about. A 403
      is the opposite — the server answered, and the answer is what the user should be told.
    */
    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_search_cases', arguments: {} }));

    expect(result.isError).toBe(true);
    expect((result.content as { text: string }[])[0]?.text).toContain('project:read');
  });

  it('refuses a hidden tool without confirming that it exists', async () => {
    const stub = api(agentRoutes({
      '/me/permissions': { status: 200, body: permissions(['project:read']) },
    }));
    const client = await connect(stub);

    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_write_case', arguments: { action: 'edit', case: 'TC-1' } }));

    expect(result.isError).toBe(true);
    const text = (result.content as { text: string }[])[0]?.text ?? '';
    // A hidden tool that answered "you lack project:contribute" would restore exactly the enumeration
    // hiding it removes — the model would learn the tool exists.
    expect(text).not.toContain('project:contribute');
    expect(text).toContain('is available');
  });

  it('names the permission of the ARM that ran, not the tool\'s first gate key', async () => {
    const stub = api(agentRoutes({
      '/cases': { status: 200, body: casePage([CASE_ROW], { size: 1 }) },
      'GET /cases/c-1': { status: 200, body: CASE_DETAIL },
      'PATCH /cases/c-1': { status: 403, body: { title: 'Forbidden', status: 403, detail: 'You do not have permission to do this.' } },
    }));
    const client = await connect(stub);

    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_write_case', arguments: { action: 'edit', case: 'TC-42', title: 'x' } }));

    const text = (result.content as { text: string }[])[0]?.text ?? '';
    // The tool's gate is [case:create, project:contribute]; the edit arm was refused, so the latter is
    // what the user takes to an administrator. Naming `case:create` would send them for the
    // wrong thing.
    expect(text).toContain('project:contribute');
    expect(text).not.toContain('case:create');
  });
});

describe('the idempotency scope', () => {
  const CREATE = { name: 'tcms_write_doc_page', arguments: { action: 'create', title: 'New' } };
  const ROUTES = agentRoutes({
    'POST /doc-pages': { status: 201, body: docPage({ key: 'DOC-2', title: 'New' }) },
  });

  it('never hands two sessions the same key, even for the same request id', async () => {
    const first = api(ROUTES);
    const second = api(ROUTES);
    const clientA = await connect(first);
    const clientB = await connect(second);

    await withApi(first, () => clientA.callTool(CREATE));
    await withApi(second, () => clientB.callTool(CREATE));

    const keyA = first.write('/doc-pages').headers.get('Idempotency-Key');
    const keyB = second.write('/doc-pages').headers.get('Idempotency-Key');

    /*
      Same client implementation, same call sequence — both sessions arrive at this create with
      the SAME JSON-RPC request id. That is the collision the session salt exists for: the server
      dedupes creates on (company, project, key) with no caller in it, so a key derived from the
      request id alone answers the second session's create with the FIRST session's row, silently
      — another caller's document, presented as the result of this one's create. The same shape
      repeats across stdio restarts, where every fresh session counts from 1.
    */
    expect(keyA).toMatch(/^mcp-/);
    expect(keyB).toMatch(/^mcp-/);
    expect(keyA).not.toBe(keyB);
  });
});

describe('notifications/tools/list_changed', () => {
  it('fires when a re-probe narrows a qualifier, not only when the listed set changes', async () => {
    const stub = api(agentRoutes());
    const client = await connect(stub);
    const notified = new Promise<void>((resolve) => {
      client.setNotificationHandler(ToolListChangedNotificationSchema, () => { resolve(); });
    });

    /*
      Every key kept — the listed NAMES do not move — but `project:contribute` narrows to OWN, which
      changes the caveat sentence `describeFor` renders into the tool descriptions for this
      session. A names-only comparison said nothing here, so a host kept showing descriptions
      that no longer described the credential.
    */
    stub.set('/me/permissions', {
      status: 200,
      body: permissions([...AGENT_KEYS], { 'project:contribute': 'OWN' }),
    });
    await withApi(stub, () => client.callTool({ name: 'tcms_whoami', arguments: {} }));

    await notified;
  });
});

describe('refusal copy — surface spec §8.4', () => {
  /*
    The one test whose failure is a security finding rather than a defect. §6t's rule is that an
    unreachable project and a non-existent one answer identically, so the 404 branch must name
    neither a permission nor a role — a message saying "you lack project:read on this" would confirm
    the row exists to a caller in another company.
  */
  it('names nothing on the 404 branch', async () => {
    const stub = api(agentRoutes({
      '/cases': { status: 404, body: { title: 'Not found', status: 404, detail: 'No such case.' } },
    }));
    const client = await connect(stub);

    const result = await withApi(stub, () =>
      client.callTool({ name: 'tcms_search_cases', arguments: {} }));

    const text = (result.content as { text: string }[])[0]?.text ?? '';
    for (const key of [...AGENT_KEYS, 'Manager', 'Member', 'Company Admin', 'Agent']) {
      expect(text, `404 copy mentioned ${key}`).not.toContain(key);
    }
    expect(text).toContain('not visible to this token');
  });

  it('tells a model a timed-out WRITE may have happened, and says nothing of the sort for a read', () => {
    const timeout = new TcmsTimeoutError('PATCH', '/cases/c-1', 15_000);

    const write = failed(timeout, { what: 'edit this case', permission: 'project:contribute', write: true });
    expect(write.content[0]?.text).toContain('may or may not have happened');

    // A read that timed out changed nothing, and telling a model otherwise invites it to go and
    // check a resource it never wrote to.
    const read = failed(timeout, { what: 'read this case', permission: 'project:read', write: false });
    expect(read.content[0]?.text).not.toContain('may or may not');
  });

  it('names the fields a validation rejection refused, because the model cannot see a screen', () => {
    /*
      The live pass's finding. `detail` on a 400 is "Check the highlighted fields." — copy written
      for a form — and the fields themselves are in `errors`, which only the CLI was reading. A
      model given the sentence alone has been told to look at something it does not have, and its
      next move is to resend the same body.
    */
    const rejected = new TcmsApiError({
      status: 400,
      detail: 'Check the highlighted fields.',
      method: 'PATCH',
      path: '/cases/c-1',
      fieldErrors: {
        stepFormat: ['Choose a step format.'],
        automationStatus: ['Choose an automation status.'],
      },
    });

    const text = failed(rejected, { what: 'edit this case', permission: 'project:contribute', write: true })
      .content[0]?.text ?? '';

    expect(text).toContain('stepFormat: Choose a step format.');
    expect(text).toContain('automationStatus: Choose an automation status.');
  });

  it('appends nothing when the refusal carries no field errors', () => {
    // A 403 has no `errors` map, and a trailing blank line would read as a truncated answer.
    const refused = new TcmsApiError({
      status: 403, detail: 'no', method: 'POST', path: '/cases',
    });

    expect(failed(refused, { what: 'x', permission: 'project:contribute', write: true }).content[0]?.text)
      .not.toContain('\n');
  });

  it('does not report a cancellation as a failure', () => {
    const cancelled = Object.assign(new Error('aborted'), { name: 'AbortError' });
    const result = failed(cancelled, { what: 'read this case', permission: 'project:read', write: false });
    expect(result.content[0]?.text).toBe('Cancelled.');
  });
});
