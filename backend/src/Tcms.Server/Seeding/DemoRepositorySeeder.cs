using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Suites;

namespace Tcms.Server.Seeding;

/// <summary>
/// One project's settings, feature tree, condition library, suites and cases (the first half of the Java
/// <c>DemoProjectSeeder</c>).
/// </summary>
/// <remarks>
/// Settings come first: whether a run may include a draft case and whether IN_REVIEW opens a review are read at the moment of
/// the move. A refused write is logged, and the seed goes on.
/// </remarks>
public sealed partial class DemoRepositorySeeder(
    IDemoStore store,
    IProjectSettingsService settings,
    IProjectClassification classification,
    IClassificationValueWriteService classificationValues,
    IConditionService conditions,
    ISuiteWriteService suites,
    ICaseCreateService caseCreate,
    ILogger<DemoRepositorySeeder> logger)
{
    public async Task<DemoRepository> SeedAsync(
        DemoCast cast, DemoSeedPlan.ProjectSpec spec, Guid projectId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var full = spec.Depth == DemoSeedPlan.Depth.Full;

        await ApplySettingsAsync(cast, spec.Key, projectId, full, cancellationToken);
        var features = full ? await FeaturesAsync(cast, projectId, cancellationToken) : [];
        var conditionIds = full ? await ConditionsAsync(cast, projectId, cancellationToken) : [];
        var suiteIds = await SuitesAsync(cast, projectId, spec.Key, conditionIds, cancellationToken);
        var cases = await CasesAsync(cast, projectId, spec.Key, suiteIds, features, conditionIds, full, cancellationToken);
        return new DemoRepository(suiteIds, cases);
    }

    /// <summary>The Java's policy: review on and approved cases only for the full project, off for the thin one.</summary>
    /// <remarks>
    /// The service refuses it, as it refuses the Java's: neither <c>REQUIRES_REREVIEW</c> nor <c>ALLOWED</c> is a mode (plan 033
    /// D28). Every demo project therefore keeps the default policy, and the counts the fixture promises depend on that.
    /// </remarks>
    private async Task ApplySettingsAsync(
        DemoCast cast, string projectKey, Guid projectId, bool full, CancellationToken cancellationToken)
    {
        store.Forget();
        var outcome = await settings.UpdateAsync(
            cast.AdminId,
            projectId,
            new ProjectSettingsBody(
                full, full, false, false, full ? 1 : 0, false, full ? "REQUIRES_REREVIEW" : "ALLOWED", full, full, true),
            cancellationToken);
        if (outcome is not SettingsWrite.Updated)
        {
            LogRefused("Settings of project", projectKey, outcome.GetType().Name);
        }
    }

    private async Task<OrderedDictionary<string, Guid>> FeaturesAsync(
        DemoCast cast, Guid projectId, CancellationToken cancellationToken)
    {
        var byPath = new OrderedDictionary<string, Guid>(StringComparer.Ordinal);
        store.Forget();
        var vocabulary = await classification.VocabularyAsync(projectId, cancellationToken);
        if (vocabulary.FirstOrDefault(dimension => dimension.Key == "feature") is not { } feature)
        {
            return byPath;
        }

        foreach (var path in DemoContent.WebFeatures)
        {
            var slash = path.LastIndexOf('/');
            var name = path[(slash + 1)..];
            Guid? parentId = slash >= 0 && byPath.TryGetValue(path[..slash], out var parent) ? parent : null;

            store.Forget();
            var outcome = await classificationValues.CreateAsync(
                cast.AdminId, projectId, new ClassificationValueBody(feature.Id, name, parentId, null), cancellationToken);
            if (outcome is ClassificationWrite.Created created)
            {
                byPath[path] = created.View.Id;
            }
        }

        return byPath;
    }

    private async Task<OrderedDictionary<string, Guid>> ConditionsAsync(
        DemoCast cast, Guid projectId, CancellationToken cancellationToken)
    {
        var byTitle = new OrderedDictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var spec in DemoContent.WebConditions)
        {
            store.Forget();
            var outcome = await conditions.CreateAsync(
                cast.Engineer,
                projectId,
                new ConditionBody(spec.Title, spec.Precondition ? "PRE" : "POST", [.. spec.Body]),
                cancellationToken);
            if (outcome is ConditionWrite.Created created)
            {
                byTitle[spec.Title] = created.View.Id;
            }
            else
            {
                LogRefused("Condition", spec.Title, outcome.GetType().Name);
            }
        }

        return byTitle;
    }

    /// <summary>The first suite carries an inherited precondition, so declining one has something to decline.</summary>
    private async Task<OrderedDictionary<string, Guid>> SuitesAsync(
        DemoCast cast,
        Guid projectId,
        string projectKey,
        OrderedDictionary<string, Guid> conditionIds,
        CancellationToken cancellationToken)
    {
        var byName = new OrderedDictionary<string, Guid>(StringComparer.Ordinal);
        ConditionRefBody[] inherited = conditionIds.TryGetValue(DemoContent.SharedCardCondition, out var shared)
            ? [new(shared, null)]
            : [];
        foreach (var suite in SuitesFor(projectKey))
        {
            store.Forget();
            var outcome = await suites.CreateAsync(
                cast.Engineer,
                projectId,
                new SuiteBody(suite.Name, suite.Description, [.. suite.TagRules], [], inherited, []),
                DemoIdempotency.Key(projectId, "suite", suite.Name),
                cancellationToken);
            inherited = [];
            var id = outcome switch
            {
                SuiteWrite.Created created => created.View.Id,
                SuiteWrite.Replayed replayed => replayed.View.Id,
                _ => (Guid?)null,
            };
            if (id is { } suiteId)
            {
                byName[suite.Name] = suiteId;
            }
            else
            {
                LogRefused("Suite", suite.Name, outcome.GetType().Name);
            }
        }

        return byName;
    }

    /// <summary>The authors alternate, so the author column and the history screens hold more than one name.</summary>
    private async Task<IReadOnlyList<TestCase>> CasesAsync(
        DemoCast cast,
        Guid projectId,
        string projectKey,
        OrderedDictionary<string, Guid> suiteIds,
        OrderedDictionary<string, Guid> features,
        OrderedDictionary<string, Guid> conditionIds,
        bool full,
        CancellationToken cancellationToken)
    {
        var created = new List<TestCase>();
        var featureIds = features.Values.ToArray();
        foreach (var (index, spec) in CasesFor(projectKey).Index())
        {
            var author = index % 3 == 0 ? cast.Tester : cast.Engineer;
            Guid?[] classifications = featureIds.Length == 0 ? [] : [featureIds[index % featureIds.Length]];

            // A library reference: a case refuses an inline condition body, since nothing in the product can render one.
            ConditionRefBody[] preconditions = full && index == 1 && conditionIds.Count > 0
                ? [new(conditionIds.GetAt(0).Value, null)]
                : [];

            await CreateAsync(
                author, projectId, spec.Title, RequestOf(spec, suiteIds, classifications, preconditions), created, cancellationToken);
        }

        if (full)
        {
            await CreateAsync(
                cast.Engineer, projectId, DemoContent.WebGherkinTitle, GherkinRequest(suiteIds), created, cancellationToken);
        }

        return created;
    }

    private async Task CreateAsync(
        Guid author,
        Guid projectId,
        string title,
        CaseRequest request,
        List<TestCase> created,
        CancellationToken cancellationToken)
    {
        store.Forget();
        var outcome = await caseCreate.CreateAsync(
            author, projectId, request, DemoIdempotency.Key(projectId, "case", title), cancellationToken);
        switch (outcome)
        {
            case CaseWrite.Created made:
                created.Add(made.View);
                break;
            case CaseWrite.Replayed replayed:
                created.Add(replayed.View);
                break;
            case CaseWrite.Invalid invalid:
                LogRefused("Case", title, $"Invalid {DemoRefusals.Fields(invalid.Errors)}");
                break;
            default:
                LogRefused("Case", title, outcome.GetType().Name);
                break;
        }
    }

    private static CaseRequest RequestOf(
        DemoContent.CaseSpec spec,
        OrderedDictionary<string, Guid> suiteIds,
        Guid?[] classifications,
        ConditionRefBody[] preconditions) =>
        new(
            spec.Title,
            SuiteId(suiteIds, spec.Suite),
            null,
            spec.Objective,
            null,
            StepFormat.STRUCTURED,
            spec.Priority,
            spec.Severity,
            spec.Automation,
            spec.AutomationKey,
            spec.Automation == AutomationStatus.NOT_AUTOMATABLE
                ? "Needs a account with 30 real orders, which staging cannot hold."
                : null,
            60 * spec.Steps.Count,
            [.. spec.Steps.Select(step => new StepRequest(null, null, step.Action, step.TestData, step.Expected, null, null))],
            null,
            classifications,
            [.. spec.Tags],
            null,
            null,
            preconditions,
            [],
            []);

    private static CaseRequest GherkinRequest(OrderedDictionary<string, Guid> suiteIds) =>
        new(
            DemoContent.WebGherkinTitle,
            SuiteId(suiteIds, DemoContent.Checkout),
            "Delivery pricing reacts to the basket total in both directions.",
            "Prove the threshold is applied and un-applied, not just applied.",
            "The delivery line matches the subtotal at every step.",
            StepFormat.GHERKIN,
            Priority.HIGH,
            Priority.MEDIUM,
            AutomationStatus.AUTOMATED,
            "checkout.delivery.threshold",
            null,
            240,
            [.. DemoContent.WebGherkinSteps.Select(GherkinStep)],
            "Imported from the delivery feature file.",
            [],
            ["checkout", "delivery"],
            null,
            null,
            [],
            [],
            []);

    private static StepRequest GherkinStep(string line)
    {
        var space = line.IndexOf(' ', StringComparison.Ordinal);
        return new StepRequest(null, line[..space], line[(space + 1)..], null, null, null, null);
    }

    private static Guid? SuiteId(OrderedDictionary<string, Guid> suiteIds, string name) =>
        suiteIds.TryGetValue(name, out var id) ? id : null;

    private static IReadOnlyList<DemoContent.SuiteSpec> SuitesFor(string projectKey) => projectKey switch
    {
        "WEB" => DemoContent.WebSuites,
        "MOB" => DemoContent.MobileSuites,
        _ => DemoContent.EhrSuites,
    };

    private static IReadOnlyList<DemoContent.CaseSpec> CasesFor(string projectKey) => projectKey switch
    {
        "WEB" => DemoContent.WebCases,
        "MOB" => DemoContent.MobileCases,
        _ => DemoContent.EhrCases,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo seed: {Element} '{Name}' was refused: {Reason}")]
    private partial void LogRefused(string element, string name, string reason);
}
