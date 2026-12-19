using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;

namespace Tcms.Execution.UnitTests;

/// <summary>The two ports this module answers for <c>Tcms.Project</c>, and the gate's pass-through questions.</summary>
[TestFixture]
public sealed class ModulePortsTests
{
    private static readonly Guid Project = new("00000000-0000-0000-0000-0000000000b0");
    private static readonly Guid User = new("00000000-0000-0000-0000-0000000000d0");

    [Test]
    public async Task Should_ReadOnlyALivePlanOfTheProject_When_AReviewNamesItsSubject()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<Tcms.Tenancy.CompanyContext>().EnterCompany(User);
        var subjects = new PlanReviewSubjects(scope.ServiceProvider.GetRequiredService<TcmsDbContext>());

        var sql = subjects.Live(Project, User).ToQueryString();
        var where = sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..];

        Assert.Multiple(() =>
        {
            Assert.That(subjects.SubjectType, Is.EqualTo(ReviewSubjectType.Plan));
            Assert.That(where, Does.Contain("project_id"));
            Assert.That(where, Does.Contain("deleted_at IS NULL"));
        });
    }

    [Test]
    public async Task Should_BlockNothing_When_TheGateIsOff()
    {
        var cases = Substitute.For<ICaseFacts>();
        var impact = new PlanRunGateImpact(cases);
        var token = TestContext.CurrentContext.CancellationToken;
        cases.PlansBlockedByUnapprovedCasesAsync(Project, token).Returns([new PlansBlockedFromRunning("TP-1", "Release", User)]);

        var blocked = await impact.PlansBlockedFromRunningAsync(Project, Settings(requireApproved: false), token);
        var draftPages = await impact.DraftDocPagesAsync(Project, token);

        Assert.Multiple(() =>
        {
            Assert.That(blocked, Is.Empty);
            Assert.That(draftPages, Is.Zero);
        });
    }

    [Test]
    public async Task Should_NameTheBlockedPlans_When_TheGateIsOn()
    {
        var cases = Substitute.For<ICaseFacts>();
        var plan = new PlansBlockedFromRunning("TP-1", "Release", User);
        var token = TestContext.CurrentContext.CancellationToken;
        cases.PlansBlockedByUnapprovedCasesAsync(Project, token).Returns([plan]);

        var blocked = await new PlanRunGateImpact(cases).PlansBlockedFromRunningAsync(Project, Settings(requireApproved: true), token);

        Assert.That(blocked, Is.EqualTo(new[] { plan }));
    }

    [Test]
    public async Task Should_AskTheEvaluator_When_AKeyIsDecidedOnAReachableProject()
    {
        var access = Substitute.For<IProjectAccess>();
        var token = TestContext.CurrentContext.CancellationToken;
        access.CanDoAsync(User, Project, "plan:create", token).Returns(true);
        access.CanDoOnAuthoredAsync(User, Project, "plan:delete", User, token).Returns(true);
        access.CanDoOnScopeAsync(User, Project, "result:record", true, token).Returns(true);
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var gate = new ProjectScope(scope.ServiceProvider.GetRequiredService<TcmsDbContext>(), access);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await gate.HoldsAsync(User, Project, "plan:create", token), Is.True);
            Assert.That(await gate.HoldsOnAuthoredAsync(User, Project, "plan:delete", User, token), Is.True);
            Assert.That(await gate.HoldsOnScopeAsync(User, Project, "result:record", true, token), Is.True);
        });
    }

    private static ReviewSettings Settings(bool requireApproved) =>
        new(false, false, false, false, 0, false, "RETAIN", requireApproved, false);
}
