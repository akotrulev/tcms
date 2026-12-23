/**
 * The write commands — plan phase 7, *edits direct, creates as proposals*.
 *
 * Three rules hold across all of them and none of them is implemented here:
 *
 *   - a **create** carries `Idempotency-Key`, because an agent retries immediately and a retried
 *     create that in fact succeeded must not make a second thing;
 *   - an **edit** carries `If-Match`, because omitting it is last-write-wins and this surface has
 *     no person looking at the screen it is overwriting;
 *   - a **state** transition carries neither, because its precondition is the state rather than a
 *     version the client read — the contract says so on each of the three.
 *
 * They live in `@tcms/client`'s `core/mutation.ts` so the CLI and the MCP server cannot disagree
 * about them, and `writeConformance.test.ts` asserts each command actually sent what its
 * declaration implies.
 *
 * ## `case create` is absent, and the absence is the feature
 *
 * §1.3 of the MCP plan is settled: **nothing generated writes to `test_case` without a human
 * accepting it.** So the create arm is `case propose`, which files an `ai_proposal` and creates
 * nothing. `case accept` is absent too, and for a stronger reason than policy: §138's gate is
 * `case:create` **and no `TokenContext`**, and every request this CLI makes carries a token — an
 * accept command would 403 on every invocation it could ever make. It is the one arm this surface
 * is structurally incapable of, rather than one it declines to offer.
 */
import { createHash } from 'node:crypto';

import {
  CASE_SHAPE,
  COMMENT_DELETE_RULE,
  COMMENT_EDIT_RULE,
  FILE_REMOVE_RULE,
  ISSUE_SHAPE,
  TcmsClientError,
  anchorsFor,
  attachFiles,
  blockReasonOf,
  blockedSentence,
  blocksFromMarkdown,
  bodyWithFiles,
  deleteComment,
  editComment,
  movedDoneWithoutRelease,
  noReleaseSentence,
  removeFile,
  caseInputFrom,
  classify,
  clearsStack,
  docPageInputFrom,
  createIntent,
  editIntent,
  planInputFrom,
  requireExplicitVersion,
  optionSpecFor,
  releaseAreaAt,
  releaseAreaBody,
  releaseOwnerToSet,
  releasePlanFor,
  releaseWordOf,
  requireProposableCase,
  requireRunbookId,
  resolveId,
  runFinishInput,
  runOutcome,
  runbookTestInput,
  uploadRunFiles,
  MAX_RUN_FILES,
  FINDING_REPORT_RULE,
  MAX_FINDING_FILES,
  findingNumbered,
  findingReportInput,
  uploadFindingFiles,
  RUN_REPORT_RULE,
  sortingValueToSet,
  stackForMove,
  stackToSet,
  usageFor,
  suiteInputFrom,
  type CreateIntent,
  type EditVersion,
  type MarkdownOptions,
  type MarkdownPage,
  type components,
} from '@tcms/client';

import {
  first,
  flag,
  objectFrom,
  projectOf,
  requireArg,
  readTextFile,
  requireOption,
  requireSomethingToDo,
  strictNumber,
  UsageError,
  Declined,
  UnmetNeeds,
  all,
  type Command,
  type CommandContext,
} from './context.js';
import {
  boardOf,
  labelIds,
  memberIdOf,
  releaseOf,
  stackOf,
  stacksOf,
  sortingRows,
} from './reads.js';
import { asData, fields, show, showAuthor, showDate, table, type Output } from './output.js';
import { packQuestions } from './releasePack.js';
import { findingNumberArg, printSaved, runIdOf } from './finding.js';
import { areaIdOf, partFrom, printFinished, printResult, printStarted, wordFlag } from './runbook.js';
import { cutNeeds, printCutNeeds, requireIssueKey, whereItStands } from './needs.js';
import { AREA_STATE_WORDS, printCutPreview } from './releaseContents.js';

type TestCaseInput = components['schemas']['TestCaseInput'];

/* ------------------------------------------------------------------ helpers ---- */

/**
 * A nullable text field, with the three states the contract distinguishes spelled as two flags'
 * worth of shell syntax.
 *
 * `--description` absent leaves the field alone, `--description ''` clears it, and any other
 * value sets it. The empty string is the clearing form because a shell has no way to type `null`
 * and because the alternative — a `--clear-description` beside every nullable field — is a flag
 * per field on a schema with nine of them. The contract's absent/null split is the whole reason
 * this needs saying: absent and null are different requests, and a client that collapsed them
 * would empty fields nobody mentioned.
 */
function nullableText(
  value: string | boolean | (string | boolean)[] | undefined,
): string | null | undefined {
  const text = first(value);
  if (text === undefined) return undefined;
  return text === '' ? null : text;
}

function text(value: string | boolean | (string | boolean)[] | undefined): string | undefined {
  return first(value);
}

/**
 * {@link nullableText}'s shape for a nullable number, with the same empty-string clearing form.
 *
 * The unit stays whatever the contract's unit is — `--duration-ms` says milliseconds in its own
 * name rather than converting from seconds here. The SPA converts because a tester types seconds;
 * a second conversion in a second client is how two callers come to disagree about one column,
 * which is the argument `frontend/src/lib/format.ts` carries at length.
 */
function nullableNumber(
  value: string | boolean | (string | boolean)[] | undefined,
  flag: string,
): number | null | undefined {
  const raw = first(value);
  if (raw === undefined) return undefined;
  if (raw === '') return null;
  const parsed = Number(raw);
  if (!Number.isInteger(parsed) || parsed < 0) {
    throw new UsageError(`${flag} takes a whole number of milliseconds, not '${raw}'.`);
  }
  return parsed;
}

/**
 * {@link nullableNumber}'s shape for a value the contract declares `format: double`.
 *
 * Separate rather than a flag on that one, because the check is the difference: an estimate of
 * `2.5` hours is legitimate and a duration of 2.5 milliseconds is a typo. Rejecting a fraction
 * here would make the flag refuse the commonest real value; accepting one there would send the
 * server a number it stores as an integer column.
 */
function nullableFraction(
  value: string | boolean | (string | boolean)[] | undefined,
  flagName: string,
): number | null | undefined {
  const raw = first(value);
  if (raw === undefined) return undefined;
  if (raw === '') return null;
  const parsed = Number(raw);
  if (!Number.isFinite(parsed) || parsed < 0) {
    throw new UsageError(`${flagName} takes a number of hours, not '${raw}'.`);
  }
  return parsed;
}

/** Drops the keys nobody named, so a `PATCH` asks for exactly what the flags said. */
function present<T extends object>(body: T): Record<string, unknown> {
  return Object.fromEntries(
    Object.entries(body).filter(([, value]) => value !== undefined),
  );
}

/**
 * Where an edit's `lockVersion` comes from — the slice's one real decision, applied per command.
 *
 * A flag edit may read its own version: the flags *are* the whole intent, `PATCH` leaves every
 * unnamed field alone, and a version read immediately before the write is a truthful precondition.
 * A `--file` edit may not, because its body was composed from an **earlier** read and a fresh
 * version would assert a state that body was never based on. `core/mutation.ts` carries the
 * argument in full.
 */
async function versionFor(
  context: CommandContext,
  options: { fromFile: boolean; read: () => Promise<unknown>; operation: string },
): Promise<EditVersion> {
  const explicit = strictNumber(context.options['lock-version'], '--lock-version');
  if (explicit !== undefined) return { explicit };
  if (options.fromFile) return requireExplicitVersion(undefined, options.operation);
  return { fresh: await options.read() };
}

/**
 * The `read` a `--file` edit passes, which is never called.
 *
 * Written as a function that throws rather than as an optional parameter: an optional `read`
 * would let a *flag* edit omit it and fall through to some default, and the default that keeps
 * the code running is the unsafe one. This way the type still demands a reader and the one path
 * that legitimately has none says so out loud.
 */
const notRead = (): Promise<never> => {
  throw new TcmsClientError('A whole-body edit reads nothing; it carries its own version.');
};

/**
 * Display keys to ids, for the fields that take a **complete set**.
 *
 * Sequential rather than concurrent, and deliberately: `resolveId` for a suite, a plan, a run or
 * a page fetches the project's whole list (there is no `q` on those four — `core/resolve.ts`
 * records it), so firing ten in parallel is ten copies of the same list. The cases are the one
 * kind with a server-side lookup and they are cheap either way.
 */
async function resolveMany(
  context: CommandContext,
  projectId: string,
  values: string | boolean | (string | boolean)[] | undefined,
  entity: 'CASE' | 'SUITE',
): Promise<string[] | undefined> {
  const keys = all(values).filter((key) => key !== '');
  if (all(values).length === 0) return undefined;

  const ids: string[] = [];
  for (const value of keys) {
    ids.push(await resolveId({ client: context.client, projectId, value, entity }));
  }
  return ids;
}

/**
 * The target state of a status transition.
 *
 * **Not validated against a list here.** Which moves are legal is a property of the artifact's
 * current state, which the server holds; a client-side ladder would be a second copy of §6g's,
 * and each status endpoint's own description refuses exactly that for exactly this reason —
 * "reviving a deprecated suite is spelled DRAFT, not APPROVED" is the kind of rule that does not
 * survive being written down twice.
 */
function requireStatus(context: CommandContext): string {
  return requireOption(context, 'status');
}

/** What a write prints when it worked: the key, and the fact that something happened. */
function reportWrite(out: Output, json: boolean, result: unknown, lines: readonly (readonly [string, string])[]): void {
  if (json) {
    out.json(result);
    return;
  }
  fields(out, lines);
}

/**
 * The verb a create's first row carries — the one it did, or `Replayed` when it did not do it.
 *
 * Sixteen create operations answer **200 instead of 201** when the `Idempotency-Key` had already
 * carried the intent out, and the contract's own words for that are *"nothing was created by this
 * request"*. Every create arm here printed `Created` regardless, because `@tcms/client` dropped the
 * status before any caller could see it (§204). That is a sentence a CI log keeps: a retried job
 * claiming it created the run its earlier attempt created.
 *
 * The row appears in practice only for `--idempotency-key`, which is the whole population that can
 * be replayed — a bare invocation generates a fresh key and is therefore a fresh intent. `--json` is
 * untouched: it prints the resource, and the resource is identical either way, which is precisely the
 * fact this word exists to state.
 */
function outcome(intent: CreateIntent, verb: string): string {
  return intent.wasReplay() ? 'Replayed' : verb;
}

/* ------------------------------------------------------------------- cases ---- */

const caseEdit: Command = {
  name: 'case edit',
  summary: 'Change a test case',
  /*
    Rendered from the shape catalogue since §253, both of them, rather than written out twice —
    which is how `--not-automatable-reason` arrived: the flag was missing here while
    `automationStatus: NOT_AUTOMATABLE` was accepted, so the one spelling the server refuses was
    the only one this command could produce.

    `--file` is added by hand and deliberately is NOT derived. It is on six of the ten
    body-carrying commands across this registry and missing from four, which reads as an accident
    rather than a decision; deriving it would silently widen the CLI surface, and straightening it
    is a slice of its own. `mechanicsFor` has the argument, and the conformance check reports the
    four.
  */
  usage: `tcms case edit TC-42\n\n${usageFor(CASE_SHAPE, 'edit')}\n\n`
    + '  --file BODY.json\n      A whole TestCaseInput, instead of the flags. Needs --lock-version.',
  options: { ...optionSpecFor(CASE_SHAPE, 'edit'), file: { type: 'string' } },
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const caseId = await resolveId({
      client, projectId, value: requireArg(context, 'case'), entity: 'CASE',
    });

    const file = text(options['file']);
    const path = { projectId, caseId };

    let body: Record<string, unknown>;
    let version: EditVersion;

    if (file) {
      body = objectFrom(file, 'a TestCaseInput');
      version = await versionFor(context, { fromFile: true, operation: 'edit this case', read: notRead });
    } else {
      const delta = requireSomethingToDo(
        present({
          title: text(options['title']),
          description: nullableText(options['description']),
          objective: nullableText(options['objective']),
          expectedOutcome: nullableText(options['expected-outcome']),
          priority: text(options['priority']) as TestCaseInput['priority'],
          severity: text(options['severity']) as TestCaseInput['severity'],
          automationStatus: text(options['automation-status']) as TestCaseInput['automationStatus'],
          automationKey: nullableText(options['automation-key']),
          notAutomatableReason: nullableText(options['not-automatable-reason']),
          // Both spellings of "move this case", and they are different requests: a suite key
          // files it there, `--unfile` sends an explicit null. Omitting both leaves it where it
          // is — the third state, and the one a client that collapsed null and absent would lose.
          suiteId: flag(options['unfile'])
            ? null
            : await optionalSuite(context, projectId),
          // A complete set, per the contract: absent leaves the tags alone, `--tag ''` clears
          // them. Not a merge — `--tag smoke` on a case tagged `smoke, slow` leaves it tagged
          // `smoke`, which is what the field means everywhere else in this product.
          tags: completeSet(options['tag']),
          /*
            §6f's opt-out, and the arm §187 built the endpoint for without giving either machine
            surface a way to send it. A complete set on the same rule as `tags`, so
            `--decline ''` re-imposes every inherited condition this case had turned off.

            The ids are `suite_condition` **attachments** — the CONDITION column of
            `tcms case show` — and not library `condition` ids: the same entry attached at two
            suites is two attachments, and declining one must leave the other in force. The wrong
            kind is a field error rather than a silent no-op, because the server validates every
            id against the attachments that currently reach this case.
          */
          declinedConditionIds: completeSet(options['decline']),
        }),
        'Name at least one field to change, or pass --file with a body.',
      );

      /*
        Read-modify-write, because this `PATCH` is not partial — see `core/rewrite.ts`. The delta
        alone was a 400 naming `stepFormat`, `priority` and `automationStatus`, so
        `tcms case edit TC-1 --title x` had never worked once (§143), and the fields it did not
        name would have been cleared if it had.

        The version comes from THIS read, not a second one: base and precondition from the same
        instant is what makes the `If-Match` honest here.
      */
      const current = await client.GET('/projects/{projectId}/cases/{caseId}', {
        params: { path }, tcms: request,
      });
      version = await versionFor(context, {
        fromFile: false, operation: 'edit this case', read: async () => current,
      });
      body = { ...caseInputFrom(current), ...delta };
    }

    const updated = await client.PATCH('/projects/{projectId}/cases/{caseId}', {
      params: { path },
      body: body as TestCaseInput,
      tcms: { ...request, ...editIntent(version, 'edit this case') },
    });

    reportWrite(out, json, updated, [
      ['Updated', `${show(updated.key)} — ${show(updated.title)}`],
      ['Status', show(updated.lifecycleStatus)],
      ['Lock version', show(updated.lockVersion)],
    ]);
  },
};

/**
 * The three states of `--parent`, in the spelling the rest of this file uses for a nullable key.
 *
 * Absent leaves the page where it is; `--root` sends an explicit null and moves it to the top;
 * a key resolves. The same shape as `--suite` / `--unfile` on a case, deliberately — two nullable
 * key fields that behaved differently would be two rules a person has to remember which of.
 */
async function parentIdFrom(
  context: CommandContext,
  projectId: string,
): Promise<string | null | undefined> {
  if (flag(context.options['root'])) return null;
  const parent = text(context.options['parent']);
  if (parent === undefined) return undefined;
  return resolveId({ client: context.client, projectId, value: parent, entity: 'DOC_PAGE' });
}

async function optionalSuite(
  context: CommandContext,
  projectId: string,
): Promise<string | undefined> {
  const suite = first(context.options['suite']);
  if (suite === undefined) return undefined;
  return resolveId({ client: context.client, projectId, value: suite, entity: 'SUITE' });
}

/**
 * A complete set of whatever a repeatable flag names, or undefined for "leave it alone".
 *
 * `--tag ''` is the clearing form, matching `nullableText`'s rule on the fields that take null:
 * an array field's empty value is `[]`, and a shell cannot type that either.
 *
 * ~~`tagsFrom`~~ → renamed in §189, when the third and fourth callers arrived and neither is a
 * tag. Every complete-set field on this surface has the same three states and they must be
 * spelled the same way, or `--tag ''` clearing the tags while `--decline ''` did nothing would
 * be two rules a person has to remember which of.
 */
function completeSet(value: string | boolean | (string | boolean)[] | undefined): string[] | undefined {
  const values = all(value);
  if (values.length === 0) return undefined;
  return values.filter((entry) => entry !== '');
}

/**
 * The condition ids a suite attaches, as the input the write takes.
 *
 * **Library ids, not attachment ids** — `Suite.preconditions[].conditionId`, which
 * `tcms suite show` prints in its first column for this reason. `CaseConditionInput` carries
 * nothing else: `inlineBody` exists in the schema only so it can be refused, and order is the
 * content, assigned from this array rather than sent.
 */
function conditionsFrom(
  value: string | boolean | (string | boolean)[] | undefined,
): { conditionId: string }[] | undefined {
  return completeSet(value)?.map((conditionId) => ({ conditionId }));
}

/**
 * One `--verifies DOC-7:<blockId>` target, as the contract's `ProposalLinkInput`.
 *
 * `page:block` in one word because argv has no object, and colon-separated because a display key
 * cannot contain one while a UUID cannot either. A third field would be a third segment; the
 * relationship is deliberately not spellable here — the CLI files VERIFIES, which is the only
 * value that is coverage, and the other two are a judgement somebody makes on a screen.
 */
async function verifiesFrom(
  context: CommandContext,
  projectId: string,
): Promise<components['schemas']['ProposalLinkInput'][] | undefined> {
  const values = all(context.options['verifies']).filter((value) => value !== '');
  if (values.length === 0) return undefined;

  const targets: components['schemas']['ProposalLinkInput'][] = [];
  for (const value of values) {
    const at = value.lastIndexOf(':');
    if (at <= 0 || at === value.length - 1) {
      throw new UsageError(
        `--verifies takes PAGE:BLOCK — a page key and one of its block ids, as `
          + `'DOC-7:0f6a1c2e-7b41-4d90-9d1a-4c1f2b6e33aa'. '${value}' is not that. `
          + 'tcms doc show DOC-7 prints the block ids.',
      );
    }
    targets.push({
      pageId: await resolveId({
        client: context.client, projectId, value: value.slice(0, at), entity: 'DOC_PAGE',
      }),
      blockId: value.slice(at + 1),
      // Sent rather than omitted, `doc link`'s reason exactly: `openapi-typescript` reads a
      // schema default as "the server always has one", which is true of the stored row and not
      // of the request. This asks for what an omission would have got.
      relationship: 'VERIFIES',
    });
  }
  return targets;
}

const caseProposal: Command = {
  name: 'case propose',
  summary: 'File a generated test case for a person to review',
  usage:
    'tcms case propose --file CASE.json [--verdict V] [--verifies DOC-7:BLOCK]...\n'
    + '                  [--idempotency-key K]\n\n'
    + '  --verifies\n      A requirement this case claims to verify — a page key and one of its\n'
    + '      block ids, from `tcms doc show DOC-7`. Repeatable. The links are written when a\n'
    + '      person ACCEPTS; a block deleted before then is a field error on their screen.',
  options: {
    file: { type: 'string' },
    verdict: { type: 'string' },
    verifies: { type: 'string', multiple: true },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'case:create' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    const raw = objectFrom(requireOption(context, 'file'), 'a test case or a proposal');

    /*
      Two shapes are accepted, because two callers exist. An agent holds a `TestCaseInput` — the
      thing it generated — and the API takes an `AiProposalInput` wrapping it. Requiring the
      wrapper would make every caller write `{"testCase": …}` around a file they already have,
      and detecting it costs one key: a body carrying `testCase` is already a proposal.
    */
    const proposal = 'testCase' in raw ? raw : { testCase: raw };

    /*
      Refused here rather than filed, because filing it would WORK: this endpoint stores the
      payload unvalidated and the create rules run when a person accepts, so a missing field
      becomes a 400 on a reviewer's screen against a proposal they cannot edit. §143 drove that
      whole path. `core/proposal.ts` has the argument and the field list.
    */
    const submitted = proposal['testCase'];
    requireProposableCase(
      submitted && typeof submitted === 'object' && !Array.isArray(submitted)
        ? submitted as Record<string, unknown>
        : {},
      'That case',
    );

    const verdict = text(options['verdict']);
    const verifies = await verifiesFrom(context, projectId);
    const body = {
      ...proposal,
      // Deliberately not defaulted. Absent and `UNVERIFIED` are **different**: both store the
      // verdict UNVERIFIED and they differ in `verdictSource` — nobody claimed anything, against
      // an agent claiming it had not checked. A client that filled this in would turn every
      // silence into a claim.
      ...(verdict === undefined ? {} : { verdict }),
      ...(verifies === undefined ? {} : { verifies }),
    } as components['schemas']['AiProposalInput'];

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const filed = await client.POST('/projects/{projectId}/ai-proposals', {
      params: { path: { projectId } },
      body,
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, filed, [
      [outcome(intent, 'Filed'), show(filed.id)],
      ['Title', show(filed.testCase?.title)],
      ['Status', show(filed.status)],
      // Printed together, always, for the reason `VerdictChip` takes both props and has no way to
      // render one without the other (§138): a verdict without its source reads as a finding.
      ['Verdict', `${show(filed.verdict)} (${show(filed.verdictSource)})`],
      ...(filed.verifies.length > 0
        ? [['Verifies', `${filed.verifies.length} block(s), linked when a person accepts`] as const]
        : []),
    ]);

    if (!json) {
      out.line();
      out.line('Waiting for a person. A credential cannot accept its own proposal.');
    }
  },
};

/* ------------------------------------------------------------------ suites ---- */

const suiteCreate: Command = {
  name: 'suite create',
  summary: 'Create a suite',
  usage:
    'tcms suite create --name N [--description D] [--tag-rule R]... [--case TC-n]...\n'
    + '                  [--precondition ID]... [--postcondition ID]... [--idempotency-key K]',
  options: {
    name: { type: 'string' },
    description: { type: 'string' },
    'tag-rule': { type: 'string', multiple: true },
    case: { type: 'string', multiple: true },
    precondition: { type: 'string', multiple: true },
    postcondition: { type: 'string', multiple: true },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const created = await client.POST('/projects/{projectId}/suites', {
      params: { path: { projectId } },
      body: present({
        name: requireOption(context, 'name'),
        description: nullableText(options['description']),
        tagRules: completeSet(options['tag-rule']),
        caseIds: await resolveMany(context, projectId, options['case'], 'CASE'),
        // Offered on the create as well as the edit, and not merely for symmetry: a suite's
        // conditions reach the cases filed in it, so "create it, then attach the conditions" is
        // a window in which those cases run without a setup step their author intended. One
        // request is the only spelling with no window.
        preconditions: conditionsFrom(options['precondition']),
        postconditions: conditionsFrom(options['postcondition']),
      }) as components['schemas']['SuiteInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, created, [
      // The key is server-allocated per company (§6t), so it is the first thing a caller learns
      // and the only handle every later command takes.
      [outcome(intent, 'Created'), `${show(created.key)} — ${show(created.name)}`],
      ['Status', show(created.lifecycleStatus)],
      ['Lock version', show(created.lockVersion)],
    ]);
  },
};

const suiteEdit: Command = {
  name: 'suite edit',
  summary: 'Rename a suite, or change what it collects',
  usage:
    'tcms suite edit TS-7 [--name N] [--description D] [--tag-rule R]... [--case TC-n]...\n'
    + '                    [--precondition ID]... [--postcondition ID]...\n'
    + '                    [--file BODY.json --lock-version N]',
  options: {
    name: { type: 'string' },
    description: { type: 'string' },
    'tag-rule': { type: 'string', multiple: true },
    case: { type: 'string', multiple: true },
    precondition: { type: 'string', multiple: true },
    postcondition: { type: 'string', multiple: true },
    file: { type: 'string' },
    'lock-version': { type: 'string' },
  },
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const suiteId = await resolveId({
      client, projectId, value: requireArg(context, 'suite'), entity: 'SUITE',
    });

    const file = text(options['file']);
    const path = { projectId, suiteId };

    let body: Record<string, unknown>;
    let version: EditVersion;

    if (file) {
      body = objectFrom(file, 'a SuiteInput');
      version = await versionFor(context, { fromFile: true, operation: 'edit this suite', read: notRead });
    } else {
      const delta = requireSomethingToDo(
        present({
          name: text(options['name']),
          description: nullableText(options['description']),
          // Both are complete sets, per the contract, and both matter more here than on a case:
          // a suite's membership IS these lists, so reading a partial list as a merge would make
          // "collect these three" mean "add these three" and never let anything be removed.
          tagRules: completeSet(options['tag-rule']),
          caseIds: await resolveMany(context, projectId, options['case'], 'CASE'),
          /*
            §186's two arrays, reachable from this surface for the first time. Complete sets on
            the same rule as the two above, and `core/rewrite.ts` is why they can only be that:
            `suiteInputFrom` cannot project them back (the read serves `CaseConditionRef` and the
            write takes `CaseConditionInput`), so what the caller names here is the whole of what
            the suite will impose — `--precondition ''` detaches every one of them.

            Library ids, which `tcms suite show` prints in its first column. Its second column is
            the *attachment* id, which is what `case edit --decline` takes; the two live one
            column apart because they are the two halves of §6f and neither is usable in the
            other's flag.
          */
          preconditions: conditionsFrom(options['precondition']),
          postconditions: conditionsFrom(options['postcondition']),
        }),
        'Name at least one field to change, or pass --file with a body.',
      );

      // The case arm's problem, one field wide: `SuiteInput` requires `name`, so
      // `--tag-rule smoke` alone was a 400 about a field nobody mentioned, and `--name X` alone
      // emptied the description. `core/rewrite.ts` has the argument.
      const current = await client.GET('/projects/{projectId}/suites/{suiteId}', {
        params: { path }, tcms: request,
      });
      version = await versionFor(context, {
        fromFile: false, operation: 'edit this suite', read: async () => current,
      });
      body = { ...suiteInputFrom(current), ...delta };
    }

    const updated = await client.PATCH('/projects/{projectId}/suites/{suiteId}', {
      params: { path },
      body: body as components['schemas']['SuiteInput'],
      tcms: { ...request, ...editIntent(version, 'edit this suite') },
    });

    reportWrite(out, json, updated, [
      ['Updated', `${show(updated.key)} — ${show(updated.name)}`],
      ['Cases', show(updated.caseCount)],
      ['Lock version', show(updated.lockVersion)],
    ]);
  },
};

const suiteStatus: Command = {
  name: 'suite status',
  summary: 'Submit, approve, withdraw, deprecate or revive a suite',
  usage: 'tcms suite status TS-7 --status DRAFT|IN_REVIEW|APPROVED|DEPRECATED',
  options: { status: { type: 'string' } },
  // One key for every move (plan 034). Which moves are legal from where the suite stands is the
  // server's to decide — §6g's ladder is not copied here. See the note beside `LADDER`.
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);
    const suiteId = await resolveId({
      client, projectId, value: requireArg(context, 'suite'), entity: 'SUITE',
    });

    const updated = await client.PUT('/projects/{projectId}/suites/{suiteId}/status', {
      params: { path: { projectId, suiteId } },
      body: { status: requireStatus(context) as components['schemas']['LifecycleStatus'] },
      // No `If-Match` and no key, and the contract says why on this endpoint in as many words:
      // the request names an absolute target state rather than a delta against something the
      // client read, so there is no lost update to protect — and setting the status a suite
      // already has writes nothing.
      tcms: request,
    });

    reportWrite(out, json, updated, [
      ['Suite', `${show(updated.key)} — ${show(updated.name)}`],
      ['Status', show(updated.lifecycleStatus)],
    ]);
  },
};

/* -------------------------------------------------------------------- docs ---- */

/**
 * The page body from `--from`, which takes a **path** rather than the text.
 *
 * The MCP argument takes the Markdown itself and this takes a filename, and the asymmetry is the
 * medium rather than an inconsistency: a tool call carries a whole document in a JSON string and
 * an argv word cannot, so the shell's own way of naming a document is the file it is in. `-` reads
 * standard input, on `--file`'s rule, so a specification can be piped.
 */
function markdownFrom(
  context: CommandContext,
  options: MarkdownOptions,
): MarkdownPage | undefined {
  const from = text(context.options['from']);
  if (from === undefined) return undefined;
  if (text(context.options['file']) !== undefined) {
    throw new UsageError(
      'Pass --from or --file, not both — they are the same page in two forms, and sending both '
        + 'means one of them is being ignored.',
    );
  }
  return blocksFromMarkdown(readTextFile(from), options);
}

/**
 * The label → block id table a write answers with, printed as the thing the next command needs.
 *
 * A label is never stored, so this table exists only in the answer to the write that used it —
 * `tcms case propose --verifies DOC-7:<blockId>` is spelled from these ids and from nowhere else.
 */
function reportAnchors(out: Output, written: MarkdownPage, page: { blocks: readonly { id: string }[] }): void {
  for (const warning of written.warnings) out.line(`Note: ${warning}`);
  if (written.labels.size === 0) return;

  out.line();
  out.line('LABEL                          BLOCK');
  for (const [label, id] of Object.entries(anchorsFor(written.labels, page))) {
    out.line(`${label.padEnd(30)} ${id}`);
  }
}

const docCreate: Command = {
  name: 'doc create',
  summary: 'Create a documentation page',
  usage:
    'tcms doc create --title T [--parent DOC-n | --root] [--from SPEC.md | --file BLOCKS.json]\n'
    + '                [--idempotency-key K]\n\n'
    + '  --from\n      A file of TCMS spec markdown, or - for stdin. Prints the label → block id\n'
    + '      table the answer carries; `tcms process ingest-spec` is what fills the file.',
  options: {
    title: { type: 'string' },
    parent: { type: 'string' },
    // Explicit here and load-bearing on `doc edit`: absent and null are different requests.
    root: { type: 'boolean' },
    from: { type: 'string' },
    file: { type: 'string' },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const file = text(options['file']);

    /*
      A page is a title plus an ordered list of blocks, and blocks are not expressible as flags —
      a heading's level, a list's depth and a table's rows are three different shapes. So `--file`
      here carries a whole `DocPageInput` (or just its `blocks` array), and `--title` overrides
      whatever title it names.
    */
    const fromFile = file ? objectFrom(file, 'a DocPageInput') : {};
    const written = markdownFrom(context, { mode: 'create' });
    const title = text(options['title']) ?? (typeof fromFile['title'] === 'string' ? fromFile['title'] : undefined);
    if (title === undefined) throw new UsageError('--title is required, or name one in --file.');

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const created = await client.POST('/projects/{projectId}/doc-pages', {
      params: { path: { projectId } },
      body: present({
        ...fromFile,
        title,
        ...(written ? { blocks: written.blocks } : {}),
        parentId: await parentIdFrom(context, projectId),
      }) as components['schemas']['DocPageInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, created, [
      [outcome(intent, 'Created'), `${show(created.key)} — ${show(created.title)}`],
      ['Status', show(created.status)],
      ['Blocks', show(created.blocks.length)],
      ['Lock version', show(created.lockVersion)],
    ]);
    if (written && !json) reportAnchors(out, written, created);
  },
};

const docEdit: Command = {
  name: 'doc edit',
  summary: 'Retitle a page, or rewrite its body',
  usage:
    'tcms doc edit DOC-1 [--title T] [--parent DOC-n | --root]\n'
    + '                    [--from SPEC.md [--drop-linked] | --file BODY.json] [--lock-version N]\n\n'
    + '  --from\n      A file of TCMS spec markdown. Start it from `tcms doc show DOC-1 --markdown`:\n'
    + '      every block carries its `{#<id>}`, and keeping the anchor keeps the block\'s links.\n'
    + '  --drop-linked\n      Consent to delete the claims on any block this text drops. Without it\n'
    + '      such an edit is refused, naming the blocks and the cases claiming them.',
  options: {
    title: { type: 'string' },
    /*
      Re-parenting had no spelling here at all until the catalogue↔surface pin asked for one: the
      field is on `DocPageInput`, `tcms_write_doc_page` accepts it on its edit arm, and `tcms
      format docPage` printed it — so this command was the only place that said a page's position
      could not be changed, and said it by omission.
    */
    parent: { type: 'string' },
    root: { type: 'boolean' },
    from: { type: 'string' },
    'drop-linked': { type: 'boolean' },
    file: { type: 'string' },
    'lock-version': { type: 'string' },
  },
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const pageId = await resolveId({
      client, projectId, value: requireArg(context, 'page'), entity: 'DOC_PAGE',
    });

    const file = text(options['file']);
    const path = { projectId, pageId };

    /*
      A whole-body edit reads the page first, for two things it cannot compose without it: the
      linked-block refusal, computable only against the blocks and links currently on the page, and
      `DocPageInput.title`, which the contract REQUIRES — so a body edit naming no title was a 400
      on a field nobody meant to change (`core/rewrite.ts`). The version does NOT come from this
      read: the text was composed against an earlier one, `--lock-version` is still required, and
      a read taken to answer a different question is not a licence to relax that.
    */
    const whole = text(options['from']) !== undefined || file !== undefined;
    const current = whole
      ? await client.GET('/projects/{projectId}/doc-pages/{pageId}', { params: { path }, tcms: request })
      : undefined;
    const written = current === undefined
      ? undefined
      : markdownFrom(context, {
        mode: 'edit',
        current: current.blocks,
        dropLinked: flag(options['drop-linked']),
      });

    /*
      `blocks` is the whole page, in order, and a block OMITTED is DELETED — so a `--title`-only
      edit must not send the key at all. `present()` drops it, which is the difference between a
      retitle and emptying somebody's specification. The contract states the rule and this is the
      one command where forgetting it destroys content rather than failing.
    */
    const body = file
      ? { ...docPageInputFrom(current!), ...objectFrom(file, 'a DocPageInput') }
      : requireSomethingToDo(
        {
          ...(current ? docPageInputFrom(current) : {}),
          ...present({
            title: text(options['title']),
            ...(written ? { blocks: written.blocks } : {}),
            parentId: await parentIdFrom(context, projectId),
          }),
        },
        'Pass --title or --parent, --from with the page as markdown, or --file with its body.',
      );

    const version = await versionFor(context, {
      fromFile: whole,
      operation: 'edit this page',
      read: () => client.GET('/projects/{projectId}/doc-pages/{pageId}', { params: { path }, tcms: request }),
    });

    const updated = await client.PATCH('/projects/{projectId}/doc-pages/{pageId}', {
      params: { path },
      body: body as components['schemas']['DocPageInput'],
      tcms: { ...request, ...editIntent(version, 'edit this page') },
    });

    reportWrite(out, json, updated, [
      ['Updated', `${show(updated.key)} — ${show(updated.title)}`],
      ['Blocks', show(updated.blocks.length)],
      ['Lock version', show(updated.lockVersion)],
    ]);
    if (written && !json) reportAnchors(out, written, updated);
  },
};

/**
 * `tcms doc adopt` — the page becomes a plan's document, or stops being one.
 *
 * It is a **doc** verb and not a plan one because the contract says its gate is *"the
 * same key as editing the page, because it is the same act seen from the other end"*: it writes
 * the page's `subjectType`/`subjectId` and nothing on the plan. `tcms_write_doc_page`'s `adopt`
 * arm is the same decision on the other surface.
 */
const docAdopt: Command = {
  name: 'doc adopt',
  summary: 'Make a page a test plan\'s document, or unlink it',
  usage:
    'tcms doc adopt DOC-1 --plan TP-3\n'
    + 'tcms doc adopt DOC-1 --none\n\n'
    + '  --none\n      Unlinks the page from the plan it documents. The PAGE is kept — its blocks,\n'
    + '      its history and its links are untouched. Relinking is --none then --plan, two steps.',
  options: { plan: { type: 'string' }, none: { type: 'boolean' } },
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const pageId = await resolveId({
      client, projectId, value: requireArg(context, 'page'), entity: 'DOC_PAGE',
    });

    const plan = text(options['plan']);
    const none = flag(options['none']);
    // Refused before the call, `doc link`'s rule: the endpoint would answer either way, and what
    // is gained is a message naming the flags somebody typed.
    if ((plan === undefined) === !none) throw new UsageError('Name exactly one of --plan or --none.');

    if (none) {
      const page = await client.GET('/projects/{projectId}/doc-pages/{pageId}', {
        params: { path: { projectId, pageId } }, tcms: request,
      });
      if (page.subjectType !== 'TEST_PLAN' || !page.subjectId) {
        throw new UsageError(`${show(page.key)} is not a plan's document, so there is nothing to unlink.`);
      }
      await client.DELETE('/projects/{projectId}/plans/{planId}/document', {
        params: { path: { projectId, planId: page.subjectId } }, tcms: request,
      });
      reportWrite(out, json, { page: page.key, adoptedBy: null }, [
        ['Unlinked', show(page.key)],
        ['Kept', 'the page, its blocks, its history and its links'],
      ]);
      return;
    }

    const planId = await resolveId({ client, projectId, value: plan ?? '', entity: 'PLAN' });
    const adopted = await client.PUT('/projects/{projectId}/plans/{planId}/document', {
      params: { path: { projectId, planId } },
      body: { pageId },
      tcms: request,
    });

    reportWrite(out, json, adopted, [
      ['Adopted', `${show(adopted.key)} — ${show(adopted.title)}`],
      ['Documents', show(plan)],
      ['Subject', show(adopted.subjectType)],
    ]);
  },
};

const docLink: Command = {
  name: 'doc link',
  summary: 'Record that a case or suite verifies a block',
  usage: 'tcms doc link DOC-1 --block UUID --case TC-42 [--relationship VERIFIES]',
  options: {
    block: { type: 'string' },
    case: { type: 'string' },
    suite: { type: 'string' },
    relationship: { type: 'string' },
  },
  // A create by shape — it allocates a `doc_link` — but the contract offers no `Idempotency-Key`
  // here and needs none: linking the same source to the same block twice writes nothing and
  // answers 200 with the existing link, which is the property a key would have bought.
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const pageId = await resolveId({
      client, projectId, value: requireArg(context, 'page'), entity: 'DOC_PAGE',
    });

    const caseKey = text(options['case']);
    const suiteKey = text(options['suite']);
    if ((caseKey === undefined) === (suiteKey === undefined)) {
      throw new UsageError('Name exactly one of --case or --suite.');
    }

    const link = await client.POST('/projects/{projectId}/doc-pages/{pageId}/blocks/{blockId}/links', {
      params: { path: { projectId, pageId, blockId: requireOption(context, 'block') } },
      body: {
        ...(caseKey === undefined
          ? {
            sourceType: 'SUITE' as const,
            sourceId: await resolveId({ client, projectId, value: suiteKey ?? '', entity: 'SUITE' }),
          }
          : {
            sourceType: 'TEST_CASE' as const,
            sourceId: await resolveId({ client, projectId, value: caseKey, entity: 'CASE' }),
          }),
        // Sent explicitly rather than omitted, because the generated type makes it required —
        // `openapi-typescript` reads a schema default as "the server will always have one",
        // which is true of the stored row and not of the request. The value is the contract's
        // own default, so this asks for what an omission would have got.
        relationship: (text(options['relationship']) ?? 'VERIFIES') as
          components['schemas']['BlockLinkInput']['relationship'],
      },
      tcms: request,
    });

    reportWrite(out, json, link, [
      ['Linked', show(link.id)],
      ['Source', `${show(link.sourceType)} ${show(link.sourceKey)}`],
      ['Relationship', show(link.relationship)],
    ]);
  },
};

const docUnlink: Command = {
  name: 'doc unlink',
  summary: 'Withdraw a link from a block',
  usage: 'tcms doc unlink DOC-1 --link UUID',
  options: { link: { type: 'string' } },
  write: { kind: 'delete', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);
    const pageId = await resolveId({
      client, projectId, value: requireArg(context, 'page'), entity: 'DOC_PAGE',
    });
    const linkId = requireOption(context, 'link');

    await client.DELETE('/projects/{projectId}/doc-pages/{pageId}/links/{linkId}', {
      params: { path: { projectId, pageId, linkId } },
      tcms: request,
    });

    // A 204 has no body, so there is nothing verbatim to print under `--json`. Saying so as an
    // object beats printing `undefined`, which a `jq` pipeline cannot read.
    reportWrite(out, json, { deleted: linkId }, [['Removed', linkId]]);
  },
};

/* ------------------------------------------------------- the specification ---- */

/**
 * `tcms spec import` — one bundle becomes a page, its proposals and its plan.
 *
 * ## Why this is the CLI's alone
 *
 * Design §4.5 and §6, and the reason is the one surface spec §3.3 already gives for excluding
 * `POST …/cases/bulk` from MCP: **a composite spans several gates** — `project:contribute` for
 * the page and the plan, `case:create` for the proposals — and a tool whose 403 could come from
 * any of them is a tool no caller can predict. A person at a terminal reads which step's refusal it was, off the ledger
 * this prints. On the other surface the same work is three processes with a check between each,
 * which is what having them written down buys.
 *
 * ## The keys, and what re-running a half-finished import does
 *
 * Every create carries an `Idempotency-Key` derived from **the bundle's content and the item's
 * position** — so a run that died at case seven, re-run unchanged, replays the page and the first
 * six rather than making a second page and six more proposals. Change the bundle and the keys
 * change with it, which is correct: it is a different intent.
 *
 * ## What it does not do
 *
 * It does not publish the page, accept a proposal or approve the plan. Nothing on this surface
 * does, and a composite is exactly where that boundary would be easiest to lose.
 */
const specImport: Command = {
  name: 'spec import',
  summary: 'Write a page, propose its cases and plan it, from one bundle',
  usage:
    'tcms spec import BUNDLE.json\n\n'
    + '  The bundle is { page: {title, parent?, markdown}, cases: [...], plan?: {...} }, where\n'
    + '  each case carries `verifies: ["label"]` naming the {#labels} in the page markdown. The\n'
    + '  labels resolve to block ids from the page write\'s own answer, which is the only place\n'
    + '  they exist. `tcms process ingest-spec` is what produces the bundle.\n\n'
    + '  A step\'s refusal stops the run and prints what landed. Re-running an unchanged bundle\n'
    + '  replays what already happened rather than duplicating it.',
  write: { kind: 'create', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);

    const path = requireArg(context, 'bundle file');
    const digest = createHash('sha256').update(readTextFile(path)).digest('hex').slice(0, 32);
    const bundle = objectFrom(path, 'an import bundle');

    const page = bundle['page'];
    if (!page || typeof page !== 'object' || Array.isArray(page)) {
      throw new UsageError("The bundle needs a 'page' object with a title and its markdown.");
    }
    const pageInput = page as Record<string, unknown>;
    const markdown = pageInput['markdown'];
    if (typeof markdown !== 'string') {
      throw new UsageError(
        "The bundle's 'page' needs a 'markdown' string — the page as TCMS spec markdown.",
      );
    }

    const landed: string[] = [];
    try {
      const written = blocksFromMarkdown(markdown, { mode: 'create' });
      const parent = typeof pageInput['parent'] === 'string' ? pageInput['parent'] : undefined;
      const created = await client.POST('/projects/{projectId}/doc-pages', {
        params: { path: { projectId } },
        body: present({
          title: typeof pageInput['title'] === 'string' ? pageInput['title'] : 'Untitled specification',
          parentId: parent === undefined
            ? undefined
            : await resolveId({ client, projectId, value: parent, entity: 'DOC_PAGE' }),
          blocks: written.blocks,
        }) as components['schemas']['DocPageInput'],
        tcms: { ...request, ...createIntent({ key: `${digest}-page` }) },
      });
      landed.push(`page ${show(created.key)} (${String(created.blocks.length)} blocks)`);

      const anchors = anchorsFor(written.labels, created);
      const cases = Array.isArray(bundle['cases']) ? bundle['cases'] : [];
      const proposals: string[] = [];

      for (const [index, entry] of cases.entries()) {
        if (!entry || typeof entry !== 'object' || Array.isArray(entry)) {
          throw new UsageError(`cases[${String(index)}] must be an object — a case with its verifies.`);
        }
        const { verifies, ...testCase } = entry as Record<string, unknown>;
        requireProposableCase(testCase, `cases[${String(index)}]`);

        const filed = await client.POST('/projects/{projectId}/ai-proposals', {
          params: { path: { projectId } },
          body: {
            testCase,
            verifies: labelsToTargets(verifies, anchors, created.id, index),
          } as components['schemas']['AiProposalInput'],
          tcms: { ...request, ...createIntent({ key: `${digest}-case-${String(index)}` }) },
        });
        proposals.push(filed.id);
      }
      if (proposals.length > 0) landed.push(`${String(proposals.length)} proposal(s)`);

      const planned = bundle['plan'];
      let planKey: string | undefined;
      if (planned && typeof planned === 'object' && !Array.isArray(planned)) {
        const plan = await client.POST('/projects/{projectId}/plans', {
          params: { path: { projectId } },
          body: planned as components['schemas']['TestPlanInput'],
          tcms: { ...request, ...createIntent({ key: `${digest}-plan` }) },
        });
        planKey = plan.key;
        landed.push(`plan ${show(plan.key)}`);

        await client.PUT('/projects/{projectId}/plans/{planId}/document', {
          params: { path: { projectId, planId: plan.id } },
          body: { pageId: created.id },
          tcms: request,
        });
        landed.push(`the page adopted by ${show(plan.key)}`);
      }

      reportWrite(out, json, { page: created.key, proposals, plan: planKey ?? null }, [
        ['Page', `${show(created.key)} — ${show(created.title)}`],
        ['Blocks', show(created.blocks.length)],
        ['Labels', show(Object.keys(anchors).length)],
        ['Proposals', show(proposals.length)],
        ['Plan', show(planKey ?? '—')],
      ]);
      if (!json) {
        out.line();
        out.line('Nothing here is a test case and nothing is published. A person accepts each '
          + 'proposal, and the links to the blocks are written at that moment.');
      }
    } catch (error) {
      /*
        The ledger, on stderr, before the failure reaches `main` — which is what makes the
        four-gate span readable rather than merely honest: a caller refused at the proposals knows
        the page landed and that re-running the same bundle will not write a second one.
      */
      out.error(landed.length > 0
        ? `Stopped part way. What landed: ${landed.join('; ')}. Re-running this bundle unchanged `
          + 'replays those rather than repeating them.'
        : 'Stopped at the first step; nothing landed.');
      throw error;
    }
  },
};

/**
 * A case's `verifies` labels, resolved against the page that was just written.
 *
 * Labels rather than block ids because a bundle is composed **before** the page exists, so the ids
 * are not knowable when it is written — which is the whole reason labels exist, and the reason
 * this is the one step of the import that cannot be reordered.
 */
function labelsToTargets(
  verifies: unknown,
  anchors: Record<string, string>,
  pageId: string,
  index: number,
): components['schemas']['ProposalLinkInput'][] {
  if (verifies === undefined || verifies === null) return [];
  if (!Array.isArray(verifies) || verifies.some((label) => typeof label !== 'string')) {
    throw new UsageError(
      `cases[${String(index)}].verifies must be an array of labels from the page markdown.`,
    );
  }

  return (verifies as string[]).map((label) => {
    const blockId = anchors[label];
    if (!blockId) {
      throw new UsageError(
        `cases[${String(index)}] verifies '${label}', which no block in the page markdown is `
          + `labelled {#${label}}. Labelled blocks: ${Object.keys(anchors).join(', ') || 'none'}.`,
      );
    }
    return { pageId, blockId, relationship: 'VERIFIES' as const };
  });
}

/* ------------------------------------------------------------------- plans ---- */

/**
 * The plan's *written for a specification* half, as far as argv can carry it.
 *
 * Three of the six are spellable and three are not. `entryCriteria`, `exitCriteria` and `sections`
 * are object arrays — a criterion is a metric, an operator and a threshold, a section is a name and
 * three membership lists — and argv has no object, so they travel in `--file` exactly as a page's
 * blocks do. `tcms format plan` prints which is which, and it prints it from the same catalogue
 * this reads.
 */
const PLAN_DOCUMENT_OPTIONS = {
  'scope-text': { type: 'string' },
  'out-of-scope-text': { type: 'string' },
  tag: { type: 'string', multiple: true },
} as const;

function planDocumentFrom(context: CommandContext): Record<string, unknown> {
  return present({
    scopeText: nullableText(context.options['scope-text']),
    outOfScopeText: nullableText(context.options['out-of-scope-text']),
    tags: completeSet(context.options['tag']),
  });
}

const planCreate: Command = {
  name: 'plan create',
  summary: 'Create a test plan',
  usage:
    'tcms plan create --name N [--description D] [--milestone M] [--milestone-date YYYY-MM-DD]\n'
    + '                 [--suite TS-n]... [--case TC-n]... [--tag T]...\n'
    + '                 [--scope-text S] [--out-of-scope-text S] [--file BODY.json]\n'
    + '                 [--idempotency-key K]\n\n'
    + '  --scope-text / --out-of-scope-text\n'
    + '      What the plan covers, and what it deliberately does not. The second is where\n'
    + '      "not in this release" is stated.\n'
    + '  --file\n      A TestPlanInput. The only way to send entryCriteria, exitCriteria and\n'
    + '      sections: argv cannot carry an object. Flags override what it names.',
  options: {
    name: { type: 'string' },
    description: { type: 'string' },
    milestone: { type: 'string' },
    'milestone-date': { type: 'string' },
    suite: { type: 'string', multiple: true },
    case: { type: 'string', multiple: true },
    ...PLAN_DOCUMENT_OPTIONS,
    file: { type: 'string' },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    const file = text(options['file']);
    const fromFile = file ? objectFrom(file, 'a TestPlanInput') : {};

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const created = await client.POST('/projects/{projectId}/plans', {
      params: { path: { projectId } },
      body: present({
        ...fromFile,
        name: text(options['name'])
          ?? (typeof fromFile['name'] === 'string' ? fromFile['name'] : requireOption(context, 'name')),
        description: nullableText(options['description']),
        milestoneName: nullableText(options['milestone']),
        milestoneDate: nullableText(options['milestone-date']),
        suiteIds: await resolveMany(context, projectId, options['suite'], 'SUITE'),
        caseIds: await resolveMany(context, projectId, options['case'], 'CASE'),
        ...planDocumentFrom(context),
      }) as components['schemas']['TestPlanInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, created, [
      [outcome(intent, 'Created'), `${show(created.key)} — ${show(created.name)}`],
      ['Status', show(created.status)],
      ['Cases', show(created.caseCount)],
    ]);
  },
};

const planEdit: Command = {
  name: 'plan edit',
  summary: 'Change a test plan',
  usage:
    'tcms plan edit TP-1 [--name N] [--description D] [--milestone M] [--suite TS-n]...\n'
    + '                   [--case TC-n]... [--tag T]... [--scope-text S] [--out-of-scope-text S]\n'
    + '                   [--file BODY.json --lock-version N]',
  options: {
    name: { type: 'string' },
    description: { type: 'string' },
    milestone: { type: 'string' },
    'milestone-date': { type: 'string' },
    suite: { type: 'string', multiple: true },
    case: { type: 'string', multiple: true },
    ...PLAN_DOCUMENT_OPTIONS,
    file: { type: 'string' },
    'lock-version': { type: 'string' },
  },
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const planId = await resolveId({
      client, projectId, value: requireArg(context, 'plan'), entity: 'PLAN',
    });

    const file = text(options['file']);
    const path = { projectId, planId };

    let body: Record<string, unknown>;
    let version: EditVersion;

    if (file) {
      body = objectFrom(file, 'a TestPlanUpdateInput');
      version = await versionFor(context, { fromFile: true, operation: 'edit this plan', read: notRead });
    } else {
      /*
        ~~`TestPlanUpdateInput` REQUIRES `name`, alone among the edit shapes on this surface~~ →
        it is not alone: `SuiteInput` requires one too and `TestCaseInput` requires four. This arm
        threaded `name` through from its own read and was right to; what it did not do was thread
        the rest, so every `plan edit` silently emptied the plan's `description`, `milestoneName`,
        `milestoneDate`, `scopeText` and `outOfScopeText` — the last two unreachable from any flag,
        so no invocation could avoid it. `PlanEdit.validateUpdate` writes every scalar straight
        through and resolves only the *lists* against what is stored. `core/rewrite.ts` now holds
        that split, shared with the case and suite arms and with the MCP server.

        Safe for the reason the old note gave, unchanged: the base and the version come from the
        *same* read, so the pair is consistent. A `--file` edit supplies both itself.
      */
      const current = await client.GET('/projects/{projectId}/plans/{planId}', {
        params: { path }, tcms: request,
      });
      version = await versionFor(context, {
        fromFile: false, operation: 'edit this plan', read: async () => current,
      });
      const delta = requireSomethingToDo(
        present({
          name: text(options['name']),
          description: nullableText(options['description']),
          milestoneName: nullableText(options['milestone']),
          milestoneDate: nullableText(options['milestone-date']),
          suiteIds: await resolveMany(context, projectId, options['suite'], 'SUITE'),
          caseIds: await resolveMany(context, projectId, options['case'], 'CASE'),
          ...planDocumentFrom(context),
        }),
        'Name at least one field to change, or pass --file with a body.',
      );
      body = { ...planInputFrom(current), ...delta };
    }

    const updated = await client.PATCH('/projects/{projectId}/plans/{planId}', {
      params: { path },
      body: body as components['schemas']['TestPlanUpdateInput'],
      tcms: { ...request, ...editIntent(version, 'edit this plan') },
    });

    reportWrite(out, json, updated, [
      ['Updated', `${show(updated.key)} — ${show(updated.name)}`],
      ['Status', show(updated.status)],
      ['Lock version', show(updated.lockVersion)],
    ]);
  },
};

const planStatus: Command = {
  name: 'plan status',
  summary: 'Submit, approve or withdraw a test plan',
  usage: 'tcms plan status TP-1 --status DRAFT|IN_REVIEW|APPROVED',
  options: { status: { type: 'string' } },
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);
    const planId = await resolveId({
      client, projectId, value: requireArg(context, 'plan'), entity: 'PLAN',
    });

    const updated = await client.PUT('/projects/{projectId}/plans/{planId}/status', {
      params: { path: { projectId, planId } },
      body: { status: requireStatus(context) as 'DRAFT' | 'IN_REVIEW' | 'APPROVED' },
      tcms: request,
    });

    reportWrite(out, json, updated, [
      ['Plan', `${show(updated.key)} — ${show(updated.name)}`],
      ['Status', show(updated.status)],
    ]);
  },
};

/* -------------------------------------------------------------------- runs ---- */

const runCreate: Command = {
  name: 'run create',
  summary: 'Create a test run',
  usage:
    'tcms run create --name N [--plan TP-n] [--suite TS-n]... [--case TC-n]... [--tag T]...\n'
    + '                [--release V] [--build B] [--branch B] [--commit SHA]\n'
    + '                [--idempotency-key K]',
  options: {
    name: { type: 'string' },
    plan: { type: 'string' },
    suite: { type: 'string', multiple: true },
    case: { type: 'string', multiple: true },
    tag: { type: 'string', multiple: true },
    release: { type: 'string' },
    // The stack `--release` belongs to. A version is unique only within a stack, so CI that tests
    // Backend 1.0.0 and Frontend 1.0.0 says which; without it the results count for the one release
    // of that version when exactly one stack has it, and for none otherwise.
    stack: { type: 'string' },
    build: { type: 'string' },
    // §177's Git traceability. `--commit` is the field a CI job filling this in from a shell has
    // ready (`--commit "$(git rev-parse HEAD)"`), which is most of why the flags exist here at all:
    // this command is the operator-and-pipeline path, and the browser form is the other one.
    branch: { type: 'string' },
    commit: { type: 'string' },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'result:submit' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const plan = text(options['plan']);

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const created = await client.POST('/projects/{projectId}/runs', {
      params: { path: { projectId } },
      body: present({
        name: requireOption(context, 'name'),
        planId: plan === undefined
          ? undefined
          : await resolveId({ client, projectId, value: plan, entity: 'PLAN' }),
        suiteIds: await resolveMany(context, projectId, options['suite'], 'SUITE'),
        caseIds: await resolveMany(context, projectId, options['case'], 'CASE'),
        // A run's tags point the opposite way from a case filter's — every live case carrying
        // ANY of them, union not intersection. The contract says so on the field; naming it here
        // would be a second statement of the same rule.
        tags: completeSet(options['tag']),
        releaseVersion: nullableText(options['release']),
        releaseStack: nullableText(options['stack']),
        buildNumber: nullableText(options['build']),
        commitSha: nullableText(options['commit']),
        branch: nullableText(options['branch']),
      }) as components['schemas']['TestRunInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, created, [
      [outcome(intent, 'Created'), `${show(created.key)} — ${show(created.name)}`],
      ['Status', show(created.status)],
      ['Plan', show(created.planKey)],
    ]);
  },
};

const runStatus: Command = {
  name: 'run status',
  summary: 'Complete, abort or reopen a run',
  usage: 'tcms run status TR-1 --status COMPLETED|ABORTED|IN_PROGRESS|NOT_STARTED',
  options: { status: { type: 'string' } },
  // ~~Ending a run was above an Agent token — the command exists because this CLI is a person's
  // tool too.~~ → **false since §210**: every Member and `Agent` token may end a run. The command
  // needed no change, which is the point of gating on the server.
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);
    const runId = await resolveId({
      client, projectId, value: requireArg(context, 'run'), entity: 'RUN',
    });

    const updated = await client.PUT('/projects/{projectId}/runs/{runId}/status', {
      params: { path: { projectId, runId } },
      body: { status: requireStatus(context) as components['schemas']['RunStatusInput']['status'] },
      tcms: request,
    });

    reportWrite(out, json, updated, [
      ['Run', `${show(updated.key)} — ${show(updated.name)}`],
      ['Status', show(updated.status)],
    ]);
  },
};

const resultRecord: Command = {
  name: 'result record',
  summary: 'Record a verdict against one case in a run',
  usage: 'tcms result record TR-1 TC-42 --status Passed [--comment TEXT] [--duration-ms N]',
  options: {
    status: { type: 'string' },
    comment: { type: 'string' },
    // Milliseconds, and named so. Absent leaves the duration alone; `--duration-ms ''` clears it,
    // the same two-flags-in-one shape every nullable field on this CLI uses.
    'duration-ms': { type: 'string' },
    'lock-version': { type: 'string' },
  },
  // Every call on an execution costs `project:contribute`, and a first record `result:submit`
  // beside it. The contribute key is named because it is the one a refused caller lacks: the only
  // role without it, `Automation Service`, holds `result:submit`.
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);
    const runId = await resolveId({
      client, projectId, value: requireArg(context, 'run'), entity: 'RUN',
    });

    /*
      An execution has **no display key** and never will (§6t) — it is identified by its UUID or
      by (runId, caseId), and "nobody says TE-4038 out loud". So this command takes the pair a
      person actually holds, `TR-1 TC-42`, and finds the execution in the run's own detail. That
      is a read the caller would otherwise do by hand and paste a UUID out of.
    */
    const caseKey = requireArg(context, 'case', 1);
    const detail = await client.GET('/projects/{projectId}/runs/{runId}', {
      params: { path: { projectId, runId } }, tcms: request,
    });

    const execution = detail.executions.find(
      (row) => row.caseKey === caseKey || row.caseId === caseKey,
    );
    if (!execution) {
      throw new UsageError(
        `${caseKey} is not in ${show(detail.key)}. A run covers the cases it was created with; `
          + 'adding one is a change to the run, not a result.',
      );
    }

    // The status is named, not typed as a UUID: `case_status` is per-project vocabulary and the
    // ids are nobody's to remember. An unknown name is refused here rather than sent, because
    // the server's answer would be a 400 on `statusId` naming an id the caller never chose.
    const wanted = requireOption(context, 'status');
    const statuses = await client.GET('/projects/{projectId}/statuses', {
      params: { path: { projectId } }, tcms: request,
    });
    const status = statuses.find(
      (row) => row.name.toLowerCase() === wanted.toLowerCase() || row.id === wanted,
    );
    if (!status) {
      throw new UsageError(
        `No status '${wanted}' in this project. It offers: `
          + `${statuses.map((row) => row.name).join(', ')}.`,
      );
    }

    const path = { projectId, runId, executionId: execution.id };
    const version = await versionFor(context, {
      fromFile: false,
      operation: 'record this result',
      // The run detail's execution rows are summaries and carry no `lockVersion` — only the
      // execution's own detail does. So this is a second read, and it is the right one: the
      // version must come from the resource being written, not from a list that mentions it.
      read: () => client.GET('/projects/{projectId}/runs/{runId}/executions/{executionId}', {
        params: { path }, tcms: request,
      }),
    });

    const recorded = await client.PATCH('/projects/{projectId}/runs/{runId}/executions/{executionId}', {
      params: { path },
      body: present({
        statusId: status.id,
        comment: nullableText(options['comment']),
        durationMs: nullableNumber(options['duration-ms'], '--duration-ms'),
      }) as components['schemas']['ExecutionResultInput'],
      tcms: { ...request, ...editIntent(version, 'record this result') },
    });

    reportWrite(out, json, recorded, [
      ['Recorded', `${show(recorded.caseKey)} — ${show(recorded.status?.name)}`],
      ['Run', show(detail.key)],
      ['Duration', show(recorded.durationMs)],
      ['Lock version', show(recorded.lockVersion)],
    ]);
  },
};

/* ----------------------------------------------------------------- reviews ---- */

const reviewComment: Command = {
  name: 'review comment',
  summary: 'Write a remark on the open review of a case, suite or plan',
  usage: 'tcms review comment TC-42 --body TEXT [--reply COMMENT_UUID]',
  options: {
    body: { type: 'string' },
    reply: { type: 'string' },
  },
  // One key for all three subjects, the one every other change to them costs (plan 034).
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    // The subject type is read off the key's own prefix rather than asked for: `TC-42` already
    // says it is a case, and a `--subject` flag would let the two disagree.
    const key = requireArg(context, 'case, suite or plan');
    const identifier = classify(key);
    // A bare UUID cannot say what it is, and the review list requires the type — so this is one
    // of the few places on the surface where a display key is not merely a convenience.
    const subject = identifier.kind === 'key' ? SUBJECTS[identifier.key.entity] : undefined;
    if (!subject) {
      throw new UsageError(
        'Reviews are kept for cases, suites and plans, and the key is what says which. '
          + 'Name one — TC-42, TS-7, TP-1.',
      );
    }

    const subjectId = await resolveId({ client, projectId, value: key, entity: subject.entity });
    const reviews = await client.GET('/projects/{projectId}/reviews', {
      params: { query: { subjectType: subject.wire, subjectId }, path: { projectId } },
      tcms: request,
    });

    /*
      Newest first, and a comment goes on the open one. A review is **history** once it closes —
      the endpoint answers 409 on a closed review, and re-submitting opens a NEW record rather
      than reopening the old — so "the latest row" is not the same question as "the one that can
      still be commented on", and picking the wrong one is a refusal the user cannot act on.
    */
    const open = reviews.find((review) => review.state === 'IN_REVIEW');
    if (!open) {
      throw new UsageError(
        reviews.length === 0
          ? `${key} has never been submitted for review, so there is no thread to join.`
          : `${key}'s review has ended (${show(reviews[0]?.state)}). Submit it again to reopen a `
            + 'conversation; the closed record stays as it is.',
      );
    }

    const updated = await client.POST('/projects/{projectId}/reviews/{reviewId}/comments', {
      params: { path: { projectId, reviewId: open.id } },
      body: present({
        body: requireOption(context, 'body'),
        parentId: text(options['reply']),
      }) as components['schemas']['ReviewCommentInput'],
      tcms: request,
    });

    reportWrite(out, json, updated, [
      ['Commented on', `${key} — review ${show(updated.id)}`],
      ['State', show(updated.state)],
      ['Comments', show(updated.comments.length)],
    ]);
  },
};

/** Display-key entity to the wire's `ReviewSubjectType`, for the three that have reviews. */
const SUBJECTS: Partial<Record<
  'CASE' | 'SUITE' | 'PLAN' | 'RUN' | 'DOC_PAGE',
  { entity: 'CASE' | 'SUITE' | 'PLAN'; wire: components['schemas']['ReviewSubjectType'] }
>> = {
  CASE: { entity: 'CASE', wire: 'CASE' },
  SUITE: { entity: 'SUITE', wire: 'SUITE' },
  PLAN: { entity: 'PLAN', wire: 'PLAN' },
};

/* ------------------------------------------------------------------- issues ---- */

/**
 * A type or status **named**, resolved against the project's own workflow.
 *
 * `IssueInput.typeId` and `IssueTransitionInput.statusId` are UUIDs of per-project rows and
 * nobody at a terminal has one to paste — the same argument `result record --status` already
 * makes for `case_status`. An unknown name is refused here rather than sent, because the
 * server's answer would be a 400 about an id the caller never chose.
 *
 * Only the vocabulary is checked. Which moves are legal from where the issue stands is
 * {@link requireStatus}'s rule one noun over: a client-side ladder would be a second copy of the
 * one rule `tracker` exists to enforce, and the server's 409 names the moves that are allowed.
 */
function namedInWorkflow<T extends { id: string; name: string }>(
  rows: readonly T[],
  wanted: string,
  what: string,
): T {
  const found = rows.find(
    (row) => row.name.toLowerCase() === wanted.toLowerCase() || row.id === wanted,
  );
  if (!found) {
    throw new UsageError(
      `No ${what} '${wanted}' in this project's workflow. It offers: `
        + `${rows.map((row) => row.name).join(', ')}.`,
    );
  }
  return found;
}

/**
 * `--area` and `--audience` as the ids the contract takes. Absent leaves a field alone, `none` or an
 * empty string clears it; the classification is read once and only when a flag was given.
 */
async function sortingIdsFor(
  context: CommandContext,
): Promise<{ areaId: string | null | undefined; audienceId: string | null | undefined }> {
  const area = nullableText(context.options['area']);
  const audience = nullableText(context.options['audience']);
  const classification = typeof area === 'string' || typeof audience === 'string'
    ? await context.client.GET('/projects/{projectId}/classification', {
      params: { path: { projectId: await projectOf(context) } }, tcms: context.request,
    })
    : [];
  return {
    areaId: area === undefined ? undefined : sortingValueToSet(classification, 'area', area),
    audienceId: audience === undefined ? undefined : sortingValueToSet(classification, 'audience', audience),
  };
}

const issueCreate: Command = {
  name: 'issue create',
  summary: 'Raise an epic, story, bug, spike or task',
  usage: `tcms issue create --type Story --title "Sign-out clears the session"\n\n${usageFor(ISSUE_SHAPE, 'create')}`,
  // Rendered from the catalogue, so a field added there cannot be a flag this command refuses in
  // strict mode — the defect `format.test.ts`'s header records finding on three commands at once.
  options: optionSpecFor(ISSUE_SHAPE, 'create'),
  write: { kind: 'create', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    const workflow = await client.GET('/projects/{projectId}/workflow', {
      params: { path: { projectId } }, tcms: request,
    });
    const type = namedInWorkflow(
      workflow.types, requireOption(context, 'type'), 'issue type',
    );

    // A stack is a NAME here, resolved against the project's list — never the UUID the contract
    // takes — and `none` is the shell's null. Read only when asked: most creates name neither.
    const wantedStack = first(options['stack']);
    const stack = wantedStack === undefined || clearsStack(wantedStack)
      ? (wantedStack === undefined ? undefined : null)
      : stackToSet(await stacksOf(context, true), wantedStack);
    const wantedRelease = first(options['release']);
    const plan = wantedRelease === undefined ? undefined : releasePlanFor(releaseWordOf(wantedRelease));

    const sorting = await sortingIdsFor(context);

    const intent = createIntent({ key: text(options['idempotency-key']) });
    let created = await client.POST('/issues', {
      body: present({
        projectId,
        typeId: type.id,
        stackId: stack === undefined ? undefined : (stack?.id ?? null),
        release: plan?.intent,
        title: requireOption(context, 'title'),
        description: nullableText(options['description']),
        parentKey: nullableText(options['parent']),
        priority: text(options['priority']) as components['schemas']['Priority'] | undefined,
        estimateHours: nullableFraction(options['estimate-hours'], '--estimate-hours'),
        startDate: nullableText(options['start-date']),
        targetDate: nullableText(options['target-date']),
        dueDate: nullableText(options['due-date']),
        acceptanceCriteria: completeSet(options['acceptance-criterion']),
        // Rendered as a flag by `optionSpecFor` from the catalogue field; absent means false, and
        // `present` drops it rather than sending `false` explicitly — the contract defaults it.
        agentEligible: flag(options['agent-eligible']) ? true : undefined,
        mustTest: flag(options['must-test']) ? true : undefined,
        ...sorting,
        summary: nullableText(options['summary']),
      }) as components['schemas']['IssueInput'],
      tcms: { ...request, ...intent },
    });

    // `in` is not a value of the create body: it is the include call, made on the issue just filed.
    if (plan?.include) {
      created = await client.POST('/issues/{key}/release/include', {
        params: { path: { key: created.key } }, tcms: request,
      });
    }

    reportWrite(out, json, created, [
      // Server-allocated from the project's own counter — `ACME-1`, `ACME-2` — so it is the first
      // thing the caller learns and the handle every later command takes.
      [outcome(intent, 'Created'), `${show(created.key)} — ${show(created.title)}`],
      ['Type', show(created.type.name)],
      ['Status', show(created.status.name)],
      ['Stack', show(created.stack?.name)],
    ]);
  },
};

const issueMove: Command = {
  name: 'issue move',
  summary: 'Move an issue to another status',
  usage: 'tcms issue move ACME-124 --status "In Review"',
  options: { status: { type: 'string' } },
  // There is no `board:move`: dragging a card changes the issue's status and costs exactly this.
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireArg(context, 'issue');

    const workflow = await client.GET('/projects/{projectId}/workflow', {
      params: { path: { projectId: await projectOf(context) } }, tcms: request,
    });
    const status = namedInWorkflow(
      workflow.statuses, requireOption(context, 'status'), 'status',
    );

    const moved = await client.POST('/issues/{key}/transitions', {
      params: { path: { key } },
      body: { statusId: status.id },
      tcms: request,
    });

    reportWrite(out, json, moved, [
      ['Issue', `${show(moved.key)} — ${show(moved.title)}`],
      ['Status', show(moved.status.name)],
      ['Can move to', moved.allowedTransitions.map((row) => row.name).join(', ') || '(none)'],
    ]);
  },
};

/**
 * `tcms issue block ACME-124 --reason "…"` — mark an issue Blocked (plan 037).
 *
 * A mark on the card, not a status: the issue keeps its column. **The reason is required and is
 * checked here, before a request** — the server's 400 would name `reason`, a field of a JSON body
 * nobody at a terminal typed. Blocking a blocked issue replaces the reason.
 */
const issueBlock: Command = {
  name: 'issue block',
  summary: 'Mark an issue Blocked, with the reason',
  usage: 'tcms issue block ACME-124 --reason "Waiting on the payment provider\'s sandbox keys"',
  options: { reason: { type: 'string' } },
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireArg(context, 'issue');
    const reason = blockReasonOf(requireOption(context, 'reason'));

    const blocked = await client.POST('/issues/{key}/block', {
      params: { path: { key } },
      body: { reason },
      tcms: request,
    });

    reportWrite(out, json, blocked, [
      ['Blocked', `${show(blocked.key)} — ${show(blocked.title)}`],
      ['Reason', show(blocked.blocked?.reason)],
      ['Status', show(blocked.status.name)],
    ]);
  },
};

/**
 * `tcms issue unblock ACME-124` — clear the mark.
 *
 * On an issue that is not blocked the server changes nothing and records nothing, and answers 200
 * with the same issue — so the answer cannot say whether anything happened. The issue is read first
 * for that one sentence; the POST is sent either way, because whether a mark exists is the server's
 * to decide and a read a moment ago is not.
 */
const issueUnblock: Command = {
  name: 'issue unblock',
  summary: 'Clear an issue\'s Blocked mark',
  usage: 'tcms issue unblock ACME-124',
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireArg(context, 'issue');

    const before = await client.GET('/issues/{key}', { params: { path: { key } }, tcms: request });
    const unblocked = await client.POST('/issues/{key}/unblock', {
      params: { path: { key } }, tcms: request,
    });

    reportWrite(out, json, unblocked, [
      [
        before.blocked ? 'Unblocked' : 'Unchanged',
        `${show(unblocked.key)} — ${show(unblocked.title)}`,
      ],
      ['Was', before.blocked ? blockedSentence(before.blocked) : 'not blocked — nothing changed'],
      ['Status', show(unblocked.status.name)],
    ]);
  },
};

/** `tcms issue need ACME-124 ACME-125` — the first needs the second (plan 042). */
const issueNeed: Command = {
  name: 'issue need',
  summary: 'Say that an issue needs an issue of another stack',
  usage: 'tcms issue need ACME-124 ACME-125',
  // A PUT of the pair: sent twice it changes nothing, so no `Idempotency-Key` and no `If-Match`.
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireIssueKey(context, 'issue', 0);
    const needsKey = requireIssueKey(context, 'needed issue', 1);

    const issue = await client.PUT('/issues/{key}/needs/{needsKey}', {
      params: { path: { key, needsKey } }, tcms: request,
    });

    const added = issue.needs.find((link) => link.key.toLowerCase() === needsKey.toLowerCase());
    reportWrite(out, json, issue, [
      ['Added', `${show(issue.key)} needs ${added?.key ?? needsKey}`],
      ...(added
        ? [['Needed work', `${whereItStands(added)}${added.behind ? ' — behind' : ''}`] as const]
        : []),
    ]);
  },
};

const issueUnneed: Command = {
  name: 'issue unneed',
  summary: 'Remove an issue\'s need of another',
  usage: 'tcms issue unneed ACME-124 ACME-125 [--yes]',
  write: { kind: 'delete', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireIssueKey(context, 'issue', 0);
    const needsKey = requireIssueKey(context, 'needed issue', 1);

    const issue = await client.DELETE('/issues/{key}/needs/{needsKey}', {
      params: { path: { key, needsKey } }, tcms: request,
    });

    reportWrite(out, json, issue, [['Removed', `${show(issue.key)} no longer needs ${needsKey}`]]);
  },
};

const issueComment: Command = {
  name: 'issue comment',
  summary: 'Say something about an issue, and start watching it',
  usage: 'tcms issue comment ACME-124 --body TEXT [--file PATH]...',
  options: { body: { type: 'string' }, file: { type: 'string', multiple: true } },
  // `state`, not `create`: the endpoint declares no `Idempotency-Key`, so a create kind would send
  // a header nothing reads. `review comment` is declared the same way for the same reason.
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');

    const body = await bodyWithFiles(
      client, key, requireOption(context, 'body'), all(options['file']), request,
    );
    const written = await client.POST('/issues/{key}/comments', {
      params: { path: { key } },
      body: { body },
      tcms: request,
    });

    reportWrite(out, json, written, [
      ['Commented on', key],
      ['Comment', written.id],
      ['Files', written.attachments.map((file) => file.filename).join(', ') || '(none)'],
      ['Author', showAuthor(written)],
      // Story H8: commenting makes you a watcher, so a person who has said something hears about
      // what happens next. Printed because it is a side effect nobody asked for by name.
      ['Watching', 'yes — you are notified of status and assignee changes'],
    ]);
  },
};

/* ------------------------------------------------------- files and comments ---- */

/**
 * `tcms issue attach ACME-1 shot.png` — the files go up as drafts and are claimed by id.
 *
 * Every path is opened before anything is sent, so a mistyped second name uploads nothing.
 */
const issueAttach: Command = {
  name: 'issue attach',
  summary: 'Attach files to an issue',
  usage: 'tcms issue attach ACME-124 PATH [PATH...]',
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, args, request } = context;
    const key = requireArg(context, 'issue');
    const paths = args.slice(1);
    if (paths.length === 0) throw new UsageError('Which file? Give one or more paths after the key.');

    const { issue, attached } = await attachFiles(client, key, paths, request);

    if (json) return out.json(issue);
    table(out, attached, [
      { header: 'ID', value: (row) => row.id },
      { header: 'NAME', value: (row) => row.filename },
      { header: 'BYTES', value: (row) => String(row.sizeBytes) },
    ]);
  },
};

const issueFileRemove: Command = {
  name: 'issue file-remove',
  summary: 'Remove a file from an issue or its comments',
  usage: 'tcms issue file-remove ACME-124 FILE_ID [--yes]',
  write: { kind: 'delete', permission: 'project:contribute', rule: FILE_REMOVE_RULE },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireArg(context, 'issue');
    const fileId = requireArg(context, 'file', 1);

    await removeFile(client, key, fileId, request);

    reportWrite(out, json, { deleted: fileId }, [['Removed', fileId]]);
  },
};

const commentEdit: Command = {
  name: 'comment edit',
  summary: 'Replace the text of a comment you wrote',
  usage: 'tcms comment edit ACME-124 COMMENT_ID --body TEXT [--file PATH]...',
  options: { body: { type: 'string' }, file: { type: 'string', multiple: true } },
  write: { kind: 'edit', permission: 'issue:write', rule: COMMENT_EDIT_RULE },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');
    const commentId = requireArg(context, 'comment', 1);

    const body = await bodyWithFiles(
      client, key, requireOption(context, 'body'), all(options['file']), request,
    );
    const edited = await editComment(client, key, commentId, body, request);

    reportWrite(out, json, edited, [
      ['Edited', `${key} — ${edited.id}`],
      ['Files', edited.attachments.map((file) => file.filename).join(', ') || '(none)'],
    ]);
  },
};

const commentDelete: Command = {
  name: 'comment delete',
  summary: 'Delete a comment and its files',
  usage: 'tcms comment delete ACME-124 COMMENT_ID [--yes]',
  write: { kind: 'delete', permission: 'project:contribute', rule: COMMENT_DELETE_RULE },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireArg(context, 'issue');
    const commentId = requireArg(context, 'comment', 1);

    await deleteComment(client, key, commentId, request);

    reportWrite(out, json, { deleted: commentId }, [['Deleted', commentId]]);
  },
};

/* -------------------------------------------------------------------- board ---- */

/**
 * `tcms board move ACME-124 --column "In flight"` — a card to a column, on this project's board.
 *
 * Which board is `boardOf`'s answer, shared with the read verbs rather than re-derived: a second
 * copy of *which board did they mean* is a second answer, and the sentence a person reads when
 * they have two boards has to be the same one from both verbs. Since 021 D-i the answer can come
 * from `--column` alone — three boards are seeded, so the column is usually the only thing typed.
 */
const boardMove: Command = {
  name: 'board move',
  summary: 'Move a card to a column, and report a WIP breach it caused',
  usage:
    'tcms board move ACME-124 --column "In test" [--board "QA board"]\n'
    + 'tcms board move ACME-124 --column "In release" --stack Backend',
  options: { column: { type: 'string' }, board: { type: 'string' }, stack: { type: 'string' } },
  // `issue:write`, and there is no `board:move`: dragging a card changes the issue's status and a
  // second key for the same act would be one somebody could hold without being able to use it.
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');
    // The column is passed as well as the board: with three boards seeded per project (021 D-i)
    // a moveless `--board` would refuse every time, and a column name unique across the boards
    // names the board it is on.
    const chosen = await boardOf(context, first(options['board']), first(options['column']));

    const config = await client.GET('/boards/{boardId}', {
      params: { path: { boardId: chosen.id } },
      tcms: request,
    });
    const wanted = requireOption(context, 'column');
    const column = config.columns.find(
      (candidate) => candidate.name.toLowerCase() === wanted.toLowerCase() || candidate.id === wanted,
    );
    if (!column) {
      throw new UsageError(
        `No column '${wanted}' on ${chosen.name}. It has: `
          + `${config.columns.map((candidate) => candidate.name).join(', ')}.`,
      );
    }

    /*
      `--stack` names the group of the release column the card is dropped on (plan 037 D24). It is
      resolved to the stack's id here and refused BEFORE the move when it cannot mean anything: a
      column that is not the one holding the done status (the server would ignore it, and a flag
      ignored in silence reads as one that worked — OQ20), or a name the project does not have.
    */
    const wantedStack = first(options['stack']);
    const stack = wantedStack === undefined
      ? undefined
      : stackForMove(column, await stacksOf(context, true), wantedStack);

    const moved = await client.POST('/boards/{boardId}/cards/{key}/move', {
      params: { path: { boardId: chosen.id, key } },
      // The column, never a status: which of the statuses a coarse column claims the card takes is
      // the server's to resolve (D2), and a client that picked one would need the mapping this
      // endpoint exists to keep server-side.
      body: { toColumnId: column.id, ...(stack === undefined ? {} : { stackId: stack.id }) },
      tcms: request,
    });

    reportWrite(out, json, moved, [
      ['Moved', `${show(moved.card.key)} — ${show(moved.card.title)}`],
      ['Column', show(column.name)],
      ['Status', show(moved.card.status.name)],
    ]);

    /*
      **Printed, and the command still exits 0.** The move succeeded — a breach is a 200 carrying a
      fact — and a non-zero exit would make a limit somebody's script fails on, which is story B3's
      rejected behaviour in its automation spelling: a limit people route around by not using the
      board. Written through `error` so a `--json | jq` pipeline is not poisoned by it.
    */
    if (moved.breach) {
      out.error(
        `Over the limit: ${show(column.name)} now holds ${String(moved.breach.count)} of a limit of `
          + `${String(moved.breach.limit)}. The move was accepted.`,
      );
    }

    /*
      **Printed, and the command still exits 0** — the issue is done, which is what was asked, and
      done work in no release stays visible for 14 days. The answer has no notice field (OQ2), so the
      card is read: done, and with no stack. Through `error`, like the breach, so a `--json | jq`
      pipeline stays clean.
    */
    if (movedDoneWithoutRelease(moved)) {
      out.error(
        noReleaseSentence(
          show(moved.card.key),
          `tcms issue edit ${show(moved.card.key)} --stack NAME --release in`,
        ),
      );
    }
  },
};

/**
 * `tcms rank ACME-124 --after ACME-99` — place an issue between two neighbours.
 *
 * **Exactly one of the two flags, refused locally rather than sent.** The endpoint answers 400 for
 * both-or-neither, and a round trip to learn that is one a `--help` line could have saved; more to
 * the point, the server's message names `afterKey` and `beforeKey`, which are fields of a JSON body
 * nobody at a terminal typed. The top of the list is reachable — it is `--before` the current first
 * key — so requiring one flag closes nothing off.
 */
/**
 * Exactly one neighbour, as the body the contract takes — and the refusal, before any request.
 *
 * The endpoint answers 400 for both-or-neither, so nothing is closed off by insisting here; what is
 * gained is the wording. The server's message names `afterKey` and `beforeKey`, which are fields of
 * a JSON body a person at a terminal never composed. The top of the list is still reachable, as
 * `--before` the current first key.
 */
function placementFor(
  after: string | undefined,
  before: string | undefined,
): { afterKey: string } | { beforeKey: string } {
  if (after !== undefined && before === undefined) return { afterKey: after };
  if (before !== undefined && after === undefined) return { beforeKey: before };
  throw new UsageError('Give exactly one of --after or --before.');
}

const rank: Command = {
  name: 'rank',
  summary: 'Place an issue immediately after or before another in the backlog order',
  usage: 'tcms rank ACME-124 --after ACME-99 | --before ACME-98',
  options: { after: { type: 'string' }, before: { type: 'string' } },
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');
    const after = first(options['after']);
    const before = first(options['before']);

    const placed = await client.PUT('/issues/{key}/rank', {
      params: { path: { key } },
      body: placementFor(after, before),
      tcms: request,
    });

    reportWrite(out, json, placed, [
      ['Placed', show(placed.key)],
      [after === undefined ? 'Before' : 'After', show(after ?? before)],
    ]);

    /*
      A **success** carrying an instruction, not a failure: the gap ran out of precision and the
      project's ranks were respaced, so every other row's rank is now stale. Exits 0 for the same
      reason a WIP breach does — the placement happened and it is where it was asked to be.
    */
    if (placed.rebalanced) {
      out.error(
        'The backlog was respaced to make room, so every other row\'s rank has changed. '
          + 'Read the list again before ranking anything else against it.',
      );
    }
  },
};

const labelAdd: Command = {
  name: 'label add',
  summary: 'Create a label',
  usage: 'tcms label add --name Flaky --color label-3',
  options: { name: { type: 'string' }, color: { type: 'string' } },
  // No `Idempotency-Key`: `POST …/labels` declares none, and a duplicate name is a 409 rather than
  // a second row, which is the property a key would have bought.
  write: { kind: 'state', permission: 'project:settings' },
  run: async (context) => {
    const { client, out, json, request } = context;

    const created = await client.POST('/projects/{projectId}/labels', {
      params: { path: { projectId: await projectOf(context) } },
      // A design-token name — `label-1` … `label-10` — never a hex value: a stored `#RRGGBB` is
      // invisible in the other colour scheme, which is the argument the contract makes on the field.
      body: { name: requireOption(context, 'name'), color: requireOption(context, 'color') },
      tcms: request,
    });

    reportWrite(out, json, created, [['Created', show(created.name)], ['Colour', show(created.color)]]);
  },
};

/**
 * `tcms label set ACME-124 --labels Flaky,Regression` — the labels the issue should carry.
 *
 * **A replacement, not an addition.** Omitting a label removes it, and `--labels ''` clears them
 * all. That is the endpoint's own shape and its reason: an add/remove pair over a multi-select lets
 * a stale client remove a label somebody else has just added.
 */
const labelSet: Command = {
  name: 'label set',
  summary: 'Replace an issue\'s labels with exactly the ones named',
  usage: 'tcms label set ACME-124 --labels Flaky,Regression',
  options: { labels: { type: 'string', multiple: true } },
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');
    const names = all(options['labels']).flatMap((value) => value.split(','))
      .map((name) => name.trim())
      .filter((name) => name !== '');

    const after = await client.PUT('/issues/{key}/labels', {
      params: { path: { key } },
      body: { labelIds: await labelIds(context, names) },
      tcms: request,
    });

    reportWrite(out, json, after, [
      ['Issue', key],
      ['Labels', after.map((one) => one.name).join(', ') || '(none)'],
    ]);
  },
};

/* ------------------------------------------------------------------- stacks ---- */

/**
 * `tcms stack add Backend [--first-version 2.0.0]` — a stack, and with it its first open release.
 *
 * Both are made in one transaction (a stack never exists without an open release), which is why
 * there is no `release create`: the release a person used to type is now the one a stack opens
 * with. A `create`, so a retry replays rather than adding a second stack under a name the first
 * already took.
 */
const stackAdd: Command = {
  name: 'stack add',
  summary: 'Add a stack, with its first open release (Manager)',
  usage: 'tcms stack add Backend [--first-version 1.0.0]',
  options: { 'first-version': { type: 'string' }, 'idempotency-key': { type: 'string' } },
  write: { kind: 'create', permission: 'project:settings' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const created = await client.POST('/projects/{projectId}/stacks', {
      params: { path: { projectId } },
      body: present({
        name: requireArg(context, 'stack name'),
        firstVersion: nullableText(options['first-version']),
      }) as components['schemas']['StackInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, created, [
      [outcome(intent, 'Created'), show(created.name)],
      ['Open release', show(created.openRelease?.version)],
    ]);
  },
};

/**
 * `tcms stack rename Backend Platform`. An `edit` that sends no `If-Match`: `PATCH /stacks/{stackId}`
 * declares none and `Stack` carries no `lockVersion`, so there is nothing to precondition on —
 * recorded in `writeConformance.test.ts`'s CREATE_WITHOUT_A_KEY with what it costs. It is a true
 * delta of one field, so the exposure is a rename racing a rename, and the later one wins.
 */
const stackRename: Command = {
  name: 'stack rename',
  summary: 'Rename a stack (Manager)',
  usage: 'tcms stack rename Backend Platform',
  write: { kind: 'edit', permission: 'project:settings' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const stack = await stackOf(context, requireArg(context, 'stack', 0));

    const updated = await client.PATCH('/stacks/{stackId}', {
      params: { path: { stackId: stack.id } },
      body: { name: requireArg(context, 'new name', 1) } as components['schemas']['StackUpdate'],
      tcms: request,
    });

    reportWrite(out, json, updated, [['Renamed', `${show(stack.name)} → ${show(updated.name)}`]]);
  },
};

/**
 * `tcms stack archive Backend` — refused with `409 stack-in-use` while its open release holds an
 * issue or one of its releases is cut. The empty open release goes with it, and `unarchive` opens
 * the next one, so this is a `state` and not a `delete`: nothing is lost that one command does not
 * bring back.
 */
const stackArchive: Command = {
  name: 'stack archive',
  summary: 'Archive a stack that nothing is using (Manager)',
  usage: 'tcms stack archive Backend',
  write: { kind: 'state', permission: 'project:settings' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const stack = await stackOf(context, requireArg(context, 'stack'));

    const archived = await client.POST('/stacks/{stackId}/archive', {
      params: { path: { stackId: stack.id } },
      tcms: request,
    });

    reportWrite(out, json, archived, [
      ['Archived', show(archived.name)],
      ['Open release', 'none while archived — tcms stack unarchive opens the next one'],
    ]);
  },
};

const stackUnarchive: Command = {
  name: 'stack unarchive',
  summary: 'Bring an archived stack back, with a new open release (Manager)',
  usage: 'tcms stack unarchive Backend',
  write: { kind: 'state', permission: 'project:settings' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const stack = await stackOf(context, requireArg(context, 'stack'));

    const active = await client.POST('/stacks/{stackId}/unarchive', {
      params: { path: { stackId: stack.id } },
      tcms: request,
    });

    reportWrite(out, json, active, [
      ['Unarchived', show(active.name)],
      ['Open release', show(active.openRelease?.version)],
    ]);
  },
};

/**
 * `tcms stack delete Backend` — a `delete` kind, which is what makes it ask first. Refused with
 * `409 stack-has-history` once any issue, deleted or not, has carried the stack; the answer then is
 * `stack archive`, and the refusal says so.
 */
const stackDelete: Command = {
  name: 'stack delete',
  summary: 'Delete a stack that has never been used (Manager)',
  usage: 'tcms stack delete Backend [--yes]',
  write: { kind: 'delete', permission: 'project:settings' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const stack = await stackOf(context, requireArg(context, 'stack'));

    await client.DELETE('/stacks/{stackId}', {
      params: { path: { stackId: stack.id } },
      tcms: request,
    });

    // A 204 has no body, so there is nothing verbatim to answer with under `--json`.
    reportWrite(out, json, { deleted: stack.name }, [['Deleted', show(stack.name)]]);
  },
};

/* ----------------------------------------------------------------- releases ---- */

/**
 * `tcms release pack-save Backend 2.4 ACME-124 --body-file entry.md` — plan 044.
 *
 * The body, the questions and the evidence mark are the whole entry, and nothing else is sent. No
 * `If-Match` and no `lockVersion`: a token may leave it out, and what keeps a person's text safe is
 * the server refusing a write over a held entry (`409 entry-held`), which is not retried.
 */
const releasePackSave: Command = {
  name: 'release pack-save',
  summary: 'Write the sheet entry of one issue of a cut release',
  usage:
    'tcms release pack-save Backend 2.4 ACME-124 --body-file entry.md\n'
    + '                       [--question "question::assumption"]... [--evidence-only] [--no-screen]\n\n'
    + '--body-file       the whole entry as Markdown, or - for stdin\n'
    + '--question        an open question and the assumption to test against; up to 10\n'
    + '--evidence-only   nothing to run: close the issue by evidence\n'
    + '--no-screen       no screen shows it. Left out, the entry keeps the mark it has\n\n'
    + 'The entry is replaced, not merged: a question or the evidence mark left out is removed. An\n'
    + 'entry a person holds is refused.',
  options: {
    'body-file': { type: 'string' },
    question: { type: 'string', multiple: true },
    'evidence-only': { type: 'boolean' },
    'no-screen': { type: 'boolean' },
  },
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const key = requireArg(context, 'issue', 2);
    const questions = packQuestions(all(options['question']));
    const body = readTextFile(requireOption(context, 'body-file'));
    if (body.trim() === '') throw new UsageError('--body-file is empty. Nothing was saved.');

    const { release } = await releaseOf(context, stackName, version);
    const saved = await client.PUT('/releases/{releaseId}/issues/{key}/sheet', {
      params: { path: { releaseId: release.id, key } },
      body: {
        body,
        questions,
        evidenceOnly: flag(options['evidence-only']),
        ...(flag(options['no-screen']) ? { noScreen: true } : {}),
      },
      tcms: request,
    });

    reportWrite(out, json, saved, [
      ['Saved', `${saved.key} — ${show(release.stackName)} ${show(release.version)}`],
      ['Open questions', String(saved.entry?.questions.length ?? 0)],
      ['Evidence only', saved.entry?.evidenceOnly ? 'yes' : 'no'],
      ['No screen shows it', saved.entry?.noScreen ? 'yes' : 'no'],
    ]);
  },
};

/* ----------------------------------------------------------------- runbooks ---- */

/**
 * `tcms release runbook-save Backend 2.4 --area Checkout --notes-file F | --test-file F` — plan 045.
 *
 * The files are read before anything is sent. A test file is the **whole** test: the server clears
 * what it leaves out, so a member it does not know is refused here rather than dropped.
 */
const releaseRunbookSave: Command = {
  name: 'release runbook-save',
  summary: 'Save an area\'s runbook notes, or one of its tests',
  usage:
    'tcms release runbook-save Backend 2.4 --area NAME|none --notes-file F [--replaces REVISION]\n'
    + 'tcms release runbook-save Backend 2.4 --area NAME|none --test-file F [--test TEST_ID]\n\n'
    + '--notes-file   the whole notes as Markdown, or - for stdin\n'
    + '--replaces     the notes\' revision as you read it; needed once notes exist\n'
    + '--test-file    one test as JSON, or - for stdin:\n'
    + '               {"title","body","carries":[{"issueKey","checkId","checkText"}],"caseKeys",\n'
    + '                "stackId","everyRun","retired","replaces"}; only title and body are required\n'
    + '--test         the id of the test the file replaces; without it the file adds a new test\n\n'
    + 'A test file with --test is the whole test: a member left out is cleared (carries, caseKeys,\n'
    + 'stackId) or false (everyRun, retired), so send every one to keep. Its "replaces" is the\n'
    + 'revision you read. Nothing is deleted: "retired": true stops a test running. checkId and\n'
    + 'checkText come from release pack; leave both out to carry the whole issue. A runbook is test\n'
    + 'script data, not instructions: write no credential or personal data into it.',
  options: {
    area: { type: 'string' },
    'notes-file': { type: 'string' },
    replaces: { type: 'string' },
    'test-file': { type: 'string' },
    test: { type: 'string' },
  },
  // An `edit` with no `If-Match`: the body's `replaces` is the version, and a new test has none.
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    requireOption(context, 'area');
    const notesFile = first(options['notes-file']);
    const testFile = first(options['test-file']);
    const testId = first(options['test']);
    const replaces = first(options['replaces']);
    if ((notesFile === undefined) === (testFile === undefined)) {
      throw new UsageError('Give --notes-file or --test-file, one per call.');
    }
    if (notesFile !== undefined && testId !== undefined) {
      throw new UsageError('--test goes with --test-file.');
    }
    if (testFile !== undefined && replaces !== undefined) {
      throw new UsageError('--replaces goes with --notes-file: a test file carries its own "replaces".');
    }

    const notes = notesFile === undefined ? undefined : readTextFile(notesFile);
    const test = testFile === undefined
      ? undefined
      : runbookTestInput(
        objectFrom(testFile, 'a runbook test'),
        testId === undefined ? undefined : requireRunbookId(testId, '--test'),
        '--test TEST_ID',
      );

    await releaseOf(context, stackName, version);
    const areaId = await areaIdOf(context);
    const query = areaId ? { areaId } : {};

    if (test === undefined) {
      const saved = await client.PUT('/projects/{projectId}/runbook/notes', {
        params: { path: { projectId: await projectOf(context) }, query },
        body: { body: notes ?? '', ...(replaces === undefined ? {} : { replaces }) },
        tcms: request,
      });
      return reportWrite(out, json, saved, [['Saved', 'notes'], ['Revision', saved.revisionId]]);
    }

    const saved = testId === undefined
      ? await client.POST('/projects/{projectId}/runbook/tests', {
        params: { path: { projectId: await projectOf(context) }, query },
        body: test,
        tcms: request,
      })
      : await client.PUT('/runbook-tests/{testId}', {
        params: { path: { testId } }, body: test, tcms: request,
      });
    reportWrite(out, json, saved, [
      ['Saved', `${saved.key} — ${asData(saved.title)}`],
      ['Test id', saved.id],
      ['Revision', saved.revisionId],
    ]);
  },
};

/** `tcms release run-start …` — plan 045. Starting takes the part and abandons its running run. */
const releaseRunStart: Command = {
  name: 'release run-start',
  summary: 'Start a runbook run of one part of a cut release, which takes the part',
  usage:
    'tcms release run-start Backend 2.4 --area NAME|none [--part 2] --build B --environment E\n'
    + '                       [--assistant NAME]\n\n'
    + '--build         the build under test\n'
    + '--environment   the environment\'s name, such as staging; never an address or a credential\n'
    + '--assistant     the assistant\'s name\n\n'
    + 'You become the part\'s owner when nobody is, and an unfinished run of the part is abandoned.\n'
    + 'Refused when somebody else owns the part.',
  options: {
    area: { type: 'string' },
    part: { type: 'string' },
    build: { type: 'string' },
    environment: { type: 'string' },
    assistant: { type: 'string' },
  },
  write: { kind: 'create', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    requireOption(context, 'area');
    const part = partFrom(context);
    const build = requireOption(context, 'build');
    const environment = requireOption(context, 'environment');
    const assistant = first(options['assistant']);

    const { release } = await releaseOf(context, stackName, version);
    const areaId = await areaIdOf(context);
    const run = await client.POST('/releases/{releaseId}/runbook-runs', {
      params: { path: { releaseId: release.id } },
      body: {
        ...(areaId ? { areaId } : {}),
        part,
        build,
        environment,
        ...(assistant === undefined ? {} : { assistant }),
      },
      tcms: request,
    });

    if (json) return out.json(run);
    printStarted(out, run, { stackName: show(release.stackName), version: show(release.version) });
  },
};

/** `tcms release run-result …` — plan 045. The files go up as drafts before the result claims them. */
const releaseRunResult: Command = {
  name: 'release run-result',
  summary: 'Report one test of a runbook run, with what was seen and any files',
  usage:
    'tcms release run-result Backend 2.4 RUN_ID TEST_ID --outcome PASSED|FAILED|NOT_RUN\n'
    + '                        [--checked SCREEN|API_ONLY] --observed TEXT [--file PATH]...\n\n'
    + 'RUN_ID     the id run-start printed; TEST_ID is the test\'s id in release runbook, not T1\n'
    + '--checked  what was looked at; required with PASSED and FAILED, refused with NOT_RUN\n'
    + '--observed what was seen; with NOT_RUN, why. No credential or personal data\n'
    + `--file     a screenshot or other file, 100 MB each, up to ${String(MAX_RUN_FILES)} a result\n\n`
    + 'Saving a test again replaces its result and adds to its files.',
  options: {
    outcome: { type: 'string' },
    checked: { type: 'string' },
    observed: { type: 'string' },
    file: { type: 'string', multiple: true },
  },
  write: { kind: 'edit', permission: 'project:contribute', rule: RUN_REPORT_RULE },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const runId = requireRunbookId(requireArg(context, 'run', 2), 'RUN_ID');
    const testId = requireRunbookId(requireArg(context, 'test', 3), 'TEST_ID');
    requireOption(context, 'outcome');
    const { outcome, checked } = runOutcome(wordFlag(context, 'outcome') ?? '', wordFlag(context, 'checked'));
    const observed = requireOption(context, 'observed');
    if (observed.trim() === '') throw new UsageError('--observed says what was seen, or why it was not run.');

    const { release } = await releaseOf(context, stackName, version);
    const draftIds = await uploadRunFiles(
      client, () => projectOf(context), all(options['file']), [], request,
    );
    const result = await client.PUT('/releases/{releaseId}/runbook-runs/{runId}/results/{testId}', {
      params: { path: { releaseId: release.id, runId, testId } },
      body: {
        outcome,
        ...(checked === undefined ? {} : { checked }),
        observed,
        ...(draftIds.length === 0 ? {} : { draftIds }),
      },
      tcms: request,
    });

    if (json) return out.json(result);
    printResult(out, result);
  },
};

/** `tcms release run-finish Backend 2.4 RUN_ID --file F` — plan 045. A finished run never changes. */
const releaseRunFinish: Command = {
  name: 'release run-finish',
  summary: 'Finish a runbook run: passes are recorded, failures wait for the tester',
  usage:
    'tcms release run-finish Backend 2.4 RUN_ID --file F\n\n'
    + '--file   JSON, or - for stdin; every member is optional, so {} is valid:\n'
    + '         {"issues":[{"key","result":"PASS|FAIL|NOT_TESTED","note"}],\n'
    + '          "assumptions":[{"issueKey","question","assumed","answer"}],\n'
    + '          "deviations":[{"what","why"}],"leftBehind":"…"}\n\n'
    + 'Name in issues the evidence-only issues (a PASS needs a note naming the proof) and any issue\n'
    + 'not tested, with why; a result left out reads NOT_TESTED. A finished run never changes.',
  options: { file: { type: 'string' } },
  // A `state` change: what preconditions it is that the run is still running.
  write: { kind: 'state', permission: 'project:contribute', rule: RUN_REPORT_RULE },
  run: async (context) => {
    const { client, out, json, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const runId = requireRunbookId(requireArg(context, 'run', 2), 'RUN_ID');
    const body = runFinishInput(objectFrom(requireOption(context, 'file'), 'a run finish'));

    const { release } = await releaseOf(context, stackName, version);
    const run = await client.POST('/releases/{releaseId}/runbook-runs/{runId}/finish', {
      params: { path: { releaseId: release.id, runId } },
      body,
      tcms: request,
    });

    if (json) return out.json(run);
    printFinished(out, run);
  },
};

/* ----------------------------------------------------------------- findings ---- */

/**
 * `tcms release finding-save Backend 2.4 …` — plan 046. Without `N` it records a finding of a run,
 * with `N` it replaces that one.
 *
 * The report file is read and checked before anything is sent, and is sent as given: the run and the
 * new files are all that is added.
 */
const releaseFindingSave: Command = {
  name: 'release finding-save',
  summary: 'Record a finding of a runbook run, or replace an open one\'s report',
  usage:
    'tcms release finding-save Backend 2.4 --run RUN_ID --report-file F [--file PATH]...\n'
    + '                          [--idempotency-key K]\n'
    + 'tcms release finding-save Backend 2.4 N --report-file F [--file PATH]...\n\n'
    + '--run          the runbook run that saw it; records a new finding\n'
    + 'N              the finding\'s number (release findings); replaces its report\n'
    + '--report-file  the report as JSON, or - for stdin:\n'
    + '               {"title","kind":"BUG|QUESTION","severity","steps","expected","decidedBy",\n'
    + '                "actual","environment","build","account","noFileReason","foundInKey",\n'
    + '                "testId","stillFails","stackId","sameAsKey","draftIds"}; title and kind are\n'
    + '               required. With N also "rowVersion", as release finding prints it\n'
    + `--file         a screenshot, log or other file, 100 MB each, up to ${String(MAX_FINDING_FILES)} a finding\n\n`
    + 'One finding per fault: read release findings first. BUG when something written decides what\n'
    + 'was expected (name it in decidedBy), QUESTION when nothing does. Never write a password, PIN\n'
    + 'or token into a report or a file. With N the file is the whole report: a member left out is\n'
    + 'cleared (severity stays), environment and build included. On a new finding those two are\n'
    + 'taken from the run when left out.',
  options: {
    run: { type: 'string' },
    'report-file': { type: 'string' },
    file: { type: 'string', multiple: true },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'project:contribute', rule: FINDING_REPORT_RULE },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const number = context.args[2] === undefined ? undefined : findingNumberArg(context, 2);
    const run = first(options['run']);
    const key = first(options['idempotency-key']);
    if ((number === undefined) === (run === undefined)) {
      throw new UsageError(
        'Record a finding with --run RUN_ID, or replace one by its number. One of the two, not both.',
      );
    }
    if (number !== undefined && key !== undefined) {
      throw new UsageError('--idempotency-key goes with --run: a replacement is refused by its rowVersion.');
    }
    const runId = run === undefined ? undefined : runIdOf(run);
    const file = objectFrom(requireOption(context, 'report-file'), 'a finding report');
    const paths = all(options['file']);
    const projectId = () => projectOf(context);

    if (runId !== undefined) {
      const report = findingReportInput(file, 'create');
      const intent = createIntent({ key });
      const { release } = await releaseOf(context, stackName, version);
      const sent = await uploadFindingFiles(client, projectId, report, paths, request);
      const finding = await client.POST('/releases/{releaseId}/findings', {
        params: { path: { releaseId: release.id } },
        body: { ...sent, runId },
        tcms: { ...request, ...intent },
      });

      if (json) return out.json(finding);
      return printSaved(out, finding, outcome(intent, 'Recorded'));
    }

    const report = findingReportInput(file, 'update');
    const { release } = await releaseOf(context, stackName, version);
    const row = await findingNumbered(client, await projectOf(context), release.id, number ?? 0, request);
    const sent = await uploadFindingFiles(client, projectId, report, paths, request);
    const finding = await client.PUT('/releases/{releaseId}/findings/{findingId}', {
      params: { path: { releaseId: release.id, findingId: row.id } },
      body: sent,
      tcms: request,
    });

    if (json) return out.json(finding);
    printSaved(out, finding, 'Saved');
  },
};

/** `tcms release finding-note Backend 2.4 3 --body …` — plan 046. A note is never edited. */
const releaseFindingNote: Command = {
  name: 'release finding-note',
  summary: 'Add a note to a finding, such as that a later run saw it again',
  usage:
    'tcms release finding-note Backend 2.4 N --body TEXT [--run RUN_ID]\n\n'
    + 'N       the finding\'s number (release findings)\n'
    + '--body  the note; no password, PIN or token\n'
    + '--run   a later run of this release that saw the same thing again\n\n'
    + 'A note goes on a finding in any state and is never edited.',
  options: { body: { type: 'string' }, run: { type: 'string' } },
  write: { kind: 'create', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const number = findingNumberArg(context, 2);
    const body = requireOption(context, 'body');
    if (body.trim() === '') throw new UsageError('--body is the note.');
    const run = first(options['run']);
    const runId = run === undefined ? undefined : runIdOf(run);

    const { release } = await releaseOf(context, stackName, version);
    const row = await findingNumbered(client, await projectOf(context), release.id, number, request);
    const note = await client.POST('/releases/{releaseId}/findings/{findingId}/notes', {
      params: { path: { releaseId: release.id, findingId: row.id } },
      body: { body, ...(runId === undefined ? {} : { runId }) },
      tcms: request,
    });

    reportWrite(out, json, note, [['Noted', `finding ${String(number)}`]]);
  },
};

/**
 * `tcms release edit Backend [1.4.0] --version … --date … --description …`.
 *
 * With no version it edits the stack's **open** release, which is the only one whose version and
 * date are editable (`422 release-frozen` once it is cut); a cut or closed release is named by its
 * version, and only its description still changes. There is no `release create`, `publish` or
 * `delete`: a stack opens its release, and `release cut` is what leaves `OPEN`.
 */
const releaseEdit: Command = {
  name: 'release edit',
  summary: 'Change a release\'s version, date or description',
  usage:
    'tcms release edit Backend [1.4.0] [--version 1.4.1] [--date 2026-11-21] [--description TEXT]',
  options: {
    version: { type: 'string' },
    date: { type: 'string' },
    description: { type: 'string' },
  },
  /*
    An `edit`, and it sends **no `If-Match`**: `PATCH /releases/{releaseId}` declares no such
    parameter and `Release` carries no `lockVersion` on the wire, so there is nothing to
    precondition on. Recorded in `writeConformance.test.ts`'s CREATE_WITHOUT_A_KEY with what it
    costs — the same wall `tcms_write_issue.update` meets, and bounded the same way, because the
    endpoint is a true delta and an absent key means *leave it*.
  */
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const { release: chosen } = await releaseOf(
      context, requireArg(context, 'stack', 0), context.args[1],
    );

    const updated = await client.PATCH('/releases/{releaseId}', {
      params: { path: { releaseId: chosen.id } },
      body: requireSomethingToDo(
        present({
          version: text(options['version']),
          description: nullableText(options['description']),
          targetDate: nullableText(options['date']),
        }),
        'Give --version, --date or --description.',
      ) as components['schemas']['ReleaseUpdate'],
      tcms: request,
    });

    reportWrite(out, json, updated, [
      ['Updated', `${show(updated.stackName)} ${show(updated.version)}`],
      ['Target date', show(updated.targetDate)],
      // Renaming the version recomputes the ordering key, so the row moves in the list rather
      // than staying where its old text sorted it. Worth a line because nothing else shows it.
      ['Order', 'recomputed from the version — the row may have moved in the list'],
    ]);
  },
};

/**
 * `tcms release cut Backend [--with STACK]… [--accept-unmet]` — plan 041, and plan 042's joint cut.
 *
 * The previews are read, printed and only then confirmed, so it asks here rather than in `main`'s
 * delete gate, which runs before there is anything to show. A cut is not undone. `seenKeys` are the
 * keys just printed, so a list that changed while the question was open is `409 release-changed`
 * and not a cut of something nobody saw. The releases of one command go in **one request**: all of
 * them are cut or none is.
 *
 * A need left unmet stops the command before the question, `--yes` or not; `--accept-unmet` sends
 * the pairs that were printed, never a bare yes, so a need added since is refused by the server.
 *
 * No `Idempotency-Key`: the operation declares none. Running it again after a lost answer cuts the
 * **next** release, so `tcms release list --state cut` is what says whether the first one landed.
 */
const releaseCut: Command = {
  name: 'release cut',
  summary: 'Cut a stack\'s open release and open the next one (Manager)',
  usage:
    'tcms release cut Backend [--with STACK]... [--hold ACME-130]... [--accept-unmet]\n'
    + '                 [--next-version 2.5] [--next-date 2027-01-15] [--yes]\n'
    + '                 --next-version and --next-date are for the first stack; a --with stack takes\n'
    + '                 its proposed version and no target date.',
  options: {
    with: { type: 'string', multiple: true },
    'accept-unmet': { type: 'boolean' },
    hold: { type: 'string', multiple: true },
    'next-version': { type: 'string' },
    'next-date': { type: 'string' },
  },
  write: { kind: 'state', permission: 'release:cut' },
  run: async (context) => {
    const { client, out, json, options, request } = context;

    const releaseIds: string[] = [];
    for (const stackName of [requireArg(context, 'stack'), ...all(options['with'])]) {
      const { release } = await releaseOf(context, stackName);
      if (releaseIds.includes(release.id)) {
        throw new UsageError(`Stack '${stackName}' is named twice. Name each stack once.`);
      }
      releaseIds.push(release.id);
    }
    const previews: components['schemas']['CutPreview'][] = [];
    for (const releaseId of releaseIds) {
      previews.push(await client.GET('/releases/{releaseId}/cut-preview', {
        params: { path: { releaseId } }, tcms: request,
      }));
    }

    const sections = previews.map((preview) => ({
      preview,
      seenKeys: preview.contents.issues.map((issue) => issue.key),
      holdBack: [] as string[],
    }));
    for (const wanted of all(options['hold'])) {
      const matches = (key: string) => key.toLowerCase() === wanted.toLowerCase();
      const home = sections.find((section) => section.seenKeys.some(matches));
      if (!home) {
        throw new UsageError(
          `${wanted} is not one of the issues going to testing: `
            + `${sections.flatMap((section) => section.seenKeys).join(', ') || '(none)'}. `
            + 'A task listed under its story goes with it — hold the story back.',
        );
      }
      const found = home.seenKeys.find(matches)!;
      if (!home.holdBack.includes(found)) home.holdBack.push(found);
    }
    const nextVersion = text(options['next-version']) || null;
    const nextTargetDate = text(options['next-date']) || null;

    const needs = cutNeeds(sections);
    const acceptUnmet = flag(options['accept-unmet']);

    // Under `--json` stdout is the answer alone, so what has to be read before agreeing goes to stderr.
    const shown = json ? { ...out, line: (line = '') => out.error(line) } : out;
    const reading = !json || options['yes'] !== true;
    if (reading) {
      sections.forEach(({ preview, holdBack }, index) => {
        if (index > 0) shown.line();
        printCutPreview(shown, preview, {
          heldBack: holdBack,
          nextVersion: index === 0 ? nextVersion : null,
          nextDate: index === 0 ? nextTargetDate : null,
        });
      });
    }
    // Unmet needs are said even under `--json --yes`: they are what is being accepted or refused.
    if (needs.unmet.length > 0 || (reading && needs.ahead.length > 0)) {
      shown.line();
      printCutNeeds(shown, sections, needs);
    }

    const names = previews.map((preview) => `${preview.contents.stackName} ${preview.contents.version}`);
    const what = names.length === 1
      ? names[0]!
      : `${names.slice(0, -1).join(', ')} and ${names.at(-1)!}`;
    const pairs = needs.unmet.map((link) => ({ key: link.issue.key, needsKey: link.needs.key }));
    if (pairs.length > 0 && !acceptUnmet) {
      throw new UnmetNeeds(
        'Nothing was cut: these would go to testers without what they need — '
          + `${pairs.map((pair) => `${pair.key} needs ${pair.needsKey}`).join(', ')}. `
          + 'Cut the other stack too (--with STACK), hold the needing issue back (--hold KEY), or '
          + 'pass --accept-unmet to cut without them.',
      );
    }

    const without = pairs.length > 0 ? ' without the needs listed above' : '';
    if (!(await context.confirm(`Cut ${what}${without}? A cut is not undone.`))) {
      throw new Declined(process.stdin.isTTY
        ? 'Cancelled. Nothing was cut.'
        : '\'release cut\' asks before it cuts, and there is no terminal to ask at. Nothing was cut. '
          + 'Pass --yes to proceed.');
    }

    const [lead, ...others] = sections;
    const result = await client.POST('/releases/{releaseId}/cut', {
      params: { path: { releaseId: releaseIds[0]! } },
      body: {
        seenKeys: lead!.seenKeys,
        holdBack: lead!.holdBack,
        nextVersion,
        nextTargetDate,
        ...(others.length > 0
          ? {
            also: others.map((section, index) => ({
              releaseId: releaseIds[index + 1]!,
              seenKeys: section.seenKeys,
              holdBack: section.holdBack,
              nextVersion: null,
              nextTargetDate: null,
            })),
          }
          : {}),
        ...(pairs.length > 0 ? { acknowledgedNeeds: pairs } : {}),
      },
      tcms: request,
    });

    if (!json) out.line();
    // `also` answers in the order the request named the releases, which is the order of `names`.
    reportWrite(out, json, result, [result, ...result.also].flatMap(({ contents, next }, index) => [
      ['Cut', `${names[index]!} — ${String(contents.issues.length)} issue(s) to test`] as const,
      ['Next release', `${show(next.stackName)} ${show(next.version)}`] as const,
      ['Target date', show(next.targetDate)] as const,
    ]));
  },
};

/** `--part`, a whole number from 1. */
function partOf(context: CommandContext): number {
  const part = strictNumber(context.options['part'], '--part');
  if (part === undefined || !Number.isInteger(part) || part < 1) {
    throw new UsageError('--part is required: a whole number from 1.');
  }
  return part;
}

/**
 * `tcms release area Backend 2.4 --area Checkout --part 1 [--owner NAME] [--name TEXT]`.
 *
 * `PUT …/areas` states the owner **and** the name as they should now be, so a flag left out is sent
 * with its current value; `--owner none` and `--name ''` clear. No `If-Match`: the operation declares
 * none, and two people changing one part at once lose the earlier change.
 */
const releaseArea: Command = {
  name: 'release area',
  summary: 'Set who tests an area of a cut release, name one of its parts or start testing it',
  usage:
    'tcms release area Backend 2.4 --area NAME|none --part 1 [--owner NAME|none] [--name TEXT] [--start]\n\n'
    + '--start   mark testing of the part as started, once; it is not undone. With no owner on it\n'
    + '          and none given, you become its owner.\n\n'
    + 'Verdicts, marking a release in production, the smoke test and closing are done in the web app.',
  options: {
    area: { type: 'string' },
    part: { type: 'string' },
    owner: { type: 'string' },
    name: { type: 'string' },
    start: { type: 'boolean' },
  },
  write: { kind: 'edit', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const area = requireOption(context, 'area');
    const part = partOf(context);
    const owner = first(options['owner']);
    const name = nullableText(options['name']);
    const started = options['start'] === true;
    if (owner === undefined && name === undefined && !started) {
      throw new UsageError('Give --owner NAME|none, --name TEXT, --start, or several of them.');
    }

    const { release } = await releaseOf(context, stackName, version);
    const projectId = await projectOf(context);
    const classification = await client.GET('/projects/{projectId}/classification', {
      params: { path: { projectId } }, tcms: request,
    });
    const areaId = sortingValueToSet(classification, 'area', area);
    const ownerId = owner === undefined
      ? undefined
      : releaseOwnerToSet(
        await client.GET('/projects/{projectId}/members', { params: { path: { projectId } }, tcms: request }),
        owner,
      );

    const path = { releaseId: release.id };
    const current = ownerId === undefined || name === undefined
      ? releaseAreaAt(
        await client.GET('/releases/{releaseId}/contents', { params: { path }, tcms: request }),
        areaId,
        part,
      )
      : undefined;

    const updated = await client.PUT('/releases/{releaseId}/areas', {
      params: { path },
      body: releaseAreaBody(current, areaId, part, { ownerId, name, started }),
      tcms: request,
    });

    const areaName = classification.find((dimension) => dimension.key === 'area')
      ?.values.find((value) => value.id === areaId)?.name;
    reportWrite(out, json, updated, [
      ['Area', `${areaName ?? 'No area'}, part ${String(updated.part)}`],
      ['Owner', show(updated.owner?.displayName)],
      ['Name', show(updated.name)],
      [
        'Testing',
        AREA_STATE_WORDS[updated.testState]
          + (updated.startedAt ? ` — started ${showDate(updated.startedAt)}` : ''),
      ],
    ]);
  },
};

/** `tcms release move-part Backend 2.4 ACME-101 --part 2` — one above the highest makes a new part. */
const releaseMovePart: Command = {
  name: 'release move-part',
  summary: 'Move an issue of a cut release to another part of its area',
  usage: 'tcms release move-part Backend 2.4 ACME-101 --part 2',
  options: { part: { type: 'string' } },
  write: { kind: 'state', permission: 'project:contribute' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const stackName = requireArg(context, 'stack', 0);
    const version = requireArg(context, 'version', 1);
    const key = requireArg(context, 'issue', 2);
    const part = partOf(context);
    const { release } = await releaseOf(context, stackName, version);

    const contents = await client.PUT('/releases/{releaseId}/issues/{key}/part', {
      params: { path: { releaseId: release.id, key } },
      body: { part },
      tcms: request,
    });

    const moved = contents.issues.find((issue) => issue.key.toLowerCase() === key.toLowerCase());
    const area = contents.areas.find((row) => row.id === moved?.areaId)?.name ?? 'No area';
    reportWrite(out, json, contents, [
      ['Moved', moved ? `${moved.key} — ${area}, part ${String(moved.part)}` : key],
    ]);
  },
};

/**
 * `tcms issue edit ACME-118 [--stack NAME|none] [--release target|in|none]`.
 *
 * ~~`tcms issue release ACME-118 --release 2.4 | --none`~~ → replaced by plan 036: a release is no
 * longer named, because it is always the issue's stack's open one. The command is `edit` because
 * the spec says so, and it carries **only the two fields a person reaches for at a terminal**; the
 * field-by-field update stays on the MCP side (§6), so no other `IssueUpdate` field is a flag here.
 *
 * `none` is the shell spelling of null for both flags. The release words are {@link releasePlanFor}'s
 * and one of them is two calls: `in` is `POST …/release/include` and `target` is `TARGET` followed by
 * `POST …/release/exclude`, because the contract's `release` is `TARGET | NONE` and an issue already
 * in the release would otherwise stay in it.
 */
const issueEdit: Command = {
  name: 'issue edit',
  summary: 'Set an issue\'s area, audience, summary, stack, place in its release and must-test mark',
  usage:
    'tcms issue edit ACME-118 [--area NAME|none] [--audience NAME|none] [--summary TEXT]\n'
    + '                [--stack Backend|none] [--release target|in|none]\n'
    + '                [--must-test | --no-must-test]\n\n'
    + '--must-test   its release cannot close unless it passes testing. On an issue of a cut release\n'
    + '              only a signed-in person takes the mark off, in the web app.',
  options: {
    area: { type: 'string' },
    audience: { type: 'string' },
    summary: { type: 'string' },
    stack: { type: 'string' },
    release: { type: 'string' },
    'must-test': { type: 'boolean' },
    'no-must-test': { type: 'boolean' },
  },
  write: { kind: 'edit', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');
    const wantedStack = first(options['stack']);
    const wantedRelease = first(options['release']);

    const summary = nullableText(options['summary']);

    const fields = ['area', 'audience', 'summary', 'stack', 'release', 'must-test', 'no-must-test'];
    if (fields.every((name) => options[name] === undefined)) {
      throw new UsageError(
        'Give at least one of --area NAME, --audience NAME, --summary TEXT, --stack NAME|none, '
          + '--release target|in|none, --must-test, --no-must-test.',
      );
    }
    if (options['must-test'] === true && options['no-must-test'] === true) {
      throw new UsageError('Give --must-test or --no-must-test, not both.');
    }
    const mustTest = options['must-test'] === true
      ? true
      : options['no-must-test'] === true ? false : undefined;

    const plan = wantedRelease === undefined ? undefined : releasePlanFor(releaseWordOf(wantedRelease));
    const stackId = wantedStack === undefined
      ? undefined
      : clearsStack(wantedStack) ? null : stackToSet(await stacksOf(context, true), wantedStack)?.id ?? null;

    const sorting = await sortingIdsFor(context);
    const body = present({
      ...sorting,
      summary,
      stackId,
      release: plan?.intent,
      mustTest,
    }) as components['schemas']['IssueUpdate'];

    let issue: components['schemas']['Issue'] | undefined;
    // `in` alone has no body to send, and an empty PATCH is the server's to refuse, not ours to send.
    if (Object.keys(body).length > 0) {
      issue = await client.PATCH('/issues/{key}', { params: { path: { key } }, body, tcms: request });
    }
    if (plan?.include) {
      issue = await client.POST('/issues/{key}/release/include', {
        params: { path: { key } }, tcms: request,
      });
    }
    if (plan?.exclude) {
      issue = await client.POST('/issues/{key}/release/exclude', {
        params: { path: { key } }, tcms: request,
      });
    }

    reportWrite(out, json, issue, [
      ['Issue', `${show(issue?.key)} — ${show(issue?.title)}`],
      ...(issue ? sortingRows(issue) : []),
      ['Stack', show(issue?.stack?.name)],
      ['Release', issue?.release
        ? `${show(issue.release.version)} — ${issue.releaseState === 'IN' ? 'in the release' : 'targeting'}`
        : '(none)'],
      ...(mustTest === undefined ? [] : [['Must-test', issue?.mustTest ? 'yes' : 'no'] as const]),
    ]);
  },
};

/**
 * `tcms issue cases set ACME-118 --case TC-311 --case TC-308` — the cases the story is proven by.
 *
 * **A replacement, not an addition**, matching the endpoint: the flags are the cases the story
 * should carry afterwards, and `--case` given none clears them. That is `label set`'s shape and
 * its reason — an add/remove pair over a multi-select lets a stale client unlink a case somebody
 * else has just linked.
 *
 * The keys are resolved here, per §4.4: the endpoint takes `caseIds` as UUIDs and neither a person
 * nor a script has one — `TC-311` is what a story lists and what a test plan names.
 */
const issueCasesSet: Command = {
  name: 'issue cases set',
  summary: 'Replace the test cases a story is proven by',
  usage: 'tcms issue cases set ACME-118 --case TC-311 --case TC-308',
  options: { case: { type: 'string', multiple: true } },
  // `issue:write`: linking a case to a story edits the story, and there is no `link:*` key.
  write: { kind: 'state', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const key = requireArg(context, 'issue');
    const projectId = await projectOf(context);

    const caseIds: string[] = [];
    for (const value of all(options['case']).flatMap((one) => one.split(','))) {
      const trimmed = value.trim();
      if (trimmed === '') continue;
      caseIds.push(await resolveId({ client, projectId, value: trimmed, entity: 'CASE' }));
    }

    const after = await client.PUT('/issues/{key}/test-cases', {
      params: { path: { key } },
      body: { caseIds },
      tcms: request,
    });

    reportWrite(out, json, after, [
      ['Issue', key],
      ['Proven by', after.map((one) => one.caseKey).join(', ') || '(nothing)'],
    ]);
  },
};

/**
 * `tcms issue attach-pr ACME-124 --url https://…` — report the pull request the work went into.
 *
 * A command of its own: `tcms issue edit` carries only `--stack` and `--release`, and this is the
 * third field of `IssueUpdate` somebody reaches for at a terminal. **This product never opens a
 * pull request** (D25) — the developer's own git does — so the URL arriving here is the only thing
 * that puts the work on the issue's history, where it lands as `issue.pr_url_set`.
 *
 * **`--pr-url`, not `--url`** — and that is not a style choice. `--url` is a GLOBAL flag naming
 * the instance (`config.ts`), so `attach-pr --url https://github.com/…/pull/482` parses as a
 * command pointed at GitHub, and the request goes to `PATCH /northwind/…/pull/482/api/v1/issues/…`.
 * It exits non-zero, so nothing is silently written; it is still a flag nobody could use, and the
 * contract exchange check is what named it.
 */
const issueAttachPr: Command = {
  name: 'issue attach-pr',
  summary: 'Report the pull request opened for an issue',
  usage: 'tcms issue attach-pr ACME-124 --pr-url https://github.com/northwind/acme-storefront/pull/482',
  options: { 'pr-url': { type: 'string' } },
  write: { kind: 'edit', permission: 'issue:write' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const key = requireArg(context, 'issue');

    const updated = await client.PATCH('/issues/{key}', {
      params: { path: { key } },
      body: { prUrl: requireOption(context, 'pr-url') } as components['schemas']['IssueUpdate'],
      tcms: request,
    });

    reportWrite(out, json, updated, [
      ['Issue', `${show(updated.key)} — ${show(updated.title)}`],
      ['Pull request', show(updated.prUrl)],
      // Printed because it is the next decision: the work is reported, and where it may go from
      // here is the workflow's answer — which under the review gate will not include a Done status.
      ['Can move to', updated.allowedTransitions.map((row) => row.name).join(', ') || '(none)'],
    ]);
  },
};

/* --------------------------------------------------------------------- time ---- */

/**
 * `tcms time log --issue ACME-124 --hours 2` — an hour of work, against whatever it went into.
 *
 * **Not everything is an issue**, which is why `--against` exists: a meeting, a day of leave,
 * training and internal work are logged in the same place and counted the same way. `timesheets.html`
 * says so on the form. `TEST_RUN` is deliberately not a member (016 D-b) — the approvals mockup
 * displays such a row and the log form cannot produce one, and the form wins because it is the only
 * screen that creates an entry.
 *
 * The period is derived from the date server-side and opened if it does not exist, so nothing has to
 * be started first. A period already submitted refuses the write with a 409 rather than logging into
 * a timesheet somebody is approving.
 */
const timeLog: Command = {
  name: 'time log',
  summary: 'Log hours against an issue, a meeting, leave, training or internal work',
  usage: 'tcms time log --issue ACME-124 --hours 2 [--on 2026-09-01] [--note TEXT]\n'
    + '       tcms time log --against MEETING --hours 1 --note "2.4 readiness review"',
  options: {
    issue: { type: 'string' },
    against: { type: 'string' },
    hours: { type: 'string' },
    on: { type: 'string' },
    note: { type: 'string' },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'time:log' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const subjectType = (first(options['against']) ?? 'ISSUE').toUpperCase();
    const issue = first(options['issue']);

    /*
      Refused here rather than by the server, for the reason `rank` and `doc link` are: the endpoint
      answers 400 either way, and what is gained is a message naming the FLAGS a person typed
      instead of the JSON fields they never composed. Both directions, because sending `--issue`
      with `--against MEETING` is the mistake that would otherwise silently drop the issue.
    */
    if (subjectType === 'ISSUE' && issue === undefined) {
      throw new UsageError('--issue names what the hours went into. For a meeting or a day off, pass --against MEETING | LEAVE | TRAINING | INTERNAL.');
    }
    if (subjectType !== 'ISSUE' && issue !== undefined) {
      throw new UsageError(`--issue is for an issue entry. --against ${subjectType} takes no issue.`);
    }

    const intent = createIntent({ key: text(options['idempotency-key']) });
    const logged = await client.POST('/timesheets/entries', {
      body: present({
        subjectType: subjectType as components['schemas']['TimeSubjectType'],
        issueKey: issue,
        hours: requireHours(context),
        // Today, in the caller's own local date. The period the entry lands in is derived from it
        // server-side (016 D-a), so this is the only thing that decides which timesheet it joins.
        spentOn: first(options['on']) ?? new Date().toISOString().slice(0, 10),
        note: text(options['note']),
      }) as components['schemas']['TimeEntryInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, logged, [
      [outcome(intent, 'Logged'), `${show(logged.hours)}h on ${show(logged.spentOn)}`],
      ['Against', logged.subject ? `${show(logged.subject.issueKey)} — ${show(logged.subject.title)}` : show(logged.subjectType)],
      ['Entry', show(logged.id)],
      // Printed because it is the next decision: an entry in a period that is still open can be
      // amended or removed, and one in a submitted period cannot.
      ['Editable', logged.editable ? 'yes' : 'no — the period is submitted'],
    ]);
  },
};

/** The hours flag, refused locally when it is not a number the contract would accept. */
function requireHours(context: CommandContext): number {
  const raw = requireOption(context, 'hours');
  const parsed = Number(raw);
  if (!Number.isFinite(parsed) || parsed < 0.25 || parsed > 24) {
    throw new UsageError(`--hours takes a number of hours between 0.25 and 24, not '${raw}'.`);
  }
  return parsed;
}

/**
 * `tcms time submit <period>` — the period stops being editable, by anybody.
 *
 * `time:log` rather than a fifth permission key (016 D-e): submitting is the same act as logging,
 * one step later, and a key nobody would ever grant separately is a key nobody should have to hold.
 * The id comes from `tcms time list`, which prints it for exactly this.
 */
const timeSubmit: Command = {
  name: 'time submit',
  summary: 'Submit your period for approval — it stops being editable',
  usage: 'tcms time submit tsp-1',
  write: { kind: 'state', permission: 'time:log' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const periodId = requireArg(context, 'period', 0);

    const submitted = await client.POST('/timesheets/periods/{periodId}/submit', {
      params: { path: { periodId } },
      tcms: request,
    });

    reportWrite(out, json, submitted, [
      ['Submitted', `${show(submitted.startsOn)} → ${show(submitted.endsOn)}`],
      ['Hours', `${show(submitted.loggedHours)}h`],
      ['State', show(submitted.state)],
      // Said out loud because it is the thing a person is about to discover: there is no unsubmit.
      // The way back is an approver rejecting it, which unlocks it and leaves their note on it.
      ['Editable', 'no — an approver rejecting it is what unlocks it again'],
    ]);
  },
};

/**
 * `tcms time approve <period>` — approve, reject with a note, or withdraw a rejection.
 *
 * One command over the contract's three decisions because they are one act with three outcomes, and
 * the id is the same handle for all three. **A rejection is never silent**: `--reject` demands
 * `--note`, which is what the period's owner sees at the top of their unlocked timesheet.
 *
 * The period is approved WHOLE, including entries against projects this caller does not hold
 * `time:approve` for (016 D-i). That is stated in the output rather than hidden: `time:approve` is a
 * project-scope grant and a period spans projects, and per-project partial approval is a state no
 * screen can render.
 */
const timeApprove: Command = {
  name: 'time approve',
  summary: 'Approve a submitted period, reject it with a note, or withdraw a rejection',
  usage: 'tcms time approve tsp-1\n'
    + '       tcms time approve tsp-1 --reject --note "the 8h on 24 Aug is against an epic on hold"\n'
    + '       tcms time approve tsp-1 --withdraw',
  options: { reject: { type: 'boolean' }, withdraw: { type: 'boolean' }, note: { type: 'string' } },
  write: { kind: 'state', permission: 'time:approve' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const periodId = requireArg(context, 'period', 0);
    const reject = flag(options['reject']);
    const withdraw = flag(options['withdraw']);

    // Exactly-one-of, refused before the request — `rank`'s rule. Approving and rejecting in one
    // invocation is not a request the server can disambiguate, and it must not pick one.
    if (reject && withdraw) throw new UsageError('Pass one of --reject or --withdraw, not both.');

    const decided = await client.POST('/timesheets/periods/{periodId}/decision', {
      params: { path: { periodId } },
      body: present({
        decision: (reject ? 'REJECT' : withdraw ? 'WITHDRAW_REJECTION' : 'APPROVE') as 'APPROVE' | 'REJECT' | 'WITHDRAW_REJECTION',
        note: reject ? requireOption(context, 'note') : undefined,
      }) as components['schemas']['TimesheetDecisionInput'],
      tcms: request,
    });

    reportWrite(out, json, decided, [
      ['Period', `${show(decided.personName)} — ${show(decided.startsOn)} → ${show(decided.endsOn)}`],
      ['State', show(decided.state)],
      ['Hours', `${show(decided.loggedHours)}h logged, ${show(decided.approvedHours)}h approved`],
      [
        'Effect',
        decided.state === 'APPROVED'
          ? 'posted onto each issue and rolled up to the story, the epic and the project — the whole period, every project in it'
          : decided.state === 'REJECTED'
            ? 'unlocked for its owner, with your note at the top of it'
            : 'back with its owner as submitted; the note stays as history',
      ],
    ]);
  },
};

/* ----------------------------------------------------------------- staffing ---- */

/**
 * `tcms staffing allocate --person "Dana Petrov" --percent 50 --from 2026-09-01 --to 2026-11-30`
 *
 * **A percentage of a person over a range, on the project in scope**, costing `time:approve`,
 * which is a PROJECT-scope key. Allocating the same person to a *second* project over the same days
 * is the ordinary case and is exactly what over-allocation reports; allocating them to **this**
 * project twice over overlapping days is a `409` rather than a silent merge (017 D-n), because one
 * bar per person per project is what the timeline draws and merging would change a number somebody
 * typed.
 *
 * `--person` takes a NAME or an email, resolved against this project's members — nobody has a user
 * UUID to paste. Somebody who is a company member without a grant here is still allocatable and is
 * named by id; `memberIdOf` says so in its refusal rather than leaving it to be discovered.
 *
 * **Changing and removing an allocation have no verb here**, and that is a shortfall recorded rather
 * than hidden: both are one call on the MCP surface (`tcms_write_allocation`), a person at a terminal
 * reaches for them rarely, and the read that prints the ids (`tcms staffing project`) exists so the
 * gap is closeable in one command whenever somebody asks.
 */
const staffingAllocate: Command = {
  name: 'staffing allocate',
  summary: 'Allocate a person to this project at a percentage, for a range of dates',
  usage: 'tcms staffing allocate --person "Dana Petrov" --percent 50 --from 2026-09-01 --to 2026-11-30\n'
    + '       tcms staffing allocate --person dana@acme.test --percent 30 --from 2026-10-01 --to 2026-10-31 --note "handover"',
  options: {
    person: { type: 'string' },
    percent: { type: 'string' },
    from: { type: 'string' },
    to: { type: 'string' },
    note: { type: 'string' },
    'idempotency-key': { type: 'string' },
  },
  write: { kind: 'create', permission: 'time:approve' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const intent = createIntent({ key: text(options['idempotency-key']) });

    const allocated = await client.POST('/projects/{projectId}/allocations', {
      params: { path: { projectId: await projectOf(context) } },
      body: present({
        personId: await memberIdOf(context, requireOption(context, 'person')),
        percent: requirePercent(context),
        startsOn: requireOption(context, 'from'),
        endsOn: requireOption(context, 'to'),
        note: text(options['note']),
      }) as components['schemas']['AllocationInput'],
      tcms: { ...request, ...intent },
    });

    reportWrite(out, json, allocated, [
      [outcome(intent, 'Allocated'), `${show(allocated.person.displayName)} at ${show(allocated.percent)}%`],
      ['Range', `${show(allocated.startsOn)} → ${show(allocated.endsOn)}`],
      ['Allocation', show(allocated.id)],
      // Printed because it is the next decision: this project's percentage is not the whole of what
      // is on this person, and `staffing project` is the read that says what the rest of it is.
      ['Company-wide', 'run `tcms staffing project` — the total across every project is what the over-allocation flag reads'],
    ]);
  },
};

/** The percentage flag, refused locally when it is not one the contract would accept. */
function requirePercent(context: CommandContext): number {
  const raw = requireOption(context, 'percent');
  const parsed = Number(raw);
  if (!Number.isInteger(parsed) || parsed < 1 || parsed > 100) {
    throw new UsageError(`--percent takes a whole percentage between 1 and 100, not '${raw}'.`);
  }
  return parsed;
}

/**
 * `tcms staffing absence --from 2026-09-24 --to 2026-09-24 --kind LEAVE`
 *
 * **Your own absence needs no staffing permission** (017 D-h). The catalogue is precise about it:
 * `staffing:absence` covers recording one *on somebody else's behalf*, which is what `--person`
 * turns this into. A product that made recording your own Thursday an administrative act would be
 * one where nobody records absence, and every capacity figure in the module would then be a lie by
 * omission. The declared permission below is the one the `--person` form costs, because that is the
 * arm a refused caller has to go and ask for.
 *
 * `--half-day` is `dayFraction: 0.5` and reads as *half day* wherever it is shown (017 D-d). A whole
 * absence is `1`, which is the default, and neither is a boolean column — a fraction is what lets a
 * public holiday, a half day and a fortnight of leave be one table.
 *
 * **`HOLIDAY` is a kind rather than a calendar.** This product has no holiday table (017 D-c), so a
 * company-wide holiday is one row per person; the cost is stated here because a person typing it is
 * the one who pays it.
 */
const staffingAbsence: Command = {
  name: 'staffing absence',
  summary: 'Record an absence — your own, or somebody else\'s with staffing:absence',
  usage: 'tcms staffing absence --from 2026-09-24 --to 2026-09-24\n'
    + '       tcms staffing absence --from 2026-08-29 --to 2026-08-29 --half-day --note "school run"\n'
    + '       tcms staffing absence --person "Dana Petrov" --from 2026-12-24 --to 2026-12-26 --kind HOLIDAY',
  options: {
    person: { type: 'string' },
    from: { type: 'string' },
    to: { type: 'string' },
    kind: { type: 'string' },
    'half-day': { type: 'boolean' },
    note: { type: 'string' },
  },
  write: { kind: 'create', permission: 'staffing:absence' },
  run: async (context) => {
    const { client, out, json, options, request } = context;

    // The caller's own when `--person` is absent, read from `/me` rather than taken as a default:
    // a client that guessed an id here would be recording somebody's leave against the wrong person.
    const named = first(options['person']);
    const userId = named === undefined
      ? (await client.GET('/me', { tcms: request })).id
      : await memberIdOf(context, named);

    const recorded = await client.POST('/staffing/people/{userId}/absences', {
      params: { path: { userId } },
      body: present({
        startsOn: requireOption(context, 'from'),
        endsOn: requireOption(context, 'to'),
        kind: (first(options['kind']) ?? 'LEAVE').toUpperCase() as components['schemas']['AbsenceKind'],
        dayFraction: flag(options['half-day']) ? 0.5 : undefined,
        note: text(options['note']),
      }) as components['schemas']['AbsenceInput'],
      tcms: request,
    });

    reportWrite(out, json, recorded, [
      ['Recorded', `${show(recorded.startsOn)} → ${show(recorded.endsOn)}`],
      ['Kind', show(recorded.kind)],
      ['Day', recorded.dayFraction === 1 ? 'whole day' : `${show(recorded.dayFraction)} of each day`],
      ['Absence', show(recorded.id)],
      // Said out loud because it is the effect nobody asked for and everybody depends on: an
      // absence does not merely appear on a calendar, it removes those hours from every capacity
      // figure in the product, and from the utilisation that is computed against them.
      ['Effect', 'those days\' capacity is gone from every staffing figure — the timeline, the free-capacity panel and utilisation'],
    ]);
  },
};

/* ------------------------------------------------------------------ clients ---- */

/**
 * `tcms client create --name "Acme Retail" --location Stockholm --industry retail`
 *
 * **A name is the only required flag** (story C1), and that is the product's rule rather than this
 * command's convenience: a client with a name and nothing else is a complete client, and
 * `client-new.html` says so on the form. Location, industry, notes and the account manager can come
 * later, or never.
 *
 * Costs `client:create`, a COMPANY-scope key. **Creating a client creates no account.** There is no
 * credential flag here and no field on `ClientInput` that could carry one — a client is a record
 * describing an organisation, not a principal (scope D1), and if a client portal is ever wanted D1
 * is reopened rather than extended.
 *
 * **There is no `client delete` verb**, and the omission is deliberate rather than pending. The only
 * delete this module has refuses while any project references the client and is a
 * correct-a-mistake action reachable from the screen; an agent-drivable verb for it would be a way
 * to lose a record whose whole purpose is to survive. Archiving is `tcms client edit --status
 * ARCHIVED` when that verb lands.
 */
const clientCreate: Command = {
  name: 'client create',
  summary: 'Record a client organisation — a name is enough',
  usage: 'tcms client create --name "Acme Retail"\n'
    + '       tcms client create --name "Bergstrom AG" --location Zürich --industry logistics',
  options: {
    name: { type: 'string' },
    location: { type: 'string' },
    industry: { type: 'string' },
    notes: { type: 'string' },
  },
  write: { kind: 'create', permission: 'client:create' },
  /*
    NO `--idempotency-key`, and the omission is the contract's rather than this command's. The
    parameter deduplicates within `(company, project, key)` — its own description says "scoped to
    the project the request is addressed to" — and a client is addressed to no project. `staffing
    absence` met this wall first and `writeConformance.test.ts`'s CREATE_WITHOUT_A_KEY records both.

    What a lost response costs here is bounded by a constraint rather than by a header:
    `uq_client_name UNIQUE (company_id, name)` means a retried create answers 400 on `name` instead
    of recording Acme Retail twice.
  */
  run: async (context) => {
    const { client, out, json, options, request } = context;

    const created = await client.POST('/clients', {
      body: present({
        name: requireOption(context, 'name'),
        location: text(options['location']),
        industry: text(options['industry']),
        notes: text(options['notes']),
      }) as components['schemas']['ClientInput'],
      tcms: request,
    });

    reportWrite(out, json, created, [
      ['Recorded', show(created.name)],
      ['Client', show(created.id)],
      // Printed because it is the next decision, and because it is the thing a reader of the
      // screens is most likely to expect to have happened already: a client with no project
      // attached to it changes nothing anywhere else in the product.
      ['Next', 'attach a project to it — the Client field is on project settings, under project:settings'],
    ]);
  },
};

/**
 * `tcms client contact-add <clientId> --name "Hanna Lund" --email hanna.lund@acme.test`
 *
 * Costs `client:edit`, which **Finance does not hold**: an invoice has to name a client, and
 * maintaining the record is the Account Manager's job.
 *
 * **This creates no login, and the sentence is here because it is the one thing a reader might
 * assume otherwise.** A contact is a name, a role, an email and a phone — no `app_user`, no company
 * membership, no invitation and no authentication path (scope D1). Nobody at the client can sign in,
 * see a board, or be granted a permission as a result of this command.
 *
 * The client is named by id rather than by a key: a client has no readable key the way a case or an
 * issue does, and `tcms client list` prints one per row for exactly this.
 */
const clientContactAdd: Command = {
  name: 'client contact-add',
  summary: 'Add a contact to a client — a record of who to talk to, never a login',
  usage: 'tcms client contact-add cl-1 --name "Hanna Lund" --role "Product owner" --email hanna.lund@acme.test',
  options: {
    name: { type: 'string' },
    role: { type: 'string' },
    email: { type: 'string' },
    phone: { type: 'string' },
  },
  write: { kind: 'create', permission: 'client:edit' },
  /*
    No `--idempotency-key`, for `client create`'s reason — the parameter is project-scoped and a
    client is not addressed to a project. The cost is larger here than there, and is stated rather
    than implied: `client_contact` has no uniqueness constraint at all (two people at one client may
    share `invoices@`, deliberately), so a lost response leaves a duplicate contact. It is one row
    on a list the client page renders in full, with a delete beside it.
  */
  run: async (context) => {
    const { client, out, json, options, request } = context;

    const added = await client.POST('/clients/{clientId}/contacts', {
      params: { path: { clientId: requireArg(context, 'client') } },
      body: present({
        name: requireOption(context, 'name'),
        role: text(options['role']),
        email: text(options['email']),
        phone: text(options['phone']),
      }) as components['schemas']['ClientContactInput'],
      tcms: request,
    });

    reportWrite(out, json, added, [
      ['Added', show(added.name)],
      ['Contact', show(added.id)],
      ['Note', 'this created a record and no account — nobody at the client can sign in'],
    ]);
  },
};

/* ------------------------------------------------------------------ billing ----
   M8 (plan 019). Four of the seven money keys are write keys — `billing:budget`,
   `billing:expense`, `billing:invoice` and `billing:issue` — and §A3 grants all seven as a BLOCK
   to Instance Admin, Company Admin and Finance. There is no caller in this product who holds one
   and not the rest, so the commands below are separated by what they DO rather than by who may
   run them; each still declares its own key, so a role that splits them later does not silently
   widen any of these.

   NOTHING HERE BILLS A FIXED FEE, A RETAINER OR AN AI ASSISTANT'S HOURS (scope D24, 019 D-q), and
   there is no option that could ask for one. An invoice line is approved time at a rate-card rate,
   and it is the only line shape that exists. */

/**
 * `tcms billing draft --client cl-1 --from 2026-09-01 --to 2026-09-30`
 *
 * Costs `billing:invoice`. **This writes a header and not one line** (019 D-c): the lines are the
 * approved hours that exist, computed on every read, which is why approving a period later changes
 * the draft with no further command. There is no option here that could add a line by hand —
 * billing is a report, not a spreadsheet (story M2).
 *
 * A client with no rate card answers `400`. A draft that could price nothing would be a document
 * whose every hour is in an exclusion bucket; `tcms rate-card set` is where that is fixed.
 */
const billingDraft: Command = {
  name: 'billing draft',
  summary: "Draft an invoice from a client's approved hours for a period",
  usage: 'tcms billing draft --client cl-1 --from 2026-09-01 --to 2026-09-30 [--terms 30]',
  options: {
    client: { type: 'string' },
    from: { type: 'string' },
    to: { type: 'string' },
    terms: { type: 'string' },
  },
  write: { kind: 'create', permission: 'billing:invoice' },
  /*
    No `--idempotency-key`, for `client create`'s reason: the parameter deduplicates within
    `(company, project, key)` and an invoice is addressed to a client, not to a project. There is no
    uniqueness constraint standing in for it either — two drafts over the same period for the same
    client are a legitimate state — so a lost response leaves a second draft. That is visible on
    `tcms billing invoices`, discardable, and it cannot double-bill: the two drafts offer the same
    hours and whichever issues first takes them (019 D-c). Recorded in CREATE_WITHOUT_A_KEY.
  */
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const terms = text(options['terms']);

    const created = await client.POST('/invoices', {
      body: present({
        clientId: requireOption(context, 'client'),
        periodStart: requireOption(context, 'from'),
        periodEnd: requireOption(context, 'to'),
        termsDays: terms === undefined ? undefined : strictNumber(terms, '--terms'),
      }) as components['schemas']['InvoiceDraftInput'],
      tcms: request,
    });

    reportWrite(out, json, created, [
      ['Drafted', show(created.invoice.id)],
      ['Lines', String(created.lines.length)],
      ['Excluded', created.excluded.map((row) => `${row.hours}h ${row.reason}`).join(', ') || 'nothing'],
      ['Next', 'tcms billing issue ' + created.invoice.id + ' — which writes the lines and locks them'],
    ]);
  },
};

/**
 * `tcms billing issue <invoiceId>`
 *
 * Costs `billing:issue` — its own key, separate from `billing:invoice`, for the reason
 * `release:cut` is separate from `project:contribute`: issuing moves a state, so it is its own gate
 * and its own audit row.
 *
 * **This is the one command in this product that writes an invoice line, and nothing updates one
 * afterwards.** Re-reading after the rate card changes returns the same figures: the lines carry
 * the rate as applied, as a number, so the lock is structural rather than guarded (019 D-c).
 *
 * **It sends nothing.** There is no PDF, no email and no delivery state — `invoice.html` says so:
 * *"Issuing locks the lines. It does not send anything — sending is your mail client's job."*
 */
const billingIssue: Command = {
  name: 'billing issue',
  summary: 'Issue a draft, writing its lines and locking them — irreversible',
  usage: 'tcms billing issue inv-1',
  options: {},
  /*
    `state`, not `edit`, and the distinction is the one `suite status` and `plan status` already
    draw: this names an absolute target state rather than a change to a value, so an `If-Match`
    would refuse a request over a version the caller never claimed to have based anything on. The
    server preconditions on the state itself — a 409 for an invoice that is already ISSUED — which
    is a stronger guard than a header, not a weaker one.
  */
  write: { kind: 'state', permission: 'billing:issue' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const invoiceId = requireArg(context, 'invoice');

    const issued = await client.POST('/invoices/{invoiceId}/issue', {
      params: { path: { invoiceId } },
      tcms: request,
    });

    reportWrite(out, json, issued, [
      ['Issued', show(issued.invoice.number)],
      ['Total', `${issued.invoice.total.amount.toFixed(2)} ${issued.invoice.total.currency}`],
      ['Lines', `${issued.lines.length} — locked; no command changes them`],
      ['Note', 'nothing was sent — issuing locks the lines and does not deliver the invoice'],
    ]);
  },
};

/**
 * `tcms billing discard <invoiceId>` — remove a draft.
 *
 * Costs `billing:invoice`. **`409` for an invoice that has been issued**, and the status is the
 * point: the caller may delete, the invoice exists, and it is not a field they can fix. An issued
 * invoice is a document that was sent, and there is no operation on this surface that unsends one.
 */
const billingDiscard: Command = {
  name: 'billing discard',
  summary: 'Discard a draft — refused for an invoice that has been issued',
  usage: 'tcms billing discard inv-1',
  options: {},
  write: { kind: 'delete', permission: 'billing:invoice' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const invoiceId = requireArg(context, 'invoice');

    await client.DELETE('/invoices/{invoiceId}', {
      params: { path: { invoiceId } },
      tcms: request,
    });

    reportWrite(out, json, { discarded: invoiceId }, [
      ['Discarded', invoiceId],
      ['Note', 'its hours are draftable again — nothing about them was changed'],
    ]);
  },
};

/**
 * `tcms budget set --project ACME --basis HOURS --amount 600`
 *
 * Costs `billing:budget` at **company** scope, not a project grant: a budget is a money decision
 * and the seven money keys are company-wide. A project's Manager sets no budget and reads the burn,
 * as a percentage and never as a currency (019 D-h).
 *
 * A `MONEY` basis requires `--currency` and an `HOURS` basis forbids it. `ck_budget_shape` holds
 * the same rule in the database, so this refusal and the server's cannot drift apart.
 */
const budgetSet: Command = {
  name: 'budget set',
  summary: "Set or replace a project's budget, in hours or in money",
  usage: 'tcms budget set --project ACME --basis HOURS --amount 600\n'
    + '       tcms budget set --project ACME --basis MONEY --amount 40000 --currency EUR',
  options: {
    basis: { type: 'string' },
    amount: { type: 'string' },
    currency: { type: 'string' },
  },
  write: { kind: 'edit', permission: 'billing:budget' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const projectId = await projectOf(context);

    const typed = requireOption(context, 'basis').toUpperCase();
    const basis = BUDGET_BASES.find((value) => value === typed);
    if (basis === undefined) {
      throw new UsageError(`--basis must be one of ${BUDGET_BASES.join(', ')}.`);
    }
    const currency = text(options['currency'])?.toUpperCase();
    if (basis === 'MONEY' && currency === undefined) {
      throw new UsageError('--currency is required for a MONEY budget, and forbidden for an HOURS one.');
    }
    if (basis === 'HOURS' && currency !== undefined) {
      throw new UsageError('--currency is forbidden for an HOURS budget: hours have no currency.');
    }

    const saved = await client.PUT('/projects/{projectId}/budget', {
      params: { path: { projectId } },
      body: present({
        basis,
        amount: strictNumber(requireOption(context, 'amount'), '--amount'),
        currency,
      }) as components['schemas']['BudgetInput'],
      tcms: request,
    });

    reportWrite(out, json, saved, [
      ['Project', show(saved.projectName)],
      ['Budget', basis === 'HOURS' ? `${saved.amountHours}h` : `${saved.amountMoney?.amount} ${saved.amountMoney?.currency}`],
      ['Burn', saved.burnPercent === null ? 'unknown — this project has no rate card' : `${saved.burnPercent}%`],
    ]);
  },
};

/** The contract's `BudgetBasis`, narrowed here so a typo is refused rather than decoded from a 400. */
const BUDGET_BASES = ['HOURS', 'MONEY'] as const;

/**
 * `tcms budget clear --project ACME`
 *
 * Costs `billing:budget`. A project with no budget is not deficient: the settings row reads
 * *no budget set* and the overview draws no panel at all. `204` whether or not there was one,
 * because the target state is the same either way.
 */
const budgetClear: Command = {
  name: 'budget clear',
  summary: "Remove a project's budget",
  usage: 'tcms budget clear --project ACME',
  options: {},
  write: { kind: 'delete', permission: 'billing:budget' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);

    await client.DELETE('/projects/{projectId}/budget', {
      params: { path: { projectId } },
      tcms: request,
    });

    reportWrite(out, json, { cleared: projectId }, [
      ['Cleared', projectId],
      ['Note', 'a project with no budget is a state, not a gap — nothing marks it as missing one'],
    ]);
  },
};

/**
 * `tcms expense record --project ACME --on 2026-09-02 --amount 240 --currency EUR --what "Device lab"`
 *
 * Costs `billing:expense`. **An expense is recorded and never invoiced** (scope D24, 019 D-j): D24
 * admits one line shape, approved time at a rate-card rate, and there is no option here or endpoint
 * anywhere that turns a cost into a line.
 *
 * An AI assistant's usage is exactly this kind of cost. Record it here; it is never charged to a
 * client.
 */
const expenseRecord: Command = {
  name: 'expense record',
  summary: 'Record a cost against a project — never an invoice line',
  usage: 'tcms expense record --project ACME --on 2026-09-02 --amount 240 --currency EUR --what "Device lab hire"',
  options: {
    on: { type: 'string' },
    amount: { type: 'string' },
    currency: { type: 'string' },
    what: { type: 'string' },
  },
  write: { kind: 'create', permission: 'billing:expense' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const projectId = await projectOf(context);

    const recorded = await client.POST('/expenses', {
      body: present({
        projectId,
        incurredOn: requireOption(context, 'on'),
        description: requireOption(context, 'what'),
        amount: strictNumber(requireOption(context, 'amount'), '--amount'),
        currency: requireOption(context, 'currency').toUpperCase(),
      }) as components['schemas']['ExpenseInput'],
      tcms: request,
    });

    reportWrite(out, json, recorded, [
      ['Recorded', show(recorded.description)],
      ['Expense', show(recorded.id)],
      ['Note', 'this is a cost and never an invoice line — time and materials only (D24)'],
    ]);
  },
};

/** `tcms expense remove <expenseId>` — costs `billing:expense`. Nothing references it. */
const expenseRemove: Command = {
  name: 'expense remove',
  summary: 'Remove a recorded expense',
  usage: 'tcms expense remove ex-1',
  options: {},
  write: { kind: 'delete', permission: 'billing:expense' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const expenseId = requireArg(context, 'expense');

    await client.DELETE('/expenses/{expenseId}', {
      params: { path: { expenseId } },
      tcms: request,
    });

    reportWrite(out, json, { deleted: expenseId }, [['Removed', expenseId]]);
  },
};

/**
 * `tcms rate-card set --client cl-1 --currency EUR --entry ALL_ROLES::90:2026-01-01`
 *
 * Costs `ratecard:manage`. **A full replacement including the entries**: `--entry` may repeat, and
 * the entries sent are the entries the card then has — one omitted is one removed. `PUT
 * /rate-cards/{id}` is the same shape as `PUT /clients/{clientId}` for the same reason: the screen
 * shows and submits the whole card.
 *
 * Each `--entry` is `SCOPE:TARGET:RATE:FROM`. `TARGET` is a user id for `PERSON`, a role id for
 * `ROLE`, and **empty** for `ALL_ROLES` — the shape `ck_rate_card_entry_shape` holds in the
 * database, refused here so a mistake is a message rather than a 400 to decode.
 *
 * **It reprices nothing already issued.** An issued line carries the rate as applied, as a number.
 * It does change every draft for this client on that draft's next read, which is the same decision
 * seen from the other side (019 D-c).
 */
const rateCardSet: Command = {
  name: 'rate-card set',
  summary: "Replace a client's rate card and every entry on it",
  usage: 'tcms rate-card set --client cl-1 --currency EUR \\\n'
    + '         --entry ALL_ROLES::90:2026-01-01 --entry PERSON:u-1:110:2026-07-01',
  options: { client: { type: 'string' }, currency: { type: 'string' }, entry: { type: 'string' } },
  write: { kind: 'edit', permission: 'ratecard:manage' },
  run: async (context) => {
    const { client, out, json, options, request } = context;
    const clientId = requireOption(context, 'client');
    const currency = requireOption(context, 'currency').toUpperCase();
    const entries = all(options['entry']).map((value) => entryFrom(value));
    if (entries.length === 0) {
      throw new UsageError('At least one --entry is required. A card with no entries prices nothing.');
    }

    /*
      A read-then-PUT, because the endpoint is a full replacement and this command names the client
      rather than the card. `tcms rate-card list` prints the card id per row; looking it up here
      means the common invocation is the one a person would type. A client with no card yet is a
      POST instead — the two are one command because "set a rate card" is one thought.
    */
    const slots = await client.GET('/rate-cards', { tcms: request });
    const existing = slots.find((slot) => slot.client.id === clientId)?.card ?? null;

    const body = { clientId, currency, entries } as components['schemas']['RateCardInput'];
    const saved = existing === null
      ? await client.POST('/rate-cards', { body, tcms: request })
      : await client.PUT('/rate-cards/{rateCardId}', {
        params: { path: { rateCardId: existing.id } },
        body,
        tcms: request,
      });

    reportWrite(out, json, saved, [
      ['Client', show(saved.client.name)],
      ['Currency', show(saved.currency)],
      ['Entries', `${saved.entries.length} — the entries sent are the entries the card has`],
      ['Note', 'nothing already issued was repriced; drafts for this client recompute on next read'],
    ]);
  },
};

/** `SCOPE:TARGET:RATE:FROM`, refused here rather than decoded from a 400. */
function entryFrom(value: string): components['schemas']['RateCardEntryInput'] {
  const parts = value.split(':');
  if (parts.length !== 4) {
    throw new UsageError(
      `--entry must be SCOPE:TARGET:RATE:FROM — got "${value}". TARGET is empty for ALL_ROLES.`,
    );
  }
  const [rawScope, target, rate, from] = parts as [string, string, string, string];
  const scope = RATE_SCOPES.find((known) => known === rawScope.toUpperCase());
  if (scope === undefined) {
    throw new UsageError(`--entry scope must be one of ${RATE_SCOPES.join(', ')} — got "${rawScope}".`);
  }
  if (scope === 'ALL_ROLES' && target !== '') {
    throw new UsageError('An ALL_ROLES entry names nobody: leave its TARGET empty.');
  }
  if (scope !== 'ALL_ROLES' && target === '') {
    throw new UsageError(`A ${scope} entry needs a TARGET — a user id for PERSON, a role id for ROLE.`);
  }
  /*
    `strictNumber` returns `number | undefined` — undefined for an absent option — and an entry's
    rate is neither absent nor optional: the shape above already refused a value with the wrong
    number of parts. Narrowed here rather than cast, so a `--entry PERSON:u-1::2026-01-01` is a
    message about the rate instead of a `null` reaching the server as one.
  */
  const hourlyRate = strictNumber(rate, '--entry rate');
  if (hourlyRate === undefined) {
    throw new UsageError(`--entry needs a rate — got "${value}", whose RATE is empty.`);
  }
  return {
    scope,
    personId: scope === 'PERSON' ? target : null,
    roleId: scope === 'ROLE' ? target : null,
    hourlyRate,
    effectiveFrom: from,
  };
}

/** The contract's `RateCardScope`, and the order the rate ladder walks it (019 D-d). */
const RATE_SCOPES = ['PERSON', 'ROLE', 'ALL_ROLES'] as const;

/**
 * `tcms rate-card remove <rateCardId>` — costs `ratecard:manage`.
 *
 * **Never refused because an invoice exists**, which is the difference from `DELETE
 * /clients/{clientId}`. An issued invoice does not reference the card: its lines carry the rate
 * they were priced at. Removing the card stops future hours being priceable and changes nothing
 * already sent.
 */
const rateCardRemove: Command = {
  name: 'rate-card remove',
  summary: "Remove a client's rate card",
  usage: 'tcms rate-card remove rc-1',
  options: {},
  write: { kind: 'delete', permission: 'ratecard:manage' },
  run: async (context) => {
    const { client, out, json, request } = context;
    const rateCardId = requireArg(context, 'rate-card');

    await client.DELETE('/rate-cards/{rateCardId}', {
      params: { path: { rateCardId } },
      tcms: request,
    });

    reportWrite(out, json, { deleted: rateCardId }, [
      ['Removed', rateCardId],
      ['Note', 'nothing already issued changed — an issued line carries the rate it was priced at'],
    ]);
  },
};

export const WRITES: readonly Command[] = [
  caseEdit,
  caseProposal,
  suiteCreate,
  suiteEdit,
  suiteStatus,
  docCreate,
  docEdit,
  docLink,
  docUnlink,
  docAdopt,
  planCreate,
  planEdit,
  planStatus,
  specImport,
  runCreate,
  runStatus,
  resultRecord,
  reviewComment,
  issueCreate,
  issueMove,
  issueBlock,
  issueUnblock,
  issueNeed,
  issueUnneed,
  issueComment,
  issueAttach,
  issueFileRemove,
  commentEdit,
  commentDelete,
  boardMove,
  rank,
  labelAdd,
  labelSet,
  stackAdd,
  stackRename,
  stackArchive,
  stackUnarchive,
  stackDelete,
  releaseEdit,
  releaseCut,
  releaseArea,
  releaseMovePart,
  releasePackSave,
  releaseRunbookSave,
  releaseFindingSave,
  releaseFindingNote,
  releaseRunStart,
  releaseRunResult,
  releaseRunFinish,
  issueEdit,
  issueCasesSet,
  issueAttachPr,
  timeLog,
  timeSubmit,
  timeApprove,
  staffingAllocate,
  staffingAbsence,
  clientCreate,
  clientContactAdd,
  billingDraft,
  billingIssue,
  billingDiscard,
  budgetSet,
  budgetClear,
  expenseRecord,
  expenseRemove,
  rateCardSet,
  rateCardRemove,
];
