import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

import { renderToolScopes, toolScopes } from './toolScopes.js';
import { TOOLS } from './tools.js';
import { annotationsFor } from './tool.js';

const COMMITTED = new URL('../../gateway/src/tools.generated.json', import.meta.url);

describe('the gateway tool list (039 AC6, AC21)', () => {
  it('TP-129 AC6 AC21 matches the registry; `npm run gen:tool-scopes -w @tcms/mcp` regenerates it', () => {
    expect(readFileSync(COMMITTED, 'utf8')).toBe(renderToolScopes(TOOLS));
  });

  it('TP-129 AC6 is out of date the moment a tool is added', () => {
    const added = { ...TOOLS[0]!, name: 'tcms_temporary' as const };
    expect(renderToolScopes([...TOOLS, added])).not.toBe(readFileSync(COMMITTED, 'utf8'));
  });

  it('TP-129 AC21 marks every tool that writes and no tool that only reads', () => {
    const marked = new Map(toolScopes(TOOLS).map((tool) => [tool.name, tool.write]));
    expect(marked.size).toBe(TOOLS.length);
    for (const tool of TOOLS) {
      expect(marked.get(tool.name), tool.name).toBe(!annotationsFor(tool)['readOnlyHint']);
    }
    expect(marked.get('tcms_whoami')).toBe(false);
    expect(marked.get('tcms_write_case')).toBe(true);
  });
});
