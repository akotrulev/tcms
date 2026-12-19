using System.Collections;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tcms.Http.Contract;

namespace Tcms.ContractTests;

/// <summary>
/// The Java <c>ContractEnumTest</c>: the wire's closed sets against the server's. The server serves every named enum as its
/// generated model, so that model is each enum's first owner; <see cref="Restatements"/> are the places the server spells the
/// same set again — an enum of its own, the strings a column stores, a list it checks input against — and each must agree.
/// </summary>
[TestFixture]
public sealed partial class ContractEnumTests
{
    private static readonly Restatement[] Restatements =
    [
        new("ReviewSubjectType", "Tcms.Project.ReviewSubjectType"),
        new("ReviewState", "Tcms.Project.Persistence.ReviewStates"),
        new("ReviewVerdict", "Tcms.Project.Persistence.ReviewVerdicts"),
        new("EditAfterApproval", "Tcms.Project.EditAfterApprovalMode"),
        new("HealthSignal", "Tcms.Repository.Cases.HealthSignals", "All"),
        new("AggregationPolicy", "Tcms.Reporting.AggregationPolicy"),
        new("ProjectColor", "Tcms.Project.Persistence.Project", "Colors"),
        new("ProposalStatus", "Tcms.Repository.Persistence.AiProposal") { Constants = @"^(?!Source|Unverified)" },
        new("VerdictSource", "Tcms.Repository.Persistence.AiProposal") { Constants = "^Source" },
        new("IngestionStatus", "Tcms.Execution.Persistence.IngestionStatuses") { WrittenOnly = true },
        new("SocialProvider", "Tcms.Identity.SocialProviderKey"),
        new("IdentityProviderKind", "Tcms.Identity.Persistence.ProviderKind"),
        new("PermissionQualifier", "Tcms.Identity.PermissionQualifier"),
        new("PermissionKey", "Tcms.Identity.PermissionKeys", "All"),
        new("ImportRunStatus", "Tcms.Tracker.Persistence.ImportRun"),
        new("NotificationDeliveryStatus", "Tcms.Integration.Persistence.NotificationDelivery"),
        new("NotificationEventType", "Tcms.Integration.Notifications.NotificationEvents", "Deliverable"),
    ];

    /// <summary>Server sets that carry a contract enum's name and are not it.</summary>
    private static readonly IReadOnlyDictionary<string, string> Homonyms = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tcms.Reporting.ReportFormat"] =
            "what a report's bytes are (`ReportJob.format`, a string on the wire), not the dialect a CI job posted",
    };

    /// <summary>Members on one side and not the other, by <c>Schema.MEMBER</c>, each with which side and why.</summary>
    private static readonly IReadOnlyDictionary<string, string> DivergenceByDecision = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["PermissionQualifier.NONE"] =
            "SERVER-ONLY: it means `not held`, and a permission the caller lacks is an absent entry, never one qualified to it",
    };

    private IReadOnlyDictionary<string, IReadOnlyList<string>> _schemas = null!;

    [OneTimeSetUp]
    public void ReadTheContract() => _schemas = OpenApiContract.Load().EnumSchemas();

    [Test]
    public void Should_HaveAnOwner_When_TheContractNamesAnEnum()
    {
        var unowned = _schemas.Keys.Where(schema => GeneratedEnum(schema) is null);
        var outlived = Restatements.Select(restatement => restatement.Schema).Where(schema => !_schemas.ContainsKey(schema));

        Assert.Multiple(() =>
        {
            Assert.That(_schemas, Has.Count.GreaterThan(10), "components.schemas has moved");
            Assert.That(unowned, Is.Empty, "no generated enum serves it");
            Assert.That(outlived, Is.Empty, "a restatement of an enum the contract no longer declares");
        });
    }

    [Test]
    public void Should_HoldTheSameMembers_When_TheServerSpellsAContractEnum()
    {
        var divergences = Divergences();

        Assert.Multiple(() =>
        {
            Assert.That(Restatements, Has.Length.GreaterThan(10));
            Assert.That(
                divergences.Where(divergence => !DivergenceByDecision.ContainsKey(divergence.Key))
                    .Select(divergence => $"{divergence.Key}: {divergence.Value}"),
                Is.Empty);
        });
    }

    [Test]
    public void Should_StillDiverge_When_ADivergenceIsRecorded() =>
        Assert.That(DivergenceByDecision.Keys.Except(Divergences().Keys), Is.Empty, "the gap closed; delete the entry");

    [Test]
    public void Should_BeListedOrExplained_When_AServerSetCarriesAContractEnumsName()
    {
        var namesakes = ServerCode.Types()
            .Where(type => type.Namespace != typeof(Problem).Namespace)
            .Where(type => _schemas.Keys.Any(schema => type.Name == schema || type.Name == schema + "s" || type.Name == schema + "es"))
            .Where(type => type.IsEnum || (type.IsAbstract && type.IsSealed && WireConstants(type, "").Count > 1))
            .Select(type => type.FullName!)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                namesakes.Except(Restatements.Select(restatement => restatement.Owner)).Except(Homonyms.Keys),
                Is.Empty,
                "a second spelling nothing compares: list it, or record what tells the two apart");
            Assert.That(Homonyms.Keys.Except(namesakes), Is.Empty, "the collision is gone; delete the entry");
        });
    }

    /// <summary>By <c>Schema.MEMBER</c>, over every generated enum and every restatement.</summary>
    private Dictionary<string, string> Divergences()
    {
        var owners = _schemas.Keys
            .Select(schema => (Schema: schema, Owner: GeneratedEnum(schema)!.Name, Members: MembersOf(GeneratedEnum(schema)!)))
            .Concat(Restatements.Select(restatement => (restatement.Schema, restatement.Owner, Members: MembersOf(restatement))));

        var divergences = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (schema, owner, members) in owners)
        {
            foreach (var member in members.Except(_schemas[schema], StringComparer.Ordinal))
            {
                divergences[$"{schema}.{member}"] = $"SERVER-ONLY — {owner} holds it and no generated client has a name for it";
            }

            var promised = Restatements.Any(restatement => restatement.Owner == owner && restatement.WrittenOnly)
                ? []
                : _schemas[schema];
            foreach (var member in promised.Except(members, StringComparer.Ordinal))
            {
                divergences[$"{schema}.{member}"] = $"CONTRACT-ONLY — the wire promises it and {owner} does not hold it";
            }
        }

        return divergences;
    }

    private static Type? GeneratedEnum(string schema) =>
        typeof(Problem).Assembly.GetType($"{typeof(Problem).Namespace}.{schema}") is { IsEnum: true } type ? type : null;

    private static IReadOnlyList<string> MembersOf(Restatement restatement)
    {
        var type = ServerCode.TypeNamed(restatement.Owner);
        if (restatement.Property is null)
        {
            return type.IsEnum ? MembersOf(type) : WireConstants(type, restatement.Constants);
        }

        const BindingFlags Static = BindingFlags.Public | BindingFlags.Static;
        var values = type.GetProperty(restatement.Property, Static)?.GetValue(null)
            ?? type.GetField(restatement.Property, Static)!.GetValue(null);
        return ((IEnumerable)values!).Cast<object>()
            .Select(value => value as string ?? value.GetType().GetProperty("Signal")!.GetValue(value)!.ToString()!)
            .ToList();
    }

    /// <summary>An enum's members as the server spells them: the declared wire name, else the name in upper snake case.</summary>
    private static IReadOnlyList<string> MembersOf(Type enumType) =>
        enumType.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name
                ?? WordStart().Replace(field.Name, "_").ToUpperInvariant())
            .ToList();

    /// <summary>The string constants of a class whose names match <paramref name="named"/>; a sentence is not a member.</summary>
    private static IReadOnlyList<string> WireConstants(Type type, string named) =>
        type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string) && Regex.IsMatch(field.Name, named))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Where(value => !value.Contains(' ', StringComparison.Ordinal))
            .ToList();

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordStart();

    /// <summary>One server spelling of a contract enum: an enum, a class's constants, or a static list it holds.</summary>
    private sealed record Restatement(string Schema, string Owner, string? Property = null)
    {
        public string Constants { get; init; } = "";

        /// <summary>
        /// The owner names only the values this server writes, not the whole set: the async states are the contract's and
        /// nothing here writes them, so only a value the contract lacks is a disagreement.
        /// </summary>
        public bool WrittenOnly { get; init; }
    }
}
