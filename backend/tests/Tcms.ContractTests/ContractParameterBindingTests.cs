using System.Collections.Frozen;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.Primitives;
using Tcms.Http;
using Tcms.Server;
using Tcms.Server.UnitTests;
using YamlDotNet.RepresentationModel;

namespace Tcms.ContractTests;

/// <summary>
/// The Java <c>ContractParameterBindingTest</c>: a query parameter or form part the contract declares and no handler reads is
/// ignored in silence, and one a handler reads that the contract lacks is code no generated client can reach. What is bound
/// comes from each endpoint's <see cref="IParameterBindingMetadata"/>; what a handler reads by hand, from its code
/// (<see cref="RequestReads"/>).
/// </summary>
[TestFixture]
public sealed class ContractParameterBindingTests
{
    private const int FormOperations = 5;

    /// <summary>
    /// Declared query parameters no handler binds, by <c>OPERATION name</c>, each with why the server answers the same with and
    /// without it. "Not implemented yet" is not a reason: delete the declaration instead. Empty, as the Java's.
    /// </summary>
    private static readonly FrozenDictionary<string, string> DeliberatelyUnbound = FrozenDictionary<string, string>.Empty;

    /// <summary>Methods that read the request by hand and are no handler's.</summary>
    private static readonly IReadOnlyDictionary<string, string> ReadersThatAreNoHandler = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tcms.Auth.Limits.PublicRoute.Of"] = "the rate limiter keys the SSO callback by `state` before routing, and binds nothing",
    };

    private OpenApiContract _contract = null!;

    private IReadOnlyList<Served> _served = null!;

    private IReadOnlyList<string> _unreached = null!;

    [OneTimeSetUp]
    public async Task ReadTheContractAndTheEndpointsAsync()
    {
        _contract = OpenApiContract.Load();
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);
        var endpoints = RouteTable.Endpoints(app)
            .Where(endpoint => endpoint.Metadata.GetMetadata<ContractStub>() is null)
            .SelectMany(endpoint => RouteTable.Keys(endpoint).Select(key => (Key: key, Endpoint: endpoint)))
            .ToDictionary(pair => pair.Key, pair => pair.Endpoint, StringComparer.Ordinal);

        var reached = new HashSet<(Module, int)>();
        _served = _contract.Operations()
            .Select(operation => Serve(
                operation, endpoints.GetValueOrDefault(RouteKey.Of(operation.Method, TcmsApp.ApiPrefix + operation.Path)), reached))
            .ToList();
        _unreached = ServerCode.Methods()
            .Where(method => RequestReads.In(method).Any() && !reached.Contains(ServerCode.Identity(method)))
            .Select(ServerCode.NameOf)
            .ToList();
    }

    private static readonly string[] StubbedUntilPlan039 =
    [
        "GET /assist", "POST /assist/sessions", "GET /me/assistants/current", "DELETE /me/assistants/current",
        "GET /projects/{projectId}/server-agent", "PUT /projects/{projectId}/server-agent",
        "DELETE /projects/{projectId}/server-agent", "POST /projects/{projectId}/server-agent/check",
        "GET /projects/{projectId}/ai-jobs", "GET /projects/{projectId}/ai-jobs/{jobId}",
        "POST /projects/{projectId}/ai-jobs/{jobId}/cancel", "POST /projects/{projectId}/ai-jobs/{jobId}/retry",
        "POST /projects/{projectId}/ai-jobs/{jobId}/claim", "GET /assist/gateway/models",
        "POST /assist/gateway/jobs/claim", "POST /assist/gateway/leases/{leaseId}/result",
    ];

    [Test]
    public void Should_ServeTheOperation_When_TheContractDeclaresIt()
    {
        var unserved = _served.Where(served => served.Handler is null).Select(served => served.Operation.ToString())
            .Except(StubbedUntilPlan039);

        Assert.Multiple(() =>
        {
            Assert.That(_served, Has.Count.GreaterThan(100), "the contract parsed to almost no operation");
            Assert.That(unserved, Is.Empty, "every client types and ships the call; implement it or delete it from the contract");
        });
    }

    [Test]
    public void Should_BindTheQueryParameter_When_TheContractDeclaresIt()
    {
        var declaring = _served.Where(served => served.Handler is not null && _contract.QueryParametersOf(served.Operation).Count > 0).ToList();

        var ignored = declaring.SelectMany(served => Unbound(served)
            .Where(name => !DeliberatelyUnbound.ContainsKey($"{served.Operation} {name}"))
            .Select(name => $"{served.Operation} ignores `{name}` (binds {string.Join(", ", served.Query)})"));

        Assert.Multiple(() =>
        {
            Assert.That(declaring, Has.Count.GreaterThan(5), "no operation was compared");
            Assert.That(ignored, Is.Empty, "the caller gets a 200 answering a broader question than it asked");
        });
    }

    [Test]
    public void Should_DeclareTheQueryParameter_When_AHandlerBindsIt()
    {
        var binding = _served.Where(served => served.Query.Count > 0).ToList();

        var undeclared = binding.SelectMany(served => served.Query
            .Except(_contract.QueryParametersOf(served.Operation), StringComparer.OrdinalIgnoreCase)
            .Select(name => $"{served.Operation} binds `{name}`"));

        Assert.Multiple(() =>
        {
            Assert.That(binding, Has.Count.GreaterThan(5), "no operation was compared");
            Assert.That(undeclared, Is.Empty, "no generated client can send it, so the code behind it never runs");
        });
    }

    [Test]
    public void Should_StillExemptSomething_When_AParameterIsExemptFromBeingBound()
    {
        var unbound = _served.Where(served => served.Handler is not null)
            .SelectMany(served => Unbound(served).Select(name => $"{served.Operation} {name}"));

        Assert.That(DeliberatelyUnbound.Keys.Except(unbound), Is.Empty, "the handler binds it now, or the contract dropped it");
    }

    [Test]
    public void Should_ReadTheFormPart_When_TheContractDeclaresIt()
    {
        var forms = Forms();

        var ignored = forms.SelectMany(served => _contract.FormPartsOf(served.Operation)
            .Where(part => !served.Form.Contains(part.Name, StringComparer.Ordinal))
            .Select(part => $"{served.Operation} ignores `{part.Name}` (reads {string.Join(", ", served.Form)})"));

        Assert.Multiple(() =>
        {
            Assert.That(forms, Has.Count.EqualTo(FormOperations), "the media type moved, or a form's handler is gone");
            Assert.That(ignored, Is.Empty, "the upload succeeds and the 201 describes a record missing what the part carried");
        });
    }

    [Test]
    public void Should_DeclareTheFormPart_When_AHandlerReadsIt()
    {
        var undeclared = _served.SelectMany(served => served.Form
            .Except(_contract.FormPartsOf(served.Operation).Select(part => part.Name), StringComparer.Ordinal)
            .Select(name => $"{served.Operation} reads `{name}`"));

        Assert.That(undeclared, Is.Empty, "no generated client can send it, so the code behind it never runs");
    }

    [Test]
    public void Should_SeeEveryHandRead_When_TheHandlersAreWalked()
    {
        var nameless = _served
            .Where(served => served.Query.Concat(served.Form).Contains(RequestReads.NotALiteral, StringComparer.Ordinal))
            .Select(served => served.Operation.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(nameless, Is.Empty, "a read whose key the walk cannot name");
            Assert.That(_unreached, Is.EquivalentTo(ReadersThatAreNoHandler.Keys), "the request is read where no handler was seen to reach");
        });
    }

    /// <summary>
    /// Requiredness is what a handler does, so it is asked: the handler is handed a form and no service, so it either refuses
    /// the form or gets as far as the service it was not given.
    /// </summary>
    [Test]
    public async Task Should_RefuseTheForm_When_ExactlyARequiredPartIsMissing()
    {
        var disagreements = new List<string>();
        foreach (var served in Forms())
        {
            var parts = _contract.FormPartsOf(served.Operation);
            var whole = await ProbeAsync(served.Handler!, parts);
            if (!whole.ReachedTheService)
            {
                disagreements.Add($"{served.Operation} refuses a form carrying every part: {whole}");
            }

            foreach (var part in parts)
            {
                var without = await ProbeAsync(served.Handler!, parts.Where(sent => sent != part).ToList());
                var refused = without.Refused.Contains(part.Name, StringComparer.Ordinal);
                if (part.Required != refused || (!part.Required && !without.ReachedTheService))
                {
                    disagreements.Add(
                        $"{served.Operation} `{part.Name}`: the contract says {(part.Required ? "required" : "optional")}, "
                        + $"and without it the handler answered {without}");
                }
            }
        }

        Assert.That(disagreements, Is.Empty);
    }

    private static async Task<Probe> ProbeAsync(MethodInfo handler, IReadOnlyList<OpenApiContract.FormPart> sent)
    {
        var id = new Guid("0198f5a2-7c31-7000-8000-000000000001");
        var fields = new Dictionary<string, StringValues>(StringComparer.Ordinal);
        var files = new FormFileCollection();
        foreach (var part in sent)
        {
            if (OpenApiContract.Text(part.Schema, "format") == "binary")
            {
                var bytes = Encoding.UTF8.GetBytes("x");
                files.Add(new FormFile(new MemoryStream(bytes), 0, bytes.Length, part.Name, "a.txt")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "text/plain",
                });
            }
            else
            {
                fields[part.Name] = SampleOf(part.Schema, id);
            }
        }

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TcmsClaims.Subject, id.ToString())])),
        };
        http.Features.Set<IFormFeature>(new FormFeature(new FormCollection(fields, files)));
        var arguments = handler.GetParameters()
            .Select(parameter => parameter.ParameterType switch
            {
                var type when type == typeof(HttpContext) => http,
                var type when type == typeof(Guid) => id,
                var type when type == typeof(CancellationToken) => (object?)CancellationToken.None,
                _ => null,
            })
            .ToArray();

        var answer = (Task<IResult>)handler.Invoke(null, arguments)!;
        await Task.WhenAny(answer);
        return answer.Exception?.InnerException is NullReferenceException
            ? new Probe(ReachedTheService: true, [], Status: null)
            : Probe.Of(await answer);
    }

    private static string SampleOf(YamlMappingNode schema, Guid id)
    {
        if (OpenApiContract.Text(schema, "format") == "uuid")
        {
            return id.ToString();
        }

        return OpenApiContract.Child(schema, "properties") is null ? "x" : JsonSerializer.Serialize(new { });
    }

    private IReadOnlyList<Served> Forms() =>
        _served.Where(served => served.Handler is not null && _contract.FormPartsOf(served.Operation).Count > 0).ToList();

    private IEnumerable<string> Unbound(Served served) =>
        _contract.QueryParametersOf(served.Operation).Except(served.Query, StringComparer.OrdinalIgnoreCase);

    private static Served Serve(OpenApiContract.Operation operation, RouteEndpoint? endpoint, ISet<(Module, int)> reached)
    {
        if (endpoint?.Metadata.GetMetadata<MethodInfo>() is not { } handler)
        {
            return new Served(operation, null, [], []);
        }

        var route = endpoint.RoutePattern.Parameters.Select(parameter => parameter.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bound = endpoint.Metadata.GetOrderedMetadata<IParameterBindingMetadata>();
        var reads = RequestReads.Of(handler, reached);
        var query = bound.Select(parameter => QueryNameOf(parameter, route))
            .Concat(reads.Where(read => read.From == RequestReads.Place.Query).Select(read => read.Key))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var form = bound.Select(FormNameOf)
            .Concat(reads.Where(read => read.From == RequestReads.Place.Form).Select(read => read.Key))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return new Served(operation, handler, query, form);
    }

    /// <summary>
    /// The query key a bound parameter reads, or null. Named by <c>[FromQuery]</c>, or, with no source named, a parsable
    /// parameter the route does not carry. The framework matches query keys ignoring case, and so do these rules.
    /// </summary>
    private static string? QueryNameOf(IParameterBindingMetadata parameter, IReadOnlySet<string> route)
    {
        var attributes = parameter.ParameterInfo.GetCustomAttributes(inherit: true);
        if (attributes.OfType<IFromQueryMetadata>().FirstOrDefault() is { } named)
        {
            return JsonNamingPolicy.CamelCase.ConvertName(named.Name ?? parameter.Name);
        }

        var elsewhere = attributes.Any(attribute => attribute
            is IFromRouteMetadata or IFromBodyMetadata or IFromHeaderMetadata or IFromFormMetadata or IFromServiceMetadata);
        return !elsewhere && parameter.HasTryParse && !route.Contains(parameter.Name)
            ? JsonNamingPolicy.CamelCase.ConvertName(parameter.Name)
            : null;
    }

    /// <summary>The form part the framework would bind a parameter from, or null. No handler has one: all read the form by hand.</summary>
    private static string? FormNameOf(IParameterBindingMetadata parameter)
    {
        var named = parameter.ParameterInfo.GetCustomAttributes(inherit: true).OfType<IFromFormMetadata>().FirstOrDefault();
        return named is not null || parameter.ParameterInfo.ParameterType == typeof(IFormFile)
            ? named?.Name ?? parameter.Name
            : null;
    }

    /// <summary>One contract operation and the handler mapped to it, with the keys that handler reads.</summary>
    private sealed record Served(
        OpenApiContract.Operation Operation, MethodInfo? Handler, IReadOnlyList<string> Query, IReadOnlyList<string> Form);

    private sealed record Probe(bool ReachedTheService, IReadOnlyList<string> Refused, int? Status)
    {
        public static Probe Of(IResult answer) =>
            answer is ProblemResult { Problem: var problem }
                ? new Probe(false, problem.Errors?.Keys.ToList() ?? [], problem.Status)
                : new Probe(false, [], (answer as IStatusCodeHttpResult)?.StatusCode);

        public override string ToString() =>
            ReachedTheService ? "nothing: it went on to the service" : $"{Status} on [{string.Join(", ", Refused)}]";
    }
}
