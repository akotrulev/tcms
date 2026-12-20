using System.Net;
using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>
/// Ports the Java <c>AzureDevOpsImportSourceTest</c>. The site is a public address literal, so the guard decides without a
/// lookup. Every document is one this repository wrote: the source stays unverified against a real organization.
/// </summary>
[TestFixture]
public sealed class AzureDevOpsImportSourceTests
{
    private const string Site = "https://203.0.113.7/northwind";

    private const string Project = "Storefront";

    private const string ProjectList = """
        {"count": 1, "value": [{"id": "9f2c", "name": "Storefront", "state": "wellFormed"}]}
        """;

    private const string WorkItemTypes = """
        {"value": [{"name": "Bug"}, {"name": "Task"}, {"name": "User Story"}]}
        """;

    private const string BugStates = """{"value": [{"name": "New"}, {"name": "Active"}, {"name": "Resolved"}]}""";

    private const string TaskStates = """{"value": [{"name": "New"}, {"name": "Active"}, {"name": "Closed"}]}""";

    private const string Wiql = """{"queryType": "flat", "workItems": [{"id": 4811}, {"id": 4812}, {"id": 4813}, {"id": 4814}]}""";

    private const string Catalogue = """
        {"value": [
          {"referenceName": "System.Title", "name": "Title", "type": "string"},
          {"referenceName": "System.State", "name": "State", "type": "string"},
          {"referenceName": "System.Rev", "name": "Rev", "type": "integer"},
          {"referenceName": "System.CommentCount", "name": "Comment Count", "type": "integer"},
          {"referenceName": "System.IterationPath", "name": "Iteration Path", "type": "treePath"},
          {"referenceName": "System.AreaPath", "name": "Area Path", "type": "treePath"},
          {"referenceName": "System.BoardColumn", "name": "Board Column", "type": "string"},
          {"referenceName": "Microsoft.VSTS.Scheduling.StoryPoints", "name": "Story Points", "type": "double"},
          {"referenceName": "Custom.Squad", "name": "Squad", "type": "string"},
          {"referenceName": "Custom.Unused", "name": "Unused", "type": "string"}
        ]}
        """;

    /// <summary>4812 answers before 4811; 4814 was deleted since the query and is omitted.</summary>
    private const string Batch = """
        {"value": [
          {"id": 4812, "fields": {
             "System.Title": "Second work item", "System.WorkItemType": "Bug", "System.State": "Active",
             "System.Reason": "Approved", "System.Rev": 4, "System.CommentCount": 0, "System.Parent": 4811,
             "System.CreatedDate": "2026-01-03T00:00:00.87Z",
             "System.CreatedBy": {"displayName": "Nobody Disclosed", "uniqueName": "NORTHWIND\\nobody"},
             "System.AreaPath": "Storefront\\Payments", "System.IterationPath": "Storefront\\Release 1\\Sprint 4",
             "System.BoardColumn": "Doing", "System.AreaLevel1": "Storefront", "Custom.Unused": ""}},
          {"id": 4811, "fields": {
             "System.Title": "First work item",
             "System.Description": "<div>As read from <b>the source</b>.</div>",
             "System.WorkItemType": "Feature", "System.State": "New", "System.Rev": 3, "System.CommentCount": 1,
             "System.Tags": "imported; migration", "System.CreatedDate": "2026-01-01T00:00:00.0000000Z",
             "System.CreatedBy": {"displayName": "A Developer", "uniqueName": "dev@northwind.test"},
             "System.AssignedTo": {"displayName": "A Developer", "uniqueName": "dev@northwind.test"},
             "System.AreaPath": "Storefront", "System.IterationPath": "Storefront",
             "Microsoft.VSTS.Scheduling.StoryPoints": 8, "Custom.Squad": "Payments"}},
          {"id": 4813,
           "relations": [
             {"rel": "System.LinkTypes.Hierarchy-Reverse", "url": "https://203.0.113.7/northwind/_apis/wit/workItems/4812"},
             {"rel": "System.LinkTypes.Hierarchy-Forward", "url": "https://203.0.113.7/northwind/_apis/wit/workItems/9999"}
           ],
           "fields": {
             "System.Title": "Third work item", "System.WorkItemType": "Task", "System.State": "Closed", "System.Rev": 2,
             "System.CommentCount": 0, "System.CreatedDate": "2026-01-04T00:00:00Z",
             "System.AreaPath": "Storefront", "System.IterationPath": "Storefront"}},
          null
        ]}
        """;

    private const string Comments = """
        {"comments": [{"id": 1, "text": "<div>A comment the import keeps.</div>",
          "createdDate": "2026-01-02T00:00:00.0000000Z",
          "createdBy": {"displayName": "Someone Else", "uniqueName": "someone@northwind.test"}}]}
        """;

    private SourceUnderTest under = null!;

    [SetUp]
    public void Bind() => under = new SourceUnderTest();

    [TearDown]
    public void Unbind() => under.Dispose();

    private IImportSource Ado => under.For(ImportProvider.AZURE_DEVOPS);

    private static ImportConnection Connection(string site = Site) => new(null, "secret", ImportProvider.AZURE_DEVOPS, site);

    private void AnswerTheSnapshot()
    {
        under.Stub
            .Answers("/_apis/wit/wiql", Wiql)
            .Answers("/_apis/wit/fields", Catalogue)
            .Answers("/_apis/wit/workitems?ids=4811,4812,4813,4814", Batch)
            .Answers("workItems/4811/comments", Comments)
            .Answers("workItems/4811/revisions", """{"count": 3}""")
            .Answers("workItems/4812/revisions", """{"count": 4}""")
            .Answers("workItems/4813/revisions", """{"count": 2}""");
    }

    private async Task<SourceProjectSnapshot> SnapshotAsync()
    {
        AnswerTheSnapshot();
        return await Ado.SnapshotAsync(Connection(), Project, static _ => { }, CancellationToken.None);
    }

    [Test]
    public void Should_ClaimOneProvider_When_Asked() =>
        Assert.That(
            Enum.GetValues<ImportProvider>().Where(Ado.Supports),
            Is.EqualTo(new[] { ImportProvider.AZURE_DEVOPS }));

    [Test]
    public async Task Should_SendBasicWithAnEmptyUserName_When_Authenticating()
    {
        under.Stub.Answers("/_apis/projects", ProjectList);

        await Ado.ProjectsAsync(Connection(), CancellationToken.None);

        // base64(":secret"), pinned to the byte: no user half, a leading colon, the token as the password.
        Assert.That(under.Stub.Requests.Single().Authorization, Is.EqualTo("Basic OnNlY3JldA=="));
    }

    [Test]
    public async Task Should_UseTheNameAsTheKeyAndDiscloseNoCount_When_ProjectsAreListed()
    {
        under.Stub.Answers("/_apis/projects", ProjectList);

        var listed = await Ado.ProjectsAsync(Connection(), CancellationToken.None);

        Assert.That(listed.Single(), Is.EqualTo(new Tcms.Tracker.Imports.SourceProject("Storefront", "Storefront", 0)));
    }

    [Test]
    public async Task Should_UnionEveryTypesStates_When_StatusNamesAreAsked()
    {
        under.Stub
            .Answers("/_apis/wit/workitemtypes?", WorkItemTypes)
            .Answers("workitemtypes/Bug/states", BugStates)
            .Answers("workitemtypes/Task/states", TaskStates)
            .Answers("workitemtypes/User%20Story/states", TaskStates);

        var names = await Ado.StatusNamesAsync(Connection(), Project, CancellationToken.None);

        Assert.That(names, Is.EqualTo(new[] { "New", "Active", "Resolved", "Closed" }));
    }

    [Test]
    public async Task Should_QueryIdsThenABatchInTheQuerysOrder_When_ASnapshotIsTaken()
    {
        var snapshot = await SnapshotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { "4811", "4812", "4813" }));
            Assert.That(under.Stub.Requests[0].Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(under.Stub.Requests[0].Url, Does.EndWith("/northwind/Storefront/_apis/wit/wiql?api-version=7.1&$top=100000"));
            Assert.That(under.Stub.Requests[0].Body, Does.Contain("[System.TeamProject] = \\u0027Storefront\\u0027"));
            Assert.That(under.Stub.Requests[2].Url, Does.EndWith("&$expand=all&errorPolicy=omit&api-version=7.1"));
        });
    }

    [Test]
    public async Task Should_AskForCommentsOnlyWhereThereAreSome_When_ASnapshotIsTaken()
    {
        var snapshot = await SnapshotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(under.Stub.Requests.Count(sent => sent.Url.Contains("/comments", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(snapshot.Issues[0].Comments.Single().Body, Is.EqualTo("A comment the import keeps."));
            Assert.That(snapshot.Issues[0].Comments.Single().AuthorEmail, Is.EqualTo("someone@northwind.test"));
            Assert.That(snapshot.Issues[1].Comments, Is.Empty);
            Assert.That(snapshot.HistoryEntryCount, Is.EqualTo(9));
        });
    }

    [Test]
    public async Task Should_ReadTypesByLevelSprintsAndParents_When_ASnapshotIsTaken()
    {
        var snapshot = await SnapshotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(
                snapshot.Types.Select(type => (type.Name, type.Subtask)),
                Is.EqualTo(new[] { ("Feature", false), ("Bug", false), ("Task", true) }));
            Assert.That(snapshot.Issues[0].SprintNames, Is.Empty, "the project's root is no sprint");
            Assert.That(snapshot.Issues[1].SprintNames, Is.EqualTo(new[] { "Sprint 4" }));
            Assert.That(snapshot.Issues[1].ParentKey, Is.EqualTo("4811"), "System.Parent");
            Assert.That(snapshot.Issues[2].ParentKey, Is.EqualTo("4812"), "the reverse hierarchy link");
            Assert.That(snapshot.Issues[0].ParentKey, Is.Null);
            Assert.That(snapshot.Issues[0].EpicKey, Is.Null);
            Assert.That(snapshot.Issues[0].Description, Is.EqualTo("As read from the source."));
            Assert.That(snapshot.Issues[0].Labels, Is.EqualTo(new[] { "imported", "migration" }));
            Assert.That(snapshot.Versions, Is.Empty);
        });
    }

    [Test]
    public async Task Should_ReportLossesAndNotBookkeeping_When_FieldsAreCounted()
    {
        var snapshot = await SnapshotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(
                snapshot.Fields.Select(field => field.Name),
                Is.EquivalentTo(new[] { "Story Points", "Iteration Path", "Area Path", "Board Column", "Squad" }));
            Assert.That(snapshot.Fields.Single(field => field.Name == "Squad").Custom, Is.True);
            Assert.That(snapshot.Fields.Single(field => field.Name == "Story Points"), Is.EqualTo(new SourceField("Story Points", "double", false, 1)));
        });
    }

    [Test]
    public async Task Should_MatchPeopleOnlyOnAnAddress_When_AUniqueNameIsADomainAccount()
    {
        var snapshot = await SnapshotAsync();

        Assert.That(snapshot.People, Is.EquivalentTo(new[]
        {
            new SourcePerson("Someone Else", "someone@northwind.test"),
            new SourcePerson("A Developer", "dev@northwind.test"),
            new SourcePerson("Nobody Disclosed", null),
        }));
    }

    [Test]
    public async Task Should_LeaveTheTotalShort_When_ARevisionCountCannotBeRead()
    {
        under.Stub.Answers("workItems/4812/revisions", "{}", HttpStatusCode.NotFound);

        var snapshot = await SnapshotAsync();

        Assert.That((snapshot.Issues.Count, snapshot.HistoryEntryCount), Is.EqualTo((3, 5)));
    }

    [Test]
    public void Should_BeOneException_When_TheOrganizationAnswers500()
    {
        under.Stub.Answers("/_apis/projects", "{}", HttpStatusCode.InternalServerError);

        Assert.That(
            () => Ado.ProjectsAsync(Connection(), CancellationToken.None),
            Throws.TypeOf<ImportSourceUnavailableException>().With.Message.Not.Contain("secret"));
    }

    [Test]
    public void Should_SendNothing_When_TheSiteIsInsideThisNetwork()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                () => Ado.ProjectsAsync(Connection("https://localhost/northwind"), CancellationToken.None),
                Throws.TypeOf<ImportUrlRefusedException>());
            Assert.That(under.Stub.Requests, Is.Empty);
        });
    }
}
