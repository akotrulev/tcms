using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>Writes a <see cref="StacksWorld"/>, fresh for every test.</summary>
public sealed class StacksSeeder(
    Seed seed, StackProbe stacks, ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
{
    public async Task<StacksWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var project = await seed.TrackerProjectAsync(company, "STK", "Stacks", cancellationToken);
        var other = await seed.TrackerProjectAsync(company, "STO", "Stacks Other", cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "STK", "Umbra Stacks", cancellationToken);

        var manager = await seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [project, other], cancellationToken);
        var member = await seed.TrackerMemberAsync(company, "Milo Member", RoleIds.Member, [project, other], cancellationToken);
        var noGrant = await seed.TrackerMemberAsync(company, "Nina Nowhere", cancellationToken);
        var outsider = await seed.TrackerMemberAsync(umbra, "Otto Outsider", RoleIds.Manager, [umbraProject], cancellationToken);

        var managerSession = await signIn(manager, company);
        var memberSession = await signIn(member, company);
        var managerBot = await api.Assistants(managerSession).ConnectAsync(
            new AssistantInput("mara-bot", project), HttpStatusCode.Created, cancellationToken);
        var memberBot = await api.Assistants(memberSession).ConnectAsync(
            new AssistantInput("milo-bot", project), HttpStatusCode.Created, cancellationToken);
        var ciSecret = SecretMint.ApiToken();
        await seed.ProjectApiTokenAsync(
            company, manager, RoleIds.AutomationService, project, "stacks-ci", ciSecret, cancellationToken);

        var main = await stacks.StackIdAsync(company, project, "Main", cancellationToken);
        var otherMain = await stacks.StackIdAsync(company, other, "Main", cancellationToken);
        var umbraMain = await stacks.StackIdAsync(umbra, umbraProject, "Main", cancellationToken);

        return new StacksWorld(
            company,
            project,
            other,
            umbra,
            umbraProject,
            main,
            await stacks.OpenReleaseIdAsync(company, main, cancellationToken),
            otherMain,
            await stacks.OpenReleaseIdAsync(company, otherMain, cancellationToken),
            umbraMain,
            await stacks.OpenReleaseIdAsync(umbra, umbraMain, cancellationToken),
            new StackActor(manager, managerSession),
            new StackActor(member, memberSession),
            new StackActor(manager, managerBot.Secret),
            new StackActor(member, memberBot.Secret),
            new StackActor(manager, ciSecret.Secret),
            new StackActor(noGrant, await signIn(noGrant, company)),
            new StackActor(outsider, await signIn(outsider, umbra)));
    }
}
