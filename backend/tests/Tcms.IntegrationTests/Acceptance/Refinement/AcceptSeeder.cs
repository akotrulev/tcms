using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>Writes an <see cref="AcceptWorld"/>: people by the harness's seed, stacks and issues through the API as the Manager.</summary>
public sealed class AcceptSeeder(
    Seed seed, ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
{
    public async Task<AcceptWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var project = await seed.TrackerProjectAsync(company, "PAY", "Checkout", cancellationToken);
        var other = await seed.TrackerProjectAsync(company, "OPS", "Operations", cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "UMB", "Umbra", cancellationToken);

        var mara = await ActorAsync(
            await seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [project], cancellationToken), company);
        var milo = await ActorAsync(
            await seed.TrackerMemberAsync(company, "Milo Member", RoleIds.Member, [project], cancellationToken), company);
        var zed = await ActorAsync(await seed.TrackerMemberAsync(company, "Zed Nowhere", cancellationToken), company);
        var pia = await ActorAsync(
            await seed.TrackerMemberAsync(company, "Pia Other", RoleIds.Manager, [other], cancellationToken), company);
        var uma = await ActorAsync(
            await seed.TrackerMemberAsync(umbra, "Uma Umbra", RoleIds.Manager, [umbraProject], cancellationToken), umbra);
        var miloBot = await api.Assistants(milo.Token).ConnectAsync(
            new AssistantInput("milo-a", project), HttpStatusCode.Created, cancellationToken);
        var piaBot = await api.Assistants(pia.Token).ConnectAsync(
            new AssistantInput("pia-a", other), HttpStatusCode.Created, cancellationToken);
        var ciSecret = SecretMint.ApiToken();
        await seed.ProjectApiTokenAsync(
            company, mara.Id, RoleIds.AutomationService, project, "pay-ci", ciSecret, cancellationToken);

        var stacks = api.Stacks(mara.Token);
        var main = (await stacks.ListAsync(project, false, cancellationToken)).Single(stack => stack.Name == "Main");
        await stacks.UpdateAsync(main.Id, new CaseBody().With("name", "Backend"), HttpStatusCode.OK, cancellationToken);
        var frontend = await stacks.CreateAsync(
            project, new CaseBody().With("name", "Frontend"), null, HttpStatusCode.Created, cancellationToken);
        var mobile = await stacks.CreateAsync(
            project, new CaseBody().With("name", "Mobile"), null, HttpStatusCode.Created, cancellationToken);
        await stacks.ArchiveAsync(mobile.Id, HttpStatusCode.OK, cancellationToken);

        await SeedTheIssuesAsync(project, mara, milo, main.Id);

        return new AcceptWorld(
            company,
            project,
            main.Id,
            main.OpenRelease!.Id,
            frontend.Id,
            frontend.OpenRelease!.Id,
            mara,
            milo,
            new StackActor(milo.Id, miloBot.Secret),
            new StackActor(mara.Id, ciSecret.Secret),
            zed,
            pia,
            new StackActor(pia.Id, piaBot.Secret),
            uma);
    }

    private async Task SeedTheIssuesAsync(Guid project, StackActor mara, StackActor milo, Guid backend)
    {
        var issues = api.Issues(mara.Token);
        var workflow = await api.Workflows(mara.Token).GetAsync(project, cancellationToken);
        var epicType = workflow.Types.Single(type => type.Name == "Epic").Id;
        var storyType = workflow.Types.Single(type => type.Name == "Story").Id;
        var subTaskType = workflow.Types.Single(type => type.Name == "Sub-task").Id;

        var epic = await issues.CreateAsync(IssueBodies.New(project, epicType, "Supplier payments"), cancellationToken);
        var story = await issues.CreateAsync(
            IssueBodies.New(project, storyType, "Import supplier invoices")
                .With("parentKey", epic.Key)
                .With("description", "Finance uploads a CSV of supplier invoices and each row becomes an invoice.")
                .With("assigneeId", milo.Id),
            cancellationToken);
        await issues.UpdateAsync(
            story.Key,
            new CaseBody().With(
                "acceptanceCriteria",
                new[]
                {
                    new CaseBody().With("text", "A CSV upload creates one invoice per row").With("done", true),
                    new CaseBody().With("text", "A row with no amount is reported").With("done", false),
                }),
            cancellationToken);
        await MoveAsync(mara, project, story.Key, "Refining");
        var subTask = await issues.CreateAsync(
            IssueBodies.New(project, subTaskType, "Add the import endpoint").With("parentKey", story.Key).With("stackId", backend),
            cancellationToken);
        await MoveAsync(mara, project, subTask.Key, "To do");
        await issues.CreateAsync(
            IssueBodies.New(project, storyType, "Export invoices to accounting").With("parentKey", epic.Key), cancellationToken);
    }

    /// <summary>Moves the issue to the status named, when it is not there already.</summary>
    private async Task MoveAsync(StackActor actor, Guid project, string key, string status)
    {
        var issues = api.Issues(actor.Token);
        if ((await issues.GetAsync(key, cancellationToken)).Status.Name == status)
        {
            return;
        }

        var workflow = await api.Workflows(actor.Token).GetAsync(project, cancellationToken);
        await issues.TransitionAsync(key, workflow.Statuses.Single(one => one.Name == status).Id, cancellationToken);
    }

    private async Task<StackActor> ActorAsync(Guid user, Guid company) => new(user, await signIn(user, company));
}
