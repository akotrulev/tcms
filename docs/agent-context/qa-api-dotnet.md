<!-- orientation-cache v1 -->
# qa-api-dotnet — orientation cache

**Last verified:** 2026-12-19 (033 Q1)
**Baseline commit:** `a06e64b7` (032 merged; 033 Q1's work sits uncommitted on top; the queue commits it)
**Fingerprints (sha256, first 12):** `backend-dotnet/global.json` d0f5d4db736c ·
`backend-dotnet/Directory.Build.props` dcd495929003 · `backend-dotnet/Directory.Packages.props` cca94558cdf8 (src packages only since 026; the test lane above is unchanged) ·
`backend-dotnet/tests/Tcms.IntegrationTests/Tcms.IntegrationTests.csproj` 96a729c2ca42 (030 Q1 links `src/**/*.cs` under `repo/`)

Trust this as a lead, not evidence. `CLAUDE.md` and `docs/plans/implemented/025-dotnet-backend-foundation.md`
(§5, D10, D17, D30–D35, Q1's and Q2's As built) and `docs/plans/implemented/026-dotnet-port-identity-and-access.md` (D12–D17,
Q1–Q3's As built) and `docs/plans/implemented/027-dotnet-port-test-repository.md` (Q1–Q7's As built, D13–D22) and `docs/plans/implemented/028-dotnet-port-execution.md` (B1's, Q1's–Q5's As built) and `docs/plans/029-dotnet-port-documentation-and-integrations.md` (D9–D21, B1's and Q1–Q3's As built) and `docs/plans/030-dotnet-port-tracker-and-work.md` (D9–D20, B1's, Q1's–Q3's As built) and `docs/plans/031-dotnet-port-reporting.md` (D9–D19, B1's and Q1–Q3's As built) and `docs/plans/033-dotnet-cutover.md` (D17–D23, Q1's As built) outrank it. `backend/` is the Java backend — read it, never edit it.

## Version lane
- `net10.0`, SDK 10.0.405 (`backend-dotnet/global.json`); central package management, warnings are errors,
  `var` is the house style (the codebase wins over api.md's "explicit types").
- NUnit 4.6.1 (no Allure anywhere in the solution), RestSharp 114.1.0, Testcontainers.PostgreSql 4.17.0
  (`new PostgreSqlBuilder("postgres:17")`, `WithResourceMapping(bytes, FilePath.Of(path))`),
  Testcontainers generic `new ContainerBuilder(image)` for `osixia/openldap:1.5.0` (arm64 ok),
  Microsoft.AspNetCore.Mvc.Testing 10.0.16 (stay on 10.x for net10), Microsoft.Extensions.TimeProvider.Testing 11.1.0,
  BCrypt.Net-Next 4.2.1 (test-only: the Java signs in `{bcrypt}` hashes only), MimeKit 5.1.1 (test-only: decodes
  GreenMail's raw messages), `greenmail/standalone:2.1.18` (pinned in `MailFixture`).
- Analyzers: `VSTHRD103` flags sync `IsDBNull`/`GetFieldValue`/`TestContext.Out.WriteLine` and
  `Assert.Multiple(async …)` — use `await Assert.MultipleAsync(async …)` or await first, assert after. `Guid.NewGuid`, `DateTime*.Now`, `Task.Delay` are
  banned (`BannedSymbols*.txt`): ids from `UuidV7IdGenerator`. NUnit1032: dispose a field host in OneTimeTearDown.
- Expected exceptions: `Assert.ThrowsAsync<T>` (exact) / `Assert.CatchAsync<T>` (derived), outside `Assert.Multiple`
  (inside it a failed one returns null).

## Run (from `backend-dotnet/`)
- `dotnet test tests/Tcms.IntegrationTests --filter "FullyQualifiedName~Tenancy|FullyQualifiedName~Schema|FullyQualifiedName~Ops"`
  — Docker; 188 run, all green (030 Q2: 173 + `BoardSchemaTests`' 15).
- `… --filter "FullyQualifiedName~.Auth.|FullyQualifiedName~.Identity."` — 026's identity/access tests (504 after
  Q4: Q1's 124 + Q2's 81 + Q3's 174 + Q4's 125); red on 501 / `NotImplementedException: B2|B4|B5` until B2–B6, three
  on 404 until B3 (026 D13); Q4's 6 `OrgChartRowSecurityTests` green already. `.Identity.` alone: 397. From B5 on add
  `&TestCategory!~Awaits` (Q3's two and Q4's two `Awaits-030`).
- `… --filter "FullyQualifiedName~Sso|FullyQualifiedName~Ldap|FullyQualifiedName~Social|FullyQualifiedName~IdentityProvider"`
  — 86 at 026 (Q2's 81 + 025's 5 `LdapSchemaTests`), listed 103 on 2026-12-19 (later plans' names; none of 029 Q1's). Needs Docker (OpenLDAP).
- `… --filter "FullyQualifiedName~.Project.&TestCategory!~Awaits"` — 026 Q5's 149 (Q6 adds reviews here): 147 red (141 on
  `501`, 6 on `NotImplementedException: B7`), 2 green already (`ProjectKeyCounterSweepTests`, the catalogue check in
  `ProjectCreateEndpointTests`). After Q6: 174 — 172 red (166 on `501`, 6 on `NotImplementedException: B7`), 2 green.
  Java: `.Project.&BothBackends` 239/239 after Q6 (Q5's 142 + Q6's 97). B7's gate adds `&FullyQualifiedName!~Review`
  (still 149 after Q6: every Q6 class name contains `Review`).
- A test name containing `Tenancy`, `Schema` or `Ops` joins the 025 filter: don't (Q2 renamed `Tenancy_` → `CrossCompany_`;
  Q5 caught `…NoTenancyId…` by the count going 172 → 173). `Review` in a Q5 name would leave B7's filter.
- `TCMS_TEST_TARGET=java … --filter "TestCategory=BothBackends"` — needs
  `TCMS_SOCIAL_GITHUB_CLIENT_ID=gh-client TCMS_SOCIAL_GITHUB_CLIENT_SECRET=gh-secret docker compose up -d --build` at the
  repo root (`.env` from `.env.example`; without GitHub configured `SocialControllerTests` fails, 026 D14); 97 in
  `(.Auth.|.Identity.)&BothBackends` after Q2 (361 after Q4), `.Identity.&BothBackends` 288 after Q4; DotnetOnly fixtures are ignored, no container starts; Java owner
  connection from `TCMS_TEST_OWNER_CONNECTION` or the repo root `.env` / `.env.example`.
- `… --filter "FullyQualifiedName~.Provisioning."` — 026 Q7's 58 (7 DotnetOnly classes in `Provisioning/`), all red on
  the verb being unknown (`exited 2`, `Unknown verb` on stderr) until B9. Every assertion message carries the `VerbRun`.
- `TCMS_TEST_TARGET=java … --filter "FullyQualifiedName~.Repository.Suite&TestCategory=BothBackends"` — 027 Q1's 141
  (35 `SuiteEndpointTests`, 90 `SuiteWriteEndpointTests`, 16 `SuiteCompositionVersionTests`), all pass on compose (no GitHub
  env needed); with `|FullyQualifiedName~.Project.Review` 238. On .NET `… --filter "FullyQualifiedName~.Repository."`: 138 red
  on `NotImplemented`, 3 anonymous-401 green (027 D13: the deny-by-default policy answers before the stub). `.Project.Review&
  TestCategory!~Awaits`: 31, 29 green, 2 red on 501 (suite ladder until B2, bulk ladder until B6). Compose needs `.env`
  (`cp .env.example .env`); if you created it, `docker compose down -v` and delete it.
- 027 Q2's case reads: `TCMS_TEST_TARGET=java … --filter "(FullyQualifiedName~.Repository.CaseListEndpoint|FullyQualifiedName~.Repository.CaseSearch|
  FullyQualifiedName~.Repository.CaseDetailEndpoint|FullyQualifiedName~.Repository.TagEndpoint)&TestCategory=BothBackends"` — 170 (84 list, 23
  search, 51 detail, 12 tags), all pass on compose. On .NET `… --filter "FullyQualifiedName~.Repository."` is 311 (Q1's 141 + 170): 304 red on
  `But was: NotImplemented`, 7 green (anonymous 401: Q1's 3 + Q2's 4, D13/D15). Compose + the GitHub env pair as above; nothing else in the
  gate needs a second run.
- 027 Q3's case writes: `TCMS_TEST_TARGET=java … --filter "(FullyQualifiedName~.Repository.CaseCreateEndpoint|FullyQualifiedName~.Repository.CaseUpdateEndpoint)&
  TestCategory=BothBackends"` — 155 (55 create, 100 update), all pass on compose. On .NET `… --filter "FullyQualifiedName~.Repository."` is 466 (Q1's 141 + Q2's 170 +
  155): 457 red on `But was: NotImplemented`, 9 green (anonymous 401: 3 + 4 + 2). It takes ~14 s; before `Seed` pooled (D16) it ran out of macOS
  ephemeral ports (`SocketException 49`, 149 tests on "Failed to connect to 127.0.0.1") — an infrastructure red, not the recorded reason; rerun after fixing the opens.
- 027 Q4's case lifecycle: `TCMS_TEST_TARGET=java … --filter "(FullyQualifiedName~.Repository.CaseDeleteEndpoint|…CaseQuarantineEndpoint|…CaseCloneEndpoint|…CaseDraftEndpoint|…CaseVersionEndpoint|
  …StepSuggestionEndpoint)&TestCategory=BothBackends"` — 131 (24 delete, 19 quarantine, 24 clone, 28 draft, 23 version, 13 step suggestion), all pass on compose. On .NET `… --filter
  "FullyQualifiedName~.Repository."` is 597: 582 red on `But was: NotImplemented`, 15 green (anonymous 401: 9 + Q4's six, one per class). ~19 s. A test that reads only the database or
  only asserts "nothing contains X" is green on the stub: give it a control request that must succeed (Q4 did both).
- 027 Q5's Gherkin, import and bulk: `TCMS_TEST_TARGET=java … --filter "(FullyQualifiedName~.Repository.CaseGherkinEndpoint|…FeatureImport|…CaseBulkEndpoint)&TestCategory=BothBackends"` — 122 (29 Gherkin, 32 import,
  61 bulk), all pass on compose. On .NET `… --filter "FullyQualifiedName~.Repository."` is 719: 698 red on `NotImplemented`, 21 green (anonymous 401: 15 + Q5's six). ~21 s. `.Repository.CaseBulkEndpoint…Single_`
  (12 of them, all but `…WhereTheBulkPathSkips`) are B4's to turn green (D18).
- 027 Q6's conditions, proposals, attachments: `TCMS_TEST_TARGET=java … --filter "(FullyQualifiedName~.Repository.ConditionWriteEndpoint|…ConditionLibraryEndpoint|…AiProposalEndpoint|…CaseAttachmentEndpoint)&TestCategory=BothBackends"` — 159
  (49 + 33 + 55 + 22), all pass on compose in ~4½ min (the 4 delivery tests wait up to a minute each on `tcms.outbox.interval`). On .NET `… --filter "FullyQualifiedName~.Repository.&TestCategory!~Awaits"` is 870: 844 red on `NotImplemented`, 26 green
  (anonymous 401: 21 + Q6's five); 878 with the 8 proposal tests that carried `Awaits-029` until 029 Q1.
- 027 Q7's case health and dashboard: `TCMS_TEST_TARGET=java … --filter "FullyQualifiedName~.Repository.DashboardEndpoint&TestCategory=BothBackends"` — 32, all pass on compose in ~5 s (the GitHub pair is not needed here). On .NET `… --filter
  "FullyQualifiedName~.Repository.&TestCategory!~Awaits"` is 1,016: 989 red, 27 green (anonymous 401: 26 + the dashboard's). The reds: 114 on `NotImplementedException("B8")` (110 `CaseHealthRecomputeTests`, 4 `CaseHealthRecomputeEventTests` — the last through the outbox row's `last_error`
  in the message), 31 dashboard on `501`. ~30 s. The generated `RecentActivity.Date` (`DateFormatConverter`) is local-midnight: read `.Date`, not `.UtcDateTime`, or the axis is a day off east of UTC.
- 028 Q1's plans: `TCMS_TEST_TARGET=java … --filter "(FullyQualifiedName~.Execution.|FullyQualifiedName~Review)&TestCategory=BothBackends"` — 242, all pass on compose in ~15 s (no GitHub
  env needed). On .NET `…~PlanCreateEndpoint|~PlanUpdateEndpoint|~PlanLifecycleEndpoint|~PlanCloneEndpoint|~PlanScopeConstraint`: 143 = 127 red on `501`, 16 green (8 anonymous 401 + 8 schema). `~Review` on .NET: 117 =
  43 green, 74 red: the 69 ex-`Awaits-028` on `501`, 2 `ReviewSubjectDirectoryTests` `Plan` rows (no plan directory until B2), 3 Doc ones (029 B2's). `~Tenancy|~Schema|~Ops`: 173 run (175 listed), all green.
- 028 Q2's runs: `TCMS_TEST_TARGET=java … --filter "FullyQualifiedName~.Execution.&TestCategory=BothBackends"` — 243, all pass on compose in ~15 s. On .NET
  `…~RunCreateEndpoint|~RunCloneEndpoint|~ExecutionBulkAssign`: 108 = 102 red on `501`, 6 green (anonymous 401).
- 028 Q3's recording, evidence, defect links: Java `.Execution.&TestCategory=BothBackends` — 380, all pass on compose in ~3 min (the backstop tests wait for Java's 1-minute outbox dispatcher). On .NET
  `(FullyQualifiedName~ExecutionEndpoint|FullyQualifiedName~ExecutionDuration)&TestCategory!~Awaits`: 134 = 125 red on `501`, 9 green (anonymous 401). Three of them are later than their fixture's B task (028 D20).
- 028 Q4's statistics, history, rollups: Java `.Execution.&TestCategory=BothBackends` — 477. On .NET
  `(FullyQualifiedName~PlanStatisticsEndpoint|~CaseHistoryEndpoint|~SuiteHistoryEndpoint|~SuiteScopeAgreement|~ReleaseSortKeyOrdering)&TestCategory!~Awaits`: 110 = 94 red on `501`, 4 on
  `NotImplementedException("B2")`, 12 green (9 sort-key + 3 anonymous 401). `~RollupAgreement` (`Awaits-031`): 12 red, 6 `"B7"` + 6 `"031"`.
- 029 Q1's documentation: `TCMS_TEST_TARGET=java … --filter "FullyQualifiedName~.Documentation.&TestCategory=BothBackends"` — 161, all pass on compose in ~5 s (no
  GitHub env needed). On .NET `… --filter "FullyQualifiedName~.Documentation."`: 164 = 148 red on `501`, 16 green (anonymous 401). The 14 ex-`Awaits-029`:
  7 are B2's, 3 DefectLinks B3's (`500`, `PendingTrackerBindingDirectory` NIE "029"), 4 proposal delivery ones B4's; their Java run takes ~5 min (outbox).
- 029 Q2's artifacts and case links: Java `.Documentation.&BothBackends` — 325 (Q1's 161 + 164), all pass on compose in
  ~3 min (the three issue-link delivery tests wait for the outbox). On .NET `.Documentation.`: 332 = 302 red on `501`,
  30 green (29 anonymous 401 + the `/me/permissions` qualifier test, 029 D18). ~8 s.
- 029 Q3's integration: Java `.IntegrationTests.Integration.&BothBackends` — 95, all pass on compose in ~2 s (no GitHub env).
  On .NET `.IntegrationTests.Integration.`: 168 = 76 red on `501`, 41 `NotImplementedException: B3`, 29 `B6`, 22 green
  (19 anonymous 401 + 3 delivery tests that only read what 026/028 record, 029 D19). `&FullyQualifiedName~Tracker`: 101.
  The delivery reds show `B6` through the outbox row's `last_error` in the assertion message. `ReviewNotificationTests`
  (6) also joins every `~Review` filter of 026/028.
- 030 Q1's tracker: `TCMS_TEST_TARGET=java … --filter "FullyQualifiedName~.Tracker.&TestCategory=BothBackends"` — 98, all
  pass on compose in ~5 s (no GitHub env). On .NET `… --filter "FullyQualifiedName~.Tracker."`: 126 = 95 red on `501`,
  31 green (15 anonymous 401, 14 schema, 2 more: 030 D16). `~.Tracker.` does not match `.Integration.Tracker*`.
  `Tcms.ArchitectureTests`: 52.
- 030 Q2's boards and releases: Java `.Tracker.&TestCategory=BothBackends` — 142 (Q1's 98 + 44), all pass on compose. On .NET
  `~BoardConfigEndpoint|~BoardConfigService|~StatusClaim|~BoardCoverage|~BoardSchema|~BoardCardService|~BoardMoveService|~RankService|~ReleaseEndpoint|~ReleaseReadiness`:
  123 = 81 red (`501`, `NotImplementedException: B3|B4|B5|B6`), 42 green (030 D19). `.Tracker.` 249 = 176 red, 73 green.
- 030 Q3's imports and work board: Java `(FullyQualifiedName~.Tracker.Import|FullyQualifiedName~.Work.)&TestCategory=BothBackends` —
  72 (8 import refusals, 64 board), all pass on compose in ~5 s. On .NET without the category: 93 = 85 red (83 `501`, 2
  `NotImplementedException: B8`), 8 green (7 anonymous 401 + the snapshot control, 030 D21). `.Tracker.` now holds Q3's import
  classes too: Q1+Q2's 249 are `FullyQualifiedName~.Tracker.&FullyQualifiedName!~.Tracker.Import`.
- `~Ops` also matches `…Stops…` (Q3 caught `…SourceStopsMidRead`); `~Review` also matches Q3's `ImportPreview*` and
  `ImportReportMatchesPreview*` class names.
- `docker compose down -v` was refused by auto mode in 030 Q3 although the gate names it: stop with `docker compose stop` and
  tell the user.
- `~Review` is case-insensitive and matches `Preview`: a test name holding it joins that filter (Q2 renamed `Preview_…` → `DryRun_…`).
- Classify reds from a TRX (`--logger "trx;LogFileName=/tmp/x.trx"`), not the console tail.
- 031 Q1's reporting: `… --filter "FullyQualifiedName~ExecutionFactRefresh|FullyQualifiedName~FailingRepeatedly|FullyQualifiedName~FlakeScore|FullyQualifiedName~PlanSnapshotRefresh|FullyQualifiedName~SuiteRunSummaryRefresh|FullyQualifiedName~SiblingProjectReads"`
  — 75, DotnetOnly, ~1 s: 71 red (`NotImplementedException: B2`) until B2, 4 fixture controls green. `~RollupAgreement`: 12 =
  10 red (`"031"`), 2 green. Green after B2.
- 031 Q2's computations: `… --filter "FullyQualifiedName~AggregateSelection|FullyQualifiedName~AggregateVariability|FullyQualifiedName~AggregateVersionDivergence|FullyQualifiedName~AggregateExecutionCrossCheck|FullyQualifiedName~CoverageMatrixReport|FullyQualifiedName~RunSummaryReport"`
  — 97, DotnetOnly, ~1 s: 96 red (`NotImplementedException: B2`, the Arrange refresh), 1 red (`B3`, the severity ladder).
  Aggregate (59) green after B3, run summary and coverage (38) after B4.

- 031 Q3's report, job and analytics tests: `… --filter "FullyQualifiedName~ReportEndpoint|FullyQualifiedName~ReportJobPipeline|FullyQualifiedName~AnalyticsIsolation"`
  → 96: 66 red `501`, 18 `"B7"`, 12 green (anonymous 401s). B5 greens `Definitions.` + analytics, B7 the rest.
- Java target for reporting: `TCMS_TEST_TARGET=java … --filter "FullyQualifiedName~.Reporting.&TestCategory=BothBackends"`
  → 78, ~7.5 min (the worker ticks every 30 s). `tcms_pgdata`/`tcms_tcmsblobs` are shared with the main checkout:
  check `docker volume ls` before `up`, and `down -v` only volumes this session created.
- A `ResourceReaperException` on every test is Testcontainers' host setup timing out, not a test result: rerun.

- 032 Q1: `… --filter "FullyQualifiedName~.Crm.|FullyQualifiedName~.Time.|FullyQualifiedName~.Staffing."` — 71 (Crm 16,
  Time 36, Staffing 19); with `(…)&TestCategory=BothBackends` on java all 71 pass (plain compose, no GitHub env). On .NET
  all 71 red on `501`; `CrmCreatesNoLoginTests.Should_ServeBillingOnItsOwnPathAlone_…` stays red until 032 B6.
- 032 Q2: `… --filter "FullyQualifiedName~.Billing."` — 61 (rate cards 8, burn 8, invoices 14, client billing 8, money boundary
  23); with `&TestCategory=BothBackends` on java all 61 pass (plain compose, ~3 s). On .NET all 61 red on `501` until 032 B5
  (rate cards, budgets, expenses) and B6.

- 033 Q1 root verbs: `… --filter "(FullyQualifiedName~.Operator.|FullyQualifiedName~HealthGroup)&TestCategory=BothBackends"` — 53
  (verb 10, health 5, seed 37, plus `CaseListEndpointTests`' one match). Java from `down -v` with
  `COMPOSE_PROJECT_NAME=tcms-q1` (a fresh project, so no shared volume): shipped image 21 green, 32 red on the seed
  defect (033 D20); ~2½ min. On .NET without the category: 73 = 72 red. `~.Provisioning.` keeps 026 D47's one red.

## Seams (tests/Tcms.IntegrationTests)
- 033 Q1: `OperatorVerbRunner(PostgresFixture?)` — null runs `docker compose run --rm -T backend <verb>` from the repo
  root, inheriting `COMPOSE_PROJECT_NAME`/`COMPOSE_FILE`; in process, `seed-demo-data` and `migrate-gherkin-source`
  also get `ConnectionStrings:App` and the three secrets. `OperatorVerbFlow.SeedDemoDataAsync/MigrateGherkinSourceAsync`;
  `DemoSeedProbe` (superuser: census per company as text lines, row counts over every `company_id` table) →
  `DemoCompanyCensus`; `GherkinMigrationSeeder`/`World`/`Probe` and `GherkinMigrationFlow` (internal, DotnetOnly);
  `HealthClient.ProbeRawAsync(group, method)`.
- `SuiteSetup` (`[SetUpFixture]`, assembly `Parallelizable(Fixtures)`) → `IntegrationSuite`: `Target`,
  `PostgresFixture?`, `TcmsAppFactory?` (shared host as `tcms_app`, pooled, fake clock), `OwnerConnectionString`.
- `TcmsAppFactory(conn, customize?, productionClock?)` — a fixture's own host (settings, `ConfigureTestServices`).
- `PostgresFixture`: role script, `TcmsMigrator` as `tcms_owner`; per-role connection strings;
  `CreateScratchDatabaseAsync(name)` → `ScratchDatabase` (`MigrateTo(n)`, `MigrateToLatest`, dropped on dispose).
- `DotnetOnlyTest` base: `Seed`, `Connections`, `Probe`, `Scopes`, `ScopesOf(factory)`.
- `BothBackendsTest` base: `Api` per test (`ForDotnet(App.CreateClient())` / `ForJava(BaseUrl)`), `NewClient()`,
  `Seed` over the target's owner connection. Typed clients on `ApiClient`: `Health`, `Auth`, `UnmappedPaths(token)`;
  DTOs in `Harness/Dtos/`; contract models `Tcms.Http.Contract.*` (`Problem`, `AuthResult`).
- `SessionTokenProvider.SignInAsync(target, seed, api)` — real `POST /auth/login` on both targets (026 Q1).
- 026 Q1 identity seams: `Seed.Identity.cs` (accounts with canonical name, memberships with `MembershipState`, company/
  project/team grants by `RoleIds`, instance admin, the baseline function, `ProvisionedAdminAsync` → `SeededAccount`,
  `PendingAdminAsync` + invitation, `ApiTokenAsync`, deactivate, `pv` bumps, `LabelledAccountAsync`); `SecretMint`
  (Java token/invitation digests) → `MintedSecret`; `IdentityProbe` (pv, last-used, lookup row, roles holding a key);
  `SessionTokenForger` + `IntegrationSuite.SessionSigningKey()` (the host's random `Tcms:Auth:Jwt:Secret` or compose's
  `TCMS_JWT_SECRET`); `BothBackendsTest.TargetNow` / `NewAddress`; `IdentityFlow` (DotnetOnly service driver, one
  DI scope per call); `RoleQualifierOverride` (restore in TearDown, `[NonParallelizable]`); `RolePersonaSeeder`;
  `AuthLimitsBinding` (`Tcms:RateLimit:*`) and `ClientAddressSeam` (`X-Test-Client-Address` → RemoteIpAddress) for
  limit fixtures on their own host; `LimitRefusal`. Clients: `Me`, `ApiTokens` (`IssueForCiAsync`), `Projects`,
  `Operations` (`SweepAsync` over `ContractDocument.ReadOperations`).
- 026 Q2 federation seams: `TestCertificateAuthority.ForThisRun` (per-run root; `IssueServerCertificate`,
  `RootPemPath`, `TrustInHttpClients` → every `IHttpClientFactory` handler), `InProcessHttpsServer`,
  `StubOidcIssuer.StartAsync(target, clock)` (`WillIssue`), `StubGithub.StartAsync(target)` (`NewSubject`,
  `WillAssert`), `LdapDirectoryFixture.StartAsync` (`UrlFor(target)`: ldaps 127.0.0.1 on .NET, plain ldap
  host.docker.internal on Java; `AddPersonAsync`, `ChangeMailAsync`), `ProviderSecretSealer` (Java layout),
  `Seed.Federation.cs` (`OidcProviderAsync`, `DirectoryProviderAsync(DirectoryProviderRow)`, identities, attempts),
  `FederationProbe`, `FederationFlow` (instance scope), `BrowserRedirect.Expect` (clients assert the 302),
  `SocialSettings`, `SocialClaimsBuilder`, `IdentityProviderBodies`; clients `Sso`, `Ldap`, `Social`,
  `SocialIdentities(token)`, `IdentityProviders(token)`; `BothBackendsTest.IssuedSessionAsync`, `Federation`;
  `Target.HostSeenByTheBackend` / `DoubleListenAddress`; `IntegrationSuite.ProviderSecretKey()`. Every host sets
  `Tcms:Auth:ProviderSecretKey`, `Tcms:Auth:Ldap:TrustedCaFile` and the GitHub pair. No client follows redirects (D15).
- 026 Q3 access seams: `MailFixture.StartAsync` (`HostSettings` → `Tcms:Mail:Host|Port`, `DeadRelaySettings()`,
  `ReceivedByAsync(address)` → `ReceivedMail`, `InvitationTokenSentToAsync`); `TcmsAppFactory.WithSettings(conn,
  settings)`, `SessionFor(user, company, pv, tokenId)` (sessions on a fixture's own host), `InvitationBaseUrl`;
  `AccessProbe` (`BothBackendsTest.Access`: membership, account, outstanding invitations/hashes, grants, baseline,
  `AuditRowsAsync(company, action)` → `AuditRow` with top-level `Changes`); `Seed.Access.cs` (`NamedCompanyAsync`,
  `NamedProjectAsync`, `ActiveMemberAsync`, `UninvitedAdminAsync`, `CompanyInvitingAsync`, invitations expire/spend,
  `ForceMembershipStateAsync`, `ForceDeactivatedAsync`, `TeamLeadAsync`, `NamedApiTokenAsync`, `RecordLoginAsync`,
  `AuditActAsync(AuditAct)`); `InvitationFlow` (DotnetOnly `IInvitationService` driver; `IssueAndRollBackAsync`,
  `SecretOf`); `GrantInputs.ToUser/ToTeam`; `ApiClient.FieldErrors(response, field)`; `RoleIds.Agent`; clients
  `Users`, `Roles` (`RoleDto`, string keys), `RoleAssignments`, `Teams`, `Grantees`, `AuditEvents` (`AuditTrailQuery`),
  `Issues`, `Projects(token).ListAsync/MembersAsync`. `InvitationAcceptDto.Password` null → `{}`.
- 026 Q4 seams: clients `OrgChart(token)` (`GetAsync` → `OrgChartView`: `Chart`, raw `Body`, `Person`/`Cell`/`GapsOn`,
  property names as served), `Assistants(token)`; `TeamClient` create/update/delete/staff/unstaff (raw + typed,
  `PutMemberRawAsync(…, "{}")`); `ApiTokenClient.ListAsync`; `IssueClient.CreateAsync`/`DeleteRawAsync`
  (`Dtos/IssueDraftDto`); `OrgChartAgreement` (canView = `project:read` on `GET /me/permissions?projectId=`);
  `AccessProbe` team reads (`TeamMembershipRow`); `AuditRow.ActorTokenId`; `IdentityProbe.LookupAsync`/`ApiTokenAsync`;
  `Seed.ChildTeamAsync`/`DeleteGrantAsync`; `TenancyProbe.CountRowsAsync`/`CountCompanyRowsAsSuperuserAsync`.
- 026 Q5 project seams: clients `Projects(token)` (now list/get/create/archive/color/settings/statuses, raw string-body
  overloads for `{}` and out-of-enum values; bodies with enums go through `TcmsJson.Options` — RestSharp's default sends
  enums as numbers), `Classification(token)` (dimensions, value create/update/retire), `ProjectRepositories(token)`;
  `ApiClient.ErrorFields(response)`; `ServedJson` (property names / null names as served, root array items, nested
  arrays); `BothBackendsTest.ProjectRows` → `ProjectProbe` (archived_at, colour, project count, audit actions oldest-first
  with an `xmin` tiebreak, target types, key counter, rows per project table, dimension/value ids, catalogue sweep);
  `Seed.Project.cs` (`DescribedProjectAsync` with description/archived, `CasesAsync` live+deleted under a key prefix,
  `FeatureValueAsync` (ltree path), `CaseStatusAsync(CaseStatusRow)`, `ProjectWithDefaultsAsync`,
  `DeleteProjectKeyCounterAsync`); `ClassificationInputs`, `ProjectRepositoryInputs`; DotnetOnly `ProjectKeysFlow`
  (`Tcms.Project.IProjectKeys`, `PendingProjectKeys` "B7") and `KeyCounterSweep` (superuser).
- 026 Q6 review seams: clients `Reviews(token)` (list with a raw subject-type string, participate via `ReviewVerdictDto`
  (verdict is a string, so APPROVED/REJECTED can be sent), comment, resolve (+ raw `{}`), assign, unassign), `Plans(token)`
  (create via `PlanDraftDto`, get, rename, rescope with `If-Match`, status), `Suites(token)` (status), `Cases(token)`
  (bulk); `ProjectClient` settings GET/PUT through `ReviewSettingsDto` (every field sent, `editAfterApproval` a string) and
  `ReviewImpactAsync`; `ReviewFlow(api, project, ids, ct)` (plans through the ladder, `OnlyReviewAsync`,
  `NewestCommentId`/`NewestAssignmentId`); `ReviewProbe` (`BothBackendsTest.ReviewRows`); `Seed.Review.cs` (keyed
  suite/case, `ReviewSettingsAsync` upsert enabling all four types, review rows past the API, peer verdicts, a draft doc
  page in the project's doc space, team row delete); `ServedJson.NamesOfFirst`; DotnetOnly `ReviewSubjectFlow` and
  `ReviewSubjectRows` (enum-computed `TestCaseData` rows carrying per-row `Awaits-0NN` categories).
- 026 Q7 operator-verb seams: `OperatorVerbRunner(PostgresFixture)` invokes `typeof(Program).Assembly.EntryPoint`
  in process with `[verb, …args, --ConnectionStrings:Owner=…, --Tcms:Invitation:BaseUrl=…, --Storage:*:Root=…]` (the
  runner's settings come last, so they win) → `VerbRun(Verb, ExitCode, Stdout, Stderr)`; console captured per async
  flow by `FlowConsole`; 2-minute deadline; own temp `EvidenceRoot` / `OutputDirectory`. Proven against `migrate`
  (exit 0, stdout captured). `OperatorVerbFlow` (the four verbs, `ProvisionedAsync` asserts exit 0), `CompanyDraft.For
  (prefix, ids)` (unique slug + `ops@<slug>.test`), `VerbOutput` (parses the Java commands' stdout: ids, `created`/
  `existed` parts, baseline count, no-op line, link/secret), `ProvisioningProbe`, `Seed.Provisioning.cs`, `ExportFlow`
  (provision with a first project, stage evidence bytes, export + read), `ExportArchive` (zip entries, manifest as
  `Dtos/ExportManifestDto` with Disallow), `ExportCoverage` (catalogue sweeps; `KeptOnPurpose` is the Java
  `DELIBERATELY_KEPT`, 026 D21). Base `Provisioning/OperatorVerbTest` is `[NonParallelizable]`.
- 027 Q1 suite seams: `Seed.Suite.cs` (`SuiteAsync(company, project, SuiteRow)`, `SuiteCasesAsync` → ids, `CaseTagAsync`,
  `SuiteTagRuleAsync`, `SuiteAddedCaseAsync`, `LibraryConditionAsync(type PRE|POST|BOTH)`, `SuiteConditionAsync`, `CaseOptOutAsync`,
  `SoftDeleteCasesInAsync`, `SuiteKeyCounterAsync`, `SuiteReviewOnAsync`), `SuiteProbe` (`BothBackendsTest.SuiteRows`: live ids,
  name, deleted_at, lock_version, status, version numbers, snapshot case ids, tag rules, attachment positions, opt-outs, audit
  `changes` by action, review pin), `SuiteInputs` (`Named`, `Named(name, pre, post)`, `Claiming`, `Ruled`), `CaseInputs`
  (`Titled`, `Edit(stored)`), `CompositionFlow` (suites, cases, claim, tag rule, refile, retag, bulk move, delete as a person),
  `ApiClient.Header`; clients `Suites(token)` (list/get/create/update/delete raw + typed, string-body and string-status raw
  overloads, `Idempotency-Key`, `If-Match`; a `SuiteInput` is sent WITHOUT its null members, which is what makes absent = "leave
  alone"), `Cases(token)` (create/get/update/delete + bulk; case bodies go with nulls through `TcmsJson.Options`).
- 027 Q2 case-read seams: `Seed.Case.cs` (`CaseAsync(CaseRow)`, `CaseClassifiedAsync`/`…ByNameAsync`, `CaseAutomationTagAsync`, `CaseStepAsync` →
  step id, `CaseConditionAsync` (library or inline), `CaseFlakeAsync(FlakeRow)`); records `CaseRow`, `StepRow`, `FlakeRow`; per-fixture
  seeder + world (`CaseListSeeder`, `CaseSearchSeeder`, `CaseDetailSeeder`, `TagSeeder`; the worlds hold ids and a marker → case id
  dictionary like `world.Cases["full"]`), each seeding two fresh companies per test; `CaseQuery.Of((name, value)…)` (typed, encoded by the
  client); `CaseClient.ListRawAsync/ListAsync` → `CasePageDto` (adds `size=200`), `Api.CaseSearch(token)` → `CaseSearchPageDto`,
  `Api.Tags(token)`; `CaseProbe` (`CaseRows`: RLS-bounded title count as `tcms_owner` with the GUC set); `FacetCounts.Of`;
  `DeprecatedFields.GherkinSourceOf` (the pragma for `[Obsolete] gherkinSource`); `ApiClient.Body(response)`; nine more `ServedJson`
  readers (`NamesAt`, `ItemNamesIn`, `NamesOfItemKeyedIn`, `NullNamesOfItemKeyedIn`, `NullNamesAt`, `NamesOfMemberOfItemKeyedIn`,
  `NamesOfElementAt`, `NullNamesOfElementAt`, `NamesOfElementTitledIn`).
- 027 Q3 case-write seams: `CaseBody` (a request body member by member — absent vs explicit `null` is the test's; `NewCase(title, suite)`, `Edit(title, suite,
  UpdateStepIds)`, `Delta(title)` = the required four, `Step`, `GherkinStep`, `With`, `Without`, `Names`, `Copy`); `CaseCreateSeeder`/`CaseCreateWorld` and
  `CaseUpdateSeeder`/`CaseUpdateWorld` (two fresh companies per test; update's `Cases["full"|"mobile"|"deleted"|"other"|"stub"|"umbra"]`, `Steps`, Feature values);
  `CaseWriteProbe` (`BothBackendsTest.CaseWrites`: `CasesInAsync` by `key_seq`, `VersionsOfAsync` → `StoredVersion` with a `VersionSnapshot`, `StepsOfAsync`,
  `AuditRowsAsync` → `StoredAudit.Change(name)`, `ColumnOfAsync` (column as text), `TagsOfAsync`, `ClassificationOfAsync`, `SuiteIdOfAsync`, `LockVersionOfAsync`,
  `CompanyValueIdAsync`); `ContractSchemas.RequiredOfAsync(schema)` (YamlDotNet over the linked openapi.yaml); `CaseClient.CreateJsonRawAsync(project, CaseBody|string,
  idempotencyKey)` / `UpdateJsonRawAsync(project, case, CaseBody|string, ifMatch)` + typed `…JsonAsync(…, expected)`. `Seed` opens pooled connections (D16).
- 027 Q4 lifecycle seams: `CaseLifecycleSeeder`/`CaseLifecycleWorld` (`SeedAsync(projectKeyPrefix)`: Acme with Banking granted to lead (Test Lead), engineer + colleague (Test Engineer), viewer,
  robot (Automation Service), admin (Company Admin + Test Engineer); Locked granted to nobody; Umbra's outsider a Test Lead; suites Payments, Refunds, Locked, Umbra) under one content seeder per
  class (`CaseDeleteSeeder`, `CaseQuarantineSeeder`, `CaseCloneSeeder`, `CaseDraftSeeder`, `CaseVersionSeeder`, `StepSuggestionSeeder` with its own world); `Seed.Lifecycle.cs` (`CaseVersionAsync(VersionRow)`,
  `CaseAutomationAsync`, `CaseApprovedAsync`, `OrphanAttachmentAsync`, `NewId`); `CaseWriteProbe` + `QuarantinedAsync` (null = no `case_flake` row), `DraftUsersAsync`, `DraftRowCountAsync`,
  `VersionRowCountAsync`, `AttachmentsOfAsync` → `StoredAttachment`; `StoredAudit.ChangeString`; `CaseClient` + `QuarantineRawAsync/QuarantineAsync`, `CloneRawAsync/CloneAsync`, `VersionsRawAsync/VersionsAsync`,
  `DraftRawAsync/DraftAsync`, `BufferDraftRawAsync/BufferDraftAsync`, `DiscardDraftRawAsync`, `AttachRawAsync/AttachAsync` (multipart `file`), `AttachmentContentRawAsync`, `RemoveAttachmentRawAsync`;
  `Api.StepSuggestions(token)`; `Dtos/CaseDraftDto` (lenient content), `DraftBodies` (`Titled`, `HalfWritten`, `WithSteps`, `OverTheCeiling`, `CaseEdit`), `CloneBodies`.
- 027 Q5 seams: `CaseGherkinSeeder` (+`LegacyBlob`), `CaseBulkSeeder` (cases `TC-1`…`TC-7` by role: draft, in-review, approved, mobile, second draft, declined, stub; `DraftStep`), `FeatureImportSeeder` (five suites,
  orphan `TC-900`, sibling `TC-901` in project `FPAY`, a custom role without `library:manage`: drop it in `[TearDown]` with `Seed.DropCustomRoleAsync`); `CaseLifecycleSeeder.SeedWithoutSuitesAsync`; `Seed.Import.cs`
  (`CaseRenameAsync`, `CaseLifecycleAsync`, `CustomRoleAsync`); `CaseWriteProbe` + `RowCountAsync(table)`, `CaseIdOfAutomationKeyAsync`, `ImportedOfAsync`, `ImportedAutomationKeysAsync`, `OptOutCountOfAsync`,
  `ConditionCountOfAsync`, `AuditActionsAsync` (oldest first), `StoredAudit.Id`; `CaseClient` `ParseGherkin*` (text/plain), `RenderGherkin*`, `Feature*` (sends `Accept: text/plain`), `SetStatusRawAsync`, `BulkJson*`;
  `Api.FeatureImports(token)`; bodies `BulkBodies`, `ImportBodies`, `GherkinBodies` (all over `CaseBody`); `ImportPlanRows`, `FeatureText.MatchedInOrder`; `FeatureFixtures.Text(name)` reads the eight
  `.feature` files under `Repository/Features/import` (csproj `<None Update … CopyToOutputDirectory>`); `ApiClient.Header` includes content headers.
- 027 Q6 seams: `TcmsAppFactory` sets the three `Storage:*:Root` keys to a per-host temp dir (`tcms-storage-*`, deleted on dispose); clients `Api.Conditions/AiProposals/DocPages(token)` (`ConditionClient`, `AiProposalClient`, `DocPageClient` — doc pages only create/get);
  lenient `AiProposalDto`; worlds `ConditionWriteSeeder` (`ConditionWriteWorld`), `ConditionLibrarySeeder`, `CaseAttachmentSeeder`, `AiProposalSeeder`; `ConditionBodies`, `ProposalBodies`; `Seed.Condition.cs` (`ConditionStoredUsageAsync`, `ConditionRetiredAsync`, `SuiteConditionDeletedAsync`,
  `AgentCredentialAsync` = `api_token` with the Agent role + `project_id`, `DocPageDeletedAsync`, `OutboxRequeuedAsync`); `CaseWriteProbe.ProposalColumnAsync/OutboxEventTypesAsync/OutboxStatusesAsync`; `OutboxDelivery.AwaitSentAsync(company, eventType, rows)` (PeriodicTimer, 3 min);
  `CaseClient.AttachBytesRawAsync/AttachBytesAsync` (null content type = a hand-written multipart body, because RestSharp sends `text/plain`).
- 027 Q7 seams: src side `Tcms.Repository/Health/` = `ICaseHealthRecompute`, `IExecutionFacts`, `IApprovalFacts`, `IConditionDrift`, `ISpecLinkage`, `IOwnerStanding`, `ICaseCompleteness` + internal `Pending/Pending*` (NIE "B8", `TryAddScoped` in `AddTcmsRepository`) and `PendingHealthRecomputeHandler`
  (both outbox events); thresholds via `Harness/CaseHealthBinding.Thresholds(sp)` (B8 binds it to `CaseHealthOptions`). Tests: `CompanyTransaction` (pooled owner connection, company GUC local to the transaction; `ExecuteAsync`/`QueryAsync`), `CaseHealthSeeder`/`CaseHealthWorld` (`world.Case("never")`,
  ~70 Acme cases and three `foreign*` Umbra ones, dated from the target clock), `CaseHealthProbe` (`SignalsAsync` in `SignalColumns` order, `LastResultAsync` → `StoredLastResult`, `MirroredAsync` → `MirroredLink`, `SetSignalAsync`, `SetEverySignalAsync`, `LinkAsync`, `WithdrawLinkAsync`, `RemoveExecutionsAsync`, `SetMembershipAsync`,
  `LastResultDisagreementsAsync`), `CaseHealthFlow(host)` (`RecomputeAsync`, `RunAsync(CaseHealthStatement)` inside a `TcmsDbContext` transaction, `RecordAsync`/`DispatchAsync`; `Statements` = the seven fact statements and the columns they own), `CaseHealthStatementRows`. Event tests start their own
  host with `OutboxBinding.HostSettings` (`TcmsAppFactory.WithSettings`). Dashboard: `Api.Dashboards(token)` (`ReadRawAsync`, `ReadServedAsync` = asserted 200 raw, `ReadAsync` → generated `RepositoryDashboard`; filters are `object` = `JsonElement`), `DashboardSeeder`/`DashboardWorld` (`world.Case("tc1")`, `DaysAgo(n)`, `LiveCaseCount` 6),
  `DashboardPanels` (total, tile, bar, segment, activity by day, `FilterKeys`/`FilterValue`/`QueryOf`), `DashboardDrill(cases, project)` (`TilesAsync`/`BarsAsync` follow every filter to the case list), `Seed.CaseCreatedAtAsync`/`CaseHealthResultAsync`, `ContractSchemas.QueryParametersOfAsync(path)`, `ServedJson.NestedItemNamesIn`.
- `Seed`: company, project, suite, case, company/project defaults, user, `SignInUserAsync(password)`; each
  company-owned insert sets the GUC in its own transaction.
- Schema: `CatalogProbe` (superuser catalogue reads), `SqlSession` (per-role session with params), `MappedModel`
  (EF model columns), `ErdExceptionList` (ERD §0.1 parsed), `PermissionDocuments`, `ReferenceDataProbe`,
  `SchemaCommentScan`, `RepositoryFiles` (docs linked into the output under `repo/`).
- Outbox / keys: `OutboxBinding` (B5 binds it, D32; config section `Tcms:Outbox`), `OutboxFlow`, `OutboxProbe`,
  `DisplayKeyFlow`, `KeySequenceProbe`. `TimestampRoundTrip` for clock checks.

- 028 Q1 plan seams: `Seed.Plan.cs` (`PlanAsync(company, project, PlanRow)` = DRAFT, no scope or version row; `PlanScopeItemAsync(PlanScopeRow)`; `PlanStatusAsync`; `RunAsync(RunRow)` NOT_STARTED manual on the default
  configuration; `ExecutionAsync(company, project, run, case)` — a SEEDED case needs `CaseVersionAsync` first, or `case_version_id` is null and the insert fails; `SoftDeleteCaseAsync`); `PlanSeeder`
  (`SeedAsync(keyPrefix)` → `PlanWorld`: Acme Banking + Mobile and Umbra, lead/engineer/viewer/noGrant/outsider; `SuitesAsync`, `ContentAsync`); `PlanFlow(api, ct)` (case, plan, `FullPlanAsync`, `MoveAsync`,
  `AttemptMoveAsync`, `ApprovedPlanAsync` — through the endpoints); `PlanBodies` over `CaseBody` (`Named`, `New`, `Full`, `Section`, `Criterion`, `Archived`, `Status`); `PlanProbe` (`BothBackendsTest.PlanRows`: column as text,
  scope targets, version numbers/snapshot, criteria columns, `AuditMarkAsync` + `AuditSinceAsync` instead of the Java's audit delete); `PlanClient` list/get/create/update/delete/clone/status/archive (raw + typed over `CaseBody`).

- 028 Q2 run seams: `RunClient` (`Api.Runs(token)`: list/get/create/clone/status raw + typed, `ExecutionAsync`, `AssignAsync`, `BulkRawAsync/BulkAsync`, bodies as `CaseBody`), `RunBodies`
  (`FromPlan`, `OnCases`, `OnScope`, `Named`, `Status`, `Assignee`, `Assign`, `Distribute`), `RunSeeder(Seed, RunRows)` → `RunWorld` (`PlanSeeder`'s people + Automation Service robot, `PlanSuites` with the `refunds` tag rule on Payments,
  default configurations), `BulkAssignSeeder` → `BulkAssignWorld`, `RunFlow` (`CasesAsync` → `RunCases`, `ReleasePlanAsync`, `RunAsync`, `EditToVersionTwoAsync`, `ApproveAsync`, `GateAsync`, `ExecutionsAsync`, `FirstExecutionAsync`,
  `NumberedCasesAsync`, `BulkRunsAsync`), `RunProbe` (`BothBackendsTest.RunRows`: run/execution counts, `CaseIdsOfAsync`, `ColumnAsync`, `AssigneesAsync`, `ExecutionAuditAsync` + `…SinceAsync`, `SameDocument`), `Seed.Run.cs` (`ClearRunScopeAsync`).
  A plan or run is created by the test that needs it, not in `[SetUp]`, so an anonymous test passes on the stub.

- 028 Q3 execution seams: `RunClient` + `ListFilteredRawAsync`, `ConfigurationsRawAsync`, `ExecutionRawAsync`, `RecordRawAsync/RecordAsync` (`If-Match`), `AssignRawAsync`, `AttachEvidenceRawAsync/AttachEvidenceAsync`
  (`EvidenceUpload.Image/Text`, `with { Caption, StepId }`), `EvidenceContentRawAsync(url)`, `DeleteEvidenceRawAsync`, `LinkDefectRawAsync/LinkDefectAsync`, `UnlinkDefectRawAsync`; `ResultBodies` (`Verdict`, `WithSteps`, `Step`,
  `Timed`), `DefectBodies.Link`; `ExecutionSeeder(Seed, RunRows).SheetAsync(world, cases)` → `ExecutionSheet` (plans, five runs, executions, Passed/Failed ids, by SQL), `.ExecutionAsync(…)`; `ExecutionFlow`
  (`GherkinCaseAsync`, `StepIdsAsync`); `Seed.Execution.cs`; `RunProbe` + `LifecycleAsync`, `VerdictKindAsync`, `StepResultCountAsync`, `StatusIdAsync`, `ExecutionIdAsync`, `OutboxAsync` (works on both targets, unlike `OutboxProbe`);
  `RunRowLock` (hold a run's row from a second connection, await the requests blocking on it, commit: a repository-level race, over HTTP); `TrackerIssueEvents` (`FiledIssue`) + `TrackerEventDelivery` (write an outbox row,
  have either target deliver it); `FlakeRow.QuarantinedOnly`. Fixture base `Execution/ExecutionEndpointFixture` (nested fixtures inherit `[Category("BothBackends")]`).

- 028 Q4 seams: src `IPlanStatistics`, `ISuiteHistory` (`"B7"`), `ICaseFacts` (`"B2"`) with `Tcms.Execution/Pending/`; `Tcms.Repository` internals are visible to the integration tests (D14). `ResultFlow` (run + record
  over HTTP), `PlanStatisticsFlow`/`CaseHistoryFlow`/`SuiteHistoryFlow`, `RollupSeeder`/`RollupFlow`/`RollupProbe`, `ReportingRollupBinding` (031 binds it), `SuiteScopeFlow`, `HostUnitOfWork` (call a host service in a company
  + transaction), `ReleaseKeyProbe`, `CountVector`, `Seed.History.cs` (configuration, moving verdict/run/version instants, `ExecutionFactsAsync`), `Dtos/CaseHistoryDto`; `PlanClient.StatisticsAsync`, `CaseClient.HistoryAsync`,
  `SuiteClient.HistoryAsync`.

- 028 Q5 seams: `Api.Ingestions/AutomationMappings/RunSchedules(token)` (an API token's secret is a token too); `IngestionBodies`, `ScheduleBodies`, `JUnitReportBuilder` (`PaddedTo(report, utf8Bytes)`);
  `IngestionSeeder.SeedAsync(api, signIn)` → `IngestionWorld` (project-bound CI token, one case per ladder rung), `ScheduleSeeder` → `ScheduleWorld` / `FiringWorld`, `HandMadeRunAsync`; `BothBackendsTest.IngestionRows/ScheduleRows`;
  `Seed.Ingestion.cs` (`ProjectApiTokenAsync` = token row + lookup, `IngestionJobAsync`, `RunCompletedAsync`), `Seed.Schedule.cs` (next fire, disable, last run, archive, change role); `ScheduleFiringFlow(app)`
  over `IRunScheduleFiring` (`"B9"`). `TcmsAppFactory` sets `Tcms:RunSchedule:Enabled=false`. A schedule is created by the test, never in an anonymous test's `[SetUp]`.

- 029 Q1 documentation seams: `DocPageSeeder` → `DocPageWorld` (two fresh companies, five password accounts; `MemberAsync`, `JoinUmbraAsync` — call it AFTER
  the sign-in, login picks the company), `CoverageAsync` → `CoverageCases`, `PlanDocumentAsync` → `PlanDocumentCatalogue`; `SessionTokenProvider.SignInAsync(SeededAccount, api)`;
  `DocPageBodies` over `CaseBody`; `Api.DocPages(token)` (now tree/search/get/create/edit/status/delete/block links, raw + typed), `Api.DocPageAttachments(token)`,
  `PlanClient.Document*`; `PlanDocumentFlow`; `Seed.Documentation.cs` (`DocLinkAsync`); `DocumentationProbe` (`BothBackendsTest.DocRows`);
  `DocumentationBinding.DraftDocPagesAsync` (`"B2"`); `ServedJson.Text(member)`.

- 029 Q2 seams: `ArtifactSeeder`/`ArtifactWorld` (`DocPageWorld` + three plans), `CaseLinkSeeder`/`CaseLinkWorld`,
  `ArtifactBodies`, `CaseLinkBodies`, `Seed.Artifact.cs` (artifact, report job), `Seed.Tracker.cs` (binding),
  `DocumentationProbe` + artifact/attachment counts, `DocLinksAsync`, `MirroredIssuesAsync`; `Api.Artifacts(token)`
  (multipart upload as the SPA sends it), `Api.ExternalLinks(token)`, `Api.IssueLinks(token)`.

- 029 Q3 integration seams: `IntegrationBinding` (every unbuilt tracker/notification service call, `B3`/`B6`;
  `AddNotifiers(services)` = throwing stand-ins B6 empties) answering `Gated<T>`/`Written<T>` (`ServiceAnswers.cs`);
  `IntegrationSeeder` → `IntegrationWorld` (banking/payments/umbra, lead/engineer/viewer/outsider),
  `TrackerIssueSeeder`, `NotificationDeliverySeeder` (own host, channels by SQL, secret sealed under
  `TcmsAppFactory.IntegrationSecretKey` with `ProviderSecretSealer`'s layout), `NotificationProbe` (ledger rows,
  redacted outbox state), `Seed.Notification.cs`, `Seed.Tracker.cs` (+ identity, issue-creation rows), `TrackerInputs`,
  `NotificationInputs`, `IntegrationBodies` (route bodies; `https://192.0.2.10` passes the guard with no DNS);
  `Api.NotificationChannels/TrackerBindings/TrackerIdentities/TrackerIssues(token)`.

- 030 Q1 tracker seams: `Seed.Issue.cs` (`TrackerCompanyAsync`, `TrackerProjectAsync`, `TrackerMemberAsync`, move/status/
  backdate/doc-link writes, `StoryRowAsync`); `TrackerProbe` (`BothBackendsTest.TrackerRows`: type/status/issue ids,
  `issue_fact` row, assignment and issues-changed outbox rows); `IssueFlow` (file, move, walk to Done, allowed moves,
  watchers), `CloseGuardFlow`, `IssueBodies`, `WorkflowEdits`; clients `Api.Issues/Workflows/Boards(token)`;
  `HostSession.ForAsync` (a forged session for a `DotnetOnlyTest` over `ApiClient.ForHost(App)`); `TrackerProjections`
  (refresh over `HostUnitOfWork`); `RepositoryFiles.FilesUnder/WritersOfAsync`. src: `IIssueFactProjection`,
  `IDocLinkProjection` with `Tcms.Tracker/Pending/` (`"B3"`).

## Facts the next run needs
- The shipped Java's `seed-demo-data` fails on an empty database, and `POST /issues` with `agentEligible: true`
  answers `500` (033 D20). No existing Java test creates an issue with the flag set.
- `[Order]` is banned (RS0030): a test must pass in any order.
- `compose.yaml` names the project `tcms` whatever the directory, so a worktree shares volumes with the main checkout:
  `docker volume ls` before `down -v`.
- `tcms_seed_project_defaults` refuses (`42501`) without `app.current_company`, the superuser included: set it per company
  on a scratch database too.
- An anonymous-401 test behind a `[SetUp]` that writes over HTTP is red on the stub: give it its own fixture.
- Instants written twice on the shared .NET host are equal (frozen clock): backdate the row by SQL before asserting that a
  write moved or kept one.
- Compose refuses private destinations, so no stub is reachable from Java: route tests stop before any outbound call,
  and a row whose credential must decrypt is never seeded there.
- The shared .NET host's clock is fake and nothing advances it: its outbox dispatcher never ticks, and a row due at the
  database's `now()` is in its future. `OutboxDelivery` runs a pass itself on .NET (029 D17); seed a due row at the
  epoch.
- Java's two plan-document `409`s carry `pageId` / `planId`, which `openapi.yaml`'s `Problem` does not declare: `Deserialize<Problem>` refuses them, read
  `ServedJson.Text("detail")`.
- Compose's run-schedule poller is on: first pass 3 minutes after the backend starts, then every minute; a schedule left due (or `0 * * * * *`) keeps firing in the persistent DB. Q5 proved the firing literals once by
  making `ScheduleFiringFlow.FireAsync` wait for the row's `next_fire_at` to move, with `[Parallelizable(ParallelScope.All)]` + `InstancePerTestCase` on the fixture, then restored.
- `dotnet test --filter` over firing tests in .NET reaches `POST /run-schedules`' `501` first, so a red there says nothing about the seam.
- `Task.Delay`, `DateTimeOffset.UtcNow` and `Guid.NewGuid()` are banned (RS0030): use `Ids.NewId()`, `TargetNow`/`App.Time`.
- `Has.Exactly(n).Items.And.Ordered` throws "Stack empty" in NUnit 4.6.1: assert the count and the order separately.
- `GET /projects/{id}/plans` items are whole `TestPlan` objects (with `description`), not `TestPlanSummary`: `Deserialize<List<TestPlan>>`.
- A harness record named like a contract type (`TrackerIssue`) is CS0104 in a test file.
- Java's run answers, literally: first key `TR-1` per company; `Idempotency-Key` replay `200` without `Location`, key over 200 → field `Idempotency-Key`; limits name 200, branch 255, tag 60, sha 7–40 hex; gate refusal `409`
  "only runs approved test cases" + "n of the m" + case keys; a finished run refuses bulk assignment `409` naming "Reopen"; bulk `dryRun` absent = preview; unchanged rows write no audit row.
- Java's plan answers, literally: first key `TP-1`, one counter per company across projects; a replayed `Idempotency-Key` is `200` without `Location`; names 200, description 2000, milestone name 200 chars; `If-Match` is the bare
  `lockVersion`, stale `409` with "Reload" in `detail`; a delete with runs is `409` ("2 test runs have …", "Delete those runs first"); an approved plan goes back to `DRAFT` only; a clone is born `DRAFT` at version 1 and audits `plan.created` + `plan.cloned`.
- Java's case create/update answers, literally: first key `TC-1`, the next in the company's other project `TC-2` (a fresh company's counter starts at 1); replay of an
  `Idempotency-Key` is `200` with the same case and writes no version/audit row/key; a blank key is absent; a >200-char key is `400` on `Idempotency-Key`;
  `If-Match` quoted `"3"` or bare is accepted, missing is last-write-wins, stale is `409` (title "Someone else saved first", no `errors`), `not-a-number` and `W/"3"` are
  `400` on `If-Match`; PATCH reads an absent member as "leave it" and `null` as "clear it"; `steps: []` on a case that has steps is `400`, on a stub `200`.
- Java's lifecycle answers, literally: delete `204` no body then `404`; `updated_by` is the deleter; a draft with no row is `204` and the key is (case, user); quarantine release of a never-quarantined case
  writes no `case_flake` row; a clone replay is `200`, an `AUTOMATED` source clones as `TO_BE_AUTOMATED` with no key; versions of a case with no history are `200 []`, of a deleted case `404` with no body.
- The generated `CaseDraft.Content` is a whole `TestCaseInput` (required enums): a draft fragment does not read as one, use `CaseDraftDto`. Compose's blob root is unreachable from the harness: a
  file whose bytes are gone is a row over a key nothing stored.
- Java's Gherkin/import/bulk answers, literally: the four refusals are `400` with `type` `gherkin-syntax|-outline|-many-scenarios|-empty` and `errors.text[0]`, `line` 4/3/4/absent; `413 payload-too-large` over 256 KiB;
  `GET …/feature` is `406` to RestSharp's default `Accept` (send `text/plain`) and carries `Content-Disposition: inline; filename="<case key>.feature"`; an import by a `case:read`-only caller is `200` with every row
  `needs case:create`; bulk `skipped[].key` is the display key, or the id's text for an id that is no case of the project; a stale-status or missing-`case:approve` edge is a skipped row in bulk and `403` on `PUT …/status`.
- Java facts (Q6): oversize upload (> 10 MiB) → `413`; no part content type → stored as `application/octet-stream`; proposal accept by an API token → `403` saying it is a person's decision; `/projects/{id}/ai-proposals` file replay → `200` without `Location`;
  the outbox dispatcher on compose runs once a minute. A name with `Tenancy` (`…TenancyFields…`) also joins the 025 filter; Q1's `Tree_…TenancyColumns…` is in it and red on 501 by design.
- A test name containing `drops`/`Ops` joins the 025 `~Ops` filter (Q5 renamed `…TheFileDropsIt`); check `--list-tests` for that filter still shows 175.
- RestSharp's default `Accept` is JSON: an operation producing `text/plain` answers it `406` before auth or routing matters (the sibling-project 404 read as 406 until the client said `text/plain`).
- A test name containing `OpS` (`NoOpSave`, Q3) joins the 025 `~Ops` filter: `--list-tests` for it shows 175, not 172.
- A new `Seed`-heavy fixture is fine now; a per-statement `new NpgsqlConnection(Suite.OwnerConnectionString)` outside `Seed`/the probes is the ephemeral-port hazard (D16).
- The owner is policed by FORCE RLS: seeding a company-owned row needs `set_config('app.current_company', …, true)` in its transaction.
- Compose's DB persists across runs of the Java gate, so a ported fixture seeds fresh companies and unique emails
  (`name@{companyId:N}.test`, `app_user.email` is instance-wide), never the Java's fixed UUIDs, slugs or per-test resets.
- A test class stays inside `dotnet format`'s whitespace rules: multi-property initializers go one property per line when a line is long;
  run `dotnet format Tcms.slnx --verify-no-changes` before the gate, it is part of it.
- `[Obsolete]` contract members (`TestCase.GherkinSource`) fail the build (warnings are errors): read them only through
  `DeprecatedFields`.
- The harness's `CaseClient.ListRawAsync` appends `size=200` unless the query names a `size` (the Java helper did the same); a
  search term's `%` and `_` are literal (`CaseSpecifications.escapeLike`), `100%` goes out as `100%25`.
- Compose's Java has no SMTP relay: invites answer `emailed: false, issued: true`; anything needing the mailed link is
  DotnetOnly against `MailFixture` (026 D16). GreenMail REST: an unknown mailbox answers 400 (read as empty).
- A test asserting "nothing changed" after a refused request must assert that request's status first, or it is
  vacuously green on .NET's 501.
- Java answers an anonymous `/api/v1/**` request with a bodiless 401 before routing; .NET answers 401 too, before a `501` stub.
- Java's sign-in answer `user.displayName` is `app_user.canonical_name`; `/me` answers the membership's name. Seed
  both alike (provisioning does) or the BothBackends login test reads the email.
- Compose's Java runs default rate limits and sees every caller as the Docker gateway (no X-Forwarded-For outside
  `prod`): a test needing the Java test's own limits or addresses is DotnetOnly (026 D12).
- Java compose JWT: HS256 over the UTF-8 bytes of `TCMS_JWT_SECRET`, issuer `tcms`, claims iss/sub/iat/exp/jti/pv/co.
- Java health body carries `groups`; .NET's does not (D34). Unknown-path Problem bodies are identical.
- Java runtime gates: OIDC issuers must be https (and the JVM trusts only its default store), GitHub URLs are
  hard-coded, LDAP trusts the JVM truststore (no CA column); so SSO and the social service are DotnetOnly (026 D14).
- The OpenLDAP container needs the people OU added after start; `LDAPTLS_REQCERT=never` only in its own wait command.
- A `tcms_app` read of a compose Java table has no connection in the harness (owner only): such a check is
  DotnetOnly (026 Q4 `OrgChartRowSecurityTests`).
- `GET /projects/{id}` through a token answers 200 in scope, 404 outside, 401 revoked on Java (026 D18).
- Java's 403 Problem names the missing key (`permission`, `scope`, 005 C1a); only `detail` keeps it out of the sentence.
- A Java project create, colour, archive and classification write all answer on compose with the defaults seeded by
  `Seed.CompanyDefaultsAsync` / `ProjectDefaultsAsync`; a forged session for an Instance Admin with no membership works.
- `doc_page.path` is `ltree`: bind with `CAST(@p AS ltree)`.
- A review opens only through its subject's ladder (plan status, suite status, case bulk — 028/027); the Java
  `ReviewService` never reads `ReviewSubjectDirectory`, and `review.subject_id` has no FK, so review rows seeded past the
  API need no subject (026 D20). Awaits is by the code a test reaches; a per-row category is `TestCaseData.SetCategory`.
- Compose's Java answers every Q6 review/plan/suite/bulk body through the contract records with `Disallow` — no drift
  found there; `TcmsJson` sends nulls (not absent), which the Java plan/bulk/assign endpoints accept.
- Verbs run on the machine clock, the shared host on its fake one (2026-12-16 09:00): a link a verb mints expires
  machine-now + the invitation TTL, and the host redeems it while 2026-12-16 is before that — true unless the machine
  date is earlier than the fake clock by more than the TTL.
- A suite is flat: `caseCount` = filed ∪ added ∪ tagged, deduped; the arms overlap, so `filedCount + addedCount + taggedCount` can exceed it.
  `key_sequence` (company, entity_type) is set to the next number after seeding `TS-n` by SQL (`SuiteKeyCounterAsync`); a fresh company
  from `tcms_seed_company_defaults` starts at 1, so per-test companies replace the Java's per-test table resets.
- A test whose subject is a later `B` task's operation needs its Arrange to reach only operations that task ports: the composition tests
  arrange through case writes, so B2 can turn only one of them green (027 D14).
- An overload `Foo(…, string body, …)` beside `Foo(…, string status, …)` is a trap: a typed overload that forwards a serialized JSON
  string picks the status one and sends `{"status":"{…}"}` (400 on Java). Forward to a private method.
- `Assert.Multiple(async …)` is VSTHRD103: `await Assert.MultipleAsync(async …)`. NUnit has no `Is.Disjoint`; intersect and assert `Is.Empty`.
- The app clock is `MicrosecondTimeProvider` (D35); the harness host replaces it with a fake.
- DbUp's journal (`schema_versions`) has no installer column; the owner of the table is the proof.
- Npgsql's pool reset clears `app.current_company` to `''`.
- EF interceptors fire only on EF's own opens; a transaction begun in an unset scope fails at the interceptor first.
- 030 Q2 board/release seams: `Seed.Board.cs` (issue rows by type and parent, assignee, status with `done_at`, links,
  release target, `execution_fact`), `IssueRows` (numbered issues and cases of one project), `TrackerServices` (one
  tracker service call in `HostUnitOfWork`), `TrackerAnswers.Allowed/Arm` (opens a `TrackerGate<T>`), flows `BoardFlow`,
  `RankFlow`, `ReleaseFlow`, `BoardInputs`, `BoardSchemaRows` (superuser), `TrackerProbe` (statuses, ranks, board ids),
  clients `BoardClient` (config, coverage, backlog), `ReleaseClient` (`Api.Releases(token)`), `RoleIds.ProjectManager`.
- 030 Q3 import seams: src `Tcms.Tracker/Imports/` (`IImportSource`, the `Source*` records, `ImportSourceUnavailableException`,
  `IImportReaper`) with `Pending/PendingImportSource` (`"B7"`) and `PendingImportReaper` (`"B8"`); `ImportFixture :
  DotnetOnlyTest` (own host, every `IImportSource` removed, one `FakeImportSource` as `Source`, `Host`, `Api`, `Rows`,
  `SeedImportProjectAsync` → `ImportWorld`, `HoldTheStorefront(n)`); `SourceSnapshots.Of(prefix, n)`, `ImportRequests`,
  `Api.Imports(token)`, `ImportRunPoller` (20 s), `ImportFlow`, `ImportReapFlow(host)` (`CompanyJobScope`, no outer
  transaction), `ImportProbe`, `CompanySnapshot` (superuser, one company's rows of every `company_id` table),
  `Seed.ImportRun.cs`. `using SourceProject = Tcms.Tracker.Imports.SourceProject;` (the contract has one too).
- 030 Q3 board seams: `Work/` = `BoardEndpointTests` (nested fixtures on `WorkBoardFixture`) and `BoardCompositionTests`;
  `WorkBoardSeeder` → `WorkBoardWorld`, `CompositionBoardSeeder`, `Seed.Work.cs` (member with two names, case + version, run
  by status, assigned/recorded execution, health signal, review/ask rows, card annotation), `BoardQuery`,
  `BoardClient.Read*/AnnotateIssue*`, `BoardCards` (card lookups), `BoardIssueFlow`, `ServedJson.CommonItemNames/ItemTexts`.
- NUnit's `Is.SubsetOf` counts duplicates: for "every item is one of these" use `Is.All.AnyOf(…)`.
- 031 Q1 reporting seams: src `Tcms.Reporting/` (`IExecutionFactRefresh`, `IRollupRefresh`, `IExecutionSource`,
  `IDocumentationSource`, records `CaseLabel`, `QuarantinedCase`, `PageHeader`) with `Pending/*` (`"B2"`), registered by
  `AddTcmsReporting()`. `ReportingSeeder` → `ReportingProject` (company + project with defaults, suite, case with v1,
  run, result), `Seed.Reporting.cs` (`ResultAsync(ResultRow)`, verdict/time/history changes, declassify, move,
  quarantine, run configuration, scope line removal, `PublishedPageAsync(PageRow)`), per-class `*Seeder` → `*World`,
  `ReportingProbe` (owner, company set: fact, flake, suite summary, plan snapshot rows), `ReportingRefreshFlow(App)`
  (one company scope, no transaction; unset and instance variants), `ReportingReadFlow` (reads inside a transaction).
  `TcmsAppFactory` sets `Tcms:Reporting:Enabled=false`.
- 031 Q2 computation seams: src `IReportComputation` (+ `IAggregateExecutionReport.WorstFirst`, `IRunSummaryReport`,
  `ICoverageMatrixReport`), `ReportModel`, `ReportParameters`, `Pending/*Report` (`"B3"`/`"B4"`). `ReportComputationFlow(App,
  reportingProject, ct)` (one company transaction per call), `ReportModelReader` (extensions: `Value`, `RowsOf`,
  `NarrativeOf`, `TableOf`, `CountsByLabel`; a missing section fails), `PlanStandingFlow` (`IPlanStatistics` as a user),
  `Seed.Reporting.cs` + `RunSourceAsync`, `PageStandingAsync`, `DocBlockAsync(BlockRow)`, `ClassificationValueRetiredAsync`,
  `FactExecutorReplacedAsync`; `ResultRow.ExecutedBy`.
- `Seed.UserAsync` is an invited account and holds no permission anywhere: a service-level caller that must pass a project
  gate is `LabelledAccountAsync` + `MembershipAsync(…, MembershipState.Active)` + `ProjectGrantAsync`.
- 031 Q3 reporting seams: src `IReportJobService`/`IReportJobRunner`/`IReportReadService` (`ReportJobRequest`,
  `ReportRead<T>`; `Pending/*` → B7). Harness: `ReportClient` (`Api.Reports(token)`), `AnalyticsClient`
  (`Api.Analytics(token)`), `ReportBodies`, `ReportJobCompletion` (both targets), `ReportRequestFlow`, `ReportJobFlow`
  (DotnetOnly), `ReportEndpointSeeder`/`ReportJobPipelineSeeder`/`AnalyticsIsolationSeeder` + `*World`,
  `ReportJobProbe`, `Seed.Delivery.cs` (`DatedReleaseAsync`, `IssueFactAsync`; `IssueFactRow` is taken by
  `TrackerProbe`), `RunRow { Name = … }`, `ServedJson.TextAt`.
- 032 Q1 crm/time/staffing seams: `Seed.Crm.cs` (`ClientAsync`, `AttachClientAsync`), `Seed.Time.cs`
  (`TimeIssueFactAsync(TimeIssueRow)`, written directly as the Java base does), `Seed.Staffing.cs` (profile, allocation);
  no period, entry, contact, skill or absence seed yet. Clients `Api.Crm|Timesheets|TimeRollups|Staffing|Allocations(token)`,
  `ProjectClient.SaveSettingsRawAsync(CaseBody)`, `CrmProbe` (`BothBackendsTest.CrmRows`, superuser on both targets via
  `IntegrationSuite.SuperuserConnectionString`), `ContractSchemas.PathsTaggedAsync`, `RoleIds.AccountManager`,
  `CalendarDay`, `TimeEntryBodies`, `ClientBodies`, `TrackTimeBodies`.
- 032 Q2 billing seams: `Seed.Billing.cs` (`TimesheetPeriodAsync(BillingPeriodRow)`, `PeriodWithIssueHoursAsync`,
  `IssueEntryAsync`/`NonIssueEntryAsync(BillingEntryRow)`, `ClientContactAsync`), `Api.Billing(token)` (one client for rate
  cards, budgets/burn, expenses, invoices, summary; client billing is `CrmClient.BillingAsync`), `BillingBodies`,
  `BillingOperationRequests` (one request per `billing`-tagged operation, checked against the contract),
  `ContractSchemas.OperationsTaggedAsync`, `RoleIds.Finance`. The generated `InvoiceDraftInput` takes `periodEnd` BEFORE
  `periodStart`: build bodies with named arguments.
- A contract `date` is `DateTimeOffset` read at local midnight: compare the day (`CalendarDay.On`), never `UtcDateTime`.
- Under `Harness/Clients`, the contract's `Project` is shadowed by the `Tcms.IntegrationTests.Project` namespace
  (CS0118): write `Tcms.Http.Contract.Project`.
