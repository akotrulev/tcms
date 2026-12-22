/**
 * One MCP server, bound to one session.
 *
 * ## Built per session, and it is not a style choice
 *
 * `instructions` is a constructor argument (SDK `ServerOptions`), sent once during
 * `initialize` and never re-sent. This surface puts the **capability summary** there (§6.2), and
 * the summary names the person, their project and the size of their reach. A process-wide server
 * object serving a remote HTTPS deployment — which is the deployment (WIP plan §4) — would
 * therefore hand every later caller the first caller's summary, through a field that looks like
 * documentation. `tools/list` has the same shape of problem one level down: it is filtered by
 * what *this* credential holds.
 *
 * So `session.ts` probes per connection and this builds a server around the answer. The cost is
 * one small object per session; the alternative is a cross-tenant disclosure in a field nobody
 * would think to audit.
 *
 * ## The dispatcher's two jobs
 *
 * Resolve the **arm** — so a refusal names the permission of the operation that actually ran
 * rather than the tool's first gate key — and hand every failure to `result.ts`, so §4.5's
 * 404-vs-403 boundary is applied in one place and never composed at a call site.
 */
import { Server } from '@modelcontextprotocol/sdk/server/index.js';
import {
  CallToolRequestSchema,
  GetPromptRequestSchema,
  ListPromptsRequestSchema,
  ListResourcesRequestSchema,
  ListToolsRequestSchema,
  ReadResourceRequestSchema,
  type CallToolResult,
  type Tool,
} from '@modelcontextprotocol/sdk/types.js';

import {
  PROCESSES,
  SHAPES,
  guideFor,
  processGuideFor,
  processNamed,
  type FailureCode,
} from '@tcms/client';

import { renderInstructions } from './instructions.js';
import { RESULT_SCHEMA, failed, ok } from './result.js';
import { MCP_VERSION, type Session } from './session.js';
import {
  annotationsFor,
  describeFor,
  isListed,
  offModule,
  shapedFor,
  switchedOffMessage,
  type ToolArm,
  type ToolDefinition,
} from './tool.js';
import { TOOLS, findTool } from './tools.js';

export const SERVER_NAME = 'tcms';

export function buildServer(session: Session, tools: readonly ToolDefinition[] = TOOLS): Server {
  const server = new Server(
    { name: SERVER_NAME, version: MCP_VERSION },
    {
      capabilities: {
        // `listChanged` is advertised because this server really does send the notification —
        // `tcms_whoami` re-probes and the listed set can change under a role change mid-session.
        // Advertising a capability nothing emits is the kind of claim a host plans around.
        tools: { listChanged: true },
        /*
          Carrier 3 of the authoring format. `listChanged` is deliberately NOT advertised here, on
          the rule the line above states: the resource set is compiled into the build and cannot
          change within a session, so claiming the notification would be a claim about behaviour
          that will never occur.

          Resources rather than more tool description because this is where the guide's prose fits
          — a tool description truncates at 2KB and the pitfalls are longer than that. Hosts vary
          in whether they surface resources at all, which is exactly why it is the third carrier
          and not the first: `tcms_shape` serves the same guide to a host that has no resource UI.
        */
        resources: {},
        /*
          The one carrier a **person** reaches. A host that surfaces prompts lists them as slash
          commands, so *"turn this specification into a page"* is `/tcms:ingest-spec` and a paste
          rather than a sentence somebody has to know to type. The tool and the resource are for
          the model; this is for the user sitting in front of it, which is why the five processes
          have four carriers and the shapes have three.

          `listChanged` is not advertised, on the rule the two capabilities above already state:
          the catalogue is compiled into the build and cannot change within a session.
        */
        prompts: {},
      },
      instructions: renderInstructions(session.reach, tools),
    },
  );

  /*
    The digest covers the per-session DESCRIPTIONS, not only the names. `describeFor` renders the
    caller's qualifiers into the text, so a re-probe that keeps every key but narrows one (an
    `ALL` becoming `OWN`) changes what a host should be showing while changing nothing about
    which tools are listed — a names-only comparison stayed silent on exactly that.
  */
  const listingOf = () => tools
    .filter((tool) => isListed(tool, session.reach.permissions, session.reach.modules))
    .map((tool) => `${tool.name}\n${describeFor(tool, session.reach.permissions, session.reach.qualifiers)}`)
    .join('\n\n');
  let listing = listingOf();
  session.onListChanged = () => {
    const now = listingOf();
    if (now === listing) return;
    listing = now;
    void server.sendToolListChanged();
  };

  server.setRequestHandler(ListToolsRequestSchema, () => ({
    tools: tools
      .filter((tool) => isListed(tool, session.reach.permissions, session.reach.modules))
      .map((tool) => describe(tool, session)),
  }));

  /*
    Unfiltered by permission, unlike `tools/list`, and that is not an oversight in the §6w.3 rule.
    That rule hides a tool an agent cannot use because it would call it, be refused, and retry.
    These carry no capability: the shape of a test case is the same document whatever a credential
    holds, it names no project, no company and no row, and withholding it would tell a caller
    nothing except that it must guess the format instead.
  */
  server.setRequestHandler(ListResourcesRequestSchema, () => ({
    resources: [
      ...Object.values(SHAPES).map((entity) => ({
        uri: `tcms://shape/${entity.entity}`,
        name: `${entity.title} — authoring format`,
        description: `Every field of a ${entity.title.toLowerCase()}, what it takes, and the `
          + 'mistakes that cost a round trip.',
        mimeType: 'text/markdown',
      })),
      // Beside the shapes and on the same terms: a shape says what one object looks like and a
      // process says the order they are written in, and neither names a project or a row.
      ...PROCESSES.map((candidate) => ({
        uri: `tcms://process/${candidate.name}`,
        name: `${candidate.title} — the steps`,
        description: candidate.summary,
        mimeType: 'text/markdown',
      })),
    ],
  }));

  server.setRequestHandler(ReadResourceRequestSchema, (request) => {
    const { uri } = request.params;

    const entity = Object.values(SHAPES).find((candidate) => uri === `tcms://shape/${candidate.entity}`);
    if (entity) {
      return { contents: [{ uri, mimeType: 'text/markdown', text: guideFor(entity) }] };
    }

    const process = PROCESSES.find((candidate) => uri === `tcms://process/${candidate.name}`);
    if (process) {
      return { contents: [{ uri, mimeType: 'text/markdown', text: processGuideFor(process) }] };
    }

    throw new Error(`No resource at '${uri}'.`);
  });

  server.setRequestHandler(ListPromptsRequestSchema, () => ({
    prompts: PROCESSES.map((candidate) => ({
      name: candidate.name,
      title: candidate.title,
      description: candidate.summary,
      arguments: candidate.arguments.map((argument) => ({
        name: argument.name,
        description: argument.describe,
        required: argument.required,
      })),
    })),
  }));

  server.setRequestHandler(GetPromptRequestSchema, (request) => {
    const process = processNamed(request.params.name);
    if (!process) throw new Error(`No prompt named '${request.params.name}'.`);

    /*
      One `user` message carrying the guide and then the arguments the person filled in, rather
      than a rendered instruction with the values interpolated into prose. The guide is the same
      text the resource and `tcms_process` serve — one source, three carriers — and interpolating
      would make this a fourth rendering of it that drifts. A missing optional argument is simply
      not stated; the steps already say what to do without it.
    */
    const given = request.params.arguments ?? {};
    const filled = process.arguments
      .filter((argument) => typeof given[argument.name] === 'string' && given[argument.name] !== '')
      .map((argument) => `## ${argument.name}\n\n${given[argument.name] ?? ''}`);

    const missing = process.arguments
      .filter((argument) => argument.required && !filled.some((text) => text.startsWith(`## ${argument.name}\n`)))
      .map((argument) => argument.name);

    return {
      description: process.summary,
      messages: [{
        role: 'user' as const,
        content: {
          type: 'text' as const,
          text: [
            processGuideFor(process),
            ...filled,
            ...(missing.length > 0
              ? [`## Still needed\n\n${missing.map((name) => `- ${name}`).join('\n')}\n\nAsk for `
                + 'these before starting; do not invent them.']
              : []),
          ].join('\n'),
        },
      }],
    };
  });

  server.setRequestHandler(CallToolRequestSchema, async (request, extra) => {
    const tool = findTool(request.params.name);
    /*
      A switched-off module is said, unlike a missing permission: the switch is the company's, every
      member can read it, and it names no key. Answered here, so nothing is sent (plan 050).
    */
    const off = tool ? offModule(tool, session.reach.modules) : undefined;
    if (off) return withoutCalling('forbidden', switchedOffMessage(off));
    /*
      An unknown or unlisted name is a **result**, not a protocol error, and it says nothing about
      why. A hidden tool that answered "you lack project:contribute" would restore precisely the
      enumeration the filtering removes — the model would learn the tool exists, which is the fact
      hiding it was meant to withhold.
    */
    if (!tool || !isListed(tool, session.reach.permissions, session.reach.modules)) {
      return withoutCalling('not_found', `No tool named '${request.params.name}' is available.`);
    }

    const input = (request.params.arguments ?? {}) as Record<string, unknown>;
    const arm = armFor(tool, input);

    try {
      // Inside the try so a host that cancels mid-prompt gets "Cancelled." as a result rather
      // than a protocol error the model never reads.
      if (arm?.kind === 'delete') {
        const refusal = await withheldConsent(server, tool, arm, input, extra.signal);
        if (refusal) return refusal;
      }

      const value = await tool.run(
        {
          ...session,
          request: { ...session.request, signal: extra.signal },
          // §4.2: the MCP adapter derives the idempotency key from the tool-call id, prefixed
          // with the session's salt. See `Session.callId` for which retry the id covers, and
          // `Session.idempotencyScope` for why the id alone was a cross-session collision.
          callId: `mcp-${session.idempotencyScope}-${String(extra.requestId)}`,
        },
        input,
      );
      // The refresh a handler may have performed lands on the shared object, so the notification
      // is checked after every call rather than only after `tcms_whoami` — the shape survives a
      // second tool learning to re-probe later.
      session.onListChanged?.();
      return ok(value) as CallToolResult;
    } catch (error) {
      return failed(error, {
        what: `${tool.title.charAt(0).toLowerCase()}${tool.title.slice(1)}`,
        permission: arm?.permission
          ?? tool.gate.permissions[0]
          ?? 'a permission this credential does not hold',
        write: arm !== undefined || tool.arms !== undefined,
        rule: arm?.rule,
      }) as CallToolResult;
    }
  });

  return server;
}

/** A refusal this server makes itself, in the envelope `result.ts` gives the server's. */
function withoutCalling(code: FailureCode, message: string): CallToolResult {
  return {
    content: [{ type: 'text', text: message }],
    isError: true,
    structuredContent: { ok: false, error: { code, message, retryable: false } },
  };
}

function describe(registered: ToolDefinition, session: Session): Tool {
  const tool = shapedFor(registered, session.localFiles);
  return {
    name: tool.name,
    title: tool.title,
    description: describeFor(tool, session.reach.permissions, session.reach.qualifiers),
    inputSchema: tool.inputSchema as Tool['inputSchema'],
    /*
      One envelope for every tool, so a host knows a result has a machine-readable half before it
      calls. Declared identically across the surface on purpose — see `RESULT_SCHEMA`, which
      explains why `data` is left unconstrained rather than mirrored from `openapi.yaml`.
    */
    outputSchema: RESULT_SCHEMA as Tool['outputSchema'],
    annotations: annotationsFor(tool) as Tool['annotations'],
    ...(tool.meta ? { _meta: tool.meta } : {}),
  };
}

/**
 * Ask the user before removing something. Returns the refusal, or `undefined` to proceed.
 *
 * ## Why this exists, and what it is standing in for
 *
 * Until 2026-08-15 an agent credential could not delete at all: the `Agent` role held no delete
 * key, and the roles spec's argument for putting the ceiling in the *catalogue* was that a ceiling
 * enforced at the tool layer controls what an agent reaches **for**, not what the credential can
 * **do**. §210 gave the role the deletes and moved the gate here, over that objection — see roles
 * spec §A6a, where it is struck through as superseded rather than as wrong. `Agent` equals Member
 * now, and every delete on this surface is `project:contribute`.
 *
 * So this is the whole of the remaining gate, and it is honest about its reach:
 *
 *   - it binds the **MCP transport only**. The `tcms_` bearer authenticates against `/api/*`, so
 *     the same credential driven by `curl`, the CLI, or any other MCP client deletes with nothing
 *     to ask. What still bounds it is the token intersection — an agent never exceeds the person
 *     who issued it — plus soft delete, the audit trail, the required `expiresAt` and Revoke.
 *   - it **refuses rather than proceeds** when the client declares no `elicitation` capability.
 *     That is the decision worth defending: a consent gate that silently degrades to "no prompt
 *     available, carry on" is not a gate, and it would fail open on exactly the minimal client an
 *     unattended agent is most likely to be. A host that wants agent deletes implements
 *     elicitation, which is a one-time cost paid by the integrator rather than a risk carried by
 *     the client's data.
 *   - a decline is a **result, not an error**. The model asked, a person said no, and that is a
 *     normal outcome of a well-behaved run — `isError` here would push the model to retry.
 *
 * The gate keys on {@link ToolArm.kind} rather than on a list of tool names, so a delete arm added
 * to any tool later is covered by construction — which §211 then relied on: three arms arrived and
 * not one line here changed. ~~Today the surface has exactly one: `tcms_write_doc_page`'s
 * `unlink` … the other deletes have no MCP tools at all yet.~~ → removing evidence is the one
 * delete unreachable from this surface, for stated reasons rather than by omission; see
 * `writes.ts`'s module header.
 */
async function withheldConsent(
  server: Server,
  tool: ToolDefinition,
  arm: ToolArm,
  input: Record<string, unknown>,
  signal: AbortSignal,
): Promise<CallToolResult | undefined> {
  const what = `${tool.title.charAt(0).toLowerCase()}${tool.title.slice(1)} (${arm.action})`;
  const target = identifying(arm, input);
  // What did not happen, in the word of the arm that was asked for.
  const done = ({ unlink: 'unlinked', unneed: 'removed' } as Record<string, string>)[arm.action] ?? 'deleted';

  if (!server.getClientCapabilities()?.elicitation) {
    return {
      content: [{
        type: 'text',
        text: `Refused: this client cannot ask for confirmation, and deletions on this server `
          + `require it. Nothing was ${done}.\n\n`
          + `Asked for: ${what}${target ? ` — ${target}` : ''}.\n\n`
          + `A host that supports MCP elicitation will prompt the user and proceed on approval. `
          + `Everything else this credential can do is unaffected.`,
      }],
      isError: true,
    };
  }

  const answer = await server.elicitInput(
    {
      message: `Confirm deletion — ${what}${target ? `\n\n${target}` : ''}`,
      requestedSchema: {
        type: 'object',
        properties: {
          confirm: {
            type: 'boolean',
            title: 'Delete this?',
            description: arm.consequence
              ?? 'This removes the item. It is a soft delete and is recorded in the audit trail.',
          },
        },
        required: ['confirm'],
      },
    },
    // The tool call's own cancellation, threaded through: without it a host that cancels the
    // call leaves this prompt pending on the user's screen for an operation nobody is waiting on.
    { signal },
  );

  if (answer.action === 'accept' && answer.content?.['confirm'] === true) return undefined;

  return {
    content: [{
      type: 'text',
      text: `Not confirmed — nothing was ${done}. `
        + `Do not retry this without being asked to.`,
    }],
  };
}

/**
 * The fields that tell a person *which* row is about to go.
 *
 * A confirmation naming only the operation is one a user cannot answer, so the prompt echoes the
 * identifying arguments back — read off {@link ToolArm.targets}, which the arm declares.
 *
 * ~~Restricted to a known list rather than dumping the whole input.~~ → **the list was right about
 * the danger and wrong about every field name (§211).** It named `caseKey`, `planKey`, `suiteKey`,
 * `runKey`, `slug`, `id`, `targetId` and `projectKey`; this surface's arguments are `case`,
 * `plan`, `suite`, `run`, `page`, `link`. Not one of the eight is declared by any tool here, so
 * `unlink` — the only delete arm there was — prompted with an empty target for as long as the gate
 * existed. The restriction stands and its reason is unchanged; what changed is that the arm now
 * says which fields those are, and a test fails when it does not.
 */
function identifying(arm: ToolArm, input: Record<string, unknown>): string {
  return (arm.targets ?? [])
    .filter((field) => typeof input[field] === 'string' || typeof input[field] === 'number')
    .map((field) => `${field}: ${String(input[field])}`)
    .join(', ');
}

/**
 * Which arm an input selected.
 *
 * Read off `action`, which every multi-arm tool takes as a required enum, so this needs no
 * per-tool knowledge. A single-arm write tool declares one arm with the action it does not take,
 * and falls through to it.
 */
export function armFor(tool: ToolDefinition, input: Record<string, unknown>): ToolArm | undefined {
  if (!tool.arms || tool.arms.length === 0) return undefined;
  if (tool.arms.length === 1) return tool.arms[0];
  const action = input['action'];
  return tool.arms.find((candidate) => candidate.action === action);
}
