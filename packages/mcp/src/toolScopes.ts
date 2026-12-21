/**
 * Which tools write, derived from the registry for the assistant gateway.
 *
 * The gateway sits in front of this server and has to know, before it has asked anything, which
 * tools need the `write` grant. It is its own npm project and may not import this one, so the answer
 * is generated into `packages/gateway/src/tools.generated.json` by `scripts/gen-tool-scopes.mjs`, and
 * `toolScopes.test.ts` fails when the registry moves without it.
 */
import { annotationsFor, deletes, type ToolDefinition } from './tool.js';

export interface ToolScope {
  name: string;
  /** Not `readOnlyHint`: an outside assistant needs the `write` grant for it. */
  write: boolean;
  /** Has a delete arm, so it is consequential (`destructiveHint`) and the server asks before it. */
  deletes: boolean;
}

export function toolScopes(tools: readonly ToolDefinition[]): ToolScope[] {
  return tools
    .map((tool) => ({ name: tool.name, write: !annotationsFor(tool)['readOnlyHint'], deletes: deletes(tool) }))
    .sort((left, right) => left.name.localeCompare(right.name, 'en'));
}

export function renderToolScopes(tools: readonly ToolDefinition[]): string {
  return `${JSON.stringify(toolScopes(tools), null, 2)}\n`;
}
