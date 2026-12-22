/** Writes the gateway's list of tools from the built registry: `npm run gen:tool-scopes -w @tcms/mcp`. */
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

import { TOOLS } from '../dist/tools.js';
import { renderToolScopes } from '../dist/toolScopes.js';

const out = fileURLToPath(new URL('../../gateway/src/tools.generated.json', import.meta.url));
writeFileSync(out, renderToolScopes(TOOLS));
process.stdout.write(`wrote ${out}\n`);
