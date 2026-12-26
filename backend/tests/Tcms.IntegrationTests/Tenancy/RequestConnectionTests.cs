using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// An authenticated request keeps one pooled connection for its queries (<see cref="RequestConnection"/>): it opens no more
/// for many queries than for few, holds none while it waits on anything but the database, and needs no second one while it
/// holds the first. The pools here are tiny, so a connection held where it must not be is a timeout and not a slow test.
/// </summary>
[TestFixture]
[OwnDatabase]
public sealed class RequestConnectionTests : InProcessTest
{
    /// <summary>
    /// Long enough for a queue of requests on a busy machine: 40 on one connection took more than 5 seconds once. A connection
    /// that never comes back still times out.
    /// </summary>
    private const int PoolTimeoutSeconds = 30;

    /// <summary>One for authentication's own scope, one for the request.</summary>
    private const int ConnectionsOfASessionRequest = 2;

    [Test]
    public async Task Should_OpenAsManyConnections_When_ARequestRunsManyQueriesAsFew()
    {
        var world = await new CaseDetailSeeder(Seed).SeedAsync(Cancellation);
        var token = await SessionAsync(App, world.Lead, world.Acme);
        using var client = ApiClient.ForHost(App);
        using var counter = new StatementCounter(client.TraceId);

        await client.Me(token).GetAsync(HttpStatusCode.OK, Cancellation);
        var (few, fewQueries) = (counter.ConnectionsOpened, counter.Queries.Count);
        counter.Reset();
        var detail = await client.Cases(token).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(detail.StatusCode, Is.EqualTo(HttpStatusCode.OK), detail.Content);
        Assert.Multiple(() =>
        {
            Assert.That(counter.Queries, Has.Count.GreaterThan(fewQueries), "the detail is the query-heavy one");
            Assert.That(few, Is.EqualTo(ConnectionsOfASessionRequest), "connections of /me");
            Assert.That(counter.ConnectionsOpened, Is.EqualTo(ConnectionsOfASessionRequest), "connections of the case detail");
        });
    }

    [Test]
    public async Task Should_OpenNoConnection_When_ARequestIsAnonymous()
    {
        using var client = ApiClient.ForHost(App);
        using var counter = new StatementCounter(client.TraceId);

        var response = await client.Projects(string.Empty).ListRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        Assert.That(counter.ConnectionsOpened, Is.Zero);
    }

    [Test]
    public async Task Should_ReadOnlyTheirOwnRows_When_TwoCompaniesShareOneConnection()
    {
        await using var host = OnAPoolOf(1);
        var acme = await CompanyAsync("Acme", "RCACM");
        var umbra = await CompanyAsync("Umbra", "RCUMB");
        var acmeToken = await SessionAsync(host, acme.Admin, acme.Id);
        var umbraToken = await SessionAsync(host, umbra.Admin, umbra.Id);
        using var client = ApiClient.ForHost(host);

        var answers = await Task.WhenAll(Enumerable.Range(0, 40).Select(async turn =>
            (Turn: turn, Seen: await client.Projects(turn % 2 == 0 ? acmeToken : umbraToken).ListAsync(Cancellation))));

        Assert.That(
            answers.Select(answer => string.Join(",", answer.Seen.Select(project => project.Id))),
            Is.EqualTo(answers.Select(answer => (answer.Turn % 2 == 0 ? acme.Project : umbra.Project).ToString())));
    }

    [Test]
    public async Task Should_AnswerEveryRequest_When_MoreArriveThanThePoolHolds()
    {
        await using var host = OnAPoolOf(2);
        var world = await new CaseDetailSeeder(Seed).SeedAsync(Cancellation);
        var token = await SessionAsync(host, world.Lead, world.Acme);
        using var client = ApiClient.ForHost(host);

        var answers = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => client.Cases(token).GetRawAsync(world.Banking, world.Cases["full"], Cancellation)));

        Assert.That(answers.Select(answer => answer.StatusCode), Has.All.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Should_AnswerEveryRequest_When_EachNeedsASecondConnection()
    {
        await using var host = OnAPoolOf(1);
        var operatorId = await Seed.AccountAsync($"rc-{Ids.NewId():N}@seed.example.test", "R. Operator", null, Cancellation);
        await Seed.InstanceAdminAsync(operatorId, Cancellation);
        var company = await CompanyAsync("Stored", "RCSTO");
        var token = await SessionAsync(host, operatorId, company.Id);
        using var client = ApiClient.ForHost(host);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => client.StorageUsage(token).InstanceRawAsync(Cancellation)));

        Assert.That(answers.Select(answer => answer.StatusCode), Has.All.EqualTo(HttpStatusCode.OK), answers[0].Content);
    }

    [Test]
    public async Task Should_ReturnTheConnection_When_ARequestFailsAfterAQuery()
    {
        var trap = new CommandTrap();
        await using var host = OnAPoolOf(1, Trapping(trap));
        var company = await CompanyAsync("Failing", "RCFAI");
        var token = await SessionAsync(host, company.Admin, company.Id);
        using var client = ApiClient.ForHost(host);
        trap.Arm("FROM project ", _ => throw new InvalidOperationException("The trap."));

        var failed = await client.Projects(token).ListRawAsync(Cancellation);
        var next = await client.Projects(token).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(failed.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError), failed.Content);
            Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.OK), next.Content);
        });
    }

    [Test]
    public async Task Should_ReturnTheConnection_When_ARequestIsCancelled()
    {
        var trap = new CommandTrap();
        await using var host = OnAPoolOf(1, Trapping(trap));
        var company = await CompanyAsync("Cancelling", "RCCAN");
        var token = await SessionAsync(host, company.Admin, company.Id);
        using var client = ApiClient.ForHost(host);
        using var abandon = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        trap.Arm("FROM project ", async request =>
        {
            request.Register(() => cancelled.TrySetResult());
            reached.SetResult();
            await new TaskCompletionSource().Task.WaitAsync(request);
        });

        var abandoned = client.Projects(token).ListRawAsync(abandon.Token);
        await Task.WhenAny(reached.Task, abandoned);
        Assert.That(reached.Task.IsCompletedSuccessfully, "the request reached the trap");
        await abandon.CancelAsync();
        await cancelled.Task.WaitAsync(Cancellation);
        await abandoned;
        var next = await client.Projects(token).ListRawAsync(Cancellation);

        Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.OK), next.Content);
    }

    [Test]
    public async Task Should_HoldNoConnection_When_AnOutboundCallIsPending()
    {
        using var tracker = new HeldHandler();
        await using var host = OnAPoolOf(1, builder =>
        {
            builder.UseSetting("Tcms:Integration:Outbound:AllowPrivateHosts", "true");
            builder.ConfigureTestServices(services =>
                services.AddHttpClient("tracker").AddHttpMessageHandler(() => tracker));
        });
        var company = await CompanyAsync("Calling", "RCCAL");
        var token = await SessionAsync(host, company.Admin, company.Id);
        using var client = ApiClient.ForHost(host);
        var connected = await client.TrackerIdentities(token).ConnectRawAsync(IntegrationBodies.Identity(), Cancellation);
        Assert.That(connected.StatusCode, Is.EqualTo(HttpStatusCode.Created), connected.Content);

        var testing = client.TrackerIdentities(token)
            .TestRawAsync(ApiClient.Deserialize<TrackerIdentity>(connected).Id, Cancellation);
        var reached = tracker.WaitUntilReachedAsync(Cancellation);
        await Task.WhenAny(reached, testing);
        Assert.That(reached.IsCompletedSuccessfully, "the call reached the tracker");
        var meanwhile = await client.Projects(token).ListRawAsync(Cancellation);
        tracker.Answer();
        var tested = await testing;

        Assert.Multiple(() =>
        {
            Assert.That(meanwhile.StatusCode, Is.EqualTo(HttpStatusCode.OK), meanwhile.Content);
            Assert.That(tested.StatusCode, Is.EqualTo(HttpStatusCode.OK), tested.Content);
        });
    }

    [Test]
    public async Task Should_HoldNoConnection_When_AnUploadBodyIsStillArriving()
    {
        await using var host = OnAPoolOf(1, builder => builder.ConfigureTestServices(services =>
        {
            services.AddHttpContextAccessor();
            services.RemoveAll<IDiskSpace>();
            services.AddSingleton<QueryingDiskSpace>();
            services.AddSingleton<IDiskSpace>(provider => provider.GetRequiredService<QueryingDiskSpace>());
        }));
        var world = await new CaseAttachmentSeeder(Seed).SeedAsync(Cancellation);
        var token = await SessionAsync(host, world.Crew.Engineer, world.Crew.Acme);
        using var client = ApiClient.ForHost(host);
        using var http = host.Server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var content = new HeldContent(OneFileForm("notes.txt", new byte[64 * 1024]), "multipart/form-data; boundary=rc");

        var uploading = http.PostAsync(AttachmentsOf(world), content, Cancellation);
        var asked = host.Services.GetRequiredService<QueryingDiskSpace>().WaitUntilAskedAsync(Cancellation);
        await Task.WhenAny(asked, uploading);
        Assert.That(asked.IsCompletedSuccessfully, "the filter queried before the body was read");
        var meanwhile = await client.Projects(token).ListRawAsync(Cancellation);
        content.SendTheRest();
        using var uploaded = await uploading;

        Assert.Multiple(() =>
        {
            Assert.That(meanwhile.StatusCode, Is.EqualTo(HttpStatusCode.OK), meanwhile.Content);
            Assert.That(uploaded.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        });
    }

    [Test]
    public async Task Should_HoldNoConnection_When_ADownloadIsNotBeingRead()
    {
        await using var host = OnAPoolOf(1);
        var world = await new CaseAttachmentSeeder(Seed).SeedAsync(Cancellation);
        var token = await SessionAsync(host, world.Crew.Engineer, world.Crew.Acme);
        using var client = ApiClient.ForHost(host);
        var file = await client.Cases(token).AttachBytesRawAsync(
            world.Crew.Banking, world.CaseA, "big.bin", "application/octet-stream", new byte[4 * 1024 * 1024], Cancellation);
        Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.Created), file.Content);
        using var http = host.Server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var unread = await http.GetAsync(
            new Uri(ApiClient.Deserialize<Attachment>(file).Url, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead,
            Cancellation);
        var meanwhile = await client.Projects(token).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unread.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(meanwhile.StatusCode, Is.EqualTo(HttpStatusCode.OK), meanwhile.Content);
        });
    }

    private TcmsAppFactory OnAPoolOf(int connections, Action<IWebHostBuilder>? customize = null)
    {
        var pooled = new NpgsqlConnectionStringBuilder(Postgres.AppConnectionStringPooled)
        {
            MaxPoolSize = connections,
            Timeout = PoolTimeoutSeconds,
        };
        var host = new TcmsAppFactory(pooled.ConnectionString, customize);
        host.Start();
        return host;
    }

    private static Action<IWebHostBuilder> Trapping(CommandTrap trap) =>
        builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<TcmsDbContext>(options => options.AddInterceptors(trap)));

    private async Task<(Guid Id, Guid Admin, Guid Project)> CompanyAsync(string name, string projectKey)
    {
        var company = await Seed.NamedCompanyAsync(name, Cancellation);
        var project = await Seed.NamedProjectAsync(company, projectKey, name, Cancellation);
        var admin = await Seed.ActiveMemberAsync(company, "admin", "A. Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        return (company, admin, project);
    }

    private async Task<string> SessionAsync(TcmsAppFactory host, Guid userId, Guid companyId) =>
        host.SessionFor(
            userId,
            companyId,
            await new IdentityProbe(Postgres.OwnerConnectionString).PermissionVersionAsync(userId, Cancellation),
            Ids.NewId());

    private static Uri AttachmentsOf(CaseAttachmentWorld world) =>
        new($"/api/v1/projects/{world.Crew.Banking:D}/cases/{world.CaseA:D}/attachments", UriKind.Relative);

    private static byte[] OneFileForm(string filename, byte[] bytes) =>
    [
        .. Encoding.UTF8.GetBytes($"--rc\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{filename}\"\r\n\r\n"),
        .. bytes,
        .. Encoding.UTF8.GetBytes("\r\n--rc--\r\n"),
    ];
}
