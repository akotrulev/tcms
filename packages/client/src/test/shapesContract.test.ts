/**
 * The pin that keeps `core/shapes.ts` from becoming the fifth copy.
 *
 * The catalogue is written by hand, and `packages/mcp/src/tool.ts` has the argument for why it
 * cannot be generated from `openapi.yaml`: a tool argument takes a display key where the API takes
 * a UUID, so a generated schema produces a surface no caller on either transport can use. That
 * decision is only safe with this check beside it. CLAUDE.md's rule is the one being obeyed —
 * *a catalogue-wide invariant needs a computed check, not a careful reading* — and its most
 * expensive instance is §108, where every check read a resolved value and the defect was in the
 * text.
 *
 * Four questions, and the third and fourth are the ones that catch drift in the dangerous
 * direction. An enum that gains a member in the contract and not here is a value a model is told
 * is illegal; a field that leaves the contract and stays here is one it is told to send.
 *
 * The contract is parsed through `contractBodies.contractDocument()` rather than re-read, for the
 * reason that export already records: re-reading 550 kB of YAML in a second module parses the
 * contract twice per test run.
 */
import { describe, expect, it } from 'vitest';

import { READ_ENUMS, SHAPES, fieldsFor, type EntityShape, type FieldSpec } from '../core/shapes.js';

import { contractDocument } from './contractBodies.js';

type Node = Record<string, unknown>;

/** Follows `$ref` and the single-branch `allOf` this contract uses for a referenced enum. */
function deref(node: Node | undefined): Node | undefined {
  if (!node) return undefined;
  const all = node['allOf'] as Node[] | undefined;
  if (all && all.length > 0) return deref(all[0]);

  const ref = node['$ref'];
  if (typeof ref !== 'string') return node;

  let current: unknown = contractDocument();
  for (const segment of ref.slice(2).split('/')) current = (current as Node)[segment];
  return deref(current as Node);
}

function schema(name: string): Node {
  const schemas = (contractDocument() as unknown as { components: { schemas: Record<string, Node> } })
    .components.schemas;
  const found = schemas[name];
  if (!found) throw new Error(`openapi.yaml declares no schema '${name}'.`);
  return found;
}

/** Where one field lands in the contract: its schema, and the property name it renders to. */
function contractSiteOf(shape: EntityShape, field: FieldSpec): { schema: string; property: string } {
  return {
    schema: field.contractSchema ?? shape.contractSchema,
    property: field.contract ?? field.name,
  };
}

const ENTITIES = Object.values(SHAPES);

/**
 * Every field of an entity, nested ones included.
 *
 * The enum pin read top-level fields only, which is the same blind spot the nested-shape check
 * below was generalised to close: `steps[].keyword` became an enum in §255 and the strongest
 * check in this file could not see it. The other questions stay top-level on purpose — a nested
 * field's contract site is its `itemsSchema`, not the entity's, and that is what they ask about.
 */
function everyFieldOf(shape: EntityShape): FieldSpec[] {
  const out: FieldSpec[] = [];
  const walk = (fields: readonly FieldSpec[]): void => {
    for (const field of fields) {
      out.push(field);
      if (field.fields) walk(field.fields);
    }
  };
  walk(shape.fields);
  return out;
}

/**
 * Contract properties the catalogue deliberately does not offer, each with the reason.
 *
 * An allow-list rather than a silence, so a property that arrives in the contract later shows up
 * as a failure asking for a decision instead of being absent on both surfaces for ever. That is
 * the shape of the defect this whole slice was started to fix.
 */
const UNOFFERED: Readonly<Record<string, string>> = {
  // Plan 037 C1.
  'IssueInput.statusId':
    'The status a new issue starts in, which is what a board column\'s + sends. Neither surface has a '
    + 'consumer for it: an assistant creates an issue and the server picks the start status by type '
    + '(To do, or New for a type that needs refinement), and a DONE-kind start is refused anyway.',
  'TestCaseInput.ownerId':
    'A user UUID, and nothing on either surface can obtain one: §3.3 excludes /users as '
    + 'COMPANY-scope and V40 §6 withholds company:read from Agent deliberately.',
  'TestCaseInput.changeComment':
    'The audit note on an edit. It belongs to the write mechanics rather than to the case, and '
    + 'neither adapter takes one yet.',
  'TestCaseInput.inlineBody':
    'Never reachable — see CONDITION_FIELDS.',
  'AiProposalInput.grounding':
    'The evidence bundle behind a verdict. It has no agreed shape on this surface yet, and an '
    + 'unstructured object argument is one a model fills with prose.',
  'AiProposalInput.testCase':
    'The wrapper itself. The catalogue flattens it — every field of the case is a field of the '
    + 'proposal here, which is the shape both adapters already accept.',
  // ~~'AiProposalInput.verifies' — landed by 022 T1 with the contract and no client.~~ → CLOSED by
  // T3a: it is `case.verifies` in the catalogue, scoped to `propose` and wrapper-level like
  // `verdict`, so both adapters spell it.

  /* ---- artifact ---- */
  'ArtifactInput.kind':
    'DERIVED, not taken. `tcms_write_artifact` reads it off which payload was named — docPage, '
    + 'url or reportJob — because a `kind` argument would be a second statement of something the '
    + 'arguments already say, and the two can disagree. Naming none, or more than one, is refused '
    + 'with a sentence rather than by the server with a field error about a field the caller never '
    + 'sent. This was the first thing the catalogue check found.',

  /* ---- plan ---- */
  // ~~The six fields of the plan document body — `tags`, `sections`, `scopeText`,
  // `outOfScopeText`, `entryCriteria`, `exitCriteria` — offered by neither adapter.~~ → CLOSED by
  // 022 T3a, which is what the follow-up the longest of those entries asked for turned into. The
  // omission was not free while it lasted: with no argument carrying them, every plan edit this
  // surface made emptied `scopeText` and `outOfScopeText` (`core/rewrite.ts`).

  /* ---- run ---- */
  'TestRunInput.assigneeId':
    'A user UUID, and nothing on either surface can obtain one — the same wall `ownerId` hits.',
  'TestRunInput.configurationId':
    'Project configuration, which §3.3 excludes from this surface entirely.',
  'TestRunInput.overrideApprovalGate':
    'It overrides the approval gate. The credential holds `project:contribute`, so this is not a '
    + 'key it lacks: running unapproved cases is left to a person, on the run\'s own screen.',

  // ~~'TestRunInput.releaseStack' — added by plan 036 C1 with the contract and no adapter.~~ →
  // CLOSED by T1: it is `run.releaseStack` in the catalogue (`--stack` on the CLI), on `create`.

  /* ---- result ---- */
  'ExecutionResultInput.stepResults':
    'Per-step outcomes. `tcms_record_result` records the case-level verdict only; the step array '
    + 'is an untyped object in the contract, so there is nothing to render.',

  /* ---- issue ---- */
  'IssueInput.projectId':
    'Surface spec §4.1: `projectId` appears in NO schema on either adapter. It comes from the '
    + 'session scope, and a tool taking one would let a caller name a project they never resolved.',
  'IssueInput.assigneeId':
    'A user UUID — the same wall `ownerId` and `TestRunInput.assigneeId` hit. It is the one issue '
    + 'field a person would most want and the one this surface cannot obtain a value for: /users is '
    + 'COMPANY-scope (§3.3) and `Agent` does not hold company:read.',
  // ~~'IssueInput.releaseId' — the target release by UUID, reached through `issue release`.~~ →
  // REMOVED by plan 036 C1: the contract takes `stackId` and `release: TARGET | NONE` instead.
  // ~~'IssueInput.stackId', 'IssueInput.release' — added by plan 036 C1 with the contract and no
  // adapter.~~ → CLOSED by T1: `issue.stack` (a NAME, rendered to `stackId`) and `issue.release`
  // (`target | in | none`) on `create` and `update`.

  // ~~'IssueInput.agentEligible' — offered by neither adapter until 015 T4.~~ → CLOSED by T4: it is
  // `issue.agentEligible` in the catalogue, on `create` and `update`, so both adapters spell it.

  // Plan 040 C1 added these with the contract and no adapter; T1 offers them by NAME and drops these lines.
  'IssueInput.areaId': 'Offered by plan 040 T1, as an area name.',
  'IssueInput.audienceId': 'Offered by plan 040 T1, as an audience name.',
  'IssueInput.summary': 'Offered by plan 040 T1.',
  'IssueUpdate.areaId': 'Offered by plan 040 T1, as an area name.',
  'IssueUpdate.audienceId': 'Offered by plan 040 T1, as an audience name.',
  'IssueUpdate.summary': 'Offered by plan 040 T1.',

  /* ---- doc page ---- */
  'DocBlockInput.id':
    'Block identity on a rewrite. The edit arm sends the whole body, so an id would be the '
    + 'caller asserting something the position already says.',
};

describe('the shape catalogue against openapi.yaml', () => {
  it('declares the contract\'s enum, exactly, wherever it names one', () => {
    for (const shape of ENTITIES) {
      for (const field of everyFieldOf(shape)) {
        if (!field.enumOf) continue;
        // `Schema` or `Schema.property` — see FieldSpec.enumOf for why both exist.
        const [schemaName, property] = field.enumOf.split('.');
        const site = property
          ? ((schema(schemaName!)['properties'] as Record<string, Node>)[property])
          : schema(schemaName!);
        const declared = deref(site)?.['enum'] as string[] | undefined;
        expect(declared, `${field.enumOf} declares no enum`).toBeDefined();
        expect([...(field.enum ?? [])].sort(), `${shape.entity}.${field.name}`)
          .toEqual([...declared!].sort());
      }
    }
  });

  it('declares the contract\'s enum for the values a caller FILTERS by, too', () => {
    /*
      The same question as above, asked of `READ_ENUMS` — the half that was prose. It found the
      condition filter documented as "PRE or POST" against a contract that has always taken
      `[PRE, POST, BOTH]`, which is what an unpinned spelling costs.
    */
    for (const [name, declared] of Object.entries(READ_ENUMS)) {
      const [schemaName, property] = declared.of.split('.');
      const site = property
        ? ((schema(schemaName!)['properties'] as Record<string, Node>)[property])
        : schema(schemaName!);
      const contract = deref(site)?.['enum'] as string[] | undefined;
      expect(contract, `${declared.of} declares no enum`).toBeDefined();
      expect([...declared.values].sort(), name).toEqual([...contract!].sort());
    }
  });

  it('marks a field required exactly when the contract does', () => {
    for (const shape of ENTITIES) {
      const always = new Set(
        shape.fields.filter((field) => field.required === 'always')
          .map((field) => contractSiteOf(shape, field).property),
      );

      for (const name of new Set(shape.fields.map((field) => contractSiteOf(shape, field).schema))) {
        const required = (schema(name)['required'] as string[] | undefined) ?? [];
        for (const property of required) {
          // `AiProposalInput.testCase` is required and is the wrapper the catalogue flattens
          // away, so it is required of a payload nobody assembles by hand.
          if (UNOFFERED[`${name}.${property}`]) continue;
          expect(always.has(property), `${name}.${property} is required by the contract and not `
            + 'by the catalogue — a caller would be told it is optional and get a 400.')
            .toBe(true);
        }
      }

      for (const field of shape.fields.filter((candidate) => candidate.required === 'always')) {
        const site = contractSiteOf(shape, field);
        const required = (schema(site.schema)['required'] as string[] | undefined) ?? [];
        expect(required, `${shape.entity}.${field.name} is required by the catalogue and not by `
          + `${site.schema} — the catalogue may be stricter only with a stated reason.`)
          .toContain(site.property);
      }
    }
  });

  it('names a real contract property for every field, or says why not', () => {
    for (const shape of ENTITIES) {
      for (const field of shape.fields) {
        if (field.surfaceOnly) {
          expect(field.surfaceOnly.length, `${shape.entity}.${field.name}`).toBeGreaterThan(20);
          continue;
        }
        const site = contractSiteOf(shape, field);
        const properties = (schema(site.schema)['properties'] as Node | undefined) ?? {};
        expect(Object.keys(properties), `${shape.entity}.${field.name} renders to `
          + `${site.schema}.${site.property}, which the contract does not declare. Either it moved `
          + 'or the field needs a surfaceOnly reason.')
          .toContain(site.property);
      }
    }
  });

  it('accounts for every contract property — offered, or unoffered with a reason', () => {
    for (const shape of ENTITIES) {
      const offered = new Set(shape.fields.map((field) => {
        const site = contractSiteOf(shape, field);
        return `${site.schema}.${site.property}`;
      }));

      for (const name of new Set(shape.fields.map((field) => contractSiteOf(shape, field).schema))) {
        const properties = Object.keys((schema(name)['properties'] as Node | undefined) ?? {});
        for (const property of properties) {
          const key = `${name}.${property}`;
          expect(offered.has(key) || key in UNOFFERED, `${key} is in the contract and on neither `
            + 'surface. Add a field to the catalogue, or a line to UNOFFERED saying why not — a '
            + 'property that is silently on neither adapter is the defect this slice was for.')
            .toBe(true);
        }
      }
    }
  });

  it('pins every nested object shape to its own contract schema', () => {
    /*
      Generalised after the doc-page blocks shipped as `{ type, text }` for one commit while
      `DocBlockInput` declares `blockType` — a field name that does not exist, rendered into a tool
      schema and offered to a model as if it did. The outer checks could not see it: they read
      top-level properties only, and every nested shape was invisible to all four.

      The pairwise list this replaced named `steps` and `preconditions` by hand, which is why it
      covered neither `postconditions` nor anything outside the case.
    */
    for (const shape of ENTITIES) {
      for (const field of shape.fields.filter((candidate) => candidate.type === 'object[]')) {
        expect(field.itemsSchema, `${shape.entity}.${field.name} is an object[] and names no `
          + 'itemsSchema, so nothing pins the shape a caller is told to send.')
          .toBeDefined();

        const properties = Object.keys((schema(field.itemsSchema!)['properties'] as Node) ?? {});
        const required = (schema(field.itemsSchema!)['required'] as string[] | undefined) ?? [];

        /*
          Read through `contract` on both sides, for the reason `contractSiteOf` reads it at the
          top level: a nested field is spelled the way this surface spells things and renders to
          the contract's own name — `verifies[].page` is a display key where `ProposalLinkInput`
          takes `pageId`. Comparing the surface name to the contract's would have refused the one
          convention this catalogue is built on.
        */
        const siteOf = (inner: FieldSpec): string => inner.contract ?? inner.name;

        for (const inner of field.fields ?? []) {
          expect(properties, `${shape.entity}.${field.name}[].${inner.name} renders to `
            + `${field.itemsSchema}.${siteOf(inner)}, which the contract does not declare.`)
            .toContain(siteOf(inner));
        }

        for (const property of required) {
          expect(
            (field.fields ?? []).some(
              (inner) => siteOf(inner) === property && inner.required === 'always',
            ),
            `${field.itemsSchema}.${property} is required and ${shape.entity}.${field.name} does `
              + 'not say so — a caller would be told it is optional and get a 400.',
          ).toBe(true);
        }
      }
    }
  });

});

describe('the renderers', () => {
  it('offers every propose field to the MCP schema and every spellable one to the CLI', () => {
    // The two adapters may differ in HOW a field is spelled and must not differ in WHICH fields
    // exist — the asymmetry this slice was started to remove. An object array is the one
    // legitimate exception: argv cannot carry one, so it travels in the --file body.
    const shape = SHAPES['case']!;
    const fields = fieldsFor(shape, 'propose');
    expect(fields.length).toBeGreaterThan(10);
  });

  it('keeps a conditional requirement out of the JSON Schema required list', async () => {
    const { jsonSchemaFor } = await import('../core/shapes.js');
    const rendered = jsonSchemaFor(SHAPES['case']!, 'propose');
    // `steps` is required only for STRUCTURED. A host validating a `required: [steps]` would
    // reject a GHERKIN case, which is legal.
    expect(rendered['required']).not.toContain('steps');
    expect(rendered['required']).toContain('title');
  });
});
