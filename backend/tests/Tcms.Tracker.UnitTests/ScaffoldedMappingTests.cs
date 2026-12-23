using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29), read back from the model built over the
/// scaffolded tracker tables, and the lock boundaries and composite keys of plan 030 §5. Whether the columns match the
/// database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Type[] Entities =
    [
        typeof(Board), typeof(BoardColumn), typeof(BoardColumnStatus), typeof(ImportDroppedField), typeof(ImportRun),
        typeof(Issue), typeof(IssueCaseSuggestion), typeof(IssueComment), typeof(IssueDependency), typeof(IssueDocLink), typeof(IssueFact), typeof(IssueLabel), typeof(IssueLabelAssignment),
        typeof(IssueStatus), typeof(IssueTransition), typeof(IssueType), typeof(IssueWatcher), typeof(RefinementItem),
        typeof(RefinementProposal), typeof(Release), typeof(ReleaseArea),
        typeof(ReleaseCheck), typeof(ReleasePackEntry), typeof(Stack), typeof(VerificationLink),
        typeof(Runbook), typeof(RunbookTest), typeof(RunbookRevision), typeof(RunbookRun), typeof(RunbookRunResult),
        typeof(RunbookRunIssue), typeof(RunbookRunAssumption), typeof(ReleaseFinding), typeof(ReleaseFindingNote),
    ];

    [TestCaseSource(nameof(Entities))]
    public async Task Should_FilterByCompany_When_TheEntityIsATrackerTable(Type entity)
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [Test]
    public async Task Should_LockOnlyIssuesBoardsReleasesTheirAreasAndStacks_When_TheModuleIsMapped()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var locked = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(TrackerServiceCollectionExtensions).Assembly)
            .Where(entity => entity.GetProperties().Any(property => property.IsConcurrencyToken))
            .Select(entity => entity.ClrType);

        Assert.That(locked, Is.EquivalentTo(new[] { typeof(Board), typeof(Issue), typeof(Release), typeof(ReleaseArea), typeof(ReleasePackEntry), typeof(Stack) }));
    }

    [TestCase(typeof(BoardColumnStatus), "CompanyId,ColumnId,StatusId")]
    [TestCase(typeof(IssueDependency), "CompanyId,IssueId,NeedsIssueId")]
    [TestCase(typeof(IssueLabelAssignment), "CompanyId,IssueId,LabelId")]
    [TestCase(typeof(IssueTransition), "FromStatusId,ToStatusId")]
    [TestCase(typeof(IssueWatcher), "IssueId,UserId")]
    [TestCase(typeof(VerificationLink), "IssueId,TargetType,TargetId")]
    public async Task Should_KeyOnSeveralColumns_When_TheJavaHasAnIdClass(Type entity, string columns)
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var key = Model(scope).FindEntityType(entity)?.FindPrimaryKey()?.Properties.Select(property => property.Name);

        Assert.That(key, Is.EqualTo(columns.Split(',')));
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
