// Prints the comparison as Markdown: the median of each backend's passes, and how far apart those passes
// were, because a difference smaller than that spread is not a result.
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const dir = process.argv[2];
const passes = readdirSync(dir)
  .filter((f) => f.endsWith('.json'))
  .sort((a, b) => parseInt(a, 10) - parseInt(b, 10))
  .map((f) => ({ ...JSON.parse(readFileSync(join(dir, f), 'utf8')), log: readFileSync(join(dir, f.replace('.json', '.log')), 'utf8') }));
const java = passes.filter((p) => p.backend === 'java');
const dotnet = passes.filter((p) => p.backend === 'dotnet');
if (!java.length || !dotnet.length) throw new Error(`need a pass of each backend in ${dir}`);

const median = (xs) => {
  const s = [...xs].sort((a, b) => a - b);
  return (s[Math.floor((s.length - 1) / 2)] + s[Math.ceil((s.length - 1) / 2)]) / 2;
};
const spread = (xs) => Math.round(((Math.max(...xs) - Math.min(...xs)) / median(xs)) * 100);
const ms = (x) => (x < 10 ? x.toFixed(1) : x.toFixed(0));
const row = (label, key, show) => console.log(`| ${label} | ${show(median(java.map((p) => p[key])))} | ${show(median(dotnet.map((p) => p[key])))} |`);

console.log(`Passes: ${passes.map((p) => p.backend).join(', ')}\n`);
console.log('| | Java | .NET |\n|---|---:|---:|');
row('Start to ready (s)', 'readyMs', (x) => (x / 1000).toFixed(1));
row('Memory, idle (MB)', 'idleMb', (x) => x.toFixed(0));
row('Memory, after load (MB)', 'loadedMb', (x) => x.toFixed(0));

console.log('\n| Endpoint | Java req/s | .NET req/s | .NET / Java | Java p50 / p95 / p99 (ms) | .NET p50 / p95 / p99 (ms) | Spread of req/s, Java / .NET |');
console.log('|---|---:|---:|---:|---:|---:|---:|');
for (const name of Object.keys(java[0].load.endpoints)) {
  const pick = (ps, k) => ps.map((p) => p.load.endpoints[name][k]);
  const j = median(pick(java, 'rps'));
  const d = median(pick(dotnet, 'rps'));
  const times = (ps) => ['p50', 'p95', 'p99'].map((k) => ms(median(pick(ps, k)))).join(' / ');
  console.log(`| ${name} | ${j.toFixed(0)} | ${d.toFixed(0)} | ${(d / j).toFixed(2)}x | ${times(java)} | ${times(dotnet)} | ${spread(pick(java, 'rps'))}% / ${spread(pick(dotnet, 'rps'))}% |`);
}

// The two backends have to do the same work for any of this to mean something.
const answers = (log) => Object.fromEntries([...log.matchAll(/ANSWER (\S+) (.*?)" source=console/g)].map((m) => [m[1], JSON.parse(JSON.parse(`"${m[2]}"`))]));
const canonical = (v) =>
  Array.isArray(v) ? v.map(canonical)
    : v && typeof v === 'object' ? Object.fromEntries(Object.keys(v).sort().map((k) => [k, canonical(v[k])]))
      : v;
const differences = (a, b, path, out) => {
  if (a && b && typeof a === 'object' && typeof b === 'object') {
    for (const k of new Set([...Object.keys(a), ...Object.keys(b)])) differences(a[k], b[k], `${path}.${k}`, out);
  } else if (a !== b) out.push(`${path}: ${JSON.stringify(a)} / ${JSON.stringify(b)}`);
  return out;
};
const a = answers(java[0].log);
const b = answers(dotnet[0].log);
console.log('\nSame answer from both:');
for (const name of Object.keys(a)) {
  const diff = differences(canonical(a[name]), canonical(b[name]), name, []);
  console.log(`- ${name}: ${diff.length ? `${diff.length} fields differ, first ${diff.slice(0, 3).join('; ')}` : 'identical'}`);
}
if (!Object.keys(a).length) console.log('- not compared: no answers in the log');

const failed = passes.reduce((n, p) => n + p.load.failedChecks, 0);
console.log(`\nFailed requests: ${failed}`);
if (failed) process.exitCode = 1;
