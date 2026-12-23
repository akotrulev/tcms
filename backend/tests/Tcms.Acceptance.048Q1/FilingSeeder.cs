using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// Writes a <see cref="FilingWorld"/>. People and credentials are seeded as the harness seeds them; stacks, issues, the comment and the
/// linked page are made through the API.
/// </summary>
public sealed class FilingSeeder(Seed seed, ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
{
    public async Task<FilingWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var project = await seed.TrackerProjectAsync(company, "PAY", "Checkout", cancellationToken);
        var other = await seed.TrackerProjectAsync(company, "OPS", "Operations", cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "PAY", "Umbra Checkout", cancellationToken);

        var mara = await seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [project], cancellationToken);
        var milo = await seed.TrackerMemberAsync(company, "Milo Member", RoleIds.Member, [project], cancellationToken);
        var zed = await seed.TrackerMemberAsync(company, "Zed Nowhere", cancellationToken);
        var pia = await seed.TrackerMemberAsync(company, "Pia Operations", RoleIds.Manager, [other], cancellationToken);
        var uma = await seed.TrackerMemberAsync(umbra, "Uma Umbra", RoleIds.Manager, [umbraProject], cancellationToken);

        var maraSession = await signIn(mara, company);
        var miloSession = await signIn(milo, company);
        var piaSession = await signIn(pia, company);
        var miloBot = await api.Assistants(miloSession).ConnectAsync(
            new AssistantInput("milo-bot", project), HttpStatusCode.Created, cancellationToken);
        var piaBot = await api.Assistants(piaSession).ConnectAsync(
            new AssistantInput("pia-bot", other), HttpStatusCode.Created, cancellationToken);
        var ciSecret = SecretMint.ApiToken();
        await seed.ProjectApiTokenAsync(company, mara, RoleIds.AutomationService, project, "pay-ci", ciSecret, cancellationToken);

        var (backend, frontend) = await StacksAsync(maraSession, project);
        await IssuesAsync(maraSession, miloSession, company, project, milo, backend);

        return new FilingWorld(
            company,
            project,
            other,
            backend,
            frontend,
            new StackActor(mara, maraSession),
            new StackActor(milo, miloSession),
            new StackActor(milo, miloBot.Secret),
            miloBot.Assistant.Id,
            new StackActor(mara, ciSecret.Secret),
            new StackActor(zed, await signIn(zed, company)),
            new StackActor(pia, piaSession),
            new StackActor(pia, piaBot.Secret),
            new StackActor(uma, await signIn(uma, umbra)));
    }

    private async Task<(Guid Backend, Guid Frontend)> StacksAsync(string maraSession, Guid project)
    {
        var stacks = api.Stacks(maraSession);
        var main = (await stacks.ListAsync(project, false, cancellationToken)).Single();
        await stacks.UpdateAsync(main.Id, new CaseBody().With("name", "Backend"), HttpStatusCode.OK, cancellationToken);
        var frontend = await stacks.CreateAsync(
            project, new CaseBody().With("name", "Frontend").With("firstVersion", "1.0.0"), null, HttpStatusCode.Created, cancellationToken);
        var mobile = await stacks.CreateAsync(
            project, new CaseBody().With("name", "Mobile").With("firstVersion", "1.0.0"), null, HttpStatusCode.Created, cancellationToken);
        await stacks.ArchiveAsync(mobile.Id, HttpStatusCode.OK, cancellationToken);
        return (main.Id, frontend.Id);
    }

    private async Task IssuesAsync(string maraSession, string miloSession, Guid company, Guid project, Guid milo, Guid backend)
    {
        var issues = api.Issues(maraSession);
        var epic = await issues.TypeIdAsync(project, "Epic", cancellationToken);
        var story = await issues.TypeIdAsync(project, "Story", cancellationToken);
        var subTask = await issues.TypeIdAsync(project, "Sub-task", cancellationToken);

        await issues.CreateAsync(IssueBodies.New(project, epic, "Supplier payments"), cancellationToken);
        await issues.CreateAsync(
            IssueBodies.New(project, story, "Import supplier invoices")
                .With("parentKey", "PAY-1")
                .With("assigneeId", milo)
                .With("description", "Finance uploads a CSV of supplier invoices and each row becomes an invoice.")
                .With(
                    "acceptanceCriteria",
                    new[] { "A CSV upload creates one invoice per row", "A row with no amount is reported" }),
            cancellationToken);
        await issues.UpdateAsync(
            "PAY-2",
            new CaseBody().With(
                "acceptanceCriteria",
                new[]
                {
                    new CaseBody().With("text", "A CSV upload creates one invoice per row").With("done", true),
                    new CaseBody().With("text", "A row with no amount is reported").With("done", false),
                }),
            cancellationToken);
        var workflow = await api.Workflows(maraSession).GetAsync(project, cancellationToken);
        await issues.TransitionAsync("PAY-2", workflow.Statuses.Single(status => status.Name == "Refining").Id, cancellationToken);
        await issues.CreateAsync(
            IssueBodies.New(project, subTask, "Add the import endpoint").With("parentKey", "PAY-2").With("stackId", backend),
            cancellationToken);
        await issues.CreateAsync(
            IssueBodies.New(project, story, "Export invoices to accounting").With("parentKey", "PAY-1"), cancellationToken);

        await api.Issues(miloSession).CommentAsync("PAY-2", "Amounts are always in euros.", cancellationToken);
        await LinkPageAsync(maraSession, company, project);
    }

    private async Task LinkPageAsync(string maraSession, Guid company, Guid project)
    {
        var pages = api.DocPages(maraSession);
        var page = await pages.CreateAsync(project, "Invoice CSV format", ["The first row names the columns."], cancellationToken);
        var issueId = await new TrackerProbe(SuiteSetup.Current.OwnerConnectionString).IssueIdAsync(company, "PAY-2", cancellationToken);
        var linked = await pages.LinkRawAsync(
            project,
            page.Id,
            page.Blocks[0].Id,
            new CaseBody().With("sourceType", "ISSUE").With("sourceId", issueId),
            cancellationToken);
        Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.Created), linked.Content);
        await new TrackerProjections(SuiteSetup.Current.App).RefreshDocLinksAsync(company, cancellationToken);
    }
}
