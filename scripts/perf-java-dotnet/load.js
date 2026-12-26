// The k6 load for run.sh: one endpoint at a time, a fixed number of users, the same for both backends.
// Phases run one after another so that a slow endpoint cannot hide in another one's numbers.
import http from 'k6/http';
import { check } from 'k6';
import exec from 'k6/execution';

const BASE = `${__ENV.TARGET}/api/v1`;
const VUS = Number(__ENV.VUS || 16);
const WARMUP = Number(__ENV.WARMUP || 20);
const SECONDS = Number(__ENV.SECONDS || 5);
const WARMUP_CREATES = 700;
const BULK_CASES = Number(__ENV.BULK_CASES || 0); // > 0: only fill the database, measure nothing

const ENDPOINTS = {
  me: (d) => get(d, '/me'),
  projects: (d) => get(d, '/projects'),
  'case-list': (d) => get(d, `/projects/${d.project}/cases?size=50&page=${Math.floor(Math.random() * 10)}`),
  'case-detail': (d) => get(d, `/projects/${d.project}/cases/${d.cases[Math.floor(Math.random() * d.cases.length)]}`),
  'case-search': (d) => get(d, '/cases/search?q=checkout'),
  dashboard: (d) => get(d, `/projects/${d.project}/dashboard`),
  'case-create': (d) => createCase(d),
};
const NAMES = Object.keys(ENDPOINTS);

function plan() {
  if (BULK_CASES > 0) {
    return { bulk: { executor: 'shared-iterations', vus: 8, iterations: BULK_CASES, maxDuration: '5m', exec: 'bulk' } };
  }
  const scenarios = {
    warmup: { executor: 'constant-vus', vus: VUS, duration: `${WARMUP}s`, gracefulStop: '1s', exec: 'warmup' },
  };
  NAMES.forEach((name, i) => {
    scenarios[name] = {
      executor: 'constant-vus',
      vus: VUS,
      duration: `${SECONDS}s`,
      startTime: `${WARMUP + 1 + i * (SECONDS + 1)}s`,
      gracefulStop: '1s',
      exec: 'measure',
      env: { ENDPOINT: name },
    };
  });
  return scenarios;
}

// k6 reports a per-scenario figure only when a threshold names it. Only the failure ones are real
// gates; the others always pass.
const thresholds = {};
if (BULK_CASES === 0) {
  for (const name of NAMES) {
    thresholds[`http_req_duration{scenario:${name}}`] = ['max>=0'];
    thresholds[`http_reqs{scenario:${name}}`] = ['count>=0'];
    thresholds[`http_req_failed{scenario:${name}}`] = ['rate==0'];
  }
}

export const options = {
  scenarios: plan(),
  thresholds,
  summaryTrendStats: ['med', 'p(95)', 'p(99)', 'max'],
};

function get(d, path) {
  return http.get(BASE + path, { headers: d.headers });
}

function createCase(d) {
  return http.post(
    `${BASE}/projects/${d.project}/cases`,
    JSON.stringify({
      title: `Checkout keeps the basket ${__VU}-${__ITER}`,
      description: 'Written by scripts/perf-java-dotnet.',
      stepFormat: 'STRUCTURED',
      priority: 'MEDIUM',
      automationStatus: 'MANUAL',
      tags: ['perf', `perf-${__ITER % 10}`],
      steps: [1, 2, 3, 4, 5].map((s) => ({ action: `Do step ${s}`, testData: `value ${s}`, expectedResult: `Step ${s} worked` })),
    }),
    { headers: d.headers },
  );
}

export function setup() {
  const login = http.post(
    `${BASE}/auth/login`,
    JSON.stringify({ email: 'admin@northwind.test', password: 'tcms-demo-2026' }),
    { headers: { 'Content-Type': 'application/json' } },
  );
  if (login.status !== 200) throw new Error(`sign-in answered ${login.status}: ${login.body}`);
  const d = { headers: { Authorization: `Bearer ${login.json('token')}`, 'Content-Type': 'application/json' } };
  const projects = get(d, '/projects').json();
  const web = (projects.items || projects).find((p) => p.key === 'WEB');
  d.project = web.id;
  d.cases = get(d, `/projects/${d.project}/cases?size=200`).json('items').map((c) => c.id);

  // One answer of each read, so run.sh can tell whether both backends did the same work.
  if (BULK_CASES === 0) {
    const reads = {
      me: '/me',
      projects: '/projects',
      'case-list': `/projects/${d.project}/cases?size=50&page=3`,
      'case-detail': `/projects/${d.project}/cases/${d.cases[0]}`,
      'case-search': '/cases/search?q=checkout',
      dashboard: `/projects/${d.project}/dashboard`,
    };
    for (const [name, path] of Object.entries(reads)) console.log(`ANSWER ${name} ${get(d, path).body}`);
  }
  return d;
}

function verify(res, name) {
  check(res, { [`${name} answered 2xx`]: (r) => r.status >= 200 && r.status < 300 });
}

export function warmup(d) {
  // Reads and writes alike, so that both JITs have seen every path before anything is measured.
  // The number of cases written is fixed: written for as long as the warm-up lasts, the faster backend
  // would be measured on the bigger database.
  const i = exec.scenario.iterationInTest;
  let name = NAMES[i % NAMES.length];
  if (name === 'case-create' && i >= WARMUP_CREATES * NAMES.length) name = 'me';
  verify(ENDPOINTS[name](d), name);
}

export function measure(d) {
  verify(ENDPOINTS[__ENV.ENDPOINT](d), __ENV.ENDPOINT);
}

export function bulk(d) {
  verify(createCase(d), 'bulk create');
}

export function handleSummary(data) {
  const failed = data.metrics.checks ? data.metrics.checks.values.fails : 0;
  if (BULK_CASES > 0) return { stdout: `bulk: ${BULK_CASES} cases, ${failed} failed\n` };
  const endpoints = {};
  for (const name of NAMES) {
    const t = data.metrics[`http_req_duration{scenario:${name}}`].values;
    endpoints[name] = {
      rps: data.metrics[`http_reqs{scenario:${name}}`].values.count / SECONDS,
      p50: t.med,
      p95: t['p(95)'],
      p99: t['p(99)'],
      failedRate: data.metrics[`http_req_failed{scenario:${name}}`].values.rate,
    };
  }
  return { stdout: JSON.stringify({ failedChecks: failed, endpoints }) + '\n' };
}
