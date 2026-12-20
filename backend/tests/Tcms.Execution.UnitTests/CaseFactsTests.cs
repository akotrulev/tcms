using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Execution.UnitTests;

/// <summary>
/// What <see cref="CaseFacts"/> answers without asking the database — the empty lists, which are not valid SQL — and how the run
/// scope's arms are composed. The queries themselves are proven over HTTP by the integration tests of each caller.
/// </summary>
[TestFixture]
public sealed class CaseFactsTests
{
    private static readonly Guid Project = new("00000000-0000-0000-0000-0000000000b0");

    [Test]
    public async Task Should_AnswerNothingAndOpenNoConnection_When_AskedAboutNothing()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var facts = scope.ServiceProvider.GetRequiredService<ICaseFacts>();
        var token = TestContext.CurrentContext.CancellationToken;

        // The host's connection string opens nothing: a query here would throw.
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await facts.PinnedCasesAsync([], token), Is.Empty);
            Assert.That(await facts.CaseCountsByPlanAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.CaseIdsInRunScopeAsync(Project, [], [], [], token), Is.Empty);
            Assert.That(await facts.CaseIdsByPlansAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.CaseCountsBySectionAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.LiveSuiteIdsAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.LiveCaseIdsAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.UnapprovedCasesAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.CaseIdsByAutomationKeyAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.CaseIdsByDisplayKeyAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.CaseKeysAsync(Project, [], token), Is.Empty);
            Assert.That(await facts.QuarantinedCaseIdsAsync([], token), Is.Empty);
            Assert.That(await facts.CurrentVersionIdsAsync(Project, [], token), Is.Empty);
        });
    }

    [TestCase(true, false, false, "c.id = ANY(@caseIds)")]
    [TestCase(false, true, false, "s.id = ANY(@suiteIds)")]
    [TestCase(false, false, true, "rt.tag = ANY(@tags)")]
    public void Should_ComposeOnlyTheNamedArm_When_OneArmHasMembers(bool cases, bool suites, bool tags, string predicate)
    {
        var sql = CaseFacts.RunScopeSql(cases, suites, tags);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain(predicate));
            Assert.That(sql, Does.Not.Contain(" OR EXISTS (SELECT 1 FROM case_tag rt"));
            Assert.That(sql!.Split("= ANY(@"), Has.Length.EqualTo(2), "one bound list");
        });
    }

    [Test]
    public void Should_UnionTheArms_When_SeveralHaveMembers()
    {
        var sql = CaseFacts.RunScopeSql(cases: true, suites: true, tags: true);

        Assert.That(sql!.Split("= ANY(@"), Has.Length.EqualTo(4));
    }
}
