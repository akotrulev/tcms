---
paths:
  - "**/*{Job,Worker,HostedService,BackgroundService,Consumer,Scheduler}.cs"
  - "**/{Jobs,Workers,HostedServices,BackgroundServices,Consumers,Schedulers}/**/*.cs"
  - "backend/src/**/*{PurgeService,DispatcherService,Sweeper,ImportRunner,StorageRootProbe,TelemetryExportAnnouncement}.cs"
---

<!-- be-dotnet rules v3 (2026-12-26): background work. Installed by /be-dotnet:rules; edit the paths above to where this project keeps its hosted services, scheduled jobs and message consumers. -->

# Background jobs and consumers

Severity tags as in `dotnet.md`. The codebase wins where it consistently does otherwise.

- Scheduled work runs on the project's one job base or scheduler; a raw `BackgroundService` only for a connection- or event-driven host. *major*
- The loop honours its stopping token, never blocks, and its whole body sits inside error handling; one failed run never stops the loop, and the failure handler cannot throw: an exception that leaves `ExecuteAsync` stops the host. *blocker*
- A job that changes state runs once per cluster in a multi-instance service: a distributed lease, released on stop and on fault. *major*
- A lease is not a mutex: a run can outlive it, so writes stay safe under overlap (concurrency token, conditional update), and a conflict fails the run visibly. *major*
- Each item is idempotent: a rerun or redelivered message changes nothing twice (processed-key table or natural-key guard). *blocker for money or outbound side effects, major otherwise*
- Each item gets its own DI scope and `DbContext`; a context is never reused after a failed `SaveChangesAsync`, which it would try again. *major*
- Nothing is kept in memory between runs; state lives in the store, as a restart or another replica continues. *major*
- Retries are bounded, backed off and classify the failure first; a poison item is parked, not retried forever in front of the others. *major*
- Intervals, batch sizes and limits from options are clamped, so zero or negative cannot spin the loop. *minor*
- Each run records start, end, items done, skipped and failed; a condition needing attention is a metric with an alert plus one `Warning`, not an `Error` per item. *major*
- A best-effort side effect (a notification) never rolls back the state it announces. *major*
- Unit tests call the run method directly, with a `FakeTimeProvider` covering the trigger instant; never the loop or the base class. *major*
