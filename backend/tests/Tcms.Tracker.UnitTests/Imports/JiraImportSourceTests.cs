using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>
/// Ports the Java <c>JiraImportSourceTest</c>. The site is a public address literal, so the guard decides without a lookup.
/// Every document is one this repository wrote: the source stays unverified against a real Jira.
/// </summary>
[TestFixture]
public sealed class JiraImportSourceTests
{
    private const string Site = "https://203.0.113.7/";

    private const string Projects = """
        {"values": [{"key": "PROJ", "name": "Northwind Storefront", "insight": {"totalIssueCount": 1482}}]}
        """;

    /// <summary><c>customfield_10016</c> is filled on one issue and <c>customfield_10099</c> on none.</summary>
    private const string Catalogue = """
        [
          {"id": "summary", "name": "Summary", "custom": false, "schema": {"type": "string"}},
          {"id": "customfield_10016", "name": "Story Points", "custom": true, "schema": {"type": "number"}},
          {"id": "customfield_10099", "name": "Squad", "custom": true, "schema": {"type": "option"}}
        ]
        """;

    private const string FirstPage = """
        {"nextPageToken": "more", "isLast": false, "issues": [
          {"key": "PROJ-1", "changelog": {"total": 5}, "fields": {
             "summary": "First issue",
             "description": "As read from the source.",
             "created": "2026-01-01T00:00:00.000+0000",
             "issuetype": {"name": "Story", "subtask": false},
             "status": {"name": "Backlog", "statusCategory": {"key": "new"}},
             "labels": ["imported"],
             "fixVersions": [{"name": "1.4.0", "released": false}],
             "customfield_10016": 8,
             "customfield_10099": null,
             "comment": {"comments": [
               {"author": {"displayName": "Someone Else", "emailAddress": "someone@northwind.test"},
                "body": "A comment the import keeps.",
                "created": "2026-01-02T00:00:00.000+0000"}
             ]}
          }}
        ]}
        """;

    /// <summary>A v3 document description, the epic link and both sprint shapes, on the second page.</summary>
    private const string LastPage = """
        {"isLast": true, "issues": [
          {"key": "PROJ-2", "changelog": {"total": 4}, "fields": {
             "summary": "Second issue",
             "created": "yesterday",
             "issuetype": {"name": "Story", "subtask": false},
             "status": {"name": "In Review", "statusCategory": {"key": "indeterminate"}},
             "description": {"type": "doc", "content": [
               {"type": "paragraph", "content": [{"type": "text", "text": "One."}]},
               {"type": "paragraph", "content": [{"type": "text", "text": "Two."}]}
             ]},
             "parent": {"key": "PROJ-1"},
             "customfield_10014": "PROJ-9",
             "customfield_10020": [
               {"boardId": 3, "name": "Sprint 4"},
               "com.atlassian.greenhopper.Sprint@1[id=7,name=Sprint 5,state=CLOSED]"
             ],
             "labels": [],
             "fixVersions": [],
             "customfield_10099": [],
             "comment": {"comments": []}
          }}
        ]}
        """;

    private SourceUnderTest under = null!;

    [SetUp]
    public void Bind() => under = new SourceUnderTest();

    [TearDown]
    public void Unbind() => under.Dispose();

    private IImportSource Jira => under.For(ImportProvider.JIRA_CLOUD);

    private static ImportConnection Cloud(string site = Site) => new("ops@northwind.test", "secret", ImportProvider.JIRA_CLOUD, site);

    private static ImportConnection DataCentre() => new(null, "secret", ImportProvider.JIRA_DATA_CENTER, Site);

    private async Task<SourceProjectSnapshot> SnapshotAsync()
    {
        under.Stub
            .Answers("/rest/api/3/field", Catalogue)
            .Answers("nextPageToken=more", LastPage)
            .Answers("/search/jql", FirstPage);
        return await Jira.SnapshotAsync(Cloud(), "PROJ", static _ => { }, CancellationToken.None);
    }

    [Test]
    public void Should_BeOneSource_When_EitherHostingIsAsked() =>
        Assert.That(under.For(ImportProvider.JIRA_DATA_CENTER), Is.SameAs(Jira));

    [Test]
    public async Task Should_SendBasicEmailAndToken_When_TheHostingIsCloud()
    {
        under.Stub.Answers("/rest/api/3/project/search", Projects);

        await Jira.ProjectsAsync(Cloud(), CancellationToken.None);

        var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes("ops@northwind.test:secret"));
        Assert.That(under.Stub.Requests.Single().Authorization, Is.EqualTo($"Basic {expected}"));
    }

    [Test]
    public async Task Should_SendABearerTokenToVersionTwo_When_TheHostingIsDataCentre()
    {
        under.Stub.Answers("/rest/api/2/project/search", Projects);

        await Jira.ProjectsAsync(DataCentre(), CancellationToken.None);

        Assert.That(under.Stub.Requests.Single().Authorization, Is.EqualTo("Bearer secret"));
    }

    [Test]
    public async Task Should_ReadKeyNameAndCount_When_ProjectsAreListed()
    {
        under.Stub.Answers("/project/search", Projects);

        var listed = await Jira.ProjectsAsync(Cloud(), CancellationToken.None);

        Assert.That(listed.Single(), Is.EqualTo(new Tcms.Tracker.Imports.SourceProject("PROJ", "Northwind Storefront", 1482)));
    }

    [Test]
    public async Task Should_UnionTheStatusNamesOfEveryType_When_TheWorkflowIsRead()
    {
        under.Stub.Answers("/rest/api/3/project/PROJ/statuses", """
            [{"name": "Story", "statuses": [{"name": "Backlog"}, {"name": "Done"}]},
             {"name": "Bug", "statuses": [{"name": "Done"}, {"name": "Triage"}, {"name": " "}]}]
            """);

        var names = await Jira.StatusNamesAsync(Cloud(), "PROJ", CancellationToken.None);

        Assert.That(names, Is.EqualTo(new[] { "Backlog", "Done", "Triage" }));
    }

    [Test]
    public async Task Should_ReadTheCatalogueOnceAndEveryPage_When_ASnapshotIsTaken()
    {
        var progress = new List<int>();
        under.Stub
            .Answers("/rest/api/3/field", Catalogue)
            .Answers("nextPageToken=more", LastPage)
            .Answers("/search/jql", FirstPage);

        var snapshot = await Jira.SnapshotAsync(Cloud(), "PR\"OJ", progress.Add, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(under.Stub.Requests, Has.Count.EqualTo(3));
            Assert.That(under.Stub.Requests[0].Url, Does.EndWith("/rest/api/3/field"));
            Assert.That(under.Stub.Requests[1].Url, Does.Contain("maxResults=50&fields=%2Anavigable&expand=changelog&jql="));
            Assert.That(
                Uri.UnescapeDataString(under.Stub.Requests[1].Url),
                Does.EndWith("jql=project = \"PROJ\" ORDER BY created ASC"));
            Assert.That(progress, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(snapshot.Issues.Select(issue => (issue.Key, issue.RankPosition)), Is.EqualTo(new[] { ("PROJ-1", 0), ("PROJ-2", 1) }));
            Assert.That(snapshot.Statuses, Is.EqualTo(new[] { new SourceStatus("Backlog", "new", 1), new SourceStatus("In Review", "indeterminate", 1) }));
            Assert.That(snapshot.Types, Is.EqualTo(new[] { new SourceType("Story", false, 2) }));
            Assert.That(snapshot.Versions, Is.EqualTo(new[] { new SourceVersion("1.4.0", false) }));
            Assert.That(snapshot.HistoryEntryCount, Is.EqualTo(9));
        });
    }

    [Test]
    public async Task Should_ReportOnlyFilledFields_When_OthersHoldNothing()
    {
        var snapshot = await SnapshotAsync();

        // customfield_10014 and 10020 hold values the catalogue cannot name, so they are no row.
        Assert.That(snapshot.Fields, Is.EqualTo(new[] { new SourceField("Story Points", "number", true, 1) }));
    }

    [Test]
    public async Task Should_KeepAuthorAndTime_When_AnIssueCarriesAComment()
    {
        var snapshot = await SnapshotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Issues[0].Comments.Single(), Is.EqualTo(new SourceComment(
                "Someone Else", "someone@northwind.test", "A comment the import keeps.",
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero))));
            Assert.That(snapshot.People, Is.EqualTo(new[] { new SourcePerson("Someone Else", "someone@northwind.test") }));
        });
    }

    [Test]
    public async Task Should_ReadTheDocumentParentEpicAndSprints_When_TheIssueIsVersionThree()
    {
        var issue = (await SnapshotAsync()).Issues[1];

        Assert.Multiple(() =>
        {
            Assert.That(issue.Description, Is.EqualTo("One.\nTwo."));
            Assert.That(issue.ParentKey, Is.EqualTo("PROJ-1"));
            Assert.That(issue.EpicKey, Is.EqualTo("PROJ-9"));
            Assert.That(issue.SprintNames, Is.EqualTo(new[] { "Sprint 4", "Sprint 5" }));
            Assert.That(issue.CreatedAt, Is.Null, "an unreadable date is not an invented one");
        });
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Redirect)]
    public void Should_BeOneExceptionThatQuotesNothing_When_TheSiteDoesNotAnswer200(HttpStatusCode status)
    {
        under.Stub.Answers("/project/search", "{}", status);

        Assert.That(
            () => Jira.ProjectsAsync(Cloud(), CancellationToken.None),
            Throws.TypeOf<ImportSourceUnavailableException>()
                .With.Message.EqualTo("The source system did not answer as expected."));
    }

    [Test]
    public void Should_SayTheAnswerWasNotJson_When_ALoginPageAnswers()
    {
        under.Stub.Answers("/project/search", "<html>Sign in</html>");

        Assert.That(
            () => Jira.ProjectsAsync(Cloud(), CancellationToken.None),
            Throws.TypeOf<ImportSourceUnavailableException>().With.Message.Contains("was not JSON"));
    }

    [Test]
    public void Should_RefuseTheAnswer_When_ItIsOverTheCap()
    {
        under.Stub.Answers("/project/search", new string(' ', ImportHttp.MaxResponseBytes + 1));

        Assert.That(
            () => Jira.ProjectsAsync(Cloud(), CancellationToken.None),
            Throws.TypeOf<ImportSourceUnavailableException>().With.Message.Contains("larger than this product will read"));
    }

    [Test]
    public void Should_BeUnavailable_When_TheSiteTimesOut()
    {
        under.Stub.Answers("/project/search", () => throw new TaskCanceledException("timed out"));

        Assert.That(
            () => Jira.ProjectsAsync(Cloud(), CancellationToken.None),
            Throws.TypeOf<ImportSourceUnavailableException>());
    }

    [Test]
    public void Should_SendNothing_When_TheSiteIsInsideThisNetwork()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                () => Jira.ProjectsAsync(Cloud("https://localhost"), CancellationToken.None),
                Throws.TypeOf<ImportUrlRefusedException>());
            Assert.That(under.Stub.Requests, Is.Empty);
        });
    }
}
