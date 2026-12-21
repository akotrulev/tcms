using System.Text.Json.Serialization.Metadata;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Server;
using YamlDotNet.RepresentationModel;

namespace Tcms.ContractTests;

/// <summary>
/// The pairing rules in their .NET reading (plan 033 D2). The contract models are generated, so the pairing of a schema with
/// its model holds by name; a request body and a handful of responses are hand-written, and their pairing is computed from
/// the operation each handler is mapped to.
/// </summary>
public sealed partial class ContractConventionTests
{
    private const string OmittedWhenNull = "Problem leaves this member off the wire when null, so a 409 without it sends the same body";

    /// <summary>
    /// Every type with members that a handler writes and that is not a generated model, and why it is not one. A request body
    /// needs no row: it is hand-written by rule, so that an absent member is told from a default, and is paired through its
    /// operation.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> HandWrittenResponses = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tcms.Documentation.Plans.PageTakenProblem"] = "a 409 with `planId`, an extension member Problem does not declare (029 D16)",
        ["Tcms.Documentation.Plans.PlanHasDocumentProblem"] = "a 409 with `pageId`, an extension member Problem does not declare (029 D16)",
        ["Tcms.Execution.History.CaseHistoryResponse"] = "the contract declares the body inline, so no model is generated",
        ["Tcms.Identity.AuditEventPage"] = "the contract declares the page inline, so no model is generated",
        ["Tcms.Integration.Tracker.TrackerIssueCreatedView"] = "a replay whose binding is gone sends `bindingId` null, as the Java does",
        ["Tcms.Repository.Cases.CasePage"] = "the contract declares the page inline, so no model is generated",
        ["Tcms.Repository.Cases.CaseSearchPage"] = "the contract declares the page inline, so no model is generated",
        ["Tcms.Repository.Lifecycle.CaseDraftView"] = "serves the draft's content as stored, which may not be a whole case",
        ["Tcms.Repository.Proposals.AiProposalPageView"] = "the contract declares the page inline, so no model is generated",
        ["Tcms.Repository.Proposals.AiProposalView"] = "serves the proposed case as filed, which is not validated",
    };

    private const string StubbedUntilPlan039 = "stubbed until plan 039 B2 and B3 map it";

    /// <summary>Members that disagree with their schema on purpose. Pinned both ways: a closed gap fails the build.</summary>
    private static readonly IReadOnlyDictionary<string, string> DivergenceByDecision = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["GET /assist (200)"] = StubbedUntilPlan039,
        ["POST /assist/sessions (request)"] = StubbedUntilPlan039,
        ["POST /assist/sessions (200)"] = StubbedUntilPlan039,
        ["GET /me/assistants/current (200)"] = StubbedUntilPlan039,
        ["GET /projects/{projectId}/server-agent (200)"] = StubbedUntilPlan039,
        ["PUT /projects/{projectId}/server-agent (request)"] = StubbedUntilPlan039,
        ["PUT /projects/{projectId}/server-agent (200)"] = StubbedUntilPlan039,
        ["POST /projects/{projectId}/server-agent/check (202)"] = StubbedUntilPlan039,
        ["GET /projects/{projectId}/ai-jobs (200)"] = StubbedUntilPlan039,
        ["GET /projects/{projectId}/ai-jobs/{jobId} (200)"] = StubbedUntilPlan039,
        ["POST /projects/{projectId}/ai-jobs/{jobId}/cancel (200)"] = StubbedUntilPlan039,
        ["POST /projects/{projectId}/ai-jobs/{jobId}/retry (200)"] = StubbedUntilPlan039,
        ["POST /projects/{projectId}/ai-jobs/{jobId}/claim (200)"] = StubbedUntilPlan039,
        ["GET /assist/gateway/models (200)"] = StubbedUntilPlan039,
        ["POST /assist/gateway/jobs/claim (200)"] = StubbedUntilPlan039,
        ["POST /assist/gateway/leases/{leaseId}/result (request)"] = StubbedUntilPlan039,
        ["AiProposal.testCase (JsonNode)"] = "the case an agent filed is stored and served unvalidated",
        ["CaseDraft.content (JsonNode)"] = "a draft is served as stored, and need not be a whole case yet",
        ["IssueStatusRef.position (WorkflowStatusBody)"] = "a submitted list's order is the position; the Java binds and ignores it",
        ["ProjectWorkflow.projectId (WorkflowBody)"] = "the path names the project; the Java binds and ignores it",
        ["Problem.pageId (PlanHasDocumentProblem)"] = "an RFC 7807 extension member, as the Java's (029 D16)",
        ["Problem.planId (PageTakenProblem)"] = "an RFC 7807 extension member, as the Java's (029 D16)",
        ["Problem.errors (PageTakenProblem)"] = OmittedWhenNull,
        ["Problem.line (PageTakenProblem)"] = OmittedWhenNull,
        ["Problem.permission (PageTakenProblem)"] = OmittedWhenNull,
        ["Problem.scope (PageTakenProblem)"] = OmittedWhenNull,
        ["Problem.errors (PlanHasDocumentProblem)"] = OmittedWhenNull,
        ["Problem.line (PlanHasDocumentProblem)"] = OmittedWhenNull,
        ["Problem.permission (PlanHasDocumentProblem)"] = OmittedWhenNull,
        ["Problem.scope (PlanHasDocumentProblem)"] = OmittedWhenNull,
        ["POST /hooks/github/{hookId} (request)"] = "GitHub's payload is not modelled: the receiver checks the signature over the raw bytes before it parses any (plan 038 D18)",
    };

    /// <summary>
    /// Inline shapes no type serves: a form is read part by part off the request, so its shape exists only as the handler's
    /// reads. Nothing here compares a form's parts; that is the parameter binding rules' question.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> FormsWithNoType = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["POST /projects/{projectId}/cases/{caseId}/attachments (request)"] = "multipart: one file part",
        ["POST /projects/{projectId}/doc-pages/{pageId}/attachments (request)"] = "multipart: one file part",
        ["POST /projects/{projectId}/runs/{runId}/executions/{executionId}/evidence (request)"] = "multipart: a file, caption, stepId",
        ["POST /projects/{projectId}/artifacts/files (request)"] = "multipart: a file and the `artifact` part",
        ["POST /projects/{projectId}/uploads (request)"] = "multipart: one file part",
    };

    private HandlerBodies _handlers = null!;

    [Test]
    public void Should_SeeEveryBody_When_TheHandlersAreWalked()
    {
        var bodies = _handlers.Operations;

        Assert.Multiple(() =>
        {
            Assert.That(bodies.Values.Count(body => body.Written.Count > 0), Is.GreaterThan(200), "the walk has stopped seeing responses");
            Assert.That(bodies.Values.Count(body => body.Read.Count > 0), Is.GreaterThan(100), "the walk has stopped seeing requests");
            Assert.That(_handlers.UnreachedWriters, Is.Empty, "a body is read or written where no handler was seen to reach");
            Assert.That(bodies.Where(body => body.Value.ReadsUntyped).Select(body => body.Key), Is.Empty, "a raw body no type describes");
            Assert.That(bodies.Where(body => body.Value.Written.Contains(typeof(object))).Select(body => body.Key), Is.Empty, "served as object");
        });
    }

    [Test]
    public void Should_ExplainTheType_When_AHandlerWritesOneThatIsNotAGeneratedModel()
    {
        var handWritten = _handlers.Operations.Values
            .SelectMany(body => body.Written)
            .Where(HasMembers)
            .Select(ElementType)
            .Where(type => type.Namespace != typeof(Problem).Namespace)
            .Select(type => type.FullName!)
            .Distinct(StringComparer.Ordinal);

        Assert.That(handWritten, Is.EquivalentTo(HandWrittenResponses.Keys));
    }

    [Test]
    public void Should_HaveAGeneratedModel_When_TheContractNamesAnObjectSchema()
    {
        var schemas = _contract.ObjectSchemas();

        Assert.Multiple(() =>
        {
            Assert.That(schemas, Has.Count.GreaterThan(100), "components.schemas has moved, and the rules would pass over nothing");
            Assert.That(schemas.Where(schema => ModelOf(schema.Name) is null).Select(schema => schema.Name), Is.Empty);
        });
    }

    [Test]
    public void Should_NameTheSameMembers_When_AGeneratedModelOrAHandlerServesAShape()
    {
        var comparison = CompareEveryShape();

        Assert.That(
            comparison.Divergences.Where(divergence => !DivergenceByDecision.ContainsKey(divergence.Key))
                .Select(divergence => $"{divergence.Key}: {divergence.Value}"),
            Is.Empty);
    }

    [Test]
    public void Should_StillDiverge_When_ADivergenceIsRecorded()
    {
        var comparison = CompareEveryShape();

        Assert.That(DivergenceByDecision.Keys.Except(comparison.Divergences.Keys), Is.Empty);
    }

    [Test]
    public void Should_CompareEveryInlineShape_When_TheContractDeclaresOne()
    {
        var compared = CompareEveryShape().Compared.ToHashSet<YamlMappingNode>(ReferenceEqualityComparer.Instance);
        var inline = _contract.InlineObjectSchemas();

        var uncompared = inline.Where(shape => !compared.Contains(shape.Schema)).Select(shape => shape.Location);

        Assert.Multiple(() =>
        {
            Assert.That(inline, Has.Count.GreaterThan(20), "the traversal has stopped seeing inline shapes");
            Assert.That(uncompared, Is.EquivalentTo(FormsWithNoType.Keys));
        });
    }

    /// <summary>
    /// Every object schema against its model, then the bodies of every operation. A request is attributed exactly, so each
    /// type read matches its own operation's body. A response helper shared by several operations attributes its every view to
    /// each of them, so the two directions are asked separately: each type written matches a body of some operation writing
    /// it, and each success body an operation declares is matched by a type that operation writes.
    /// </summary>
    private ShapeComparison CompareEveryShape()
    {
        var comparison = new ShapeComparison(_contract);
        foreach (var (name, schema) in _contract.ObjectSchemas())
        {
            if (ModelOf(name) is { } model)
            {
                comparison.Compare(name, schema, model, bound: false);
            }
        }

        var mapped = _contract.Operations()
            .Select(operation => (
                Operation: operation,
                Handler: _handlers.Operations.GetValueOrDefault(RouteKey.Of(operation.Method, TcmsApp.ApiPrefix + operation.Path))))
            .Where(operation => operation.Handler is not null)
            .ToList();
        foreach (var (operation, handler) in mapped)
        {
            var requests = _contract.RequestBodies(operation);
            foreach (var type in handler!.Read)
            {
                comparison.CompareWithClosest(
                    $"{operation} reads {type.Name}", requests.Select(body => (body.Location, body.Schema, type)), bound: true);
            }

            if (requests.Count > 0 && handler.Read.Count == 0)
            {
                comparison.Divergences[$"{operation} (request)"] = "declares a JSON body and the handler reads no type";
            }

            foreach (var (location, schema) in _contract.ResponseBodies(operation).Where(IsASuccessShape))
            {
                comparison.CompareWithClosest(
                    location, handler.Written.Select(type => (location, schema, type)), bound: false);
            }
        }

        foreach (var written in mapped.SelectMany(
                     operation => operation.Handler!.Written.Where(HasMembers),
                     (operation, type) => (operation.Operation, Type: type)).GroupBy(write => write.Type, write => write.Operation))
        {
            comparison.CompareWithClosest(
                $"{written.Key.Name} written by {written.First()}",
                written.SelectMany(_contract.ResponseBodies).Select(body => (body.Location, body.Schema, written.Key)),
                bound: false);
        }

        return comparison;
    }

    /// <summary>A 2xx body with members to disagree about, listed or not.</summary>
    private bool IsASuccessShape((string Location, YamlMappingNode Schema) body) =>
        body.Location.Contains(" (2", StringComparison.Ordinal)
        && _contract.PropertiesOf(_contract.ElementOf(body.Schema, "items") ?? body.Schema).Count > 0;

    private static Type? ModelOf(string schema) => typeof(Problem).Assembly.GetType($"{typeof(Problem).Namespace}.{schema}");

    /// <summary>A scalar has no members to disagree about: a shape it was served for is left for another type to carry.</summary>
    private static bool HasMembers(Type type) => TcmsJson.Options.GetTypeInfo(ElementType(type)).Kind != JsonTypeInfoKind.None;

    /// <summary>A list or array body is about what it lists.</summary>
    private static Type ElementType(Type type) =>
        TcmsJson.Options.GetTypeInfo(type) is { ElementType: { } element } ? ElementType(element) : type;
}
