# Java against .NET: a short performance comparison

Compares the two backends at `c7824cd8`, the last commit that held both (2026-12-19). It says nothing
about today's `backend/`, which has gained features and migrations since.

```bash
scripts/perf-java-dotnet/run.sh          # about 8 minutes; needs Docker (10 CPUs) and Node
scripts/perf-java-dotnet/run.sh clean    # removes everything it created in Docker
```

Close what you can first: other programs on the machine are the largest source of error.

## What is held equal

- One database: migrated once (V1–V15 are byte-identical in both trees), filled with the demo companies
  plus 2,000 cases, and restored from that copy before every pass.
- The production limits of that commit: 2 CPUs, 1536 MB, and its JVM flags. Rate limiting is off in both.
- Separate CPUs for the backend, Postgres and k6.
- 16 users with no pause, 30 s of warm-up, then 5 s per endpoint. The warm-up writes at most 700 cases, so
  the faster backend is not measured on a bigger database.
- The report compares one answer of each read from both backends.

## Result, 2026-12-26 (Apple M1 Pro, three passes each, median)

| | Java | .NET |
|---|---:|---:|
| Start to ready (s) | 9.9 | 1.8 |
| Memory, idle (MB) | 416 | 61 |
| Memory, after load (MB) | 527 | 120 |

| Endpoint | Java req/s (lowest–highest) | .NET req/s (lowest–highest) | .NET / Java | Java p95 (ms) | .NET p95 (ms) |
|---|---:|---:|---:|---:|---:|
| me | 1644 (1034–1890) | 1837 (1832–1858) | 1.12x | 16 | 15 |
| projects | 440 (351–453) | 350 (291–350) | 0.80x | 56 | 58 |
| case-list | 434 (414–451) | 368 (363–386) | 0.85x | 55 | 59 |
| case-detail | 585 (412–640) | 406 (360–445) | 0.69x | 40 | 58 |
| case-search | 382 (267–383) | 256 (150–268) | 0.67x | 79 | 83 |
| dashboard | 333 (242–345) | 248 (205–273) | 0.74x | 68 | 83 |
| case-create | 113 (71–122) | 106 (98–116) | 0.94x | 382 | 413 |

No request failed, and every compared answer was identical except the dashboard's `generatedAt`.

- **.NET starts about five times faster and uses about a quarter of the memory.** Java's start includes
  Flyway's check; .NET migrates in a separate step that is not counted.
- **Java serves more of most reads once warm.** `me` and `case-create` are ties. The ranges of
  `case-detail` and `dashboard` overlap, and those of `projects` and `case-search` nearly touch: read
  them as a direction, not a percentage. Java's fifth pass was slow on every endpoint.
- **Warm-up decides the answer.** After only 3 s of it, .NET was ahead on every endpoint, by 1.7x to 2.5x.
- **.NET makes Postgres work harder.** On `case-detail` Postgres used about 310% CPU at 445 req/s under
  .NET, and about 115% at 585 req/s under Java (one pass each, sampled every 2 s).
- **Preparing statements is not the fix.** With `Max Auto Prepare=200`, Postgres used about half the CPU
  on `case-detail`, but throughput did not clearly rise, and `case-list` fell to 197–256 req/s from 342 in
  the pass between them. ~~The cause of the gap has not been found.~~ → superseded
  2026-12-26: EF Core was opening a connection around every query, each with its own `set_config` and pool
  reset, and a request now keeps one (`docs/specs/tenancy-invariants.md`). The comparison has not been run
  again, so how much of the gap this explains is not measured.
