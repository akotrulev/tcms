using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Project;
using Tcms.Billing;
using Tcms.Crm;
using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Pages;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Integration.Notifications;
using Tcms.Reporting;
using Tcms.Server.Seeding;
using Tcms.Staffing;
using Tcms.Time;
using Tcms.Tracker;
using Tcms.Tracker.Issues;
using Tcms.Tracker.PullRequests;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>Which areas a project's depth reaches. Each area's own rules are its seeder's tests.</summary>
[TestFixture]
public sealed class DemoWorkspaceSeederTests
{
    [TestCase(DemoSeedPlan.Depth.Partial, 0)]
    [TestCase(DemoSeedPlan.Depth.Full, 1)]
    public async Task Should_WriteArtifactsReportsChannelsAndTokensOnlyWhenFull_When_Seeding(DemoSeedPlan.Depth depth, int times)
    {
        var pages = Substitute.For<IDocPageWriteService>();
        var artifacts = Substitute.For<IArtifactWriteService>();
        var reportJobs = Substitute.For<IReportJobService>();
        var channels = Substitute.For<INotificationChannelService>();
        var tokens = Substitute.For<IApiTokenService>();
        var profiles = Substitute.For<IProfileService>();
        var clients = Substitute.For<IClientService>();
        pages.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new DocPageWrite.Forbidden());
        artifacts.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new ArtifactWrite.Forbidden());
        reportJobs.RequestAsync(default, default, default, default, default, default, default, default)
            .ReturnsForAnyArgs(new ReportJobRequest.Forbidden());
        channels.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new NotificationChannelWrite.Forbidden());
        tokens.IssueAsync(default, default!, default).ReturnsForAnyArgs(new ApiTokenOutcome.Forbidden());
        profiles.ListSkillsAsync(default, default)
            .ReturnsForAnyArgs(new StaffingOutcome<IReadOnlyList<Skill>>.Written([]));
        clients.ListAsync(default, default, default, default)
            .ReturnsForAnyArgs(new CrmOutcome<IReadOnlyList<Client>>.Forbidden());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Fixed.MidDecember);
        services.AddSingleton(pages).AddSingleton(artifacts).AddSingleton(reportJobs).AddSingleton(channels).AddSingleton(tokens);
        services.AddSingleton(profiles).AddSingleton(clients);
        services.AddSingleton(Substitute.For<IReportJobRunner>()).AddSingleton(Substitute.For<IWorkflowService>());
        services.AddSingleton(Substitute.For<IIssueWriteService>()).AddSingleton(Substitute.For<ITransitionService>())
            .AddSingleton(Substitute.For<IIssueBlockService>())
            .AddSingleton(Substitute.For<IPullRequestSeed>());
        services.AddSingleton(Substitute.For<IDemoStore>()).AddSingleton(Substitute.For<IProjectClassification>());
        services.AddSingleton(Substitute.For<IAbsenceService>()).AddSingleton(Substitute.For<IAllocationService>());
        services.AddSingleton(Substitute.For<IProjectClientService>()).AddSingleton(Substitute.For<IIssueFactProjection>());
        services.AddSingleton(Substitute.For<ITimeEntryService>()).AddSingleton(Substitute.For<ITimesheetService>());
        services.AddSingleton(Substitute.For<IRateCardService>()).AddSingleton(Substitute.For<IBudgetService>());
        services.AddSingleton(Substitute.For<IExpenseService>()).AddSingleton(Substitute.For<IInvoiceService>());
        services.AddScoped<DemoWorkspaceSeeder>().AddScoped<DemoDocumentSeeder>().AddScoped<DemoBoardSeeder>();
        services.AddScoped<DemoStaffingSeeder>().AddScoped<DemoTimeSeeder>().AddScoped<DemoBillingSeeder>();
        services.AddScoped<DemoIntegrationSeeder>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var report = new DemoSeedReport();

        await scope.ServiceProvider.GetRequiredService<DemoWorkspaceSeeder>().SeedAsync(
            Fixed.Cast,
            new DemoSeedPlan.ProjectSpec("WEB", "Web", "A project", depth, false),
            Fixed.Project,
            report,
            "label",
            CancellationToken.None);

        await artifacts.ReceivedWithAnyArgs(2 * times).CreateAsync(default, default, default!, default, default);
        await reportJobs.ReceivedWithAnyArgs(times).RequestAsync(
            default, default, default, default, default, default, default, default);
        await channels.ReceivedWithAnyArgs(2 * times).CreateAsync(default, default, default!, default);
        await tokens.ReceivedWithAnyArgs(2 * times).IssueAsync(default, default!, default);
        await clients.ReceivedWithAnyArgs(2).ListAsync(default, default, default, default);
    }
}
