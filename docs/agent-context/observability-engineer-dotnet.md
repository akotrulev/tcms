# observability-engineer-dotnet — orientation cache

Written 2026-12-16 by plan 026 O1. Re-derive any lane whose key file changed. Re-check the export path every run
whatever this says.

## Version lane (keyed to: backend-dotnet/Directory.Build.props, backend-dotnet/Directory.Packages.props @ d33b58c9, deploy/local/docker-compose.yml)

- TFM: `net10.0` for every project (one `<TargetFramework>`, in `Directory.Build.props`); .NET 10 SDK from
  `backend-dotnet/global.json`. `Activity.AddException` is available (net9+).
- OTel SDK: **none yet**. No `OpenTelemetry*`, `ActivitySource`, `Meter` or Serilog anywhere in `backend-dotnet/`
  at O1. O2 adds the packages (one release train, pinned in `Directory.Packages.props`).
- Logging: `Microsoft.Extensions.Logging` (no Serilog; plan 026 §4 keeps it that way and routes it to the OTel
  logging provider).
- Local stack image: `grafana/otel-lgtm:0.43.0` (Grafana 13.3.2), the latest on Docker Hub on 2026-12-16.

## Telemetry map

- Backend: self-hosted local only: `deploy/local/` (plan 026 O1), one otel-lgtm container (the Collector, Tempo,
  Loki, Prometheus and Grafana). Production telemetry is plan 033's.
- Collector: present inside otel-lgtm. OTLP gRPC `127.0.0.1:4317`, HTTP `127.0.0.1:4318`, Grafana `127.0.0.1:3000`.
- Export path: the app exports nothing yet. O2 wires OTLP gRPC to the Collector, on only when
  `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
- Grafana datasource UIDs (read from `/api/datasources`): `tempo`, `loki`, `prometheus`, `pyroscope`. Loki has a
  `trace_id` derived field → Tempo, provisioned by the image.
- Names decided in plan 026 §4: `service.name=tcms-backend`; `ActivitySource`/`Meter` `Tcms.<Module>` via
  `TcmsTelemetry.For`; spans `<module>.<op>`; metrics `tcms.<module>.<thing>`; ids never metric labels.
- Metric label sets in use: none in the backend yet. The smoke sample uses `tcms_smoke_sample_total{outcome}`,
  service `tcms-smoke`.
- Dashboards and alert rules: none committed.

## Commands

- Stack: `docker compose -f deploy/local/docker-compose.yml up -d` / `… down -v` (project `tcms-telemetry`,
  volume `tcms-telemetry_lgtm-data`; never touches the `tcms` project).
- Smoke: `deploy/local/smoke.sh <trace-id>|span:<name> <metric>...`, plus `SMOKE_SPANS="a.b c.d"` for more
  span names (bash + curl + jq; exit 0/1/2; bounded retries `SMOKE_RETRIES`×`SMOKE_INTERVAL`; plan 026 D7).
- Sample signals without the backend: `trace_id="$(deploy/local/send-sample.sh)"`.

## Traps

- **`GRAFANA_URL` is exported in developer shells** (for the Grafana MCP server, pointing at a non-local Grafana).
  `smoke.sh` reads `TCMS_GRAFANA_URL` instead (plan 026 D7). Never send local smoke traffic through `GRAFANA_URL`.
- Tempo search (`span:`) lags ingest by seconds and may return an older trace than the one just sent.
- Tempo `/api/v2/traces/<id>` needs `Accept: application/json` (otherwise protobuf).
- OTLP logs land in Loki with `trace_id` as structured metadata: query `{service_name=~".+"} | trace_id="<id>"`.
- OTel counter `tcms.x.y` with unit `{event}` becomes `tcms_x_y_total` in Prometheus (curly-brace unit dropped).
- `docker compose down` is gated by auto mode. A task's gate may run it once, scoped to this compose file.
