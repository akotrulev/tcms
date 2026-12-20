using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A case request body written member by member, the way the Java tests built theirs as a map (plan 027 Q3): a member left
/// out is absent on the wire, a member set to <c>null</c> is an explicit <c>null</c>, and the order is the order written.
/// The case endpoints read the two differently — absent leaves a column alone, <c>null</c> clears it — which a typed input
/// that always sends every member cannot say.
/// </summary>
public sealed class CaseBody
{
    private readonly JsonObject members = [];

    /// <summary>
    /// The payload the SPA's editor submits on create: every field it renders and none it does not, filed in
    /// <paramref name="suiteId"/>, with two steps of no id.
    /// </summary>
    public static CaseBody NewCase(string title, Guid suiteId) =>
        Common(title, suiteId).With("steps", new[] { Step(null, "Open the refund screen"), Step(null, "Submit") });

    /// <summary>
    /// The payload the SPA's editor submits on edit: the same fields, filed in <paramref name="suiteId"/>, carrying
    /// <paramref name="stepIds"/> as the ids of its three steps.
    /// </summary>
    public static CaseBody Edit(string title, Guid suiteId, UpdateStepIds stepIds)
    {
        ArgumentNullException.ThrowIfNull(stepIds);
        return Common(title, suiteId).With(
            "steps",
            new[]
            {
                Step(stepIds.One, "Open the refund screen"),
                Step(stepIds.Two, "Enter the full amount"),
                Step(stepIds.Three, "Submit"),
            });
    }

    /// <summary>The smallest legal edit: the four members the schema requires, and nothing else.</summary>
    public static CaseBody Delta(string title) =>
        new CaseBody()
            .With("title", title)
            .With("stepFormat", "STRUCTURED")
            .With("priority", "CRITICAL")
            .With("automationStatus", "MANUAL");

    /// <summary>A step of the structured lens: every member written, <c>keyword</c> null.</summary>
    public static CaseBody Step(Guid? id, string action) =>
        new CaseBody()
            .With("id", id?.ToString("D"))
            .With("keyword", null)
            .With("action", action)
            .With("testData", null)
            .With("expectedResult", null)
            .With("docString", null)
            .With("dataTable", null);

    /// <summary>A step of the Gherkin lens: the structured step with <paramref name="keyword"/> set.</summary>
    public static CaseBody GherkinStep(Guid? id, string keyword, string action) => Step(id, action).With("keyword", keyword);

    /// <summary>Sets <paramref name="name"/> to <paramref name="value"/>, replacing what was there; <c>null</c> is written as JSON <c>null</c>.</summary>
    public CaseBody With(string name, object? value)
    {
        members[name] = value switch
        {
            null => null,
            CaseBody body => body.members.DeepClone(),
            IEnumerable<CaseBody> bodies => new JsonArray(bodies.Select(body => body.members.DeepClone()).ToArray()),
            _ => JsonSerializer.SerializeToNode(value),
        };
        return this;
    }

    /// <summary>Leaves <paramref name="name"/> out of the body.</summary>
    public CaseBody Without(string name)
    {
        members.Remove(name);
        return this;
    }

    /// <summary>The members written, in order.</summary>
    public IReadOnlyList<string> Names => members.Select(member => member.Key).ToList();

    /// <summary>The body as sent.</summary>
    public string ToJson() => members.ToJsonString();

    /// <summary>A copy, so one test can vary a body it has already sent.</summary>
    public CaseBody Copy()
    {
        var copy = new CaseBody();
        foreach (var member in members)
        {
            copy.members[member.Key] = member.Value?.DeepClone();
        }

        return copy;
    }

    private static CaseBody Common(string title, Guid suiteId) =>
        new CaseBody()
            .With("title", title)
            .With("suiteId", suiteId.ToString("D"))
            .With("objective", "Prove a merchant can recover funds.")
            .With("description", "Refunds the whole captured amount.")
            .With("expectedOutcome", "The payment reaches REFUNDED.")
            .With("priority", "CRITICAL")
            .With("severity", "HIGH")
            .With("automationStatus", "MANUAL")
            .With("automationKey", null)
            .With("notAutomatableReason", null)
            .With("estimatedDurationSec", 240)
            .With("stepFormat", "STRUCTURED")
            .With("changeComment", null);
}

/// <summary>The ids of the three steps the update fixture's case <c>full</c> carries, in position order.</summary>
public sealed record UpdateStepIds(Guid One, Guid Two, Guid Three);
