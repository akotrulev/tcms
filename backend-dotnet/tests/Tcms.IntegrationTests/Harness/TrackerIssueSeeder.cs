using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One company with a bound project: a Test Lead who has connected nothing, Alice and Bob connected — Alice entitled to the issue,
/// Bob not — and Carla who never connected. The Java <c>TrackerIssueEndpointTest</c> fixture.
/// </summary>
public sealed record TrackerIssueWorld(
    Guid Company, Guid Project, Guid Lead, Guid Alice, Guid Bob, Guid Carla, string AliceAccount, string BobAccount, Guid Binding)
{
    public const string IssueId = "10042";

    public ServiceCaller AsLead => new(Company, Lead);

    public ServiceCaller AsAlice => new(Company, Alice);

    public ServiceCaller AsBob => new(Company, Bob);

    public ServiceCaller AsCarla => new(Company, Carla);
}

/// <summary>
/// Seeds <see cref="TrackerIssueWorld"/> on <paramref name="host"/>: the accounts by SQL, the binding and the two connections
/// through the services, the issue and who may see it in the fake tracker, reset first.
/// </summary>
public sealed class TrackerIssueSeeder(Seed seed, TcmsAppFactory host)
{
    public async Task<TrackerIssueWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var company = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var project = await seed.NamedProjectAsync(company, "TIOLB", "Online Banking", cancellationToken);
        var lead = await seed.ActiveMemberAsync(company, "issue-lead", "L. Lead", cancellationToken);
        var alice = await seed.ActiveMemberAsync(company, "issue-alice", "A. Lice", cancellationToken);
        var bob = await seed.ActiveMemberAsync(company, "issue-bob", "B. Ob", cancellationToken);
        var carla = await seed.ActiveMemberAsync(company, "issue-carla", "C. Arla", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.TestLead, lead, project, cancellationToken);
        foreach (var engineer in new[] { alice, bob, carla })
        {
            await seed.ProjectGrantAsync(company, RoleIds.TestEngineer, engineer, project, cancellationToken);
        }

        var aliceAccount = $"alice-{company:N}@acme.test";
        var bobAccount = $"bob-{company:N}@acme.test";

        IntegrationBinding.ResetTracker(host);
        var bound = await IntegrationBinding.CreateBindingAsync(
            host, new ServiceCaller(company, lead), project, TrackerInputs.JiraBinding("PAY"), cancellationToken);
        await IntegrationBinding.ConnectAsync(
            host, new ServiceCaller(company, alice), TrackerInputs.Connection($"token-for-{aliceAccount}", accountId: aliceAccount), cancellationToken);
        await IntegrationBinding.ConnectAsync(
            host, new ServiceCaller(company, bob), TrackerInputs.Connection($"token-for-{bobAccount}", accountId: bobAccount), cancellationToken);

        IntegrationBinding.RegisterIssue(
            host,
            new TrackerIssue(
                bound.View.Id,
                TrackerIssueWorld.IssueId,
                "PAY-991",
                TrackerProvider.JIRA_CLOUD,
                TrackerIssueStatusCategory.IN_PROGRESS,
                "In Progress",
                "Fix the rounding",
                $"{TrackerInputs.Jira}/browse/PAY-991"));
        IntegrationBinding.Entitle(host, aliceAccount, TrackerIssueWorld.IssueId, true);
        IntegrationBinding.Entitle(host, bobAccount, TrackerIssueWorld.IssueId, false);

        return new TrackerIssueWorld(company, project, lead, alice, bob, carla, aliceAccount, bobAccount, bound.View.Id);
    }
}
