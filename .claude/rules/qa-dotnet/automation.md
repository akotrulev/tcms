---
paths:
  - "**/*{ApiTests,UiTests,AppiumTests,MobileTests,DesktopTests,E2ETests,IntegrationTests,AcceptanceTests,BddTests,Bdd.Tests}/**/*.cs"
  - "**/TestCore/**/*.cs"
  - "backend/tests/Tcms.IntegrationTests/**/*.cs"
---

<!-- qa-dotnet rules v4 (2026-12-26): core. Installed by /qa-dotnet:rules; edit the paths above to where this project keeps its automated suites. -->

# .NET test-automation standards (NUnit)

A tag is the review severity: **blocker** ships a bug or breaks a hard rule, **major** is a design or correctness problem, **minor** is style, **nit** is preference.

**The codebase wins**: follow what the suite consistently does, do not flag it. It never widens what is automated. Detect versions first: `net10.0` primary, `net8.0`/`net9.0` supported, NUnit 4.x, `Microsoft.Playwright` 1.63 (no 1.64-only API), `Appium.WebDriver` 9 (8.x on an Appium 2 cloud), `FlaUI.UIA3` 5.0.0. Never up-level a package, SDK pin or TFM as a side effect; never flag a down-level suite.

## What is automated

- A test proves a business rule, or who may do what. Name it first; if there is none, write no test. Only the project's own rule file widens this. *major*

| Write | Not here (where it is proven) |
|---|---|
| A limit, fee, tier, due date, money gate, rate limit | A field's required, length, format or boundary check (backend unit tests; form messages: frontend) |
| A state change and what it allows next; a refusal that changes nothing | A create, get or update that echoes; a test per changed field (seen inside a rule's test) |
| Who may do what: the route walk (`api.md`), whose data, a named permission | A `401` or `403` per endpoint (the route walk) |
| `404` after a delete, or hiding another customer's record | `404` for an unknown id (backend unit tests) |
| The filter a person finds a record with | Page size, sort order, filter mechanics (manual) |
| A journey across screens | One screen's rendering, configuration data, the harness (manual) |

- Variants of one rule are `[TestCase]` rows of plain data, never a client call or delegate. A BDD scenario has no NUnit twin. *major*
- An existing test this list excludes is reported as a "candidate to delete", never deleted unasked. *minor*

## How a test reads

- **Name:** `Should_<Outcome>_When_<Condition>`, one of each, at most 70 characters: no `_And_`, case id or endpoint path. `Should_RefuseTheOrder_When_QuantityIsAboveTheCap`, not `Should_Return422AndKeepTheStock_When_QuantityIsAboveTheCapForARetailCustomer`. *minor*
- **Body:** one behaviour: set up, one action, its assertions. `[SetUp]` or a fixture signs in, seeds and reaches the screen. No `if`, `switch`, ternary, loop or `try`; only infrastructure branches (base test, env loader, driver factory, platform finder, teardown registry, row source). *major*
- **Assertion:** every test has one. *blocker*
- It compares a named value with one literal from the case's worked example, on staged inputs, never a copy of the system's formula. No query, sum, tuple, cast or arithmetic inside; the client, probe, page or flow returns the value. No `.Or.`, `Is.AnyOf`, `||` or `"a|b"` regex, unless a recorded instruction allows two values. `Has.All.Property(...)` is fine. *major*

```csharp bad
Assert.That(orders.Where(o => o.CustomerId == id).Sum(o => o.Total), Is.EqualTo(120.50m));
```

```csharp
decimal customerTotal = await orderClient.GetCustomerTotalAsync(id, HttpStatusCode.OK);
Assert.That(customerTotal, Is.EqualTo(120.50m), $"total of customer {id}");
```

- **Around it:** at most three attributes beside the data rows: the test, its tier (`smoke`, `critical`, `regression`) and one id. Epic, feature, story and owner sit on the class; severity is not written. *minor*
- **No comment**, doc comment, banner, `#region`, `TODO`, plan number or case id in prose in a test, page method, step or hook. Allowed: a defect id behind a skip, an instructed deviation, a magic value's source. Elsewhere an XML doc only states a contract the name cannot. *minor; major when wrong*
- **Types:** every C# local in the suite has its type written, never `var` (anonymous types aside). *minor*
- **Library:** NUnit constraints, several under `Assert.Multiple`, each naming its subject; no FluentAssertions. *major*
- **Database:** the API is the evidence (`db-verification.md`). *major*

## Structure and data

- The simplest test that proves the rule: no DSL or wrapper over the runner, driver or client, no speculative base class. *major*
- A reusable piece is named for its role (page, component, client, flow, builder, fixture, seeder, probe, token provider, driver factory, wait condition), never `Helper`, `Util`, `Common` or `Misc`; third-party names stay. A test class has no private method that drives the app or builds data. *major*
- Tests run alone, in any order: no `[Order]`, shared mutable state or another test's data (`test-data.md`). *blocker*
- No hardcoded URL, host or credential: configuration, with secrets read lazily, never logged, committed or attached. *blocker*
- Constructor injection; no static mutable state; nullable honoured, no scattered `!`. *major*
- `System.Text.Json`, not `Newtonsoft.Json` *(major)*; log with templates, no `Console.WriteLine`. *minor*
- A skip (`[Explicit]` too) has a reason and a ticket; a flaky test gets `[Category("Flaky")]` and `[AllureIssue]`, not `[Ignore]`. *minor*

## Errors, async and waiting

- An expected exception is `Assert.ThrowsAsync<T>`, not `Assert.Throws<T>` around a `Task`; any other reaches NUnit. Hooks never catch; cleanup is registered and runs in `[TearDown]`. *major*
- Only a client, seeder, probe, base class, driver factory or teardown registry catches: one named type, logged or rethrown, no silent default. *major*
- Await every call: no `.Result`, `.Wait()`, `.GetAwaiter().GetResult()` or `async void`. *blocker*
- Wait on a condition, never `Thread.Sleep`, `Task.Delay` or `WaitForTimeoutAsync`; a job test triggers the job. *blocker*
- No hand-rolled retry; `[Retry(2)]` only on a documented, dated hotspot. *major*
