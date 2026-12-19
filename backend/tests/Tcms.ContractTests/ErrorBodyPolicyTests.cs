using Tcms.Http;
using Tcms.Http.Contract;
using YamlDotNet.RepresentationModel;

namespace Tcms.ContractTests;

/// <summary>
/// The Java <c>ErrorBodyPolicyTest</c>: which refusals carry a document and which are a status and nothing else. This file
/// is the contract's half; <c>ErrorBodyPolicyTests.Server.cs</c> asks the running pipeline and
/// <c>ErrorBodyPolicyTests.Source.cs</c> reads the code that decides it.
/// </summary>
[TestFixture]
public sealed partial class ErrorBodyPolicyTests
{
    /// <summary>Spelled here, not read from <see cref="ProblemResult.MediaType"/>: the server's constant is under test.</summary>
    private const string ProblemJson = "application/problem+json";

    private static readonly string[] BodilessStatuses = ["401", "404"];

    private static readonly string[] BodiedStatuses = ["400", "409", "422", "429"];

    /// <summary>Member names that hand the caller back the URL it just sent.</summary>
    private static readonly string[] RequestEchoMembers = ["instance", "path", "uri", "url", "requestUri", "requestUrl", "resource"];

    private readonly OpenApiContract _contract = OpenApiContract.Load();

    [Test]
    public void Should_DeclareNoBody_When_TheStatusIs401Or404()
    {
        var declared = Responses().Where(response => BodilessStatuses.Contains(response.Status)).ToList();

        var bodied = declared.Where(response => OpenApiContract.Child(response.Response, "content") is not null)
            .Select(response => $"{response.Operation} {response.Status}");

        Assert.Multiple(() =>
        {
            Assert.That(declared, Has.Count.GreaterThan(100), "the response walk has stopped matching the contract");
            Assert.That(bodied, Is.Empty, "the server writes nothing there, and a body would say which id or credential failed");
        });
    }

    [Test]
    public void Should_DeclareABody_When_TheStatusIsAlwaysAnswered()
    {
        // TooManyRequests is written by a filter before routing, so no operation references it.
        var declared = Responses().Where(response => BodiedStatuses.Contains(response.Status))
            .Append((Operation: "components/responses/TooManyRequests", Status: "429", Response: _contract.ComponentResponse("TooManyRequests")))
            .ToList();

        var empty = declared.Where(response => OpenApiContract.Child(response.Response, "content") is null)
            .Select(response => $"{response.Operation} {response.Status}");

        Assert.Multiple(() =>
        {
            Assert.That(declared, Has.Count.GreaterThan(70), "the response walk has stopped matching the contract");
            Assert.That(empty, Is.Empty, "every such refusal carries a Problem; a generated client would type it as never");
        });
    }

    [Test]
    public void Should_DeclareProblemJson_When_ARefusalHasABody()
    {
        var shared = new[] { "BadRequest", "Forbidden", "Conflict", "PreHandlerRefusal", "TooManyRequests" };
        var bodied = Responses()
            .Where(response => response.Status.StartsWith('4') || response.Status.StartsWith('5'))
            .Concat(shared.Select(name => (Operation: $"components/responses/{name}", Status: "", Response: _contract.ComponentResponse(name))))
            .Select(response => (response.Operation, response.Status, Types: OpenApiContract.MediaTypesOf(response.Response)))
            .Where(response => response.Types.Count > 0)
            .ToList();

        var others = bodied.Where(response => !response.Types.SequenceEqual([ProblemJson]))
            .Select(response => $"{response.Operation} {response.Status} {string.Join(", ", response.Types)}");

        Assert.Multiple(() =>
        {
            Assert.That(bodied, Has.Count.GreaterThan(150), "the response walk has stopped matching the contract");
            Assert.That(others, Is.Empty, "a media type this server does not send");
        });
    }

    [Test]
    public void Should_DeclareNoRequestEcho_When_TheProblemSchemaIsRead() =>
        Assert.That(ProblemMembers().Intersect(RequestEchoMembers), Is.Empty, "a refusal does not say where the caller just was");

    /// <summary>A ninth member is a decision about what a caller can do with it, not an edit.</summary>
    [Test]
    public void Should_HaveTheEightMembers_When_TheProblemSchemaIsRead() =>
        Assert.That(
            ProblemMembers(),
            Is.EquivalentTo(new[] { "type", "title", "status", "detail", "permission", "scope", "line", "errors" }));

    [Test]
    public void Should_BeTheContractsProblem_When_TheGeneratedRecordIsSerialized()
    {
        var members = TcmsJson.Options.GetTypeInfo(typeof(Problem)).Properties.Select(property => property.Name);

        Assert.That(members, Is.EquivalentTo(ProblemMembers()));
    }

    private IEnumerable<(string Operation, string Status, YamlMappingNode Response)> Responses() =>
        _contract.Operations().SelectMany(operation => _contract.ResponsesOf(operation)
            .Select(response => (operation.ToString(), response.Status, response.Response)));

    private IReadOnlyList<string> ProblemMembers() =>
        _contract.PropertiesOf(_contract.Schemas().Single(schema => schema.Name == "Problem").Schema).Keys.ToList();
}
