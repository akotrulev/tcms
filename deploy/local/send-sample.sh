#!/usr/bin/env bash
# Sends one span, one log line on that span and one counter point to the local stack over OTLP/HTTP JSON,
# then prints the trace id, so smoke.sh can be proven without the backend (plan 026 O1's gate):
#
#   trace_id="$(deploy/local/send-sample.sh)"
#   deploy/local/smoke.sh "$trace_id" tcms.smoke.sample
#
# OTLP_HTTP_URL defaults to http://127.0.0.1:4318. Needs bash, curl and od (coreutils/BSD).
set -euo pipefail

OTLP="${OTLP_HTTP_URL:-http://127.0.0.1:4318}"
OTLP="${OTLP%/}"
hex() { od -An -N"$1" -tx1 /dev/urandom | tr -d ' \n'; }
TRACE_ID="$(hex 16)"; SPAN_ID="$(hex 8)"
END_NS="$(date +%s)000000000"; START_NS="$(( $(date +%s) - 1 ))000000000"
RESOURCE='{"attributes":[
  {"key":"service.name","value":{"stringValue":"tcms-smoke"}},
  {"key":"deployment.environment","value":{"stringValue":"local"}}]}'

post() { # post <signal> <json>
  curl -fsS -m 10 -o /dev/null -H 'Content-Type: application/json' -X POST "${OTLP}/v1/$1" --data-binary "$2" \
    || { echo "send-sample: POST ${OTLP}/v1/$1 failed" >&2; exit 1; }
}

post traces '{"resourceSpans":[{"resource":'"$RESOURCE"',"scopeSpans":[{"scope":{"name":"Tcms.Smoke"},"spans":[{
  "traceId":"'"$TRACE_ID"'","spanId":"'"$SPAN_ID"'","name":"smoke.sample","kind":1,
  "startTimeUnixNano":"'"$START_NS"'","endTimeUnixNano":"'"$END_NS"'","status":{"code":1}}]}]}]}'

post logs '{"resourceLogs":[{"resource":'"$RESOURCE"',"scopeLogs":[{"scope":{"name":"Tcms.Smoke"},"logRecords":[{
  "timeUnixNano":"'"$END_NS"'","observedTimeUnixNano":"'"$END_NS"'","severityNumber":9,"severityText":"Information",
  "body":{"stringValue":"smoke sample log line"},"traceId":"'"$TRACE_ID"'","spanId":"'"$SPAN_ID"'"}]}]}]}'

post metrics '{"resourceMetrics":[{"resource":'"$RESOURCE"',"scopeMetrics":[{"scope":{"name":"Tcms.Smoke"},"metrics":[{
  "name":"tcms.smoke.sample","unit":"{event}","description":"One point per send-sample.sh run",
  "sum":{"aggregationTemporality":2,"isMonotonic":true,"dataPoints":[{
    "startTimeUnixNano":"'"$START_NS"'","timeUnixNano":"'"$END_NS"'","asInt":"1",
    "attributes":[{"key":"outcome","value":{"stringValue":"success"}}]}]}}]}]}]}'

echo "$TRACE_ID"
