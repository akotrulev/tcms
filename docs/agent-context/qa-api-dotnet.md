<!-- orientation-cache v1 -->
# qa-api-dotnet — orientation cache

**Last verified:** 2026-12-23 (049 Q2 and Q4: build, list and `dotnet format` only)
**Baseline commit:** `b6f61062` (046 merged; 049's tasks sit uncommitted or on the plan branch on top).
**Last verified:** 2026-12-23 (046 Q3: build, list and `dotnet format` only)
**Baseline commit:** `41f73439` (045 merged; 046's tasks sit uncommitted on top).
**Last verified:** 2026-12-23 (047 Q4: build and list only)
**Baseline commit:** `fc683af9` (044 merged; 047's tasks sit uncommitted on top).
**Last verified:** 2026-12-23 (048 Q1: build, list and `dotnet format` only)
**Baseline commit:** `19fdb2af` (043 merged; 044's tasks sit uncommitted on top).
**Fingerprints (sha256, first 12):** `backend/global.json` d0f5d4db736c ·
`backend/Directory.Build.props` dcd495929003 · `backend/Directory.Packages.props` 771abf07523b (041 B1: `YamlDotNet` 18.1.2; test packages unchanged) ·
`backend/tests/Tcms.IntegrationTests/Tcms.IntegrationTests.csproj` 5e4716291258 (030 Q1 links `src/**/*.cs` under `repo/`)

Trust this as a lead, not evidence. `CLAUDE.md` and `docs/plans/implemented/025-dotnet-backend-foundation.md`
(§5, D10, D17, D30–D35, Q1's and Q2's As built) and `docs/plans/implemented/026-dotnet-port-identity-and-access.md` (D12–D17,
Q1–Q3's As built) and `docs/plans/implemented/027-dotnet-port-test-repository.md` (Q1–Q7's As built, D13–D22) and `docs/plans/implemented/028-dotnet-port-execution.md` (B1's, Q1's–Q5's As built) and `docs/plans/implemented/029-dotnet-port-documentation-and-integrations.md` (D9–D21, B1's and Q1–Q3's As built) and `docs/plans/implemented/030-dotnet-port-tracker-and-work.md` (D9–D20, B1's, Q1's–Q3's As built) and `docs/plans/implemented/031-dotnet-port-reporting.md` (D9–D19, B1's and Q1–Q3's As built) and `docs/plans/implemented/033-dotnet-cutover.md` (D5, D47, D48, Q1's and Q2's As built) outrank it. `backend/` is the .NET solution (033 I1). ~~`backend/` is the Java backend — read it, never edit it~~ →
superseded 2026-12-19: the Java is deleted.

## Version lane
- `net10.0`, SDK 10.0.405 (`backend/global.json`); central package management, warnings are errors,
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

## Run (from `backend/`)
- One target since 033 Q2: the in-process host over a Testcontainers Postgres 17. No target variable, no categories on
  fixtures; only `ReviewSubjectRows` still sets per-row `Awaits-0NN` categories where a row names one.
- `dotnet test tests/Tcms.IntegrationTests` (Docker): 4,124 tests in ~5½ min; 4,123 pass. The one red is
  `ExportTablesTests.Should_WalkOrExcludeEveryTableAndNeverBoth_…` (033 D47): leave it, G1 asks the user.
- Narrow by namespace: `--filter "FullyQualifiedName~.Repository."`, `~.Ops.|~.Schema.`. A bare `~Ops`, `~Schema`,
  `~Tenancy` or `~Review` also matches inside test names (`Stops`, `drops`, `Preview`): keep the dots, or check
  `--list-tests`.
- Classify reds from a TRX (`--logger "trx;LogFileName=x.trx"`, lands in `tests/Tcms.IntegrationTests/TestResults/`),
  not the console tail. Compare two runs per class and per test name from the TRX `TestDefinitions` + `Results`.
- A `ResourceReaperException` on every test is Testcontainers' host setup timing out, not a test result: rerun.
- `docker compose down -v` was refused by auto mode in 030 Q3: stop with `docker compose stop` and tell the user.
  `compose.yaml` names the project `tcms` whatever the directory, so a worktree shares volumes with the main checkout.

## Seams (tests/Tcms.IntegrationTests)
- 045 Q4, `backend/tests/Tcms.Acceptance.045Q4/` (9, built and listed only): `RunRdAcceptanceTest : PackEntryTest` (`RunRdCutTheDepotAsync`, `RunRdWriteTheBookAsync`, `RunRdReferenceRunAsync`, `RunRdNineWaitsAsync`), `RunRdClient`, `RunRdViews` (run marks, release areas, pack carriers, run evidence), `RunRdPrompt` (literals, `Under(heading)`). Moving time back also moves `runbook_run_result.recorded_at`. `PackPromptText`/`PackPromptLiterals` read a prompt from any project.
- 045 Q3, `backend/tests/Tcms.Acceptance.045Q3/` (24, built and listed only): `RunFinAcceptanceTest : PackEntryTest` seeds 12 issues, sheet and runbook per test (TD2's `CUT`+`BOOK`), `RunFinClient` (start, result, finish, read, list, confirm). Runs compare instants and the clock stands still: move `runbook_run.started_at`/`finished_at` back with `VerdictLetTimePassAsync`, checks and runs always together. A status's `IssueStatusRole` is `TO_DO`, `WORKING`, `IN_REVIEW`, `DONE`.
- 045 Q2, `backend/tests/Tcms.Acceptance.045Q2/` (19, built and listed only): `RunStartClient` (runs, results, result files, the project upload link, the runbook calls a run needs), `RunStartTest : PackEntryTest` (a second Member `Nora`, session and assistant; `RunStartCutAsync`, `RunStartCloseAsync`), `RunStartAiTest : PackWriteTest` for the in-app, server-agent and CI credentials. A run's cut needs no more than `PackEntryCutAsync` + `savePackEntry`.
- 040 Q2, a temporary `Q` project (`backend/tests/Tcms.Acceptance.040Q2/`, folded into `Acceptance/Sorting/` by G1): build with
  `--no-dependencies`, list with `--no-build --list-tests`; `Guid.NewGuid()` is banned there too (use `Ids`). `AssistTest` and
  `AssistProbe.ExecuteAsync/RowsAsync` (superuser SQL) are public and reusable from such a project.
- 036 Q1, `Acceptance/Stacks/` (ten classes, 227 tests): `StacksTest : ApiTest` seeds a `StacksWorld` per test (Acme projects `STK` and `STO`, an
  Umbra `STK`; Manager, Member, a manager's and a member's assistant, a CI token, a no-grant user, an Umbra manager; Main stacks and their `1.0.0`
  read back by SQL); `StackFlow` makes stacks with a chosen name, version and date, archived stacks, issues **through the API** (`IssueRows` numbers its own
  keys and collides) and places them by SQL; `StackActions`, `StackOrders`, `ForeignReach` are the table drivers; `RepositoryBodies`.
- 036 Q1 harness: `StackClient` (list/create/update/reorder/archive/unarchive/delete, raw and typed); `Seed.Stack.cs` (`StackRowAsync`, `OpenReleaseRowAsync`,
  `CutReleaseRowAsync`, `ClosedReleaseRowAsync`, `PlaceIssueRowAsync`, `RepositoryRowAsync`: no API makes a CUT or CLOSED release); `StackProbe`
  (OPEN releases per stack, placements, fact placements, audit rows about an id, `StackChanged` outbox rows, `ReleaseLinesAsync`); `ReaderFactsFlow.DeliverAsync`
  (refreshes `issue_fact`, then `execution_fact`, because the shared host's frozen clock never runs them); `VersionedSnapshots` (a Jira snapshot with
  released and unreleased versions + the run input). `IssueClient` gained include/exclude and `ReplaceTestCasesRawAsync`; `ReleaseClient` list filters,
  `ReadinessAsync`; `ProjectRepositoryClient` `EditJsonRawAsync`/`AddJsonRawAsync` (`CaseBody`: absent versus null `stackId`).
- 036 Q1, `Schema/ReleaseRebuildMigrationTests.cs` second fixture `ReleaseRebuildOverReferencedReleasesTests`: scratch DB `MigrateTo(18)`, superuser
  inserts (company, project, releases, issue_type, issue_status, configuration, issue with `rank`, test_run, issue_fact), `MigrateToLatest`.
- 035 Q1, `Acceptance/Media/`: `MediaTest : ApiTest` seeds a `MediaWorld` per test (two Acme projects, an Umbra
  project also keyed `MED`, one person per role); `MediaFlow` arranges drafts, attached files, comments with a
  file, assistant and CI credentials, case files, an execution with a recorded step; `StorageHost` is a host with
  its own `Storage:*` settings and `SessionFor`.
- 035 Q1, streamed and raw bodies: `StreamedContent` + `request.Carrying(HttpContent)` (a RestSharp interceptor),
  `GeneratedFileStream(length)` for a 100 MB file without an array; `Attach…StreamRawAsync` on the case, evidence,
  doc-page and artifact clients. Clients `UploadClient`, `IssueFileClient`, `UploadLinkClient` (anonymous),
  `StorageUsageClient`; `MediaProbe` (attachment, upload-link, notice and audit rows).
- 033 Q1: `OperatorVerbRunner(PostgresFixture)` runs a verb in process; `seed-demo-data` and `migrate-gherkin-source`
  also get `ConnectionStrings:App` and the three secrets. `OperatorVerbFlow.SeedDemoDataAsync/MigrateGherkinSourceAsync`;
  `DemoSeedProbe` (superuser: census per company as text lines, row counts over every `company_id` table) →
  `DemoCompanyCensus`; `GherkinMigrationSeeder`/`World`/`Probe` and `GherkinMigrationFlow` (internal, in process);
  `HealthClient.ProbeRawAsync(group, method)`.
- `SuiteSetup` (`[SetUpFixture]`, assembly `Parallelizable(Fixtures)`) → `IntegrationSuite`: `Postgres`, `App` (shared
  host as `tcms_app`, pooled, fake clock), owner and superuser connection strings, `Target` (only the loopback address
  the doubles listen on).
- `TcmsAppFactory(conn, customize?, productionClock?)` — a fixture's own host (settings, `ConfigureTestServices`).
- `InProcessTest` base (reaches into the host): `Seed`, `Connections`, `Probe`, `Scopes`, `ScopesOf(factory)`.
- `ApiTest` base (HTTP surface): `Api` per test, `NewClient()`, `Seed` over the owner connection. Typed clients on
  `ApiClient`; DTOs in `Harness/Dtos/`; contract models `Tcms.Http.Contract.*`.
- `SessionTokenProvider.SignInAsync(target, seed, api)` — real `POST /auth/login` (026 Q1).
- `PostgresFixture`: role script, `TcmsMigrator` as `tcms_owner`; per-role connection strings;
  `CreateScratchDatabaseAsync(name)` → `ScratchDatabase` (`MigrateTo(n)`, `MigrateToLatest`, dropped on dispose).
- 026 Q1 identity seams: `Seed.Identity.cs` (accounts with canonical name, memberships with `MembershipState`, company/
  project/team grants by `RoleIds`, instance admin, the baseline function, `ProvisionedAdminAsync` → `SeededAccount`,
  `PendingAdminAsync` + invitation, `ApiTokenAsync`, deactivate, `pv` bumps, `LabelledAccountAsync`); `SecretMint`
  (Java token/invitation digests) → `MintedSecret`; `IdentityProbe` (pv, last-used, lookup row, roles holding a key);
  `SessionTokenForger` + `IntegrationSuite.SessionSigningKey()` (the host's random `Tcms:Auth:Jwt:Secret` or compose's
  `TCMS_JWT_SECRET`); `ApiTest.TargetNow` / `NewAddress`; `IdentityFlow` (in-process service driver, one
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
  `SocialIdentities(token)`, `IdentityProviders(token)`; `ApiTest.IssuedSessionAsync`, `Federation`;
  `Target.HostSeenByTheBackend` / `DoubleListenAddress`; `IntegrationSuite.ProviderSecretKey()`. Every host sets
  `Tcms:Auth:ProviderSecretKey`, `Tcms:Auth:Ldap:TrustedCaFile` and the GitHub pair. No client follows redirects (D15).
- 026 Q3 access seams: `MailFixture.StartAsync` (`HostSettings` → `Tcms:Mail:Host|Port`, `DeadRelaySettings()`,
  `ReceivedByAsync(address)` → `ReceivedMail`, `InvitationTokenSentToAsync`); `TcmsAppFactory.WithSettings(conn,
  settings)`, `SessionFor(user, company, pv, tokenId)` (sessions on a fixture's own host), `InvitationBaseUrl`;
  `AccessProbe` (`ApiTest.Access`: membership, account, outstanding invitations/hashes, grants, baseline,
  `AuditRowsAsync(company, action)` → `AuditRow` with top-level `Changes`); `Seed.Access.cs` (`NamedCompanyAsync`,
  `NamedProjectAsync`, `ActiveMemberAsync`, `UninvitedAdminAsync`, `CompanyInvitingAsync`, invitations expire/spend,
  `ForceMembershipStateAsync`, `ForceDeactivatedAsync`, `TeamLeadAsync`, `NamedApiTokenAsync`, `RecordLoginAsync`,
  `AuditActAsync(AuditAct)`); `InvitationFlow` (in-process `IInvitationService` driver; `IssueAndRollBackAsync`,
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
  arrays); `ApiTest.ProjectRows` → `ProjectProbe` (archived_at, colour, project count, audit actions oldest-first
  with an `xmin` tiebreak, target types, key counter, rows per project table, dimension/value ids, catalogue sweep);
  `Seed.Project.cs` (`DescribedProjectAsync` with description/archived, `CasesAsync` live+deleted under a key prefix,
  `FeatureValueAsync` (ltree path), `CaseStatusAsync(CaseStatusRow)`, `ProjectWithDefaultsAsync`,
  `DeleteProjectKeyCounterAsync`); `ClassificationInputs`, `ProjectRepositoryInputs`; in-process `ProjectKeysFlow`
  (`Tcms.Project.IProjectKeys`, `PendingProjectKeys` "B7") and `KeyCounterSweep` (superuser).
- 026 Q6 review seams: clients `Reviews(token)` (list with a raw subject-type string, participate via `ReviewVerdictDto`
  (verdict is a string, so APPROVED/REJECTED can be sent), comment, resolve (+ raw `{}`), assign, unassign), `Plans(token)`
  (create via `PlanDraftDto`, get, rename, rescope with `If-Match`, status), `Suites(token)` (status), `Cases(token)`
  (bulk); `ProjectClient` settings GET/PUT through `ReviewSettingsDto` (every field sent, `editAfterApproval` a string) and
  `ReviewImpactAsync`; `ReviewFlow(api, project, ids, ct)` (plans through the ladder, `OnlyReviewAsync`,
  `NewestCommentId`/`NewestAssignmentId`); `ReviewProbe` (`ApiTest.ReviewRows`); `Seed.Review.cs` (keyed
  suite/case, `ReviewSettingsAsync` upsert enabling all four types, review rows past the API, peer verdicts, a draft doc
  page in the project's doc space, team row delete); `ServedJson.NamesOfFirst`; in-process `ReviewSubjectFlow` and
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
  `SoftDeleteCasesInAsync`, `SuiteKeyCounterAsync`, `SuiteReviewOnAsync`), `SuiteProbe` (`ApiTest.SuiteRows`: live ids,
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
  `CaseWriteProbe` (`ApiTest.CaseWrites`: `CasesInAsync` by `key_seq`, `VersionsOfAsync` → `StoredVersion` with a `VersionSnapshot`, `StepsOfAsync`,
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
  `AttemptMoveAsync`, `ApprovedPlanAsync` — through the endpoints); `PlanBodies` over `CaseBody` (`Named`, `New`, `Full`, `Section`, `Criterion`, `Archived`, `Status`); `PlanProbe` (`ApiTest.PlanRows`: column as text,
  scope targets, version numbers/snapshot, criteria columns, `AuditMarkAsync` + `AuditSinceAsync` instead of the Java's audit delete); `PlanClient` list/get/create/update/delete/clone/status/archive (raw + typed over `CaseBody`).

- 028 Q2 run seams: `RunClient` (`Api.Runs(token)`: list/get/create/clone/status raw + typed, `ExecutionAsync`, `AssignAsync`, `BulkRawAsync/BulkAsync`, bodies as `CaseBody`), `RunBodies`
  (`FromPlan`, `OnCases`, `OnScope`, `Named`, `Status`, `Assignee`, `Assign`, `Distribute`), `RunSeeder(Seed, RunRows)` → `RunWorld` (`PlanSeeder`'s people + Automation Service robot, `PlanSuites` with the `refunds` tag rule on Payments,
  default configurations), `BulkAssignSeeder` → `BulkAssignWorld`, `RunFlow` (`CasesAsync` → `RunCases`, `ReleasePlanAsync`, `RunAsync`, `EditToVersionTwoAsync`, `ApproveAsync`, `GateAsync`, `ExecutionsAsync`, `FirstExecutionAsync`,
  `NumberedCasesAsync`, `BulkRunsAsync`), `RunProbe` (`ApiTest.RunRows`: run/execution counts, `CaseIdsOfAsync`, `ColumnAsync`, `AssigneesAsync`, `ExecutionAuditAsync` + `…SinceAsync`, `SameDocument`), `Seed.Run.cs` (`ClearRunScopeAsync`).
  A plan or run is created by the test that needs it, not in `[SetUp]`, so an anonymous test passes on the stub.

- 028 Q3 execution seams: `RunClient` + `ListFilteredRawAsync`, `ConfigurationsRawAsync`, `ExecutionRawAsync`, `RecordRawAsync/RecordAsync` (`If-Match`), `AssignRawAsync`, `AttachEvidenceRawAsync/AttachEvidenceAsync`
  (`EvidenceUpload.Image/Text`, `with { Caption, StepId }`), `EvidenceContentRawAsync(url)`, `DeleteEvidenceRawAsync`, `LinkDefectRawAsync/LinkDefectAsync`, `UnlinkDefectRawAsync`; `ResultBodies` (`Verdict`, `WithSteps`, `Step`,
  `Timed`), `DefectBodies.Link`; `ExecutionSeeder(Seed, RunRows).SheetAsync(world, cases)` → `ExecutionSheet` (plans, five runs, executions, Passed/Failed ids, by SQL), `.ExecutionAsync(…)`; `ExecutionFlow`
  (`GherkinCaseAsync`, `StepIdsAsync`); `Seed.Execution.cs`; `RunProbe` + `LifecycleAsync`, `VerdictKindAsync`, `StepResultCountAsync`, `StatusIdAsync`, `ExecutionIdAsync`, `OutboxAsync` (works on both targets, unlike `OutboxProbe`);
  `RunRowLock` (hold a run's row from a second connection, await the requests blocking on it, commit: a repository-level race, over HTTP); `TrackerIssueEvents` (`FiledIssue`) + `TrackerEventDelivery` (write an outbox row,
  have either target deliver it); `FlakeRow.QuarantinedOnly`. Fixture base `Execution/ExecutionEndpointFixture` (nested fixtures inherit its setup).

- 028 Q4 seams: src `IPlanStatistics`, `ISuiteHistory` (`"B7"`), `ICaseFacts` (`"B2"`) with `Tcms.Execution/Pending/`; `Tcms.Repository` internals are visible to the integration tests (D14). `ResultFlow` (run + record
  over HTTP), `PlanStatisticsFlow`/`CaseHistoryFlow`/`SuiteHistoryFlow`, `RollupSeeder`/`RollupFlow`/`RollupProbe`, `ReportingRollupBinding` (031 binds it), `SuiteScopeFlow`, `HostUnitOfWork` (call a host service in a company
  + transaction), `ReleaseKeyProbe`, `CountVector`, `Seed.History.cs` (configuration, moving verdict/run/version instants, `ExecutionFactsAsync`), `Dtos/CaseHistoryDto`; `PlanClient.StatisticsAsync`, `CaseClient.HistoryAsync`,
  `SuiteClient.HistoryAsync`.

- 028 Q5 seams: `Api.Ingestions/AutomationMappings/RunSchedules(token)` (an API token's secret is a token too); `IngestionBodies`, `ScheduleBodies`, `JUnitReportBuilder` (`PaddedTo(report, utf8Bytes)`);
  `IngestionSeeder.SeedAsync(api, signIn)` → `IngestionWorld` (project-bound CI token, one case per ladder rung), `ScheduleSeeder` → `ScheduleWorld` / `FiringWorld`, `HandMadeRunAsync`; `ApiTest.IngestionRows/ScheduleRows`;
  `Seed.Ingestion.cs` (`ProjectApiTokenAsync` = token row + lookup, `IngestionJobAsync`, `RunCompletedAsync`), `Seed.Schedule.cs` (next fire, disable, last run, archive, change role); `ScheduleFiringFlow(app)`
  over `IRunScheduleFiring` (`"B9"`). `TcmsAppFactory` sets `Tcms:RunSchedule:Enabled=false`. A schedule is created by the test, never in an anonymous test's `[SetUp]`.

- 029 Q1 documentation seams: `DocPageSeeder` → `DocPageWorld` (two fresh companies, five password accounts; `MemberAsync`, `JoinUmbraAsync` — call it AFTER
  the sign-in, login picks the company), `CoverageAsync` → `CoverageCases`, `PlanDocumentAsync` → `PlanDocumentCatalogue`; `SessionTokenProvider.SignInAsync(SeededAccount, api)`;
  `DocPageBodies` over `CaseBody`; `Api.DocPages(token)` (now tree/search/get/create/edit/status/delete/block links, raw + typed), `Api.DocPageAttachments(token)`,
  `PlanClient.Document*`; `PlanDocumentFlow`; `Seed.Documentation.cs` (`DocLinkAsync`); `DocumentationProbe` (`ApiTest.DocRows`);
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
  backdate/doc-link writes, `StoryRowAsync`); `TrackerProbe` (`ApiTest.TrackerRows`: type/status/issue ids,
  `issue_fact` row, assignment and issues-changed outbox rows); `IssueFlow` (file, move, walk to Done, allowed moves,
  watchers), `CloseGuardFlow`, `IssueBodies`, `WorkflowEdits`; clients `Api.Issues/Workflows/Boards(token)`;
  `HostSession.ForAsync` (a forged session for a `InProcessTest` over `ApiClient.ForHost(App)`); `TrackerProjections`
  (refresh over `HostUnitOfWork`); `RepositoryFiles.FilesUnder/WritersOfAsync`. src: `IIssueFactProjection`,
  `IDocLinkProjection` with `Tcms.Tracker/Pending/` (`"B3"`).

- 034 Q1 acceptance seams: `Acceptance/TwoRoles/` — base `TwoRolesTest : ApiTest` (`World`, `Content`, `People`),
  `TwoRolesSeeder` → `TwoRolesWorld` (Ada Company Admin, Mara/Milo Alpha, Bruno Beta, Nina nowhere, grant ids),
  `AlphaContent` (suite/case/plan/issue/release/review-on/submitted subjects; `SuiteAsync` once per test: fixed key),
  `ReviewedSubject`, `SettingsBodies`. Clients `Api.ProjectInvitations/CiCredentials(token)`,
  `RoleAssignments.ChangeAsync/ListRawAsync`, `Issues.RankBeforeRawAsync`; `Seed.JitProvisioningAsync`,
  `Seed.ExpireApiTokenAsync` (cross an expiry without moving the shared clock). `RunRowLock.HoldAsync` also holds a
  `project` row (`SELECT … FOR UPDATE` with `@run`).

- 037 Q1 acceptance seams (plan 037, three-column board): `Acceptance/Board/` — base `BoardTest : ApiTest` (`World`, `Stage`, `BoardRows`,
  `Actor(name)`, `MemberAssistantAsync`/`NoGrantAssistantAsync`, `CardsOf`), `BoardSeeder` → `BoardWorld` (Acme: Yard project "YRD" with
  Backend 1.1.0 + Frontend 2.0.0, Manager/Member/Peer/NoGrant/CI; Umbra company with `UmbraIssue` UMB-1, `UmbraStack`), `BoardStage` (arranges by SQL:
  `ProjectAsync(prefix, ProjectShape.Yard|Solo|Bare|Cold)`, `CardAsync(project, role, title, stack, Placement, assignee, typeName)`, `FrozenCardAsync`
  (cut/closed release), `AgeAsync`/`AgedBy`, `MarkBlockedAsync`, `PutInStatusAsync`, `AddWontDoAsync`, `RemoveMoveAsync`, `ReviewToCloseAsync`,
  `BuildingAsync`/`RefinementAsync`, `MovesAsync`), `BoardMoves` (`ByBoardAsync/ByTransitionAsync/ByIncludeAsync/ByExcludeAsync`, `IntoInReleaseAsync(Via)`,
  `CardAsync`), `BoardEdits` (`AsInput`, `WithoutColumn`, …), `BoardWorkflowEdits`. Harness: `BoardProbe` (`MarksAsync` → `IssueMarks`, `StatusIdOfRoleAsync`, audit
  `ActionsAboutAsync`/`ChangesOfAsync`, `PendingIssuesChangedAsync`), `Seed.BoardMarks.cs`; clients `BoardClient.MoveRawAsync(boardId,key,toColumnId,stackId)`,
  `CardsAsync(boardId, BoardQuery{Blocked})`, `IssueClient.BlockRawAsync/UnblockRawAsync`, `WorkflowClient.PutJsonRawAsync`.
  Statuses are found by `role` lazily (`Stage.StatusAsync` fails "old seed (plan 037 B2)"), so `[SetUp]` works on the old seed.

- 038 Q1 acceptance seams (plan 038, cards follow pull requests): `Acceptance/PullRequests/` — base `PullRequestTest : BoardTest` (`Flow`, `Grid`, `Complete`, `Parse`,
  `Scenes`, static `Pulls`, `TokenOfAsync(who)` for Manager/ManagerAssistant/Member/MemberAssistant/Ci/NoGrant/Outsider/Anonymous, `UmbraTwinAsync()` = an Umbra project
  keyed like Yard with `YRD-1`). `PullRequestPayload` (record; SEND recipe of TD2: `Without(dottedPath)`, `PaddedTo(totalBytes)`, `ToJson()`, `Stamp.At(minute)`),
  `Hook` (record from connecting a repository: `Opened/Draft/Reopened/Ready/ToDraft/Edited/Closed/Merged/MergedInto`), `DeliverySignature.Of(secret, body)`,
  `SignatureDefects.Of(defect, secret, body)`, `UnknownHooks.Path`, `SecretEntropy.BytesOf` (hex/base64/base64url, OQ2). Clients `GithubConnectionClient`
  (`List/Connect/DisconnectRawAsync`, `AttemptAsync(op, …)`) and `GithubDeliveryClient.PostRawAsync` (sends the exact bytes, never an Authorization header).
  `PullRequestFlow` (connect/rotate/send/queue/drain, `DeliverAsync` = queue + per-company drain, `TaskInAsync`, `PersonMovesAsync`, `PersonDropsIntoReleaseAsync`,
  `InStateAsync`), `OutboxDrain` (`CompanyAsync` = the per-company dispatcher pass, `EveryCompanyAsync` = the hosted service's `RunOnceAsync`), `StateGridFlow` + `GridCell` +
  `GridRows` + `StateGridTables` (W-S1–W-S8, literal cells), `CompleteGridFlow` (W-C, W-C2), `ParseProjectStage`, `ScenarioFlow` (waiting cards, clearing paths, races),
  `PullRequestProbe` (`LinksAsync`, `ConnectionAsync`, `QueuedAsync`, `AuditAsync`, `LookupAsync`, `ReleaseVersionAsync`). `Harness/Seed.PullRequests.cs`:
  `StackArchivedRowAsync`, `ProjectArchivedRowAsync`.

- 046 Q1 findings, recording: `tests/Tcms.Acceptance.046Q1/` (temporary, G1 folds it into `Acceptance/Findings/`): on
  `Acceptance/Runbooks/RunStartTest` and `RunStartAiTest` (both public), `RecFindingClient` (eight operations), `RecBodies`,
  `RecSweep`. 22 tests, never run. A run's area part is owned by its first tester, so a second person's start of the same
  part is `409 area-owned`. The frozen clock stamps findings, notes and files alike: move `created_at` back by SQL where
  order is asserted. `page` is 0-based. `StackActor` is `(Id, Token)`.
- 046 Q2 findings, deciding: `tests/Tcms.Acceptance.046Q2/` (temporary, G1 folds it too): `LogFindingTest` on
  `RunStartTest` seeds a cut with an epic/story/sub-task/bug and run 1 with a failed result; `LogFindingClient` (read, update,
  note, similar, log, close, reopen, files), `LogFindingBodies`, `LogFindingTexts`. 24 tests, never run. Server ids are
  monotonic (`UuidV7IdGenerator`), so a `(created_at, id)` or id order is creation order under the frozen clock. A Bug
  cannot be filed under a Story through the API: stage `issue.parent_id` by SQL before the cut. A product-AI token is an
  assistant connection whose `api_token.purpose` is set by SQL (`IN_APP_ASSISTANT`, `SERVER_AGENT`).
- 046 Q3 findings on the reads and the prompt: `tests/Tcms.Acceptance.046Q3/` (temporary, G1 folds it too): `ReadFindingTest` on
  `RunStartTest` seeds a cut (story and its sub-task, bug, receipt); `ReadFindingClient` (record, get, log, close, file),
  `ReadFindingBodies`. 9 tests, never run. `RunRdPrompt.Under(prompt, "## Report")` cuts one part out of a prompt. The agent
  context is `Api.Issues(token).AgentContextAsync(key)`; a release closes with `RunStartCloseAsync(notPassedKeys)`.
- 049 Q2 Home: `tests/Tcms.Acceptance.049Q2/` (temporary, G1 folds it): `ProposalNeedsTest` on `AssistTest` (adds Nora;
  arranges proposed areas, refinement rounds asked or server-agent-filed, suggested and proposed cases, a cut with a part
  owner, plan reviews, AI jobs), `ProposalHomeClient` (`getNeedsYou`). 27 tests, never run. A plan's submitter cannot
  approve it by default: decide with the second Manager.
- 049 Q1 Home: `tests/Tcms.Acceptance.049Q1/` (temporary, G1 folds it): `ReleaseNeedsClient` (`getNeedsYou`, raw and typed),
  `ReleaseNeedsTest` on `VerdictTest` (assign, block, part owner, instants by SQL, ship/smoke/close, hidden and archived
  projects, a personal token), `ReleaseRunNeedsTest` on `RunStartTest` (a run started, reported and finished; age runs by SQL).
  37 tests, never run. `StacksSeeder` grants Manager and Member on `STK` **and** `STO`, though `StacksWorld`'s comment says
  `STK` only; a second verdict on an issue needs `replaces`, else `409 check-changed`; the harness leaves AI off, so no
  sorting or pack job is queued by filing or cutting.
- 049 Q4 Home: `tests/Tcms.Acceptance.049Q4/` (temporary, G1 folds it): `ShareTest` on `AssistTest` (adds Nora, sets
  `ai_share_from` by SQL, comments/moves/cuts, a signed GitHub delivery, one staged multi-issue history row), `ShareClient`
  (`getAiShare`, `writeDigest`, the digests of `getActivity`). 44 tests, never run. A new project's workflow lists every move
  (V22), review-to-close is off; the CI role has `issue:write` (so it can comment) and no `project:contribute`.

## Facts the next run needs
- 037 Q1: on the pre-B2 branch 171 tests run in ~10 s: 5 green guards (401s on block/unblock, 404 unknown board, Epic/Story start in the first status), 156 red
  on "old seed", 8 BoardSeed content assertions, 2 on `501`. The post-B2 arms (move, block, listing) have never run against a seeded project, so a wiring defect in them
  is possible; B2/B3 find it, G1 may fix it (plan D17). In namespace `…Acceptance.Board` the name `Board` is the namespace: write `Tcms.Http.Contract.Board`.
  `Assert.Multiple` around `await` is VSTHRD103: read first, assert in a sync block. The move body field is `toColumnId`. `CaseBody.With` serialises enums with default
  options: pass strings.
- 036 Q1 (stacks and open releases, plan 036): the contract answers beat the test plan's assumptions (plan D19): a foreign/archived `stackId` is `400` on the
  field, a reorder with a bad id `422 stack-order-incomplete`. `Problem.Type` is a bare string. A `format: date` field deserialises to a `DateTimeOffset` at **local**
  midnight: compare `.Date`, never `.UtcDateTime.Date`. A bare `ProblemDetails` for a stub is `{"type":"not-implemented"}`.
- 036 Q1: B1's `ReleaseService.FiguresAsync` cannot be translated by EF, so `getRelease`/`updateRelease`/`listReleases` answer `500` for any release (plan D20) until
  B2. To see a host exception, resolve the service in a scope (`Suite.App.Services.CreateAsyncScope()`, `CompanyContext.EnterCompany`) and call it:
  the in-process host logs nothing.
- 036 Q1 gate figures: `dotnet test … --filter "FullyQualifiedName~.Acceptance.Stacks."` = 227 run, 194 red (112 on 501, 58 old behaviour, 24 on 500), 33 green guards.
  Tests are red by design until B2–B4; do not read a red run as a regression.
- Evidence on a step needs a recorded result for that step first (`400` on `stepId` otherwise).
- An extra host's hosted loops wait on its own fake clock (outbox `InitialDelay` 1 min), so it never touches
  other tests' rows.
- A CI credential's comment is authored by the person who issued the credential.
- `Seed.IssueRowAsync` does not fill `issue_fact`: logging time against a key needs `Seed.TimeIssueFactAsync` (else 404).
- `PUT /projects/{id}/settings` takes the REVIEW settings (`requiredPeerReviews`, `editAfterApproval`), not a project
  description; a description-only body is `400`.
- A check on a retired permission key answers `500` (`PermissionSet.Has` throws), not `403` (034 B1).
- Ingestion needs an `Idempotency-Key` (`400` without). A run with no result cannot be `COMPLETED` (`409`). An issue
  moves only along its workflow: take `issue.AllowedTransitions`. Accept-invitation and team-member removal are `204`.
- `Harness.CiCredential` shadows the contract's: write `Tcms.Http.Contract.CiCredential`.
- The "Java's … answers, literally" notes below are the behaviour .NET was ported to; the Java itself is no longer a
  target (033 Q2). Seam notes above that name compose describe history.
- `ReportRequestFlow.AwaitWorkerQuietAsync` is a no-op and `Target` is near-empty: both exist only so `Q` files did not
  have to change (033 D48). A `Q` task that rewrites those files can drop them.
- `[Order]` is banned (RS0030): a test must pass in any order.
- `tcms_seed_project_defaults` refuses (`42501`) without `app.current_company`, the superuser included: set it per company
  on a scratch database too.
- An anonymous-401 test behind a `[SetUp]` that writes over HTTP is red on the stub: give it its own fixture.
- Instants written twice on the shared .NET host are equal (frozen clock): backdate the row by SQL before asserting that a
  write moved or kept one.
- The shared .NET host's clock is fake and nothing advances it: its outbox dispatcher never ticks, and a row due at the
  database's `now()` is in its future. `OutboxDelivery` runs a pass itself on .NET (029 D17); seed a due row at the
  epoch.
- Java's two plan-document `409`s carry `pageId` / `planId`, which `openapi.yaml`'s `Problem` does not declare: `Deserialize<Problem>` refuses them, read
  `ServedJson.Text("detail")`.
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
- A test class stays inside `dotnet format`'s whitespace rules: multi-property initializers go one property per line when a line is long;
  run `dotnet format Tcms.slnx --verify-no-changes` before the gate, it is part of it.
- `[Obsolete]` contract members (`TestCase.GherkinSource`) fail the build (warnings are errors): read them only through
  `DeprecatedFields`.
- The harness's `CaseClient.ListRawAsync` appends `size=200` unless the query names a `size` (the Java helper did the same); a
  search term's `%` and `_` are literal (`CaseSpecifications.escapeLike`), `100%` goes out as `100%25`.
- A test asserting "nothing changed" after a refused request must assert that request's status first, or it is
  vacuously green on .NET's 501.
- Java answers an anonymous `/api/v1/**` request with a bodiless 401 before routing; .NET answers 401 too, before a `501` stub.
- Java's sign-in answer `user.displayName` is `app_user.canonical_name`; `/me` answers the membership's name. Seed
  both alike (provisioning does) or the login test reads the email.
- The OpenLDAP container needs the people OU added after start; `LDAPTLS_REQCERT=never` only in its own wait command.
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
  InProcessTest` (own host, every `IImportSource` removed, one `FakeImportSource` as `Source`, `Host`, `Api`, `Rows`,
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
  (in process), `ReportEndpointSeeder`/`ReportJobPipelineSeeder`/`AnalyticsIsolationSeeder` + `*World`,
  `ReportJobProbe`, `Seed.Delivery.cs` (`DatedReleaseAsync`, `IssueFactAsync`; `IssueFactRow` is taken by
  `TrackerProbe`), `RunRow { Name = … }`, `ServedJson.TextAt`.
- 032 Q1 crm/time/staffing seams: `Seed.Crm.cs` (`ClientAsync`, `AttachClientAsync`), `Seed.Time.cs`
  (`TimeIssueFactAsync(TimeIssueRow)`, written directly as the Java base does), `Seed.Staffing.cs` (profile, allocation);
  no period, entry, contact, skill or absence seed yet. Clients `Api.Crm|Timesheets|TimeRollups|Staffing|Allocations(token)`,
  `ProjectClient.SaveSettingsRawAsync(CaseBody)`, `CrmProbe` (`ApiTest.CrmRows`, superuser on both targets via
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
- 038 Q1: 580 tests (`~.Acceptance.PullRequests.`) all red in ~45 s on the pre-B2 stub, every one on `501` of `POST …/github-connection` (arrangement connects first, so
  no test reaches the delivery route yet). The delivery route is `POST /api/v1/hooks/github/{hookId}`; the outbox row type is `integration.pull_request_changed`;
  outbox statuses are `PENDING|SENT|FAILED|DEAD`. The timer never fires on the fake clock: drain per company (`OutboxDrain.CompanyAsync`), because the all-companies
  `RunOnceAsync` is slow and disturbs the Board tests that count PENDING `tracker.issues_changed` rows. Case 079 (handler fails once) is unbuilt until B3 gives the handler
  type; cases 080/081 race over HTTP and two per-company passes, not two replicas. The V23 contract is `GithubConnection`/`GithubConnectionSecret`, `IssuePullRequest`,
  `MergeWaitingReason`; `Issue` carries `PullRequests`, `BranchName`, `MergeWaiting`, `PrUrl`; `BoardIssueCard.MergeWaiting`.
- 039 Q1 assist seams: base `Acceptance/Assist/AssistTest` (`[NonParallelizable]`, its own `TcmsAppFactory` with
  `Tcms:Assist:*` per test, `ai_job` emptied in SetUp because the gateway claim is cross-company, gateway actor, job
  builders). Clients `Api.Assist|ServerAgents|AiJobs(token)`, `Api.Gateway(secret)`; `Seed.Assist.cs` (`AiJobAsync`);
  `AssistProbe` (superuser rows); `AssistCapture` (logs, spans, `tcms.assist.*` meters; process-wide, so dispose it).
  Date job rows from the host clock, never the column default. No person's role holds `project:read` without
  `project:contribute`. 222 tests, about 4 min, red on `501` until B2/B3.
- 040 Q1: `backend/tests/Tcms.Acceptance.040Q1/` (temporary, outside `Tcms.slnx`; G1 folds it in). A `Q` project builds
  with `--no-dependencies` in seconds and can subclass the harness's `AssistTest` / `PullRequestTest` for an AI host, a
  server-agent credential or a merged pull request. `Seed.FeatureValueAsync` writes an Area value; audiences are seeded
  with the project. 44 tests, never run.
- 050 Q1 module switches: `tests/Tcms.Acceptance.050Q1/` (temporary, G1 folds it into `Acceptance/Modules/`): `ModulesTest`,
  `ModulesSeeder` (records in all four modules; admin, member, instance admin, token), `ModulesClient`, `ModulesOperations`
  (56 rows), `ModulesProbe`. `Seed.CompanyAsync`/`NamedCompanyAsync` have all four on, `BareCompanyAsync` all off.
  `CompanySnapshot` is the "wrote nothing" check (except `api_token`, whose last-used a request moves). A second
  `seed-demo-data` fixture needs its own `PostgresFixture` + `TcmsAppFactory`. A `Q` project outside `Tcms.slnx` needs its
  own `Microsoft.NET.Test.Sdk`, `NUnit`, `NUnit3TestAdapter` references; `db/` and `repo/` files arrive transitively.
- 041 Q1 release cut: `tests/Tcms.Acceptance.041Q1/` (temporary, G1 folds it into `Acceptance/Cut/`): `CutTest` on
  `Acceptance/Stacks/StacksTest` (public, so a `Q` project reuses its world), `CutClient`, `CutBodies`, `CutShop`. 18 tests,
  never run. Issue history is `audit_event` rows targeting the issue (`Acceptance/Sorting/ApplyProbe.HistoryAsync`, public).
  `PlaceIssueRowAsync` leaves `stack_confirmed` false, so a placed issue reads `STACK` as unconfirmed. `POST …/release/include`
  moves the issue to Done. The host clock is frozen (2026-12-16 09:00 UTC). A `Q` project's name does not end in `Tests`:
  set `IsTestProject` in its csproj to get the NUnit analyzers before the fold.
- 041 Q2 frozen list and owners: `tests/Tcms.Acceptance.041Q2/` (temporary, G1 folds it into `Acceptance/Cut/`): `AreaTest` on
  `StacksTest`, `FrozenListTests` on `PullRequestTest`, `AreaClient`, `AreaBodies`, `AreaRefusal`, `AreaFrozenSeeder`. 8 tests,
  never run. `IssueUpdate` has no `typeId`: no request changes an issue's type (plan 041 D20).
- 042 Q2 cut and joint cut: `tests/Tcms.Acceptance.042Q2/` (temporary, G1 folds it into `Acceptance/Needs/`): `JointTest` on
  `Acceptance/Cut/CutTest` (public, reusable from a `Q` project, with `CutClient`/`CutBodies`), `JointBodies`, `JointNeedClient`.
  12 tests, never run. `AuditRow.Changes` gives an array or object member as its raw JSON text. Format a project outside
  `Tcms.slnx` with `dotnet format whitespace <dir> --folder --verify-no-changes`.
- 042 Q1 needs and their reads: `tests/Tcms.Acceptance.042Q1/` (temporary, G1 folds it into `Acceptance/Needs/`): `NeedTest` on
  `Acceptance/Stacks/StacksTest`, `NeedShop` (`R-NEEDS`, `SHP-n` is `STK-n`), `NeedStages` (`R-STAGES`, cut and closed releases by
  SQL rows), `NeedClient`. 16 tests, never run. A new issue is listed only on the refinement board: put it in "To do" before
  reading its card from the building board. `dotnet format <project dir> --verify-no-changes --no-restore` also works on it.
- 043 Q3 production, smoke test, close, needs at a step: `tests/Tcms.Acceptance.043Q3/` (temporary, G1 folds it into
  `Acceptance/Testing/`): `StepTest` (a base on `Acceptance/Cut/CutTest`; `StepShopAsync` is a cut `Backend 2.4.0`,
  `StepLetTimePassAsync` also ages `release.production_at`), `StepClient`, `StepVerdictFlow`, `StepProbe` (row snapshots
  for "nothing changed"). 20 tests, never run. `Harness/RunRowLock` also queues two writes behind a release row in the
  order sent (TP-057). `Seed.PlaceIssueRowAsync` with no release gives a task that carries a stack and is in none.
- 043 Q2 testing reads: `tests/Tcms.Acceptance.043Q2/` (temporary, G1 folds it into `Acceptance/Testing/`): `ReadTest` on
  `Acceptance/Cut/CutTest`, `ReadShop` (`R-CUT`, `shop[n]` is `STK-n`), `ReadVerdictClient`, `ReadVerdictFlow` (replaces the
  verdict the contents show), `ReadBodies`, `ReadCounts`. 6 tests, never run. A done issue of a cut release is on no board.
  A release closed by SQL needs `status` and `closed_at` together (`ck_release_closed_at`). `UuidV7IdGenerator` is monotonic,
  so ids order rows the frozen clock stamps alike.
- 043 Q1 verdicts, evidence, must-test, Start testing: `tests/Tcms.Acceptance.043Q1/` (temporary, G1 folds it into
  `Acceptance/Testing/`): `VerdictTest` (a base on `Acceptance/Cut/CutTest`; `VerdictLetTimePassAsync` is the §8 ageing
  step), `VerdictClient`, `VerdictBodies`. 25 tests, never run. `Manager` and `Member` of `StacksWorld` hold `STK` only:
  `Seed.ProjectGrantAsync` before either uploads to `OtherProject`. A status move is
  `Api.Issues(token).TransitionAsync(key, statusId)` with ids from `Api.Workflows(token).GetAsync`; a move inside a cut
  release keeps the membership. `Acceptance/Board/BoardWorkflowEdits.WithoutMove` removes a workflow move.
- 044 Q2 pack prompt, procedure, note: `tests/Tcms.Acceptance.044Q2/` (temporary, G1 folds it into `Acceptance/Packs/`):
  `PackPromptTest` (a base on `Acceptance/Testing/VerdictTest`: project renamed `Parcel`, area `Accounts`, a cut with limit 2
  and an acknowledged need), `PackPromptClient`, `PackPromptText` (reads free-form text: missing literals, keys, "listed
  under"). 8 tests, never run. The host's public address is `TcmsAppFactory.InvitationBaseUrl`. A token holding
  `project:settings` is `Seed.ProjectApiTokenAsync(…, RoleIds.Manager, …)`; an assistant's token lacks it.
- 044 Q1 pack sheet, hold rule, read: `tests/Tcms.Acceptance.044Q1/` (temporary, G1 folds it into `Acceptance/Packs/`):
  `PackEntryTest` (a base on `Acceptance/Testing/VerdictTest`: `PackEntryCutAsync(titles)`, split limit, redraft staged by
  SQL; fixtures for a material-rich cut and a 13-issue change cut), `PackEntryClient`, `PackEntryBodies`. 14 tests, never run.
  Tracker 403s do not reliably carry `permission`. No API links an outside address to an issue: insert `doc_link`
  (`source_type` `ISSUE`, `EXTERNAL_URL`) by SQL, then `new TrackerProjections(Suite.App).RefreshDocLinksAsync(company)`.
  A Frontend need not yet cut blocks a cut: cut with `Acceptance/Needs/JointBodies.Cut(keys, JointBodies.Pair(a, b))`.
- 044 Q3 pack writing, requests, events: `tests/Tcms.Acceptance.044Q3/` (temporary, G1 folds it into `Acceptance/Packs/`):
  `PackWriteTest` (a base on `Acceptance/Assist/AssistTest`: Alpha's seeded `Main` release, `cutRelease` on the AI host, or on
  the run's host for a cut made with AI off; a scripted writer under the claim's credential), `PackWriteClient`,
  `PackWriteBodies`, `PackWriteText`. 8 tests, never run. Filing issues with AI on queues `issues.sort` jobs that the
  gateway claim also hands out: the drain deletes every other kind before a claim. `Host.Time.Advance` is safe on an
  `AssistTest` host; take sessions after advancing.
- 047 Q2 proposals for an issue (2026-12-23, build and list only): `tests/Tcms.Acceptance.047Q2/` (temporary, G1 folds it
  into `Acceptance/CaseMapping/`): `IssueProposalTests` on `Acceptance/Stacks/StacksTest`, `IssueProposalFlow`,
  `IssueProposalClient` (`?issueKey=`, accept with a body, suggestion material, `POST /issues/{key}/test-cases`). 7 tests,
  never run. The harness `AiProposalDto` reads no `issueKey`/`reason`. `Acceptance/Cut/AreaRefusal.AssertProblem/AssertInvalid`
  are public and reusable; the CI token holds `case:create` (V16).
- 047 Q1 case suggestions (2026-12-23, build and list only): `tests/Tcms.Acceptance.047Q1/` (temporary, G1 folds it into
  `Acceptance/CaseMapping/`): `SuggestTest` (a base on `Acceptance/Testing/VerdictTest`: W-1's cases by SQL, suggestions by
  the Member's assistant), `SuggestClient`, `SuggestShop`. 10 tests, never run. `PackEntryClient`/`PackEntryBodies` are
  reusable to write a sheet. The harness clock stands still: stage `issue_comment.created_at` and `test_case.updated_at`
  by SQL. The CI token holds `issue:write`, not `project:contribute`.
- 047 Q4 suggestion request and job (2026-12-23, build and list only): `tests/Tcms.Acceptance.047Q4/` (temporary, G1 folds it
  into `Acceptance/CaseMapping/`): `CaseSuggestionRequestTests` (5) on `Acceptance/Assist/AssistTest`, `SuggestRequestTest`,
  `SuggestRequestClient`. With AI off `ai-jobs` is `404`: count jobs through `Rows`. The `issue` key column is `issue_key`.
  `AiJobQueue` dedupes over `PENDING` and `RUNNING`. Identity's `RequireSession()` answers `forbidden`, not
  `person-required` (`ProblemResults.PersonRequired()`).
- 047 Q3 case results in a release (2026-12-23, build and list only): `tests/Tcms.Acceptance.047Q3/` (temporary, G1 folds it
  into `Acceptance/CaseMapping/`): `ReleaseCaseTest` (a base on `Acceptance/Testing/VerdictTest`: cases, links, runs and
  recorded results through the API), `ReleaseCaseClient`, `ReleaseCaseTests` + `RunFromReleaseTests` (9), never run.
  `StackFlow.CaseAsync` + `Cases.GetAsync` gives a runnable case with its key; a SQL-seeded case cannot be run. Move
  `test_execution.executed_at` by SQL to stage "before the last done". `Acceptance/Testing/{StepClient,StepBodies}` mark,
  smoke-test and close a release from any base. One `case_status` per kind (`RunRows.StatusIdAsync`); a run with no result
  cannot be completed.
- 045 Q1 runbooks: `tests/Tcms.Acceptance.045Q1/` (temporary, G1 folds it into `Acceptance/Runbooks/`): `RunbookAcceptanceTest`
  (a base on `Acceptance/Packs/PackEntryTest`), `RunbookClient`, `RunbookBodies`, `RunbookCheck` (W-CL's K1 and K2),
  `RunbookSweep` (six operations as one caller), `RunbookRepositoryProbe` (a SQL-seeded case and test run, and the reads over
  them). 9 tests, never run.
- 048 Q1 refinement read, material, filing, reject: `tests/Tcms.Acceptance.048Q1/` (temporary, G1 folds it into
  `Acceptance/Refinement/`): `RefinementFilingTests` (on `ApiTest`), `FilingSeeder` (its own company; two active stacks and
  an archived one, issues, comment and a linked doc page through the API), `FilingClient`, `FilingBodies`, `FilingCases`,
  `FilingFlow` (done, cut-release and closed-release story through the API). 81 tests, never run. The default workflow holds
  every status-to-status move. A closed release keeps its story: pass, mark, smoke, close, then move the story back. In a
  `…Acceptance.Refinement` namespace the contract type `Refinement` needs an alias. `dotnet build` of a Q project takes
  `--no-dependencies` once the harness has output.
- 048 Q2 refinement accept: `tests/Tcms.Acceptance.048Q2/` (temporary, G1 folds it into `Acceptance/Refinement/`):
  `RefinementAcceptTests` (on `ApiTest`), `AcceptSeeder`/`AcceptWorld` (project `PAY`, `PAY-1`…`PAY-4`, stacks renamed,
  made and archived through the API), `AcceptClient`, `AcceptBodies`. 52 cases, never run. It reuses `Cut/CutClient` +
  `CutBodies` and `Testing/StepVerdictClient` + `StepBodies` to freeze a story with no SQL (stack, include, cut, fail).
  `RunRowLock` also holds an `issue` row; `AwaitWaitersAsync` counts transitive waiters.
- 048 Q3 refinement request and job: `tests/Tcms.Acceptance.048Q3/` (temporary, G1 folds it into `Acceptance/Refinement/`):
  `RefinementRequestTests` on `RequestTest : AssistTest`, `RequestClient`, `RequestBodies`. 25 cases, never run. A person's
  job: `claimAiJob` as the asker, the run's `Credential.Token` for its calls, `Result(…)` on the gateway secret to end it;
  the gateway claim never takes it. The AI-off cases use `ApiTest.Api` + `IssuedSessionAsync` over the same `AssistWorld`.
- 049 Q5 digest job (2026-12-23, build, list and `dotnet format` only; harness output of 049 B1): `tests/Tcms.Acceptance.049Q5/`
  (temporary, G1 folds it into `Acceptance/Home/`): `DigestJobTests` on `DigestTest : AssistTest`, `DigestClient`. 26 cases,
  never run. A background pass (`IDigestQueue`) is resolved from `Host.Services`; a second host or an AI-off host is
  `StartHost(SecretKey, …)`, each with its own clock. A host's scheduled job fires when its clock passes the hour, so assert
  stored `ai_job` rows, never a pass's return. `OwnCompaniesOnly` also narrows a pass's company walk.
