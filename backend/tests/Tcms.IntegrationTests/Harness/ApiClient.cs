using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestSharp;
using Tcms.Http;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The suite's base HTTP client: RestSharp over the in-process host's <see cref="HttpClient"/> (plan 025 D17). Typed
/// resource clients sit on top of it. One instance per test: every request it sends carries the same W3C
/// <c>traceparent</c> trace id, so a failing test's requests can be found together in the host's logs.
/// </summary>
public sealed class ApiClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = CreateJsonOptions();

    private readonly RestClient rest;
    private readonly string traceId = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    private ApiClient(RestClient rest)
    {
        this.rest = rest;
    }

    public HealthClient Health => new(this);

    public AuthClient Auth => new(this);

    public MeClient Me(string token) => new(this, token);

    public SsoClient Sso => new(this);

    public LdapClient Ldap => new(this);

    public SocialClient Social => new(this);

    public SocialIdentityClient SocialIdentities(string token) => new(this, token);

    public IdentityProviderClient IdentityProviders(string token) => new(this, token);

    public ApiTokenClient ApiTokens(string token) => new(this, token);

    public ProjectClient Projects(string token) => new(this, token);

    public ClassificationClient Classification(string token) => new(this, token);

    public ProjectRepositoryClient ProjectRepositories(string token) => new(this, token);

    public ReviewClient Reviews(string token) => new(this, token);

    public PlanClient Plans(string token) => new(this, token);

    public RunClient Runs(string token) => new(this, token);

    public IngestionClient Ingestions(string token) => new(this, token);

    public AutomationMappingClient AutomationMappings(string token) => new(this, token);

    public RunScheduleClient RunSchedules(string token) => new(this, token);

    public SuiteClient Suites(string token) => new(this, token);

    public CaseClient Cases(string token) => new(this, token);

    public CaseSearchClient CaseSearch(string token) => new(this, token);

    public TagClient Tags(string token) => new(this, token);

    public DashboardClient Dashboards(string token) => new(this, token);

    public StepSuggestionClient StepSuggestions(string token) => new(this, token);

    public FeatureImportClient FeatureImports(string token) => new(this, token);

    public ConditionClient Conditions(string token) => new(this, token);

    public AiProposalClient AiProposals(string token) => new(this, token);

    public DocPageClient DocPages(string token) => new(this, token);

    public DocPageAttachmentClient DocPageAttachments(string token) => new(this, token);

    public ArtifactClient Artifacts(string token) => new(this, token);

    public ExternalLinkClient ExternalLinks(string token) => new(this, token);

    public IssueLinkClient IssueLinks(string token) => new(this, token);

    public UserClient Users(string token) => new(this, token);

    public RoleClient Roles(string token) => new(this, token);

    public RoleAssignmentClient RoleAssignments(string token) => new(this, token);

    public ProjectInvitationClient ProjectInvitations(string token) => new(this, token);

    public CiCredentialClient CiCredentials(string token) => new(this, token);

    public TeamClient Teams(string token) => new(this, token);

    public OrgChartClient OrgChart(string token) => new(this, token);

    public AssistantClient Assistants(string token) => new(this, token);

    public AssistClient Assist(string token) => new(this, token);

    public ServerAgentClient ServerAgents(string token) => new(this, token);

    public AiJobClient AiJobs(string token) => new(this, token);

    public GatewayClient Gateway(string secret) => new(this, secret);

    public GranteeClient Grantees(string token) => new(this, token);

    public AuditEventClient AuditEvents(string token) => new(this, token);

    public IssueClient Issues(string token) => new(this, token);

    public WorkflowClient Workflows(string token) => new(this, token);

    public BoardClient Boards(string token) => new(this, token);

    public ReleaseClient Releases(string token) => new(this, token);

    public StackClient Stacks(string token) => new(this, token);

    public ReportClient Reports(string token) => new(this, token);

    public AnalyticsClient Analytics(string token) => new(this, token);

    public ImportClient Imports(string token) => new(this, token);

    public NotificationChannelClient NotificationChannels(string token) => new(this, token);

    public TrackerBindingClient TrackerBindings(string token) => new(this, token);

    public TrackerIdentityClient TrackerIdentities(string token) => new(this, token);

    public TrackerIssueClient TrackerIssues(string token) => new(this, token);

    public CrmClient Crm(string token) => new(this, token);

    public TimesheetClient Timesheets(string token) => new(this, token);

    public TimeRollupClient TimeRollups(string token) => new(this, token);

    public StaffingClient Staffing(string token) => new(this, token);

    public AllocationClient Allocations(string token) => new(this, token);

    public BillingClient Billing(string token) => new(this, token);

    public UploadClient Uploads(string token) => new(this, token);

    public IssueFileClient IssueFiles(string token) => new(this, token);

    public UploadLinkClient UploadLinks => new(this);

    public StorageUsageClient StorageUsage(string token) => new(this, token);

    /// <summary>Any method on any path, with <paramref name="token"/> (<c>string.Empty</c> for anonymous).</summary>
    public OperationClient Operations(string token) => new(this, token);

    /// <summary>Paths with no operation, asked with <paramref name="token"/> (<c>string.Empty</c> for anonymous).</summary>
    public UnmappedPathClient UnmappedPaths(string token) => new(this, token);

    /// <summary>The trace id every request of this client carries.</summary>
    public string TraceId => traceId;

    /// <summary>
    /// Over <paramref name="host"/>'s in-memory handler, redirects not followed: a <c>302</c> is an answer to assert
    /// (plan 026 Q2).
    /// </summary>
    public static ApiClient ForHost(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return ForDotnet(host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false }));
    }

    /// <summary>
    /// Over the factory's in-memory handler; the client does not own it. Redirects are not followed here either: RestSharp
    /// 114 follows them itself, past the handler's <c>AllowAutoRedirect</c>, and a followed 302 would be answered by the
    /// in-memory host whatever origin it named (plan 026 D33).
    /// </summary>
    public static ApiClient ForDotnet(HttpClient httpClient) =>
        new(new RestClient(httpClient, new RestClientOptions(httpClient.BaseAddress!) { ThrowOnAnyError = false, FollowRedirects = false }));

    /// <summary>Sends <paramref name="request"/> and returns the response whatever its status.</summary>
    public Task<RestResponse> ExecuteAsync(RestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var spanId = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
        request.AddOrUpdateHeader("traceparent", $"00-{traceId}-{spanId}-01");
        return rest.ExecuteAsync(request, cancellationToken);
    }

    /// <summary>
    /// The messages a <c>400</c>'s problem body files under <paramref name="field"/>, empty when it names none.
    /// </summary>
    public static IReadOnlyList<string> FieldErrors(RestResponse response, string field) =>
        Deserialize<Tcms.Http.Contract.Problem>(response).Errors?.GetValueOrDefault(field) ?? [];

    /// <summary>The first value of response header <paramref name="name"/>, content headers (<c>Content-Disposition</c>) included; null when the response carries none.</summary>
    public static string? Header(RestResponse response, string name)
    {
        ArgumentNullException.ThrowIfNull(response);
        return (response.Headers ?? []).Concat(response.ContentHeaders ?? [])
            .FirstOrDefault(header => string.Equals(header.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;
    }

    /// <summary>The body as sent, empty when the response carried none.</summary>
    public static string Body(RestResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return response.Content ?? string.Empty;
    }

    /// <summary>The fields a <c>400</c>'s problem body files errors under, in the order served; empty when it names none.</summary>
    public static IReadOnlyList<string> ErrorFields(RestResponse response) =>
        Deserialize<Tcms.Http.Contract.Problem>(response).Errors?.Keys.ToList() ?? [];

    /// <summary>
    /// The body as <typeparamref name="T"/>, refusing any member the type does not declare; a failure names
    /// the path, the type and the status, and carries the body.
    /// </summary>
    public static T Deserialize<T>(RestResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        try
        {
            return JsonSerializer.Deserialize<T>(response.Content ?? string.Empty, Json)
                ?? throw new JsonException($"The body is JSON null, not a {typeof(T).Name}.");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"{(int)response.StatusCode} {response.StatusCode} body does not read as {typeof(T).Name} at "
                + $"{exception.Path ?? "$"}: {exception.Message}{Environment.NewLine}{response.Content}",
                exception);
        }
    }

    public void Dispose() => rest.Dispose();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        TcmsJson.Apply(options);
        return options;
    }
}
