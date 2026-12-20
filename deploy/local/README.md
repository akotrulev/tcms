# Local telemetry stack

One `grafana/otel-lgtm:0.43.0` container: the OpenTelemetry Collector, Tempo (traces), Loki (logs),
Prometheus (metrics) and Grafana, in one image. Every module plan's telemetry smoke runs against it (plan 026
§4, O1). It is for local use only: Grafana runs with the image's anonymous admin and no password.

| What | Where |
|---|---|
| Grafana | <http://127.0.0.1:3000> (anonymous admin) |
| OTLP gRPC | `127.0.0.1:4317` (the .NET OTLP exporter's default protocol) |
| OTLP HTTP | `127.0.0.1:4318` (`/v1/traces`, `/v1/metrics`, `/v1/logs`) |

Every port is bound to `127.0.0.1` only. Override the host side with `TELEMETRY_GRAFANA_PORT`,
`TELEMETRY_OTLP_GRPC_PORT` or `TELEMETRY_OTLP_HTTP_PORT` if one is taken. The compose project is
`tcms-telemetry`, and its one volume is `tcms-telemetry_lgtm-data`. So `down -v` here never touches the `tcms`
project's volumes (`pgdata`, `tcmsblobs`, `pgdata-dotnet`, …) from the root `compose.yaml`.

## Start, stop

```bash
docker compose -f deploy/local/docker-compose.yml up -d
until curl -fsS http://127.0.0.1:3000/api/health >/dev/null; do sleep 2; done   # ~10 s on a warm image

docker compose -f deploy/local/docker-compose.yml down       # stop, keep the stored telemetry
docker compose -f deploy/local/docker-compose.yml down -v    # stop and drop it (what a gate does)
```

Point the .NET backend at it with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`. From a container on the
compose network, use `http://host.docker.internal:4317` instead.

## Grafana datasource UIDs

Read from the running Grafana (`curl -s http://127.0.0.1:3000/api/datasources | jq -r '.[] | "\(.type) \(.uid)"'`,
image 0.43.0, 2026-12-16). They are provisioned by the image, so they hold until the tag changes.

| Datasource | Type | UID | Backend inside the container |
|---|---|---|---|
| Tempo | `tempo` | `tempo` | `http://127.0.0.1:3200` |
| Loki | `loki` | `loki` | `http://127.0.0.1:3100` |
| Prometheus | `prometheus` | `prometheus` | `http://127.0.0.1:9090` |
| Pyroscope | `grafana-pyroscope-datasource` | `pyroscope` | `http://127.0.0.1:4040` (unused) |

`smoke.sh` does not rely on this table: it looks each UID up by type at run time.

## The smoke

```bash
deploy/local/smoke.sh <trace-id> <metric>...
deploy/local/smoke.sh span:<span-name> <metric>...                       # no id at hand
SMOKE_SPANS="outbox.dispatch job.company" deploy/local/smoke.sh span:outbox.dispatch tcms.outbox.delivered
```

- **Tempo, by span name:** with `span:<name>` as the first argument, the most recent trace holding a span of
  that name is looked up (TraceQL `{name="<name>"}`, last `SMOKE_SINCE` seconds, default 3600). That trace then
  goes through the two checks below. "Most recent" means the newest one Tempo's search has indexed, and search
  lags ingest by a few seconds. Each name in `SMOKE_SPANS` (space- or comma-separated) must also exist in some
  trace. This is how a plan's gate checks every span its tasks named (plan 026 §4).
- **Tempo:** the trace with that id exists. Prints its span count and span names.
- **Loki:** a log line carries that trace id (`{service_name=~".+"} | trace_id="<id>"`, last `SMOKE_SINCE`). Prints the
  count and the latest line. `SMOKE_SKIP_LOGS=1` skips this check.
- **Prometheus:** each metric has at least one series. Prints the series names and one value. A metric can be
  given three ways:
  - An OTel name with dots (`tcms.outbox.delivered`): translated to underscores, and it also matches the
    suffixes the OTLP→Prometheus translation adds (`_total`, a unit such as `_seconds`, `_bucket`/`_sum`/`_count`).
  - An exact Prometheus name (`tcms_outbox_delivered_total`).
  - Any PromQL selector (`tcms_auth_sign_in_total{outcome="success"}`), passed through as written.

Each query is retried at most `SMOKE_RETRIES` times (default 10), `SMOKE_INTERVAL` seconds apart (default 2).
Tempo needs a moment after ingest, and the retries stop after that bound. Exit codes: `0` every signal was found,
`1` a signal is missing, `2` bad usage or Grafana not reachable.

**The Grafana URL is `TCMS_GRAFANA_URL`** (default `http://127.0.0.1:3000`), not `GRAFANA_URL`. Developer shells
here export `GRAFANA_URL` for the Grafana MCP server, and it points at a different, non-local Grafana (plan 026 D7).

### Proving it without the backend

`send-sample.sh` posts one span, one log line on that span and one counter point (`tcms.smoke.sample`,
service `tcms-smoke`) over OTLP/HTTP JSON, then prints the trace id:

```bash
trace_id="$(deploy/local/send-sample.sh)"
deploy/local/smoke.sh "$trace_id" tcms.smoke.sample
```

## Querying by hand

Through Grafana's datasource proxy, which is the same path `smoke.sh` uses:

```bash
G=http://127.0.0.1:3000/api/datasources/proxy/uid

# Tempo — a trace by id; a TraceQL search
curl -s -H 'Accept: application/json' "$G/tempo/api/v2/traces/<trace-id>" | jq .
curl -s -G "$G/tempo/api/search" --data-urlencode 'q={resource.service.name="tcms-backend"}' | jq '.traces[:5]'

# Prometheus — an instant query; every metric name the backend has sent
curl -s -G "$G/prometheus/api/v1/query" --data-urlencode 'query=tcms_outbox_delivered_total' | jq '.data.result'
curl -s "$G/prometheus/api/v1/label/__name__/values" | jq -r '.data[]' | grep '^tcms_'

# Loki — lines for one service, or the lines for one trace (nanosecond start)
curl -s -G "$G/loki/loki/api/v1/query_range" --data-urlencode 'query={service_name="tcms-backend"}' \
  --data-urlencode "start=$(( $(date +%s) - 3600 ))000000000" --data-urlencode limit=20 | jq '.data.result'
curl -s -G "$G/loki/loki/api/v1/query_range" --data-urlencode 'query={service_name=~".+"} | trace_id="<trace-id>"' \
  --data-urlencode "start=$(( $(date +%s) - 3600 ))000000000" | jq '.data.result'
```

In the UI, Explore → Tempo → a trace id opens the trace. Loki's `trace_id` derived field links a log line to its
trace, and the image provisions both.
