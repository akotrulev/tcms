using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Provisioning;
using Tcms.Server.Seeding;
using Tcms.Tenancy;
using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>
/// The company seeder over substitutes, with real child scopes: everything is accepted, so a test arranges only the refusal it
/// is about.
/// </summary>
internal sealed class SeedingWorld : IAsyncDisposable
{
    private readonly ServiceProvider provider;

    public SeedingWorld(IDemoProjectSeeder content, bool companyCreated = true)
    {
        Provisioning.ProvisionAsync(default!, default).ReturnsForAnyArgs(Provisioned(companyCreated, link: null));
        Projects.CreateAsync(default, default!, default).ReturnsForAnyArgs(call => new ProjectWrite.Created(
            Views.Of<ProjectView>(new { id = Ids.Of(call.Arg<ProjectBody>()?.Key ?? ""), key = call.Arg<ProjectBody>()?.Key })));
        Projects.SetArchivedAsync(default, default, default, default)
            .ReturnsForAnyArgs(new ProjectWrite.Updated(Views.Of<ProjectView>(new { key = "LEG" })));
        Invites.InviteAsync(default, default!, default).ReturnsForAnyArgs(call => new MembershipInvite.Invited(
            Views.Of<Tcms.Http.Contract.UserInvitation>(
                new { user = new { id = Ids.Of(call.Arg<Tcms.Http.Contract.UserInvitationInput>()?.Email ?? "") } })));
        Invitations.ReissueAsync(default, default, default, default)
            .ReturnsForAnyArgs(new InvitationIssue("http://tcms.test/accept-invitation?token=secret", null, true));
        Grants.GrantAsync(default, default!, default)
            .ReturnsForAnyArgs(new RoleGrant.Created(Views.Of<Tcms.Http.Contract.RoleAssignment>(new { })));
        Teams.CreateAsync(default, default!, default).ReturnsForAnyArgs(call => new TeamWrite.Created(
            Views.Of<Tcms.Http.Contract.Team>(new { id = Ids.Of(call.Arg<Tcms.Http.Contract.TeamInput>()?.Name ?? "") })));

        var services = new ServiceCollection();
        services.AddScoped<CompanyContext>();
        services.AddSingleton<ChildScopes>();
        services.AddSingleton(Provisioning);
        services.AddSingleton(Projects);
        services.AddSingleton(Invites);
        services.AddSingleton(Invitations);
        services.AddSingleton(Grants);
        services.AddSingleton(Teams);
        services.AddSingleton(Store);
        services.AddSingleton(content);
        services.AddScoped<DemoCompanySeeder>();
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<DemoDataSeeder>>(NullLogger<DemoDataSeeder>.Instance);
        services.AddSingleton<DemoDataSeeder>();
        provider = services.BuildServiceProvider(validateScopes: true);
    }

    public IServiceProvider Services => provider;

    public ICompanyProvisioning Provisioning { get; } = Substitute.For<ICompanyProvisioning>();

    public IProjectWriteService Projects { get; } = Substitute.For<IProjectWriteService>();

    public IMembershipInviteService Invites { get; } = Substitute.For<IMembershipInviteService>();

    public IInvitationService Invitations { get; } = Substitute.For<IInvitationService>();

    public IRoleGrantService Grants { get; } = Substitute.For<IRoleGrantService>();

    public ITeamWriteService Teams { get; } = Substitute.For<ITeamWriteService>();

    public IDemoStore Store { get; } = Substitute.For<IDemoStore>();

    public static ProvisionCompanyResult Provisioned(bool companyCreated, string? link) => new(
        Ids.Of("company"), companyCreated, Ids.Of("admin"), companyCreated, companyCreated, companyCreated, 0, null, false, link, null);

    public SeedDemoDataCommand Command() => new(
        provider.GetRequiredService<DemoDataSeeder>(), NullLogger<SeedDemoDataCommand>.Instance);

    public ValueTask DisposeAsync() => provider.DisposeAsync();
}
