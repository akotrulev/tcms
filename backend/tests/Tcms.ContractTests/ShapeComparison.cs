using System.Text.Json.Serialization.Metadata;
using Tcms.Http;
using YamlDotNet.RepresentationModel;

namespace Tcms.ContractTests;

/// <summary>
/// One contract schema against the CLR type serving it, member for member in both directions, all the way down. Member names
/// are read from <see cref="TcmsJson.Options"/>, so they are the names the server puts on the wire or accepts from it.
/// </summary>
internal sealed class ShapeComparison(OpenApiContract contract)
{
    private readonly Dictionary<YamlMappingNode, HashSet<(Type, bool)>> _compared = new(ReferenceEqualityComparer.Instance);

    /// <summary>By <c>location.member (Type)</c>, the reading of what disagrees there.</summary>
    public SortedDictionary<string, string> Divergences { get; } = new(StringComparer.Ordinal);

    /// <summary>Every schema node some type's members were compared with.</summary>
    public IReadOnlyCollection<YamlMappingNode> Compared => _compared.Keys;

    /// <summary>Compares every candidate and keeps the one that disagrees least: where one matches, nothing is recorded.</summary>
    public void CompareWithClosest(
        string subject, IEnumerable<(string Location, YamlMappingNode Schema, Type Type)> candidates, bool bound)
    {
        var closest = candidates
            .Select(candidate =>
            {
                var attempt = new ShapeComparison(contract);
                attempt.Compare(candidate.Location, candidate.Schema, candidate.Type, bound);
                return attempt;
            })
            .MinBy(attempt => attempt.Divergences.Count);
        if (closest is null)
        {
            Divergences[subject] = "nothing on the other side to compare with";
            return;
        }

        foreach (var (at, reading) in closest.Divergences)
        {
            Divergences[at] = reading;
        }

        foreach (var (node, types) in closest._compared)
        {
            foreach (var seen in types)
            {
                FirstVisit(node, seen);
            }
        }
    }

    /// <param name="bound">Whether the type is read from the wire (its settable members) or written to it (its readable ones).</param>
    public void Compare(string location, YamlMappingNode schema, Type type, bool bound)
    {
        if (OpenApiContract.SchemaNameOf(schema) is { } name)
        {
            location = name;
            schema = contract.Resolve(schema);
        }

        var info = TcmsJson.Options.GetTypeInfo(Nullable.GetUnderlyingType(type) ?? type);
        var declared = contract.PropertiesOf(schema);
        switch (info.Kind)
        {
            case JsonTypeInfoKind.Object:
                CompareMembers(location, schema, declared, info, bound);
                break;
            case JsonTypeInfoKind.Enumerable when contract.ElementOf(schema, "items") is { } items:
                Compare($"{location}[]", items, info.ElementType!, bound);
                break;
            case JsonTypeInfoKind.Dictionary when declared.Count == 0:
                if (contract.ElementOf(schema, "additionalProperties") is { } values)
                {
                    Compare($"{location}.*", values, info.ElementType!, bound);
                }

                break;
            case JsonTypeInfoKind.None when declared.Count == 0 && contract.ElementOf(schema, "items") is null:
                break;
            default:
                Diverge(location, info.Type, "UNTYPED — the contract declares a shape and the type does not carry it");
                break;
        }
    }

    private void CompareMembers(
        string location,
        YamlMappingNode schema,
        IReadOnlyDictionary<string, YamlMappingNode> declared,
        JsonTypeInfo info,
        bool bound)
    {
        if (!FirstVisit(schema, (info.Type, bound)))
        {
            return;
        }

        var members = info.Properties
            .Where(property => bound ? property.Set is not null || property.AssociatedParameter is not null : property.Get is not null)
            .ToDictionary(property => property.Name, property => property.PropertyType, StringComparer.Ordinal);
        foreach (var missing in declared.Keys.Where(property => !members.ContainsKey(property)))
        {
            Diverge($"{location}.{missing}", info.Type, "CONTRACT-ONLY — declared, and the type has no such member");
        }

        foreach (var (member, memberType) in members)
        {
            if (declared.TryGetValue(member, out var property))
            {
                Compare($"{location}.{member}", property, memberType, bound);
            }
            else
            {
                Diverge($"{location}.{member}", info.Type, "SERVER-ONLY — the type has it and the contract declares it nowhere");
            }
        }
    }

    private void Diverge(string at, Type type, string reading) => Divergences[$"{at} ({type.Name})"] = reading;

    private bool FirstVisit(YamlMappingNode node, (Type, bool) seen)
    {
        if (!_compared.TryGetValue(node, out var types))
        {
            _compared[node] = types = [];
        }

        return types.Add(seen);
    }
}
