/**
 * The file and comment verbs (plan 035 T1) against a running instance: the built CLI, the stdio MCP
 * server and the `--http` one, each as its own process, and the `curl` line run as printed.
 *
 *   npm run build
 *   TCMS_URL=http://localhost:8080 TCMS_TOKEN=tcms_… node scripts/smoke-files.mjs
 *
 * The token must see exactly one project. It raises one issue there and leaves it behind, so use a
 * throwaway instance. The instance's public address (`TCMS_BASE_URL`) must reach its API, or the
 * upload link points at nothing. Exits 1 on the first thing that is not as expected.
 */
import { spawn, spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, truncateSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';
import { StreamableHTTPClientTransport } from '@modelcontextprotocol/sdk/client/streamableHttp.js';
import { ElicitRequestSchema } from '@modelcontextprotocol/sdk/types.js';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const CLI = join(root, 'cli/dist/main.js');
const MCP = join(root, 'mcp/dist/main.js');
const { TCMS_URL, TCMS_TOKEN } = process.env;
const HTTP_PORT = 18099;

if (!TCMS_URL || !TCMS_TOKEN) {
  console.error('Set TCMS_URL and TCMS_TOKEN.');
  process.exit(2);
}

const work = mkdtempSync(join(tmpdir(), 'tcms-smoke-'));
// A one-pixel PNG.
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhWpBsQAAAABJRU5ErkJggg==',
  'base64',
);
const shot = join(work, "snímek o'clock.png");
writeFileSync(shot, PNG);
const log = join(work, 'trace.log');
writeFileSync(log, 'line one\n');

function check(holds, what, detail = '') {
  if (!holds) {
    console.error(`FAIL  ${what}\n${detail}`);
    process.exit(1);
  }
  console.log(`ok    ${what}`);
}

function cli(args, expected = 0, what = args.join(' ')) {
  const ran = spawnSync('node', [CLI, ...args], { encoding: 'utf8', cwd: work });
  check(ran.status === expected, `cli ${what} → exit ${expected}`, `exit ${ran.status}\n${ran.stderr}`);
  return ran;
}

const json = (args) => JSON.parse(cli([...args, '--json']).stdout);

/* ------------------------------------------------------------------ the CLI ---- */

const key = json(['issue', 'create', '--type', 'Story', '--title', 'Files smoke']).key;

const attached = json(['issue', 'attach', key, shot, log]).attachments;
check(attached.length === 2, 'attach put both files on the issue');
const picture = attached.find((file) => file.filename.endsWith('.png'));
check(picture?.filename === "snímek o'clock.png", 'a non-ASCII name survives multipart', picture?.filename);
check(picture.contentType === 'image/png', 'the type was stated', picture.contentType);
check(json(['issue', 'files', key]).length === 2, 'files lists them');

const out = join(work, 'back.png');
cli(['issue', 'file-get', key, picture.id, '--out', out]);
check(readFileSync(out).equals(PNG), 'the same bytes come back');
cli(['issue', 'file-get', key, picture.id], 2, 'file-get over an existing name');

const comment = json(['issue', 'comment', key, '--body', 'See the log.', '--file', log]);
check(comment.attachments.length === 1, 'comment --file claimed the draft');
const edited = json(['comment', 'edit', key, comment.id, '--body', 'Corrected.', '--file', shot]);
check(edited.attachments.length === 2, 'comment edit claimed a second file');

cli(['issue', 'attach', key, join(work, 'absent.png')], 2, 'attach a missing path');
const big = join(work, 'big.bin');
writeFileSync(big, '');
truncateSync(big, 105 * 1024 * 1024 + 1);
const refused = spawnSync('node', [CLI, 'issue', 'attach', key, big], { encoding: 'utf8' });
check(refused.status === 2 && refused.stderr.includes('100 MB'), 'a file over the limit is refused',
  `exit ${refused.status}\n${refused.stderr}`);

cli(['comment', 'delete', key, comment.id], 130, 'comment delete with nobody to ask');
cli(['comment', 'delete', key, comment.id, '--yes']);
cli(['issue', 'file-remove', key, picture.id, '--yes']);
cli(['issue', 'file-get', key, picture.id], 5, 'file-get of a removed file');

/* -------------------------------------------------------------------- MCP ---- */

async function connect(transport, confirm) {
  const client = new Client({ name: 'smoke', version: '0.0.0' }, { capabilities: { elicitation: {} } });
  client.setRequestHandler(ElicitRequestSchema, () => ({ action: 'accept', content: { confirm } }));
  await client.connect(transport);
  return client;
}

async function tool(client, name, args, failing = false) {
  const result = await client.callTool({ name, arguments: args });
  check(Boolean(result.isError) === failing, `mcp ${name}${failing ? ' refuses' : ''}`,
    JSON.stringify(result.content));
  return result;
}

const local = await connect(new StdioClientTransport({
  command: 'node', args: [MCP], env: { ...process.env },
}), true);

const sent = (await tool(local, 'tcms_issue_attach', { issue: key, paths: [shot] })).structuredContent.data;
const id = sent.attached[0].id;
await tool(local, 'tcms_issue_files', { issue: key });
const seen = await tool(local, 'tcms_issue_file_read', { issue: key, file: id });
check(seen.content[0].type === 'image' && seen.content[0].data === PNG.toString('base64'),
  'file_read answers the picture');
const opened = (await tool(local, 'tcms_read_issue', { issue: key, comments: true })).structuredContent.data;
check(opened.attachments.some((file) => file.id === id), 'read_issue lists the file');
const posted = (await tool(local, 'tcms_write_issue', { action: 'comment', issue: key, body: 'From MCP.' }))
  .structuredContent.data;
await tool(local, 'tcms_comment_edit', { issue: key, commentId: posted.id, body: 'Edited.' });
await tool(local, 'tcms_comment_delete', { issue: key, commentId: posted.id });
await tool(local, 'tcms_issue_file_remove', { issue: key, file: id });
await tool(local, 'tcms_issue_file_read', { issue: key, file: id }, true);
await local.close();

/* --------------------------------------------------------------- MCP, hosted ---- */

const server = spawn('node', [MCP, '--http', '--port', String(HTTP_PORT)], { stdio: 'pipe' });
process.on('exit', () => server.kill());
await new Promise((resolve) => { server.stderr.once('data', resolve); });

const hosted = await connect(new StreamableHTTPClientTransport(
  new URL(`http://127.0.0.1:${HTTP_PORT}/mcp`),
  { requestInit: { headers: { authorization: `Bearer ${TCMS_TOKEN}` } } },
), false);

await tool(hosted, 'tcms_issue_attach', { issue: key, paths: [shot] }, true);
const link = (await tool(hosted, 'tcms_issue_attach', { issue: key, filename: "snímek o'clock.png" }))
  .structuredContent.data;
const curl = spawnSync('sh', ['-c', `${link.curl} -sS`], { encoding: 'utf8', cwd: work });
const draft = JSON.parse(curl.stdout || '{}');
check(draft.filename === "snímek o'clock.png" && draft.contentType === 'image/png',
  'the curl line stores the file under its name and type', curl.stdout + curl.stderr);
await tool(hosted, 'tcms_issue_attach', { issue: key, draftIds: [draft.id] });
await tool(hosted, 'tcms_issue_attach', { issue: key, draftIds: [draft.id] }, true);
const again = spawnSync('sh', ['-c', `${link.curl} -sS`], { encoding: 'utf8', cwd: work });
check(again.stdout.includes('link-expired'), 'a link takes one file', again.stdout);
const kept = await tool(hosted, 'tcms_issue_file_remove', { issue: key, file: draft.id });
check(kept.content[0].text.startsWith('Not confirmed'), 'a declined delete deletes nothing');
await hosted.close();

console.log(`\nDone. ${key} holds what was left.`);
process.exit(0);
