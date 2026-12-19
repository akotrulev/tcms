using YamlDotNet.RepresentationModel;

namespace Tcms.ContractTests;

/// <summary>
/// The contract's own convention checks — the Java <c>ContractConventionTest</c>: a catalogue-wide invariant needs a computed
/// check, not a careful reading. This half is every rule that is a property of the source text; the other half
/// (<c>ContractConventionTests.Pairing.cs</c>) pairs the contract's shapes with the server's types.
/// </summary>
[TestFixture]
public sealed partial class ContractConventionTests
{
    /// <summary>
    /// Operations that legitimately declare no 4xx: each <strong>cannot fail with a client error</strong>, which is a claim
    /// about the endpoint, not about how interesting its errors are.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> NoClientErrorPossible = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["POST /auth/logout"] = "answers 204 to an absent or expired session; saying a logout failed would probe for token validity",
        ["GET /auth/sso/{providerId}/authorize"] = "a browser mid-redirect reads no status: 302 in every case, one opaque marker",
        ["GET /auth/sso/callback"] = "302 in every case; telling the causes apart is an oracle on a pre-authentication surface",
        ["GET /auth/social/{provider}/authorize"] = "302 in every case, an unknown provider segment included",
        ["GET /auth/social/callback"] = "302 in every case, one opaque marker",
        ["GET /auth/social/providers"] = "instance configuration: no auth, no parameters, no body, one 200",
    };

    /// <summary>
    /// Object schemas that declare no <c>required</c>: an entry means <strong>no property of the schema is always
    /// present</strong>. The usual repair is to list the subset that is, not to add a row here.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> NoAlwaysPresentProperty = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [".paths./auth/invitations/{token}/accept.post.requestBody.content.application/json.schema"] =
            "a password is carried only when the invitee has no account; a returning user sends an empty body, so that an "
            + "invitation never confers the ability to overwrite a credential",
        [".components.schemas.BulkPayload"] =
            "the sibling `action` decides which member is required, so none is present across all eight actions",
        [".components.schemas.ExecutionBulkPayload"] =
            "`assigneeId` is ASSIGN's and `assigneeIds` is DISTRIBUTE's, so neither is present across both actions",
    };

    private OpenApiContract _contract = null!;

    [OneTimeSetUp]
    public async Task ReadTheContractAndTheHandlersAsync()
    {
        _contract = OpenApiContract.Load();
        _handlers = await HandlerBodies.ReadAsync(CancellationToken.None);
    }

    [Test]
    public void Should_DeclareAClientError_When_AnOperationCanRefuseIt()
    {
        var offenders = _contract.Operations()
            .Where(operation => !DeclaresAClientError(operation) && !NoClientErrorPossible.ContainsKey(operation.ToString()))
            .Select(operation => $"{operation} (declares only {string.Join(", ", operation.ResponseCodes)})");

        Assert.That(offenders, Is.Empty, "an undeclared 401 or 404 is a response the generated types say cannot happen");
    }

    [Test]
    public void Should_DeclareRequired_When_AnObjectSchemaHasProperties()
    {
        var offenders = ObjectNodes()
            .Where(node => OpenApiContract.Child(node.Node, "required") is null && !NoAlwaysPresentProperty.ContainsKey(node.Location))
            .Select(node => node.Location);

        Assert.That(offenders, Is.Empty, "without `required` every generated property is optional; `required` does not descend");
    }

    [Test]
    public void Should_StillExemptSomething_When_AnOperationIsExemptFromDeclaringAClientError()
    {
        var withoutOne = _contract.Operations()
            .Where(operation => !DeclaresAClientError(operation))
            .Select(operation => operation.ToString());

        Assert.That(NoClientErrorPossible.Keys.Except(withoutOne), Is.Empty, "the operation is gone, or declares a 4xx now");
    }

    [Test]
    public void Should_StillExemptSomething_When_ASchemaIsExemptFromDeclaringRequired()
    {
        var withoutIt = ObjectNodes()
            .Where(node => OpenApiContract.Child(node.Node, "required") is null)
            .Select(node => node.Location);

        Assert.That(NoAlwaysPresentProperty.Keys.Except(withoutIt), Is.Empty, "the schema is gone, or declares `required` now");
    }

    [Test]
    public void Should_WrapInAllOf_When_AReferenceIsNullable()
    {
        var offenders = _contract.Walk()
            .Where(node => OpenApiContract.Text(node.Node, "nullable") == "true" && OpenApiContract.Child(node.Node, "$ref") is not null)
            .Select(node => $"{node.Location} -> {OpenApiContract.Text(node.Node, "$ref")}");

        Assert.That(offenders, Is.Empty, "a $ref sibling is not merged, so the property generates as non-nullable");
    }

    [Test]
    public void Should_DeclareNoQueryParameter_When_TheParameterSitsOnThePathItem()
    {
        var offenders = _contract.PathLevelQueryParameters()
            .Select(path => $"{path.Path} declares {string.Join(", ", path.Names)} for all of {string.Join(", ", path.Methods)}");

        Assert.That(offenders, Is.Empty, "every operation under the path inherits it, whether it binds it or not");
    }

    private static bool DeclaresAClientError(OpenApiContract.Operation operation) =>
        operation.ResponseCodes.Any(code => code.StartsWith('4'));

    /// <summary>
    /// Keyed on <c>properties</c>, not <c>type: object</c>: an <c>allOf</c> branch and an inline body routinely omit the type,
    /// and those are where <c>required</c> gets forgotten.
    /// </summary>
    private IEnumerable<(string Location, YamlMappingNode Node)> ObjectNodes() =>
        _contract.Walk().Where(node => OpenApiContract.Entries(OpenApiContract.Map(node.Node, "properties")).Any());
}
