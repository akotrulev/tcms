#!/usr/bin/env bash
# The telemetry smoke (plan 026 §4, O1): proves a trace, its log lines and a set of metrics reached
# Tempo, Loki and Prometheus, read back through Grafana's datasource proxy — the same path a person's
# Explore query takes, so a broken datasource fails here too.
#
#   deploy/local/smoke.sh <trace-id> <metric>...
#   deploy/local/smoke.sh span:<span-name> <metric>...
#
#   <trace-id>  32 hex chars. Tempo must hold the trace; Loki must hold a log line carrying it
#               (structured metadata `trace_id`, which the OTLP log path writes).
#   span:<name> Instead of an id: the most recent trace Tempo's search has indexed holding a span of that
#               name (TraceQL `{name="<name>"}`; search lags ingest by seconds), then the same two checks.
#   <metric>    One per argument. A Prometheus name (`tcms_outbox_delivered_total`) is queried exactly;
#               an OTel name with dots (`tcms.outbox.delivered`) is translated to underscores and also
#               matches the suffixes the OTLP→Prometheus translation appends (`_total`, a unit, `_bucket`…).
#               Any other PromQL selector (`tcms_auth_sign_in_total{outcome="success"}`) is passed verbatim.
#
# SMOKE_SPANS="a.b c.d"  More span names (space- or comma-separated); each must exist in some trace in Tempo
#               within SMOKE_SINCE. This is how a plan's gate checks every span its tasks named.
#
# Environment: TCMS_GRAFANA_URL (default http://127.0.0.1:3000) — deliberately NOT `GRAFANA_URL`, which
# developer shells export for the Grafana MCP server and which points at a different, non-local Grafana
# (plan 026 D7). SMOKE_RETRIES (10), SMOKE_INTERVAL (2 s),
# SMOKE_SINCE (lookback for Loki and Tempo search, seconds, default 3600), SMOKE_SKIP_LOGS=1 to skip the Loki check.
# Uses the image's anonymous admin. Needs bash, curl and jq, nothing else.
# Exit 0 only when every signal was found; 1 on a missing signal; 2 on bad usage or no Grafana.
set -euo pipefail

GRAFANA_URL="${TCMS_GRAFANA_URL:-http://127.0.0.1:3000}"
GRAFANA_URL="${GRAFANA_URL%/}"
RETRIES="${SMOKE_RETRIES:-10}"
INTERVAL="${SMOKE_INTERVAL:-2}"
SINCE="${SMOKE_SINCE:-3600}"

usage() { echo "usage: $0 <trace-id>|span:<span-name> <metric>..." >&2; exit 2; }
[[ $# -ge 1 ]] || usage
command -v curl >/dev/null || { echo "smoke: curl is required" >&2; exit 2; }
command -v jq   >/dev/null || { echo "smoke: jq is required" >&2; exit 2; }

TRACE_ID=""; TRACE_SPAN=""
if [[ "$1" == span:?* ]]; then
  TRACE_SPAN="${1#span:}"
else
  TRACE_ID="$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]')"
  [[ "$TRACE_ID" =~ ^[0-9a-f]{32}$ ]] || { echo "smoke: trace id must be 32 hex chars or span:<name>, got '$1'" >&2; exit 2; }
fi
shift
SMOKE_SPANS="${SMOKE_SPANS:-}"; read -r -a EXTRA_SPANS <<<"${SMOKE_SPANS//,/ }"

fetch() { # fetch <path> [curl args...] — GET through Grafana, body on stdout; non-2xx is a failure
  local path="$1"; shift
  curl -fsS -m 10 "$@" "${GRAFANA_URL}${path}"
}

# ── Datasource UIDs, read from the running Grafana by type rather than assumed ──────────────────────
curl -fsS -m 5 "${GRAFANA_URL}/api/health" >/dev/null 2>&1 \
  || { echo "smoke: Grafana is not answering at ${GRAFANA_URL}/api/health" >&2; exit 2; }
DATASOURCES="$(fetch /api/datasources)" \
  || { echo "smoke: ${GRAFANA_URL}/api/datasources refused (is this the local stack's anonymous-admin Grafana?)" >&2; exit 2; }
uid_of() { jq -r --arg t "$1" '[.[] | select(.type == $t)][0].uid // empty' <<<"$DATASOURCES"; }
TEMPO_UID="$(uid_of tempo)"; LOKI_UID="$(uid_of loki)"; PROM_UID="$(uid_of prometheus)"
for pair in "tempo:$TEMPO_UID" "loki:$LOKI_UID" "prometheus:$PROM_UID"; do
  [[ -n "${pair#*:}" ]] || { echo "smoke: no ${pair%%:*} datasource in Grafana" >&2; exit 2; }
done
echo "smoke: Grafana ${GRAFANA_URL} — tempo=${TEMPO_UID} loki=${LOKI_UID} prometheus=${PROM_UID}"

FAILED=0
pass() { printf '  PASS  %s\n' "$*"; }
fail() { printf '  FAIL  %s\n' "$*"; FAILED=1; }

# retry <check-function> <args...> — bounded: RETRIES attempts, INTERVAL seconds apart, never forever.
retry() {
  local i
  for ((i = 1; i <= RETRIES; i++)); do
    if "$@"; then return 0; fi
    ((i < RETRIES)) && sleep "$INTERVAL"
  done
  return 1
}

# ── Tempo: a span name → the most recent trace holding it ───────────────────────────────────────────
FOUND_TRACE=""
check_span() {
  local name="$1" now body
  now="$(date +%s)"
  body="$(fetch "/api/datasources/proxy/uid/${TEMPO_UID}/api/search" -G \
            --data-urlencode "q={name=\"${name}\"}" --data-urlencode "start=$((now - SINCE))" \
            --data-urlencode "end=$((now + 60))" --data-urlencode "limit=20" 2>/dev/null)" || return 1
  FOUND_TRACE="$(jq -r '[.traces[]?] | sort_by(.startTimeUnixNano | tonumber) | last | .traceID // empty' <<<"$body")"
  [[ -n "$FOUND_TRACE" ]] || return 1
  # Tempo trims leading zeros from search results' trace ids; the by-id and Loki lookups want all 32.
  FOUND_TRACE="$(printf '%32s' "$FOUND_TRACE" | tr ' ' 0)"
}
echo "Tempo"
if [[ -n "$TRACE_SPAN" ]]; then
  if retry check_span "$TRACE_SPAN"; then
    TRACE_ID="$FOUND_TRACE"; pass "span ${TRACE_SPAN} — latest trace ${TRACE_ID}"
  else
    fail "no span named ${TRACE_SPAN} in Tempo (last ${SINCE}s)"
  fi
fi
for span in "${EXTRA_SPANS[@]+"${EXTRA_SPANS[@]}"}"; do
  if retry check_span "$span"; then pass "span ${span} — trace ${FOUND_TRACE}"; else fail "no span named ${span} in Tempo (last ${SINCE}s)"; fi
done

# ── Tempo: the trace by id ──────────────────────────────────────────────────────────────────────────
RESULT=""
check_trace() {
  local body
  body="$(fetch "/api/datasources/proxy/uid/${TEMPO_UID}/api/v2/traces/${TRACE_ID}" -H 'Accept: application/json' 2>/dev/null)" || return 1
  # Count every span object, whatever the response's nesting (v1 `batches`, v2 `trace.resourceSpans`).
  RESULT="$(jq -r '[.. | objects | select(has("spanId") and has("name"))]
                   | if length == 0 then empty
                     else "\(length) span(s): \([.[].name] | unique | join(", "))" end' <<<"$body")"
  [[ -n "$RESULT" ]]
}
if [[ -z "$TRACE_ID" ]]; then
  echo "  SKIP  trace and log checks: no trace was found for span ${TRACE_SPAN}"
elif retry check_trace; then pass "trace ${TRACE_ID} — ${RESULT}"; else fail "trace ${TRACE_ID} not found in Tempo"; fi

# ── Loki: a log line carrying the trace id ──────────────────────────────────────────────────────────
check_logs() {
  local now start body
  now="$(date +%s)"; start=$((now - SINCE))
  body="$(fetch "/api/datasources/proxy/uid/${LOKI_UID}/loki/api/v1/query_range" -G \
            --data-urlencode "query={service_name=~\".+\"} | trace_id=\"${TRACE_ID}\"" \
            --data-urlencode "start=${start}000000000" --data-urlencode "end=$((now + 60))000000000" \
            --data-urlencode "limit=5" --data-urlencode "direction=backward" 2>/dev/null)" || return 1
  RESULT="$(jq -r '[.data.result[] | .stream.service_name as $s | .values[] | "[\($s)] \(.[1])"]
                   | if length == 0 then empty else "\(length) line(s), latest: \(.[0][0:160])" end' <<<"$body")"
  [[ -n "$RESULT" ]]
}
echo "Loki"
if [[ -z "$TRACE_ID" ]]; then
  echo "  SKIP  log lines: no trace id"
elif [[ "${SMOKE_SKIP_LOGS:-0}" == "1" ]]; then
  echo "  SKIP  log lines (SMOKE_SKIP_LOGS=1)"
elif retry check_logs; then
  pass "trace_id=${TRACE_ID} — ${RESULT}"
else
  fail "no log line with trace_id=${TRACE_ID} in Loki (last ${SINCE}s)"
fi

# ── Prometheus: each metric has at least one series ─────────────────────────────────────────────────
promql_for() {
  local m="$1"
  if [[ "$m" =~ ^[A-Za-z_][A-Za-z0-9_.]*$ && "$m" == *.* ]]; then
    printf '{__name__=~"%s(_[a-z]+)*"}' "${m//./_}"     # OTel name → translated name plus suffixes
  else
    printf '%s' "$m"                                     # Prometheus name or full selector, verbatim
  fi
}
check_metric() {
  local q="$1" body
  body="$(fetch "/api/datasources/proxy/uid/${PROM_UID}/api/v1/query" -G --data-urlencode "query=${q}" 2>/dev/null)" || return 1
  RESULT="$(jq -r '[.data.result[]?] | if length == 0 then empty
                   else "\(length) series: \([.[].metric.__name__ // "?"] | unique | join(", ")) = \(.[0].value[1])" end' <<<"$body")"
  [[ -n "$RESULT" ]]
}
echo "Prometheus"
if [[ $# -eq 0 ]]; then echo "  (no metrics named)"; fi
for metric in "$@"; do
  query="$(promql_for "$metric")"
  if retry check_metric "$query"; then pass "${metric} — ${RESULT}"; else fail "${metric} has no series (query: ${query})"; fi
done

if ((FAILED)); then echo "smoke: FAILED — a signal is missing"; exit 1; fi
echo "smoke: OK"
