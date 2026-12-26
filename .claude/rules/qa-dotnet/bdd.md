---
paths:
  - "**/*.feature"
  - "**/{StepDefinitions,Steps,Hooks}/**/*.cs"
  - "**/*{BddTests,Bdd.Tests}/**/*.cs"
---

<!-- qa-dotnet rules v3 (2026-12-26): BDD. Installed by /qa-dotnet:rules; edit the paths above to where this project keeps its feature files and Reqnroll bindings. -->

# Gherkin and Reqnroll standards

Severity tags, explicit types and "the codebase wins" as in `automation.md`.

## Feature files

- Steps are declarative: no clicks, CSS or URLs unless the mechanic is the subject. *major*
- One `When` per scenario; no step hiding a second behaviour. *major*
- `Background` holds only preconditions every scenario needs: no `When`, `Then` or data. *minor*
- Variants are a `Scenario Outline` with `Examples`, one behaviour per outline; invalid rows get their own `Examples` tagged `@negative`. *minor*
- One phrasing per concept; one step per field, filter or column, named after it (`I select {string} for Deal Type filter`), never a generic step taking the field name. *major*
- Tags carry priority, tier, type and `@AC-<n>`; every source case or AC maps to a scenario. *minor*
- No `#` comments or commented-out scenarios; explain in the `Feature:` block, disable with a tag and ticket. *minor*

## Step definitions and hooks

- A step used as both Given and When carries both attributes. A step never calls another step: both call the same flow. *major*
- Each catalogue step is bound exactly once; an undefined or ambiguous step fails the run. *blocker*
- Bindings split by domain; Cucumber Expressions over regex. *minor*
- State is the scoped `ScenarioState`, constructor-injected: no static state, no `new` page objects, no `ScenarioContext` string bag. *major*
- The step is the intent layer: a step may act on a control or element the page exposes (`filterPage.DealType.SelectAsync(option)`); a page method only wraps a sequence. One interaction or assertion per step; no branch, locator or wait; page objects come from the UI project. *major*
- No binding has an empty body; a feature ahead of its automation carries the skip tag (`@not-automated`) and a ticket. *blocker*
- `Then` asserts; `Given` and `When` never do, not even "page loaded". *major*
- Browser lifecycle and cleanup are `[BeforeScenario]` / `[AfterScenario]` hooks, never steps; the closing hook keeps trace, screenshot and video when `TestError` is set. *blocker for a leaked browser*
- `[ScenarioDependencies]` is static, returns `IServiceCollection`, registers no `[Binding]` class. *minor*
