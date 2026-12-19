using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;
using SuiteEntity = Tcms.Repository.Persistence.Suite;

namespace Tcms.Repository.Cases;

/// <summary>
/// <see cref="TestCaseRow"/> rows → <see cref="TestCaseSummary"/> — the Java <c>CaseSummaries</c>, shared by the list and the
/// detail because the detail is <c>allOf [TestCaseSummary, …]</c> and a second implementation of "which Test Type does this
/// case show" is how a grid and a detail page come to disagree about one case.
/// </summary>
/// <remarks>
/// Four queries for any page size: tags, classifications, health, people. None is per row — a mapped navigation away from 5N.
/// </remarks>
internal sealed class CaseSummaries(TcmsDbContext db, CaseOwners owners)
{
    public async Task<IReadOnlyList<TestCaseSummary>> RenderAsync(
        Guid companyId,
        IReadOnlyList<TestCaseRow> cases,
        IReadOnlyList<SuiteEntity> liveSuites,
        IReadOnlyList<ClassificationDimension> vocabularies,
        CancellationToken cancellationToken)
    {
        if (cases.Count == 0)
        {
            return [];
        }

        var caseIds = cases.Select(row => row.Id).ToArray();
        var suiteNames = liveSuites.ToDictionary(suite => suite.Id, suite => suite.Name);
        var tagsByCase = (await db.Set<CaseTag>().AsNoTracking()
                .Where(tag => caseIds.Contains(tag.CaseId))
                .OrderBy(tag => tag.Tag)
                .ToListAsync(cancellationToken))
            .ToLookup(tag => tag.CaseId, tag => tag.Tag);
        var healthByCase = (await db.Set<CaseHealth>().AsNoTracking()
                .Where(health => caseIds.Contains(health.CaseId))
                .ToListAsync(cancellationToken))
            .ToDictionary(health => health.CaseId);
        var people = await owners.ResolveAsync(companyId, PeopleIds(cases), cancellationToken);
        var classified = await ClassifyAsync(caseIds, vocabularies, cancellationToken);

        return [.. cases.Select(row =>
        {
            var health = healthByCase.GetValueOrDefault(row.Id);
            return new TestCaseSummary(
                automationStatus: ContractEnum.Parse<AutomationStatus>(row.AutomationStatus),
                createdBy: people[row.CreatedBy],
                features: classified.All(row.Id, DimensionKeys.Feature),
                healthSignals: health?.Signals() ?? [],
                id: row.Id,
                key: row.Key,
                keySeq: checked((int)row.KeySeq),
                lastResult: health?.LastResult(),
                lifecycleStatus: ContractEnum.Parse<LifecycleStatus>(row.LifecycleStatus),
                owner: people[row.OwnerId],
                priority: ContractEnum.Parse<Priority>(row.Priority),
                stepFormat: ContractEnum.Parse<StepFormat>(row.StepFormat),
                suiteId: row.SuiteId,
                suiteName: row.SuiteId is { } suiteId ? suiteNames.GetValueOrDefault(suiteId, string.Empty) : null,
                tags: [.. tagsByCase[row.Id]],
                testLevel: classified.Single(row.Id, DimensionKeys.TestLevel),
                testType: classified.Single(row.Id, DimensionKeys.TestType),
                title: row.Title,
                updatedAt: Wire.Instant(row.UpdatedAt));
        })];
    }

    private static Guid[] PeopleIds(IReadOnlyList<TestCaseRow> cases) =>
        [.. cases.SelectMany(row => new[] { row.OwnerId, row.CreatedBy }).OfType<Guid>().Distinct()];

    private async Task<ClassifiedCases> ClassifyAsync(
        Guid[] caseIds, IReadOnlyList<ClassificationDimension> vocabularies, CancellationToken cancellationToken)
    {
        var nameByValue = vocabularies.SelectMany(dimension => dimension.Values).ToDictionary(value => value.Id, value => value.Name);
        var keyByDimension = vocabularies.ToDictionary(dimension => dimension.Id, dimension => dimension.Key);
        var assignments = await db.Set<CaseClassification>().AsNoTracking()
            .Where(row => caseIds.Contains(row.CaseId))
            .ToListAsync(cancellationToken);

        var byCase = new Dictionary<Guid, Dictionary<string, List<string>>>();
        foreach (var assignment in assignments)
        {
            if (!nameByValue.TryGetValue(assignment.ValueId, out var name) || !keyByDimension.TryGetValue(assignment.DimensionId, out var dimension))
            {
                continue;
            }

            if (!byCase.TryGetValue(assignment.CaseId, out var dimensions))
            {
                dimensions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                byCase[assignment.CaseId] = dimensions;
            }

            if (!dimensions.TryGetValue(dimension, out var names))
            {
                names = [];
                dimensions[dimension] = names;
            }

            names.Add(name);
        }

        foreach (var names in byCase.Values.SelectMany(dimensions => dimensions.Values))
        {
            names.Sort(StringComparer.Ordinal);
        }

        return new ClassifiedCases(byCase);
    }

    private sealed record ClassifiedCases(Dictionary<Guid, Dictionary<string, List<string>>> ByCase)
    {
        public string? Single(Guid caseId, string dimensionKey) => All(caseId, dimensionKey).FirstOrDefault();

        public IReadOnlyList<string> All(Guid caseId, string dimensionKey) =>
            ByCase.TryGetValue(caseId, out var dimensions) && dimensions.TryGetValue(dimensionKey, out var names) ? [.. names] : [];
    }
}
