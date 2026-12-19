using System.Reflection;
using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.ContractGen.Tests;

/// <summary>
/// A member the contract lists in its schema's <c>required</c> array is non-nullable in C#; a member it
/// leaves out is nullable, whether or not the schema also says <c>nullable: true</c>.
/// </summary>
[TestFixture]
public sealed class RequiredMembersTests
{
    private static readonly NullabilityInfoContext Nullability = new();

    [TestCase(typeof(Problem), "type")]
    [TestCase(typeof(Problem), "status")]
    [TestCase(typeof(UserRef), "id")]
    [TestCase(typeof(BulkOperation), "caseIds")]
    [TestCase(typeof(CaseQuarantineInput), "quarantined")]
    [TestCase(typeof(SuiteInput), "name")]
    public void Should_BeNonNullable_When_TheMemberIsRequired(Type schema, string member)
    {
        Assert.That(ReadState(schema, member), Is.EqualTo(NullabilityState.NotNull));
    }

    [TestCase(typeof(Problem), "permission")]
    [TestCase(typeof(Problem), "line")]
    [TestCase(typeof(UserRef), "avatarUrl")]
    [TestCase(typeof(BulkOperation), "dryRun")]
    [TestCase(typeof(CaseQuarantineInput), "reason")]
    [TestCase(typeof(SuiteInput), "caseIds")]
    public void Should_BeNullable_When_TheMemberIsOptional(Type schema, string member)
    {
        Assert.That(ReadState(schema, member), Is.EqualTo(NullabilityState.Nullable));
    }

    private static NullabilityState ReadState(Type schema, string jsonName)
    {
        var property = schema.GetProperties()
            .Single(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name == jsonName);
        return Nullability.Create(property).ReadState;
    }
}
