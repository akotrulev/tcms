# observability-engineer-dotnet — orientation cache

Written 2026-12-16 by plan 026 O1, updated by O2 the same day and by 033 O1 (2026-12-19). Re-derive any lane whose key file changed. Re-check
the export path every run whatever this says.

## Version lane (keyed to: backend-dotnet/global.json d0f5d4db736c, Directory.Build.props dcd495929003, Directory.Packages.props cca94558cdf8 — sha256 first 12; deploy/local/docker-compose.yml 2fca20bd7472)

- TFM: `net10.0` for every project (one `<TargetFramework>`, in `Directory.Build.props`); .NET 10 SDK from
  `backend-dotnet/global.json`. `Activity.AddException` is available (net9+).
- OTel SDK train (O2, nuget.org 2026-12-16): `OpenTelemetry.Extensions.Hosting`, `.Exporter.OpenTelemetryProtocol`,
  `.Exporter.InMemory` 1.22.0; `OpenTelemetry.Instrumentation.{AspNetCore,Http,Runtime}` 1.21.0 (contrib's newest
  stable); `Npgsql.OpenTelemetry` 10.0.4 matching Npgsql 10.0.4 (11.x is not for net10.0).
- Logging: `Microsoft.Extensions.Logging` → the OTel logging provider (no Serilog; plan 026 §4). Console stays.
- Local stack image: `grafana/otel-lgtm:0.43.0` (Grafana 13.3.2).

## Telemetry map

- Backend: self-hosted local only: `deploy/local/` (plan 026 O1), one otel-lgtm container (the Collector, Tempo,
  Loki, Prometheus and Grafana). Production: environment-only, off by default (plan 033 §6, D10); no collector chosen
  (033 open question 1). `deploy/compose.prod.yaml` passing the `OTEL_*` variables is 033 I3.
- Collector: present inside otel-lgtm. OTLP gRPC `127.0.0.1:4317`, HTTP `127.0.0.1:4318`, Grafana `127.0.0.1:3000`.
- **Export path (O2):** `AddTcmsTelemetry(services, configuration)` in `backend-dotnet/src/Tcms.Http/Telemetry/
  TelemetryServiceCollectionExtensions.cs`, called by `src/Tcms.Server/TcmsApp.cs`. `UseOtlpExporter()` (all three
  signals) only when `OTEL_EXPORTER_OTLP_ENDPOINT` is non-blank; otherwise providers build and nothing leaves. No
  direct-to-backend exporter anywhere. The compose `backend-dotnet` service sets no OTEL variable.
- Start-up line (033 O1, D31): `TelemetryExportAnnouncement` (hosted, so web host only, never a verb) writes
  `telemetry export on (<scheme>://<host>:<port>)` / `telemetry export off`; never user info, path or headers.
  `appsettings*.json` may not commit `OTEL_EXPORTER_OTLP_*HEADERS` (`Tcms.Server.UnitTests/CommittedSettings.cs`).
- Verbs that export: `ProvisioningVerb`, `MigrateGherkinSourceVerb`, `seed-demo-data` (`migrate` and `health` emit
  nothing). Each resolves the providers itself and flushes by disposing the unstarted host.
- Auto-instrumentation: ASP.NET Core (traces filter out `/actuator/health`), HttpClient, runtime; Npgsql added by
  `AddTcmsTenancy()` (`ConfigureOpenTelemetry{Tracer,Meter}Provider` → `AddNpgsql()` / `AddNpgsqlInstrumentation()`),
  data source span names from `src/Tcms.Tenancy/Persistence/NpgsqlSpanNames.cs` (SQL keyword or `postgresql`).
- Resource: `service.name=tcms-backend`, `service.version` = Tcms.Http informational version (`1.0.0+<sha>`),
  `deployment.environment` from `Tcms:Environment` (default `local`), SDK `service.instance.id`.
- Own instruments: `TcmsTelemetry.For("<Module>")` → `ModuleTelemetry(Source, Meter)` named `Tcms.<Module>`,
  subscribed by `Tcms.*`. Static (plan §4), not `IMeterFactory`. Arch rule
  `tests/Tcms.ArchitectureTests/TelemetryConstructionTests.cs`: no `new ActivitySource(`/`new Meter(` outside
  `TcmsTelemetry.cs`. Pattern per module: an internal static `<Module>Telemetry` (see `src/Tcms.Tenancy/TenancyTelemetry.cs`).
  Error spans: `activity.Failed(exception)` (`ActivityFailures.cs`). Attribute names: `TelemetryAttributes.cs`.
- `ActivitySource`s / `Meter`s: `Tcms.Tenancy` (O2). Spans `outbox.dispatch` {`tcms.company.id`, `event_type`},
  `job.company` {`tcms.company.id`}. Counters `tcms.outbox.delivered{event_type}`,
  `tcms.outbox.failed{event_type,outcome=retry|dead}` (dead includes FAILED at the ceiling, plan 026 D8),
  `tcms.job.company.failed{}`. No id on any metric.
  033: `Tcms.Operator` (`src/Tcms.Server/Verbs/OperatorTelemetry.cs`): spans `operator.seed_demo_data`,
  `operator.migrate_gherkin_source`; counter `tcms.operator.seed.refusals{element}` (no point without a refusal). The
  other modules' sources are listed in `docs/agent-context/be-dotnet.md`, not here.
- Grafana datasource UIDs: `tempo`, `loki`, `prometheus`, `pyroscope`. Loki has a `trace_id` derived field → Tempo.
- Dashboards and alert rules: none committed.

## Commands

- Stack: `docker compose -f deploy/local/docker-compose.yml up -d` / `… down -v` (project `tcms-telemetry`,
  volume `tcms-telemetry_lgtm-data`; never touches the `tcms` project).
- Smoke: `deploy/local/smoke.sh <trace-id>|span:<name> <metric>...`, plus `SMOKE_SPANS="a.b c.d"`.
- Backend → stack: from `backend-dotnet/`, `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test
  tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Ops"`, then
  `SMOKE_SPANS="job.company" ../deploy/local/smoke.sh span:outbox.dispatch tcms.outbox.delivered` (green at O2).
- Testing signals: `OpenTelemetry.Exporter.InMemory`; unit `tests/Tcms.Tenancy.UnitTests/TelemetryCapture.cs`;
  integration hosts add exporters via `ConfigureTestServices(s => s.ConfigureOpenTelemetry…Provider(…AddInMemoryExporter(…)))`
  into `Harness/LockedCollection<T>` (fixtures run in parallel; sources are process-wide — filter spans by company,
  counts by a fixture-unique `event_type`, read the newest cumulative snapshot only).

## Traps

- Seed smoke (033 O1): `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 dotnet test tests/Tcms.IntegrationTests
  --filter "FullyQualifiedName~SeedDemoData"`, then `../deploy/local/smoke.sh span:operator.seed_demo_data
  tcms.operator.seed.refusals` (green).
- Starting the built server by hand needs `Tcms__Auth__Jwt__Secret`, `Tcms__Auth__ProviderSecretKey`,
  `Tcms__Integration__SecretKey`, `ConnectionStrings__App` and writable `Storage__{Evidence,Reports,RawReports}__Root`.
- **`GRAFANA_URL` is exported in developer shells** for a non-local Grafana. `smoke.sh` reads `TCMS_GRAFANA_URL`.
- Tempo search (`span:`) lags ingest by seconds and may return an older trace than the one just sent.
- Tempo `/api/v2/traces/<id>` needs `Accept: application/json` (otherwise protobuf).
- OTLP logs land in Loki with `trace_id` as structured metadata: query `{service_name=~".+"} | trace_id="<id>"`.
- OTel counter `tcms.x.y` with unit `{event}` becomes `tcms_x_y_total` in Prometheus (curly-brace unit dropped).
- otel-lgtm copies resource attributes (incl. `service_instance_id`, new per process) onto every series.
- Metrics leave on the 60 s periodic reader or at host disposal; a short test run exports them at dispose.
- `docker compose down` is gated by auto mode. A task's gate may run it once, scoped to this compose file.

## Session log

- 2026-12-16 · BUILD (026 O1) · local stack, smoke.sh, send-sample.sh.
- 2026-12-16 · BUILD (026 O2) · OTel base in Tcms.Http, Npgsql tracing in Tenancy, outbox + job signals; smoke green.
- 2026-12-19 · EXTEND (033 O1) · empty endpoint tests, start-up export line, committed-headers check; seed smoke green.
