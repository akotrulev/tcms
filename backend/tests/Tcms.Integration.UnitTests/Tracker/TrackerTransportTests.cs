using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.Integration.Tracker;

namespace Tcms.Integration.UnitTests.Tracker;

/// <summary>
/// The Java <c>TrackerTransportTest</c>: what is sent and how the answer is read, through the registered <c>tracker</c> client
/// with a stub where the network is. Nothing here is a claim about a real Jira or Azure DevOps.
/// </summary>
[TestFixture]
public sealed class TrackerTransportTests
{
    private const string JiraIssue =
        """{"id":"10042","key":"CHECKOUT-7","fields":{"summary":"Fix the rounding","status":{"name":"In Progress","statusCategory":{"key":"indeterminate"}}}}""";

    private static readonly Guid Binding = new("da001000-0000-4000-8000-000000000001");

    private StubHandler stub = null!;
    private ServiceProvider provider = null!;
    private AsyncServiceScope scope;

    [SetUp]
    public void SetUp() => Build(allowPrivateHosts: true);

    [TearDown]
    public async Task TearDown()
    {
        await scope.DisposeAsync();
        await provider.DisposeAsync();
        stub.Dispose();
    }

    private void Build(bool allowPrivateHosts)
    {
        stub = new StubHandler();
        provider = IntegrationServices.Build(services =>
        {
            services.Configure<OutboundOptions>(options => options.AllowPrivateHosts = allowPrivateHosts);
            services.AddHttpClient(OutboundHttp.Tracker).ConfigurePrimaryHttpMessageHandler(() => stub);
        });
        scope = provider.CreateAsyncScope();
    }

    private ITrackerPort Port(TrackerProvider tracker) => scope.ServiceProvider.GetRequiredService<TrackerAdapters>().For(tracker);

    private static TrackerBindingTarget Jira(TrackerProvider tracker = TrackerProvider.JIRA_CLOUD) =>
        new(Binding, tracker, "https://acme.atlassian.net", "PAY", BindingConfig.Read("{}"));

    private static TrackerBindingTarget Ado(string config = "{}") =>
        new(Binding, TrackerProvider.AZURE_DEVOPS, "https://dev.azure.com", "acme/payments", BindingConfig.Read(config));

    private static TrackerCredential JiraToken(TrackerProvider tracker = TrackerProvider.JIRA_CLOUD) =>
        new(tracker, "https://acme.atlassian.net", "tester@acme.test", "api-token-value");

    private static TrackerCredential AdoToken() => new(TrackerProvider.AZURE_DEVOPS, "https://dev.azure.com", null, "pat-value");

    private static string Basic(string pair) => "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(pair));

    [Test]
    public async Task Should_ReadTheKeyFromTheAnswer_When_AJiraIssueIsFetchedById()
    {
        stub.Answers(JiraIssue);

        var issue = await Port(TrackerProvider.JIRA_CLOUD).GetAsync(JiraToken(), Jira(), "10042", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests.Single().Url, Is.EqualTo("https://acme.atlassian.net/rest/api/3/issue/10042?fields=summary,status"));
            Assert.That(stub.Requests.Single().Authorization, Is.EqualTo(Basic("tester@acme.test:api-token-value")));
            Assert.That(issue, Is.EqualTo(new TrackerIssue(
                Binding, "10042", "CHECKOUT-7", TrackerProvider.JIRA_CLOUD, TrackerIssueStatusCategory.IN_PROGRESS,
                "In Progress", "Fix the rounding", "https://acme.atlassian.net/browse/CHECKOUT-7")));
        });
    }

    [TestCase("done", TrackerIssueStatusCategory.DONE)]
    [TestCase("brand-new", TrackerIssueStatusCategory.TODO)]
    public async Task Should_SendABearerToTheOlderApi_When_TheTrackerIsJiraDataCenter(string category, TrackerIssueStatusCategory expected)
    {
        stub.Answers($$"""{"id":"10042","key":"PAY-1","fields":{"status":{"statusCategory":{"key":"{{category}}"} } } }""");

        var issue = await Port(TrackerProvider.JIRA_DC)
            .GetAsync(JiraToken(TrackerProvider.JIRA_DC), Jira(TrackerProvider.JIRA_DC), "10042", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests.Single().Url, Does.Contain("/rest/api/2/issue/10042"));
            Assert.That(stub.Requests.Single().Authorization, Is.EqualTo("Bearer api-token-value"));
            Assert.That(issue?.StatusCategory, Is.EqualTo(expected));
        });
    }

    [Test]
    public async Task Should_ReadAsNoIssue_When_JiraRefusesTheFetch()
    {
        stub.Answers("{}", HttpStatusCode.Forbidden);

        Assert.That(await Port(TrackerProvider.JIRA_CLOUD).GetAsync(JiraToken(), Jira(), "10042", CancellationToken.None), Is.Null);
    }

    [TestCase("""{}""", """project = "PAY" AND text ~ "the rounding" ORDER BY updated DESC""")]
    [TestCase("""{"jql":"labels = qa"}""", """(labels = qa) AND text ~ "the rounding" ORDER BY updated DESC""")]
    public async Task Should_QuoteTheTextInsideTheBindingsScope_When_JiraIsSearched(string config, string jql)
    {
        stub.Answers($$"""{"issues":[{{JiraIssue}}]}""");
        var target = Jira() with { Config = BindingConfig.Read(config) };

        var found = await Port(TrackerProvider.JIRA_CLOUD)
            .SearchAsync(JiraToken(), target, "the \"roun\\ding", 20, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(
                Uri.UnescapeDataString(stub.Requests.Single().Url),
                Is.EqualTo($"https://acme.atlassian.net/rest/api/3/search/jql?maxResults=20&fields=summary,status&jql={jql}"));
            Assert.That(found.Single().BindingId, Is.EqualTo(Binding));
        });
    }

    [TestCase(TrackerProvider.JIRA_CLOUD, "\"type\":\"doc\"")]
    [TestCase(TrackerProvider.JIRA_DC, "\"description\":\"a body\"")]
    public async Task Should_SendTheDescriptionAsTheApiTakesIt_When_AJiraIssueIsFiled(TrackerProvider tracker, string description)
    {
        stub.Answers("""{"id":"10042","key":"CHECKOUT-7"}""").Answers(JiraIssue);

        var created = await Port(tracker).CreateAsync(
            JiraToken(tracker), Jira(tracker), new TrackerDraft("Filed", "a body", null, null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests[0].Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(stub.Requests[0].Body, Does.Contain(description).And.Contain("\"issuetype\":{\"name\":\"Bug\"}"));
            Assert.That(created.Key, Is.EqualTo("CHECKOUT-7"));
        });
    }

    [Test]
    public async Task Should_StillAnswerTheFiledIssue_When_ItCannotBeReadBack()
    {
        stub.Answers("""{"id":"10042","key":"PAY-9"}""").Answers("{}", HttpStatusCode.InternalServerError);

        var created = await Port(TrackerProvider.JIRA_CLOUD)
            .CreateAsync(JiraToken(), Jira(), new TrackerDraft("Filed", null, "Task", null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests[0].Body, Does.Contain("\"name\":\"Task\"").And.Not.Contain("description"));
            Assert.That(created, Is.EqualTo(new TrackerIssue(
                Binding, "10042", "PAY-9", TrackerProvider.JIRA_CLOUD, TrackerIssueStatusCategory.TODO, string.Empty, "Filed",
                "https://acme.atlassian.net/browse/PAY-9")));
        });
    }

    [TestCase("", "[no body]")]
    [TestCase("""{"error":"priority is required, got api-token-value"}""", "priority is required, got [redacted]")]
    public void Should_QuoteTheStatusAndWhatItSaid_When_TheTrackerRefuses(string body, string quoted)
    {
        stub.Answers(body, HttpStatusCode.InternalServerError);

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message
                .StartsWith("500 Internal Server Error on GET request for \"https://acme.atlassian.net/[redacted]\": ")
                .And.Message.Contains(quoted));
    }

    [Test]
    public void Should_CutALongBody_When_TheTrackerRefuses()
    {
        stub.Answers(new string('x', 600), HttpStatusCode.BadRequest);

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.EndsWith(new string('x', 500) + "…\""));
    }

    [Test]
    public async Task Should_SendAPatAsBasicWithNoUser_When_AnAzureWorkItemIsFetched()
    {
        stub.Answers("""{"id":42,"fields":{"System.Title":"Rounding","System.State":"Closed"}}""");

        var issue = await Port(TrackerProvider.AZURE_DEVOPS).GetAsync(AdoToken(), Ado(), "42", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests.Single().Authorization, Is.EqualTo(Basic(":pat-value")));
            Assert.That(stub.Requests.Single().Url, Does.StartWith("https://dev.azure.com/acme/_apis/wit/workitems/42?"));
            Assert.That(issue, Is.EqualTo(new TrackerIssue(
                Binding, "42", "42", TrackerProvider.AZURE_DEVOPS, TrackerIssueStatusCategory.DONE, "Closed", "Rounding",
                "https://dev.azure.com/acme/_workitems/edit/42")));
        });
    }

    [Test]
    public async Task Should_QueryIdsAndThenFetchThem_When_AzureDevOpsIsSearched()
    {
        stub.Answers("""{"workItems":[{"id":42},{"id":43}]}""")
            .Answers("""{"value":[{"id":42,"fields":{"System.State":"Active"}},{"id":43,"fields":{"System.State":"New"}}]}""");

        var found = await Port(TrackerProvider.AZURE_DEVOPS)
            .SearchAsync(AdoToken(), Ado(), "round'ing", 20, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests[0].Url, Does.StartWith("https://dev.azure.com/acme/payments/_apis/wit/wiql?"));
            Assert.That(stub.Requests[0].Body, Does.Contain("[System.TeamProject] = @project").And.Contain("rounding"));
            Assert.That(stub.Requests[1].Url, Does.Contain("ids=42,43"));
            Assert.That(
                found.Select(issue => (issue.Id, issue.StatusCategory)),
                Is.EqualTo(new[] { ("42", TrackerIssueStatusCategory.IN_PROGRESS), ("43", TrackerIssueStatusCategory.TODO) }));
        });
    }

    [Test]
    public async Task Should_MakeNoSecondCall_When_TheQueryFindsNothing()
    {
        stub.Answers("""{"workItems":[]}""");

        var found = await Port(TrackerProvider.AZURE_DEVOPS)
            .SearchAsync(AdoToken(), Ado("""{"wiql":"[System.Tags] = 'qa'"}"""), "nothing", 20, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.Empty);
            Assert.That(stub.Requests.Single().Body, Does.Contain("System.Tags"));
        });
    }

    [Test]
    public async Task Should_SendAJsonPatch_When_AnAzureWorkItemIsFiled()
    {
        stub.Answers("""{"id":44,"fields":{"System.Title":"Filed","System.State":"New"}}""");

        var created = await Port(TrackerProvider.AZURE_DEVOPS).CreateAsync(
            AdoToken(), Ado(), new TrackerDraft("Filed", "a body", null, "acme\\qa"), CancellationToken.None);

        var sent = stub.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(sent.Url, Does.Contain("/acme/payments/_apis/wit/workitems/$Bug?"));
            Assert.That(sent.ContentType, Is.EqualTo("application/json-patch+json"));
            Assert.That(sent.Body, Does.Contain("/fields/System.Description").And.Contain("/fields/System.AreaPath"));
            Assert.That(created.Id, Is.EqualTo("44"));
        });
    }

    [Test]
    public async Task Should_TakeTheTypeFromTheBinding_When_TheDraftNamesNone()
    {
        stub.Answers("""{"id":44}""");

        await Port(TrackerProvider.AZURE_DEVOPS).CreateAsync(
            AdoToken(), Ado("""{"workItemType":"Issue"}"""), new TrackerDraft("Filed", null, null, " "), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stub.Requests.Single().Url, Does.Contain("/$Issue?"));
            Assert.That(stub.Requests.Single().Body, Does.Not.Contain("AreaPath").And.Not.Contain("Description"));
        });
    }

    [Test]
    public async Task Should_AskForOneProject_When_AnAzureTokenIsVerified()
    {
        stub.Answers("""{"value":[]}""");

        await Port(TrackerProvider.AZURE_DEVOPS).VerifyAsync(AdoToken(), CancellationToken.None);

        Assert.That(stub.Requests.Single().Url, Is.EqualTo("https://dev.azure.com/_apis/projects?api-version=7.1&$top=1"));
    }

    [Test]
    public async Task Should_NeverReachTheTransport_When_TheGuardRefuses()
    {
        await TearDown();
        Build(allowPrivateHosts: false);
        var target = Jira() with { BaseUrl = "http://acme.atlassian.net" };

        var refusal = Assert.ThrowsAsync<TrackerUnavailableException>(
            () => Port(TrackerProvider.JIRA_CLOUD).SearchAsync(JiraToken(), target, "secret", 20, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(refusal?.Message, Is.EqualTo("This instance will not connect to acme.atlassian.net (NOT_HTTPS)."));
            Assert.That(stub.Requests, Is.Empty);
        });
    }

    [TestCase("https://10.0.0.1", "10.0.0.1 (PRIVATE_DESTINATION)")]
    [TestCase("https://", "that address (MALFORMED)")]
    public async Task Should_SayWhichRule_When_TheGuardRefuses(string baseUrl, string said)
    {
        await TearDown();
        Build(allowPrivateHosts: false);

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken() with { BaseUrl = baseUrl }, CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.Contains(said));
    }

    [Test]
    public void Should_Refuse_When_TheAnswerIsOverOneMebibyte()
    {
        stub.Answers(() => new HttpResponseMessage { Content = new ByteArrayContent(new byte[(1024 * 1024) + 1]) });

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.Contains("larger than this product will read"));
    }

    [Test]
    public void Should_Refuse_When_TheAnswerIsNotJson()
    {
        stub.Answers("<html>sign in</html>");

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.Contains("not JSON"));
    }

    [Test]
    public void Should_AcceptIt_When_TheAnswerHasNoBody()
    {
        stub.Answers(string.Empty);

        Assert.That(() => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None), Throws.Nothing);
    }

    [Test]
    public void Should_RedactTheMessage_When_TheTransportFails()
    {
        stub.Answers(() => throw new HttpRequestException("refused api-token-value at https://acme.atlassian.net/rest/api/3/myself"));

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>()
                .With.Message.EqualTo("refused [redacted] at https://acme.atlassian.net/[redacted]"));
    }

    [Test]
    public void Should_CallItATimeout_When_TheCallIsCancelledByTheClientAndNotTheCaller()
    {
        stub.Answers(() => throw new TaskCanceledException());

        Assert.That(
            () => Port(TrackerProvider.JIRA_CLOUD).VerifyAsync(JiraToken(), CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.Contains("did not answer in time"));
    }

    [Test]
    public void Should_NeverShowTheSecret_When_ACredentialIsPrinted() =>
        Assert.That(JiraToken().ToString(), Does.Not.Contain("api-token-value").And.Not.Contain("tester@"));
}
