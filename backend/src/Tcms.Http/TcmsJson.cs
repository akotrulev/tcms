using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Tcms.Http.Contract;

namespace Tcms.Http;

/// <summary>
/// The one set of JSON settings (plan 025 §6): camelCase members, enums as their contract strings,
/// instants ending in <c>Z</c>, and nulls written — except on <see cref="Problem"/>.
/// </summary>
public static class TcmsJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>
    /// Applies the settings to an options instance someone else owns — the framework's
    /// <c>JsonOptions</c>, so an endpoint's response and a <see cref="ProblemResult"/> agree.
    /// </summary>
    public static void Apply(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PropertyNameCaseInsensitive = true;
        options.NumberHandling = JsonNumberHandling.AllowReadingFromString;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new UtcInstantJsonConverter());
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(OmitAbsentProblemMembers);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Apply(options);
        options.MakeReadOnly();
        return options;
    }

    /// <summary>
    /// <see cref="Problem"/>'s optional members — <c>errors</c>, <c>permission</c>, <c>scope</c>,
    /// <c>line</c> — are left out when null, as the Java record's <c>NON_NULL</c> did, so a 409 does not
    /// carry an empty <c>errors</c> a client could read as "no field was wrong". Optional is read off the
    /// generated record's nullability, which follows the contract's <c>required</c> array (B1).
    /// </summary>
    private static void OmitAbsentProblemMembers(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(Problem))
        {
            return;
        }

        var nullability = new NullabilityInfoContext();
        foreach (var property in typeInfo.Properties)
        {
            if (property.AttributeProvider is PropertyInfo member
                && nullability.Create(member).ReadState == NullabilityState.Nullable)
            {
                property.ShouldSerialize = static (_, value) => value is not null;
            }
        }
    }
}
