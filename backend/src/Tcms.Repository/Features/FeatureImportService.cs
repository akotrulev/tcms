using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using StepRow = Tcms.Repository.Persistence.TestStep;
using ConditionEntity = Tcms.Repository.Persistence.Condition;
using ProjectEntity = Tcms.Project.Persistence.Project;
using SuiteEntity = Tcms.Repository.Persistence.Suite;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Features;

/// <summary>
/// <c>POST /projects/{projectId}/feature-imports</c> — a folder of <c>.feature</c> files becomes suites, library preconditions and cases keyed
/// for Cucumber (the Java <c>FeatureImportService</c>).
/// </summary>
/// <remarks>
/// <para>
/// <strong>Plan, then apply, and the plan is the same code both times.</strong> A preview builds the plan and returns it; an apply builds the SAME
/// plan inside the transaction and then executes it. There is no second decision procedure and no "what the caller approved" carried across a
/// request: recomputing is what makes a preview honest under a concurrent writer (a case created between the two calls turns a CREATE into a SKIP,
/// not into a constraint violation).
/// </para>
/// <para>
/// <strong>This class assembles nothing.</strong> Every write goes through <see cref="CaseCreateService"/>, <see cref="CaseUpdateService"/>,
/// <see cref="SuiteWriteService"/> or <see cref="ConditionService"/>, so an imported case is validated by <see cref="CaseEdit"/>, versioned,
/// audited and health-recomputed exactly as an authored one is; a second normaliser would produce content hashes that disagree with the editor's.
/// The one thing written directly is the provenance triple, <see cref="TestCaseRow.RecordImport"/>: not authored content, so not in a version.
/// </para>
/// <para>
/// <strong>Permission is decided per row, never as a 403.</strong> <c>project:read</c> on a visible project is what it takes to call this; a caller
/// with that and nothing else gets a complete plan in which every CREATE is <c>REFUSE "needs case:create"</c>. The services still gate; this
/// decides what to attempt.
/// </para>
/// <para>
/// <strong>One transaction.</strong> The services join it (<see cref="WriteTransaction"/>): conditions, then suites, then cases, then provenance.
/// A constraint violation on a raced key rolls the whole request back and answers 409, because a folder that imported its first eleven files is a
/// state nobody can reason about or repeat.
/// </para>
/// </remarks>
internal sealed class FeatureImportService(
    TcmsDbContext db,
    ProjectScope scope,
    ConditionLibrary library,
    ConditionService conditions,
    CaseConditions caseConditions,
    CaseCreateService creation,
    CaseUpdateService updates,
    SuiteWriteService suiteWrites,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private const string CreateCase = "case:create";
    private const string EditCase = "case:edit";
    private const string ManageSuite = "suite:manage";
    private const string ManageLibrary = "library:manage";
    private const string AutomationKeyIndex = "test_case_automation_key_idx";
    private const string ConditionKeyIndex = "condition_imported_key_idx";

    /// <summary>The PATCH presence map for an update: every field the import states is mentioned, and the ones it must not move are not.</summary>
    private static readonly PatchBody UpdatesEverything = new(JsonSerializer.SerializeToElement(
        new[] { "title", "objective", "stepFormat", "automationStatus", "automationKey", "steps", "tags", "preconditions" }
            .ToDictionary(member => member, _ => (object?)null, StringComparer.Ordinal)));

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The four write keys, answered once per request rather than once per row.</summary>
    private sealed record Keys(bool Create, bool Edit, bool Suite, bool Library);

    /// <summary>One file, parsed — or one file, refused. A refused file contributes exactly one REFUSE row and no scenarios.</summary>
    private sealed record ParsedFile(string Path, ParsedFeature? Feature, string? Refusal);

    /// <summary>
    /// Plans, and in an apply executes. Gated by the READ gate rather than a write one: the write keys are per-row, and a caller who can read the
    /// project is entitled to ask what an import would do. An unreachable project answers the same bodiless 404 every read in this module does.
    /// </summary>
    public async Task<ImportOutcome> RunAsync(Guid userId, Guid projectId, ImportInput request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.FeatureImportRunSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(RepositoryTelemetry.ImportMode, request.Mode.ToString());
        try
        {
            var outcome = await RunCoreAsync(userId, projectId, request, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.GetType().Name.ToLowerInvariant());
            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ImportOutcome> RunCoreAsync(Guid userId, Guid projectId, ImportInput request, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return new ImportOutcome.NotFound();
        }

        var errors = ImportPlanning.ShapeErrors(request.Files);
        if (errors.Count > 0)
        {
            return new ImportOutcome.Invalid(errors);
        }

        await using var transaction = request.Apply ? await WriteTransaction.BeginAsync(db, cancellationToken) : null;
        try
        {
            var outcome = await PlanAsync(userId, projectId, request, cancellationToken);
            if (transaction is not null && outcome is ImportOutcome.Planned planned)
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                CountFiles(planned.Plan);
            }

            return outcome;
        }
        catch (DbUpdateException raced) when (raced.InnerException is PostgresException { ConstraintName: AutomationKeyIndex or ConditionKeyIndex } violated)
        {
            // Not any integrity violation: every other one (a null, a foreign key, a check) is a defect in this service or its callers, and
            // answering it "another writer took your key" would tell the caller to retry something that fails identically for ever while hiding
            // the stack that says why. Those are not caught, so they land on the 500 path with their cause intact.
            return new ImportOutcome.Raced(violated.ConstraintName == ConditionKeyIndex);
        }
    }

    // =====================================================================
    // the plan
    // =====================================================================

    private async Task<ImportOutcome> PlanAsync(Guid userId, Guid projectId, ImportInput request, CancellationToken cancellationToken)
    {
        var liveSuites = await LiveSuites.OfProjectAsync(db, projectId, cancellationToken);
        if (request.SuiteId is { } target && liveSuites.All(suite => suite.Id != target))
        {
            return Invalid("suiteId", "That suite is not a live suite of this project.");
        }

        var keys = new Keys(
            await scope.HoldsAsync(userId, projectId, CreateCase, cancellationToken),
            await scope.HoldsAsync(userId, projectId, EditCase, cancellationToken),
            await scope.HoldsAsync(userId, projectId, ManageSuite, cancellationToken),
            await scope.HoldsAsync(userId, projectId, ManageLibrary, cancellationToken));

        var parsed = ParseAll(request);
        var scenarios = parsed.Sum(file => file.Feature?.Scenarios.Count ?? 0);
        if (scenarios > ImportPlanning.MaxScenarios)
        {
            return Invalid("files", $"more than {ImportPlanning.MaxScenarios} scenarios in one request");
        }

        // ---- conditions: one per DISTINCT Background step across the whole request (AM1) ----
        var backgrounds = ImportPlanning.DistinctBackgrounds(parsed.Select(file => file.Feature).OfType<ParsedFeature>());
        var entries = backgrounds.ToDictionary(step => step.Key, step => step.Entry, StringComparer.Ordinal);
        var existingConditions = (await library.FindLiveImportedInProjectAsync(projectId, [.. entries.Keys], cancellationToken))
            .ToDictionary(condition => condition.ImportedKey!, StringComparer.Ordinal);
        var conditionActions = PlanConditions(backgrounds, existingConditions, keys);

        // ---- suites: one per distinct Feature: name, unless the request named one ----
        var suiteActions = PlanSuites(parsed, liveSuites, request, keys);

        var byAutomationKey = await ExistingCasesAsync(parsed, cancellationToken);

        if (request.Apply)
        {
            await WriteConditionsAsync(userId, projectId, entries, existingConditions, conditionActions, cancellationToken);
            await WriteSuitesAsync(userId, projectId, suiteActions, cancellationToken);
        }

        var rows = new List<ImportRow>();
        foreach (var file in parsed)
        {
            rows.AddRange(await PlanFileAsync(userId, projectId, file, request, keys, suiteActions, byAutomationKey, entries, existingConditions, cancellationToken));
        }

        return new ImportOutcome.Planned(new FeatureImportPlan(
            request.Apply,
            [.. conditionActions],
            request.Apply ? FeatureImportPlanMode.APPLY : FeatureImportPlanMode.PREVIEW,
            await OrphansAsync(request, suiteActions, parsed, cancellationToken),
            rows,
            [.. suiteActions.Select(action => action.Value)],
            ImportPlanning.Totals(rows)));
    }

    private static ImportOutcome.Invalid Invalid(string field, string message) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });

    // =====================================================================
    // parsing
    // =====================================================================

    private static List<ParsedFile> ParseAll(ImportInput request)
    {
        var parsed = new List<ParsedFile>(request.Files.Count);
        foreach (var file in request.Files)
        {
            var path = file!.Path!;
            try
            {
                var feature = GherkinScenarios.ParseFeature(file.Content);
                parsed.Add(feature.Name is null ? new ParsedFile(path, null, "Feature has no name") : new ParsedFile(path, feature, null));
            }
            catch (GherkinSyntaxException refused)
            {
                // The parser's own sentence, with its line and column: re-wording it would leave the caller a list of file names and nothing to
                // open the file at.
                parsed.Add(new ParsedFile(path, null, refused.Message));
            }
        }

        return parsed;
    }

    // =====================================================================
    // conditions — one per distinct Background step (AM1)
    // =====================================================================

    private static List<ConditionAction> PlanConditions(
        IReadOnlyList<(string Key, ImportPlanning.BackgroundEntry Entry)> backgrounds,
        IReadOnlyDictionary<string, ConditionEntity> existing,
        Keys keys)
    {
        var actions = new List<ConditionAction>(backgrounds.Count);
        foreach (var (key, entry) in backgrounds)
        {
            existing.TryGetValue(key, out var already);
            var reason = entry.Truncated ? $"title truncated to {ConditionEdit.MaxTitle} characters" : null;

            ConditionActionAction verdict;
            if (!keys.Library)
            {
                verdict = ConditionActionAction.REFUSE;
                reason = "needs library:manage for the Background";
            }
            else if (already is null)
            {
                verdict = ConditionActionAction.CREATE;
            }
            else if (already.Title != entry.Title)
            {
                // The only way an existing entry changes: the key hashes the BODY, so the body cannot have moved. A title can, because it is the
                // truncation of the step text and the budget is a constant somebody may one day raise.
                verdict = ConditionActionAction.UPDATE;
            }
            else
            {
                verdict = ConditionActionAction.UNCHANGED;
            }

            actions.Add(new ConditionAction(verdict, already?.Id, key, reason, entry.Title));
        }

        return actions;
    }

    /// <summary>
    /// Creates the library entries the plan says to create, and re-titles the one kind that can move. The action list is rewritten in place with the
    /// new ids so the rows below can attach by id without a second lookup, and so the returned plan names the condition that now exists.
    /// </summary>
    private async Task WriteConditionsAsync(
        Guid userId,
        Guid projectId,
        IReadOnlyDictionary<string, ImportPlanning.BackgroundEntry> entries,
        Dictionary<string, ConditionEntity> existing,
        List<ConditionAction> actions,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < actions.Count; index++)
        {
            var action = actions[index];
            var entry = entries[action.ImportedKey];
            switch (action.Action)
            {
                case ConditionActionAction.CREATE:
                    var created = await conditions.CreateImportedAsync(userId, projectId, entry.Title, entry.Body, action.ImportedKey, cancellationToken);
                    existing[action.ImportedKey] = created;
                    actions[index] = action with { ConditionId = created.Id };
                    break;
                case ConditionActionAction.UPDATE:
                    await conditions.RetitleImportedAsync(userId, projectId, existing[action.ImportedKey].Id, entry.Title, cancellationToken);
                    break;
            }

            // UNCHANGED is the point of hashing the step; REFUSE has already turned every scenario of the affected feature into a refused row.
        }
    }

    // =====================================================================
    // suites — one per distinct Feature: name
    // =====================================================================

    private static Dictionary<string, SuiteAction> PlanSuites(
        IReadOnlyList<ParsedFile> parsed, IReadOnlyList<SuiteEntity> liveSuites, ImportInput request, Keys keys)
    {
        var actions = new Dictionary<string, SuiteAction>(StringComparer.Ordinal);
        if (request.SuiteId is not null)
        {
            // Nothing is matched and nothing is created: the caller has already answered the question this section exists to answer.
            return actions;
        }

        foreach (var name in parsed.Select(file => file.Feature?.Name).OfType<string>())
        {
            if (actions.ContainsKey(name))
            {
                continue;
            }

            var matches = liveSuites.Where(suite => suite.Name == name).ToList();
            if (matches.Count > 1)
            {
                // Sorted, so the sentence is the same on every run: two suites with one name have no defined order within the tree.
                var keysNamed = string.Join(", ", matches.Select(suite => suite.Key).Order(StringComparer.Ordinal));
                actions[name] = new SuiteAction(SuiteActionAction.REFUSE, name, $"two suites are named '{name}' ({keysNamed}) — pass suiteId", null);
            }
            else if (matches.Count == 1)
            {
                actions[name] = new SuiteAction(SuiteActionAction.REUSE, name, null, matches[0].Id);
            }
            else if (!keys.Suite)
            {
                actions[name] = new SuiteAction(SuiteActionAction.REFUSE, name, $"needs suite:manage for suite '{name}'", null);
            }
            else
            {
                actions[name] = new SuiteAction(SuiteActionAction.CREATE, name, null, null);
            }
        }

        return actions;
    }

    private async Task WriteSuitesAsync(
        Guid userId, Guid projectId, Dictionary<string, SuiteAction> actions, CancellationToken cancellationToken)
    {
        foreach (var (name, action) in actions.Where(entry => entry.Value.Action == SuiteActionAction.CREATE).ToList())
        {
            // A flat suite with a name and nothing else: a feature is a grouping, and everything else about a suite is a human decision the import
            // has no input to make it with.
            var outcome = await suiteWrites.CreateAsync(userId, projectId, new SuiteBody(name, null, null, null, null, null), null, cancellationToken);
            actions[name] = outcome is SuiteWrite.Created created
                ? action with { SuiteId = created.View.Id }

                // The plan asked whether the caller holds suite:manage before proposing CREATE, so the only remaining refusals are ones nothing here
                // can repair. Reported as a refused suite rather than thrown, so the scenarios of the OTHER features still import.
                : action with { Action = SuiteActionAction.REFUSE, Reason = $"needs suite:manage for suite '{name}'" };
        }
    }

    // =====================================================================
    // cases
    // =====================================================================

    private async Task<Dictionary<string, TestCaseRow>> ExistingCasesAsync(IReadOnlyList<ParsedFile> parsed, CancellationToken cancellationToken)
    {
        var wanted = parsed
            .Where(file => file.Feature is not null)
            .SelectMany(file => file.Feature!.Scenarios
                .Where(scenario => scenario.Name is not null)
                .Select(scenario => AutomationKeys.Cucumber(file.Feature.Name!, scenario.Name!)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (wanted.Length == 0)
        {
            return [];
        }

        return (await db.Set<TestCaseRow>().AsNoTracking()
                .Where(row => row.DeletedAt == null && row.AutomationKey != null && wanted.Contains(row.AutomationKey))
                .ToListAsync(cancellationToken))
            .ToDictionary(row => row.AutomationKey!, StringComparer.Ordinal);
    }

    /// <summary>
    /// Every row one file contributes, in the order of the decision table: the first match wins, R4 (another project) before R5 (approved), because a
    /// caller cannot fix the second without the first. R7, permission, is applied last by construction: the action is chosen, then the key it needs.
    /// </summary>
    private async Task<List<ImportRow>> PlanFileAsync(
        Guid userId,
        Guid projectId,
        ParsedFile file,
        ImportInput request,
        Keys keys,
        IReadOnlyDictionary<string, SuiteAction> suiteActions,
        IReadOnlyDictionary<string, TestCaseRow> byAutomationKey,
        IReadOnlyDictionary<string, ImportPlanning.BackgroundEntry> backgrounds,
        IReadOnlyDictionary<string, ConditionEntity> conditionsByKey,
        CancellationToken cancellationToken)
    {
        if (file.Feature is not { } feature)
        {
            return [new ImportRow(ImportRowAction.REFUSE, null, null, null, null, file.Path, [], file.Refusal, null)];
        }

        suiteActions.TryGetValue(feature.Name!, out var suiteAction);
        var rows = new List<ImportRow>();
        foreach (var scenario in feature.Scenarios)
        {
            rows.Add(await PlanScenarioAsync(
                userId, projectId, new Origin(file.Path, feature.Name!, scenario), request, keys, suiteAction, byAutomationKey, backgrounds, conditionsByKey, cancellationToken));
        }

        return rows;
    }

    /// <summary>Where a scenario came from: the file, the feature and the scenario itself.</summary>
    private sealed record Origin(string Path, string Feature, ParsedScenario Scenario);

    private async Task<ImportRow> PlanScenarioAsync(
        Guid userId,
        Guid projectId,
        Origin origin,
        ImportInput request,
        Keys keys,
        SuiteAction? suiteAction,
        IReadOnlyDictionary<string, TestCaseRow> byAutomationKey,
        IReadOnlyDictionary<string, ImportPlanning.BackgroundEntry> backgrounds,
        IReadOnlyDictionary<string, ConditionEntity> conditionsByKey,
        CancellationToken cancellationToken)
    {
        var scenario = origin.Scenario;
        var key = scenario.Name is null ? null : AutomationKeys.Cucumber(origin.Feature, scenario.Name);

        // R1 — an Outline, or a nameless scenario there is no way to key.
        if (scenario.Refusal is not null)
        {
            return Refused(origin, key, scenario.Refusal);
        }

        if (key is null)
        {
            return Refused(origin, null, "Scenario has no name");
        }

        byAutomationKey.TryGetValue(key, out var existing);

        // R4 — the key is taken in a SIBLING project. Before R5: the caller cannot act on a lifecycle they cannot reach.
        if (existing is not null && existing.ProjectId != projectId)
        {
            return Refused(origin, key, $"automationKey already used by {existing.Key} in project {await ProjectKeyOfAsync(existing, cancellationToken)}");
        }

        // Whether the caller may write the library is asked BELOW, after the action is chosen: a row that turns out to be SKIP needs no key at all,
        // and refusing it for library:manage would tell a Viewer that an untouched case is a permission problem.
        var ownedKeys = scenario.Background.Select(ImportPlanning.KeyOf).ToList();
        return existing is null
            ? await PlanCreateAsync(userId, projectId, origin, request, keys, suiteAction, key, ownedKeys, backgrounds, conditionsByKey, cancellationToken)
            : await PlanExistingAsync(userId, projectId, origin, request, keys, existing, key, ownedKeys, backgrounds, conditionsByKey, cancellationToken);
    }

    // ------------------------------------------------------------------ create ----

    private async Task<ImportRow> PlanCreateAsync(
        Guid userId,
        Guid projectId,
        Origin origin,
        ImportInput request,
        Keys keys,
        SuiteAction? suiteAction,
        string key,
        IReadOnlyList<string> ownedKeys,
        IReadOnlyDictionary<string, ImportPlanning.BackgroundEntry> backgrounds,
        IReadOnlyDictionary<string, ConditionEntity> conditionsByKey,
        CancellationToken cancellationToken)
    {
        var scenario = origin.Scenario;
        var preconditionTitles = TitlesOf(ownedKeys, backgrounds);

        // R7 for a create, and its two riders.
        if (!keys.Create)
        {
            return Refused(origin, key, "needs case:create");
        }

        if (suiteAction is { Action: SuiteActionAction.REFUSE })
        {
            return Refused(origin, key, suiteAction.Reason);
        }

        if (ownedKeys.Count > 0 && !keys.Library)
        {
            // The WHOLE scenario, not a partial attach: a case imported without its setup steps is one a tester runs and fails for a reason the
            // file already stated.
            return Refused(origin, key, "needs library:manage for the Background");
        }

        var suiteId = request.SuiteId ?? suiteAction?.SuiteId;
        if (!request.Apply)
        {
            return RowOf(origin, key, ImportRowAction.CREATE, null, null, preconditionTitles);
        }

        var written = await creation.CreateAsync(
            userId,
            projectId,
            ImportPlanning.CaseRequestOf(
                scenario, key, suiteId, Priority.MEDIUM, Attachments(ownedKeys, conditionsByKey), [.. scenario.Steps.Select(step => ImportPlanning.StepOf(step))]),
            null,
            cancellationToken);
        if (written is not CaseWrite.Created created)
        {
            return Refused(origin, key, ImportPlanning.WhyRefused(written));
        }

        await StampAsync(projectId, created.View.Id, origin, cancellationToken);
        return RowOf(origin, key, ImportRowAction.CREATE, null, created.View.Key, preconditionTitles);
    }

    // ------------------------------------------------------------------ existing ----

    private async Task<ImportRow> PlanExistingAsync(
        Guid userId,
        Guid projectId,
        Origin origin,
        ImportInput request,
        Keys keys,
        TestCaseRow existing,
        string key,
        IReadOnlyList<string> ownedKeys,
        IReadOnlyDictionary<string, ImportPlanning.BackgroundEntry> backgrounds,
        IReadOnlyDictionary<string, ConditionEntity> conditionsByKey,
        CancellationToken cancellationToken)
    {
        var scenario = origin.Scenario;

        // What this case's preconditions are AFTER the row is applied: the file's owned set in Background order, then the human-attached ones in
        // their existing relative order (catalog addendum I.3). Read from the PLAN rather than from the library, so a preview names the conditions
        // a clean import is going to create, which do not exist yet.
        var humanPre = await HumanAttachedPreAsync(existing.Id, cancellationToken);
        var titles = TitlesOf(ownedKeys, backgrounds).Concat(await TitlesOfIdsAsync(humanPre, cancellationToken)).ToList();

        // R3 — the caller asked for SKIP.
        if (request.OnExisting == FeatureImportRequestOnExisting.SKIP)
        {
            return RowOf(origin, key, ImportRowAction.SKIP, "exists (SKIP)", existing.Key, titles);
        }

        // R5 — a lifecycle an UPDATE may not touch.
        if (existing.LifecycleStatus == nameof(LifecycleStatus.APPROVED))
        {
            return RowOf(origin, key, ImportRowAction.SKIP, "approved — not touched by UPDATE", existing.Key, titles);
        }

        if (existing.LifecycleStatus == nameof(LifecycleStatus.DEPRECATED))
        {
            return RowOf(origin, key, ImportRowAction.SKIP, "deprecated — not touched by UPDATE", existing.Key, titles);
        }

        // R6's own short-circuit, and the ONE reader of imported_source: the file has not changed since this case was written from it, so there is
        // nothing to write and no version to mint. BOTH halves are needed and the second is not redundant: imported_source is cut from the SCENARIO's
        // own lines, and a Background lives ABOVE the first scenario, so editing one leaves every scenario's text byte-identical. On the first half
        // alone, removing a Background step could never detach the condition it minted, on any re-import, ever.
        if (scenario.Source == existing.ImportedSource && ownedKeys.SequenceEqual(await AttachedImportedKeysAsync(existing.Id, cancellationToken)))
        {
            return RowOf(origin, key, ImportRowAction.SKIP, "unchanged since import", existing.Key, titles);
        }

        if (!keys.Edit)
        {
            return Refused(origin, key, "needs case:edit");
        }

        if (ownedKeys.Count > 0 && !keys.Library)
        {
            return Refused(origin, key, "needs library:manage for the Background");
        }

        if (!request.Apply)
        {
            return RowOf(origin, key, ImportRowAction.UPDATE, null, existing.Key, titles);
        }

        var attached = Attachments(ownedKeys, conditionsByKey).Concat(humanPre).ToList();

        // The stored priority, spelled back. CaseRequest.Overlay takes the four contract-REQUIRED fields from the body as sent rather than from the
        // row, so sending the import's own default here would silently reset every re-imported case to MEDIUM; api-surface §5.4 says priority is
        // untouched by an UPDATE, and this line is what makes that true.
        var stored = await db.Set<StepRow>().AsNoTracking()
            .Where(step => step.CaseId == existing.Id)
            .OrderBy(step => step.Position).ThenBy(step => step.Id)
            .Select(step => new { step.Id, step.Keyword, step.Action })
            .ToListAsync(cancellationToken);
        var sent = ImportPlanning.CaseRequestOf(
            scenario,
            key,
            existing.SuiteId,
            ContractEnum.Parse<Priority>(existing.Priority),
            attached,
            ImportPlanning.KeepStepIds([.. stored.Select(step => (step.Id, step.Keyword, (string?)step.Action))], scenario.Steps));
        var written = await updates.UpdateAsync(userId, projectId, existing.Id, sent, UpdatesEverything, null, cancellationToken);
        if (written is not CaseWrite.Updated)
        {
            return Refused(origin, key, ImportPlanning.WhyRefused(written));
        }

        await StampAsync(projectId, existing.Id, origin, cancellationToken);
        return RowOf(origin, key, ImportRowAction.UPDATE, null, existing.Key, titles);
    }

    // =====================================================================
    // shared helpers
    // =====================================================================

    private static List<Guid> Attachments(IReadOnlyList<string> ownedKeys, IReadOnlyDictionary<string, ConditionEntity> conditionsByKey) =>
        [.. ownedKeys.Where(conditionsByKey.ContainsKey).Select(key => conditionsByKey[key].Id)];

    /// <summary>The Background titles, in Background order: the preview's answer before anything exists.</summary>
    private static List<string> TitlesOf(IReadOnlyList<string> ownedKeys, IReadOnlyDictionary<string, ImportPlanning.BackgroundEntry> backgrounds) =>
        [.. ownedKeys.Where(backgrounds.ContainsKey).Select(key => backgrounds[key].Title)];

    /// <summary>The titles of some library entries, in the order the ids were given.</summary>
    private async Task<List<string>> TitlesOfIdsAsync(IReadOnlyList<Guid> conditionIds, CancellationToken cancellationToken)
    {
        if (conditionIds.Count == 0)
        {
            return [];
        }

        var known = await library.LiveByIdsAsync(conditionIds, cancellationToken);
        return [.. conditionIds.Where(known.ContainsKey).Select(id => known[id].Title)];
    }

    /// <summary>
    /// The case's existing <c>PRE</c> attachments that the import does NOT own. Ownership is the condition's <c>imported_key</c> being non-null, and
    /// that is the whole of the rule (AM1): everything a human attached comes back, in its existing relative order, after the file's set.
    /// </summary>
    private async Task<List<Guid>> HumanAttachedPreAsync(Guid caseId, CancellationToken cancellationToken)
    {
        var attached = await caseConditions.LiveAttachedIdsOfAsync(caseId, SuiteCondition.Pre, cancellationToken);
        if (attached.Count == 0)
        {
            return [];
        }

        var known = await library.LiveByIdsAsync(attached, cancellationToken);
        return [.. attached.Where(id => known.TryGetValue(id, out var condition) && condition.ImportedKey is null)];
    }

    /// <summary>
    /// The <c>imported_key</c>s this case currently carries as <c>PRE</c>, in attachment order: the second half of R6's comparison. Order is
    /// significant on purpose, because a reordered Background is a real change even when the set is identical.
    /// </summary>
    private async Task<List<string>> AttachedImportedKeysAsync(Guid caseId, CancellationToken cancellationToken)
    {
        var attached = await caseConditions.LiveAttachedIdsOfAsync(caseId, SuiteCondition.Pre, cancellationToken);
        if (attached.Count == 0)
        {
            return [];
        }

        var known = await library.LiveByIdsAsync(attached, cancellationToken);
        return [.. attached.Where(known.ContainsKey).Select(id => known[id].ImportedKey).OfType<string>()];
    }

    private async Task StampAsync(Guid projectId, Guid caseId, Origin origin, CancellationToken cancellationToken)
    {
        if (await CaseRows.TrackedLiveInProjectAsync(db, projectId, caseId, cancellationToken) is { } row)
        {
            row.RecordImport(origin.Scenario.Source, origin.Path, origin.Scenario.Line, time.GetUtcNow());
        }
    }

    /// <summary>
    /// Read ONLY to name a sibling project in one refusal sentence, never to decide anything. The automation-key index is unique per COMPANY, so a key
    /// taken in a sibling project makes the row impossible here, and api-surface §5.4 fixes the sentence that says so.
    /// </summary>
    private async Task<string> ProjectKeyOfAsync(TestCaseRow existing, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Id == existing.ProjectId)
            .Select(project => project.Key)
            .FirstOrDefaultAsync(cancellationToken)
        ?? "another project";

    private static ImportRow RowOf(Origin origin, string? key, ImportRowAction action, string? reason, string? caseKey, IReadOnlyList<string> preconditions) =>
        new(action, key, caseKey, origin.Feature, origin.Scenario.Line, origin.Path, preconditions, reason, origin.Scenario.Name);

    private static ImportRow Refused(Origin origin, string? key, string? reason) =>
        RowOf(origin, key, ImportRowAction.REFUSE, reason, null, []);

    // =====================================================================
    // orphans and metrics
    // =====================================================================

    /// <summary>
    /// Keyed cases filed in the target suites that these files do not name. Listed and never touched: a scenario renamed in the automation repository
    /// leaves the old case behind, and deleting it would destroy a case's whole history on the strength of a file somebody edited.
    /// </summary>
    private async Task<List<Orphan>> OrphansAsync(
        ImportInput request, IReadOnlyDictionary<string, SuiteAction> suiteActions, IReadOnlyList<ParsedFile> parsed, CancellationToken cancellationToken)
    {
        var targets = request.SuiteId is { } named
            ? [named]
            : suiteActions.Values.Select(action => action.SuiteId).OfType<Guid>().Distinct().ToList();
        if (targets.Count == 0)
        {
            return [];
        }

        var wanted = parsed
            .Where(file => file.Feature is not null)
            .SelectMany(file => file.Feature!.Scenarios
                .Where(scenario => scenario.Name is not null)
                .Select(scenario => AutomationKeys.Cucumber(file.Feature.Name!, scenario.Name!)))
            .ToHashSet(StringComparer.Ordinal);

        var filed = await db.Set<TestCaseRow>().AsNoTracking()
            .Where(row => row.SuiteId != null && targets.Contains(row.SuiteId.Value) && row.AutomationKey != null && row.DeletedAt == null)
            .OrderBy(row => row.KeySeq)
            .ToListAsync(cancellationToken);
        return [.. filed.Where(row => !wanted.Contains(row.AutomationKey!)).Select(row => new Orphan(row.AutomationKey!, row.Key))];
    }

    /// <summary>
    /// One count per file of a COMMITTED apply, by what became of it: <c>imported</c> (a case was created or updated), <c>refused</c> (nothing in
    /// it was importable) or <c>skipped</c>. A preview is not counted: it wrote nothing, and the SPA previews before every apply.
    /// </summary>
    private static void CountFiles(FeatureImportPlan plan)
    {
        foreach (var file in plan.Scenarios.GroupBy(row => row.Path, StringComparer.Ordinal))
        {
            var outcome = file.Any(row => row.Action is ImportRowAction.CREATE or ImportRowAction.UPDATE)
                ? "imported"
                : file.All(row => row.Action == ImportRowAction.REFUSE) ? "refused" : "skipped";
            RepositoryTelemetry.FeatureImportFiles.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
        }
    }
}
