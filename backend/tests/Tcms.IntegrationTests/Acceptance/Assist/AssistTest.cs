using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>
/// Acme with projects Alpha and Beta, and Umbra, another company. <c>Mara</c> and <c>Max</c> manage Alpha, <c>Bella</c>
/// manages Beta, <c>Milo</c> is a Member of Alpha, <c>Bo</c> of Alpha and Beta, <c>Ada</c> is Company Admin, <c>Nina</c>
/// belongs to Acme and no project, <c>Otto</c> manages Umbra's project.
/// </summary>
public sealed record AssistWorld(
    Guid Company,
    Guid Alpha,
    Guid Beta,
    Guid Umbra,
    Guid UmbraProject,
    Guid Mara,
    Guid Max,
    Guid Bella,
    Guid Milo,
    Guid MiloGrant,
    Guid Bo,
    Guid Ada,
    Guid Nina,
    Guid Otto);

/// <summary>
/// The base of the plan 039 acceptance tests. Each test has its own host with AI on (its own fake clock and keys) and its own
/// <see cref="AssistWorld"/>. The gateway's claim reads every company's jobs, so each fixture has a database of its own,
/// where its tests run one after another: each starts with no jobs, and its hosts list only the companies created since it
/// began (<see cref="OwnCompaniesOnly"/>).
/// </summary>
[OwnDatabase]
public abstract class AssistTest : ApiTest
{
    protected const string GatewaySecret = "gateway-secret-for-the-039-acceptance-tests";
    protected const string Sonnet = "claude-sonnet-5-5";
    protected const string Haiku = "claude-haiku-5-5";
    protected const string OpenAiModel = "gpt-6.2-sol";
    protected const string GoogleModel = "gemini-4-neon";

    protected static readonly Guid ServerAgentUser = Guid.Parse("10000000-0000-4000-8000-0000000000a1");

    private TcmsAppFactory? host;
    private ApiClient? ai;
    private AssistWorld? world;
    private DateTime started;

    protected TcmsAppFactory Host => host ?? throw new InvalidOperationException("The AI host has not started.");

    /// <summary>A client on the host with AI on; <see cref="ApiTest.Api"/> is the run's host, where it is off.</summary>
    protected ApiClient Ai => ai ?? throw new InvalidOperationException("The AI host has not started.");

    protected AssistWorld World => world ?? throw new InvalidOperationException("The world is not seeded.");

    /// <summary>The host's <c>Tcms:Assist:SecretKey</c>.</summary>
    protected string SecretKey { get; private set; } = string.Empty;

    protected DateTimeOffset Now => Host.Time.GetUtcNow();

    protected static AssistProbe Rows => new(Suite.SuperuserConnectionString);

    /// <summary>Registrations a fixture adds to its host.</summary>
    protected virtual void Customize(IWebHostBuilder builder)
    {
    }

    [SetUp]
    public async Task StartTheAiHost()
    {
        await Rows.ClearJobsAsync(Cancellation);
        started = await Rows.NowAsync(Cancellation);
        SecretKey = NewSecretKey();
        host = StartHost(SecretKey, new Dictionary<string, string>());
        ai = ApiClient.ForHost(host);
        world = await SeedWorldAsync();
    }

    [TearDown]
    public async Task StopTheAiHost()
    {
        ai?.Dispose();
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    protected static string NewSecretKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>A started host over the run's database with AI on, <paramref name="extra"/> layered last.</summary>
    protected TcmsAppFactory StartHost(string secretKey, IReadOnlyDictionary<string, string> extra)
    {
        var settings = new Dictionary<string, string>
        {
            ["Tcms:Assist:Enabled"] = "true",
            ["Tcms:Assist:GatewaySecret"] = GatewaySecret,
            ["Tcms:Assist:SecretKey"] = secretKey,
        };
        (string Provider, string Id, string Label)[] models =
        [
            ("anthropic", Sonnet, "Claude Sonnet 5.5"),
            ("anthropic", Haiku, "Claude Haiku 5.5"),
            ("openai", OpenAiModel, "GPT 6.2 Sol"),
            ("google", GoogleModel, "Gemini 4 Neon"),
        ];
        foreach (var (model, index) in models.Select((model, index) => (model, index)))
        {
            settings[$"Tcms:Assist:Models:{index}:Provider"] = model.Provider;
            settings[$"Tcms:Assist:Models:{index}:Id"] = model.Id;
            settings[$"Tcms:Assist:Models:{index}:Label"] = model.Label;
        }

        foreach (var (key, value) in extra)
        {
            settings[key] = value;
        }

        var factory = new TcmsAppFactory(Suite.Postgres.AppConnectionStringPooled, builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services => services.ConfigureDbContext<TcmsDbContext>(
                options => options.AddInterceptors(new OwnCompaniesOnly(started))));
            Customize(builder);
        });
        factory.Start();
        return factory;
    }

    private async Task<AssistWorld> SeedWorldAsync()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var alpha = await Seed.TrackerProjectAsync(company, "ALP", "Alpha Payments", Cancellation);
        var beta = await Seed.TrackerProjectAsync(company, "BET", "Beta Mobile", Cancellation);
        var umbra = await Seed.TrackerCompanyAsync(Cancellation);
        var umbraProject = await Seed.TrackerProjectAsync(umbra, "ALP", "Umbra Secret", Cancellation);

        var mara = await Seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [alpha], Cancellation);
        var max = await Seed.TrackerMemberAsync(company, "Max Manager", RoleIds.Manager, [alpha], Cancellation);
        var bella = await Seed.TrackerMemberAsync(company, "Bella Manager", RoleIds.Manager, [beta], Cancellation);
        var milo = await Seed.TrackerMemberAsync(company, "Milo Member", Cancellation);
        var miloGrant = await Seed.ProjectGrantAsync(company, RoleIds.Member, milo, alpha, Cancellation);
        var bo = await Seed.TrackerMemberAsync(company, "Bo Both", RoleIds.Member, [alpha, beta], Cancellation);
        var ada = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, ada, Cancellation);
        var nina = await Seed.TrackerMemberAsync(company, "Nina Nowhere", Cancellation);
        var otto = await Seed.TrackerMemberAsync(umbra, "Otto Outsider", RoleIds.Manager, [umbraProject], Cancellation);
        await Seed.CompanyReadBaselineAsync(company, Cancellation);
        await Seed.CompanyReadBaselineAsync(umbra, Cancellation);

        return new AssistWorld(company, alpha, beta, umbra, umbraProject, mara, max, bella, milo, miloGrant, bo, ada, nina, otto);
    }

    // ---- credentials ----

    /// <summary>A session for <paramref name="userId"/>, signed by the AI host at its clock now, in Acme unless a company is named.</summary>
    protected async Task<string> SessionAsync(Guid userId, Guid? companyId = null) =>
        Host.SessionFor(userId, companyId ?? World.Company, await Identity.PermissionVersionAsync(userId, Cancellation), Ids.NewId());

    /// <summary>An assistant token <paramref name="userId"/> connects for themselves through <c>POST /me/assistants</c>.</summary>
    protected async Task<IssuedAssistant> AssistantAsync(Guid userId, Guid? projectId) =>
        await Ai.Assistants(await SessionAsync(userId)).ConnectAsync(
            new AssistantInput($"bot-{Ids.NewId():N}", projectId), HttpStatusCode.Created, Cancellation);

    /// <summary>A CI credential on <paramref name="projectId"/>.</summary>
    protected async Task<string> CiTokenAsync(Guid projectId)
    {
        var secret = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara, RoleIds.AutomationService, projectId, $"ci-{Ids.NewId():N}", secret, Cancellation);
        return secret.Secret;
    }

    /// <summary>The in-app assistant's credential for <paramref name="userId"/>, bound to <paramref name="projectId"/> when there is one.</summary>
    protected async Task<AssistantCredential> OpenSessionAsync(Guid userId, Guid? projectId)
    {
        var response = await Ai.Assist(await SessionAsync(userId)).OpenSessionRawAsync(projectId?.ToString("D"), Cancellation);
        Expect(response, HttpStatusCode.OK);
        return ApiClient.Deserialize<AssistantCredential>(response);
    }

    /// <summary>The server agent's own credential in Alpha, obtained the only way there is: by the gateway claiming a job.</summary>
    protected async Task<string> AgentCredentialAsync()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);
        return (await ClaimAsync()).Credential.Token;
    }

    // ---- the server agent ----

    /// <summary>A key no other test holds, ending in <c>WXYZ</c>.</summary>
    protected static string StagedKey(string label = "MARKER") => $"sk-ant-{label}-{Ids.NewId():N}-WXYZ";

    protected static CaseBody AgentBody(
        string? apiKey, string provider = "anthropic", string model = Sonnet, bool enabled = true, long budget = 2_000_000)
    {
        var body = new CaseBody()
            .With("provider", provider)
            .With("model", model)
            .With("enabled", enabled)
            .With("monthlyTokenBudget", budget);
        return apiKey is null ? body : body.With("apiKey", apiKey);
    }

    /// <summary>Saves <paramref name="projectId"/>'s server agent as its Manager (Mara, or Bella for Beta), expecting <c>200</c>.</summary>
    protected async Task<ServerAgent> SaveAgentAsync(
        Guid projectId, string? apiKey = null, bool enabled = true, long budget = 2_000_000, bool withKey = true)
    {
        var manager = projectId == World.Beta ? World.Bella : projectId == World.UmbraProject ? World.Otto : World.Mara;
        var session = await SessionAsync(manager, projectId == World.UmbraProject ? World.Umbra : null);
        var key = withKey ? apiKey ?? StagedKey() : null;
        var response = await Ai.ServerAgents(session).SaveRawAsync(
            projectId, AgentBody(key, enabled: enabled, budget: budget), Cancellation);
        Expect(response, HttpStatusCode.OK);
        return ApiClient.Deserialize<ServerAgent>(response);
    }

    // ---- jobs ----

    /// <summary>A job row dated a minute ago on the host's clock, so it is due.</summary>
    protected AiJobRow Due() => new() { CreatedAt = Now.AddMinutes(-1), NextAttemptAt = Now.AddMinutes(-1) };

    protected Task<Guid> JobAsync(Guid projectId, AiJobRow? row = null, Guid? companyId = null) =>
        Seed.AiJobAsync(
            companyId ?? (projectId == World.UmbraProject ? World.Umbra : World.Company), projectId, row ?? Due(), Cancellation);

    /// <summary>A finished server-agent run of this month that cost <paramref name="tokens"/>.</summary>
    protected Task<Guid> SpentAsync(Guid projectId, long tokens) =>
        JobAsync(projectId, Due() with
        {
            Status = "DONE",
            Payer = "SERVER_AGENT",
            InputTokens = tokens,
            ServerAgentTokensMonth = new DateOnly(Now.UtcDateTime.Year, Now.UtcDateTime.Month, 1),
        });

    protected Task<RestResponse> GatewayClaimRawAsync() => Ai.Gateway(GatewaySecret).ClaimRawAsync(Cancellation);

    /// <summary>The gateway's claim, expecting a job.</summary>
    protected async Task<AiJobClaimed> ClaimAsync()
    {
        var response = await GatewayClaimRawAsync();
        Expect(response, HttpStatusCode.OK);
        return ApiClient.Deserialize<AiJobClaimed>(response);
    }

    protected static CaseBody Result(string outcome, long inputTokens = 120, long outputTokens = 45, string? errorCode = null)
    {
        var body = new CaseBody()
            .With("outcome", outcome)
            .With("model", Sonnet)
            .With("inputTokens", inputTokens)
            .With("outputTokens", outputTokens);
        return errorCode is null ? body : body.With("errorCode", errorCode);
    }

    protected Task<RestResponse> ReportRawAsync(Guid leaseId, CaseBody body) =>
        Ai.Gateway(GatewaySecret).ReportRawAsync(leaseId.ToString("D"), body, Cancellation);

    protected async Task ReportAsync(Guid leaseId, CaseBody body) =>
        Expect(await ReportRawAsync(leaseId, body), HttpStatusCode.NoContent);

    /// <summary>The job as Mara reads it (Bella in Beta).</summary>
    protected async Task<AiJob> ReadJobAsync(Guid projectId, Guid jobId)
    {
        var session = await SessionAsync(projectId == World.Beta ? World.Bella : World.Mara);
        var response = await Ai.AiJobs(session).GetRawAsync(projectId, jobId, Cancellation);
        Expect(response, HttpStatusCode.OK);
        return ApiClient.Deserialize<AiJob>(response);
    }

    // ---- assertions ----

    protected static void Expect(RestResponse response, HttpStatusCode status)
    {
        ArgumentNullException.ThrowIfNull(response);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(status),
            $"{response.Request.Method} {response.Request.Resource}: {response.Content}");
    }

    /// <summary>The claims of a bearer's header or payload segment, unverified.</summary>
    protected static JsonElement Segment(string token, int index)
    {
        ArgumentNullException.ThrowIfNull(token);
        var segment = token.Split('.')[index].Replace('-', '+').Replace('_', '/');
        var padded = segment.PadRight(segment.Length + ((4 - (segment.Length % 4)) % 4), '=');
        using var document = JsonDocument.Parse(Convert.FromBase64String(padded));
        return document.RootElement.Clone();
    }

    protected static void Capture(IWebHostBuilder builder, AssistCapture capture) =>
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILoggerProvider>(capture);
            services.AddLogging(logging => logging.AddFilter<AssistCapture>(null, LogLevel.Trace));
        });
}
