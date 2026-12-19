using System.Text;
using Npgsql;
using Tcms.Http;

namespace Tcms.Reporting;

/// <summary>
/// What an aggregate execution report was asked to cover — the Java <c>AggregateSelection</c>: parsed once and compiled to one
/// set of predicates over <c>execution_fact</c>, so every section of the report narrows identically.
/// </summary>
/// <remarks>
/// A facet appears in the SQL only when it has members, so no selection at all is the whole project. A date bound drops the
/// results that carry no time, and the upper bound is excluded so two adjacent ranges never count one result twice.
/// </remarks>
internal sealed record AggregateSelection(
    AggregationPolicy Policy,
    IReadOnlyList<Guid> PlanIds,
    IReadOnlyList<Guid> ConfigurationIds,
    IReadOnlyList<Guid> FeatureIds,
    IReadOnlyList<string> SuitePaths,
    IReadOnlyList<string> AutomationStatuses,
    IReadOnlyList<string> Sources,
    DateTimeOffset? From,
    DateTimeOffset? To)
{
    public bool IsWholeProject =>
        PlanIds.Count == 0 && ConfigurationIds.Count == 0 && FeatureIds.Count == 0 && SuitePaths.Count == 0
        && AutomationStatuses.Count == 0 && Sources.Count == 0 && From is null && To is null;

    /// <exception cref="ArgumentException">An unknown policy, a malformed facet or a range that covers nothing.</exception>
    public static AggregateSelection Parse(ReportParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var policy = PolicyOf(parameters.OptionalText("policy"));
        var from = parameters.OptionalInstant("from");
        var to = parameters.OptionalInstant("to");
        if (to < from)
        {
            throw ReportRefusal.Because("'to' is before 'from', so the range covers nothing");
        }

        return new AggregateSelection(
            policy,
            parameters.IdList("planIds"),
            parameters.IdList("configurationIds"),
            parameters.IdList("featureIds"),
            parameters.TextList("suitePaths"),
            parameters.TextList("automationStatuses"),
            parameters.TextList("sources"),
            from,
            to);
    }

    /// <summary>
    /// The predicates on <c>execution_fact f</c>, each beginning with <c>AND</c>. Every value is a named parameter, the suite
    /// paths included. <c>&amp;&amp;</c> and the <c>OR</c> over paths are unions: a facet list assembles a selection.
    /// </summary>
    public string Where()
    {
        var sql = new StringBuilder();
        if (PlanIds.Count > 0)
        {
            sql.Append(" AND f.plan_id = ANY(@planIds)");
        }

        if (ConfigurationIds.Count > 0)
        {
            sql.Append(" AND f.configuration_id = ANY(@configurationIds)");
        }

        if (AutomationStatuses.Count > 0)
        {
            sql.Append(" AND f.automation_status = ANY(@automationStatuses)");
        }

        if (Sources.Count > 0)
        {
            sql.Append(" AND f.source = ANY(@sources)");
        }

        if (FeatureIds.Count > 0)
        {
            sql.Append(" AND f.feature_ids && @featureIds");
        }

        if (SuitePaths.Count > 0)
        {
            sql.Append(" AND (")
                .AppendJoin(" OR ", SuitePaths.Select((_, i) => FormattableString.Invariant($"f.suite_path <@ CAST(@suitePath{i} AS ltree)")))
                .Append(')');
        }

        if (From is not null)
        {
            sql.Append(" AND f.executed_at >= @from");
        }

        if (To is not null)
        {
            sql.Append(" AND f.executed_at < @to");
        }

        return sql.ToString();
    }

    /// <summary>A new parameter for every name <see cref="Where"/> used: an Npgsql parameter belongs to one command.</summary>
    public IReadOnlyList<NpgsqlParameter> Parameters()
    {
        var parameters = new List<NpgsqlParameter>();
        AddArray(parameters, "planIds", PlanIds);
        AddArray(parameters, "configurationIds", ConfigurationIds);
        AddArray(parameters, "automationStatuses", AutomationStatuses);
        AddArray(parameters, "sources", Sources);
        AddArray(parameters, "featureIds", FeatureIds);
        parameters.AddRange(SuitePaths.Select((path, i) => new NpgsqlParameter<string>(FormattableString.Invariant($"suitePath{i}"), path)));
        if (From is { } from)
        {
            parameters.Add(new NpgsqlParameter<DateTimeOffset>("from", from));
        }

        if (To is { } to)
        {
            parameters.Add(new NpgsqlParameter<DateTimeOffset>("to", to));
        }

        return parameters;
    }

    /// <summary>
    /// What this report narrowed on, in a fixed order. Not the request verbatim, which the report header prints, so a reader
    /// can see a facet that was sent and not understood.
    /// </summary>
    public IReadOnlyList<ReportModel.Entry> Applied()
    {
        var entries = new List<ReportModel.Entry> { new("Aggregation policy", Policy.ToString()) };
        if (IsWholeProject)
        {
            entries.Add(new("Selection", "Every recorded execution in this project"));
            return entries;
        }

        AddCount(entries, "Plans", PlanIds.Count);
        AddCount(entries, "Configurations", ConfigurationIds.Count);
        AddCount(entries, "Features", FeatureIds.Count);
        AddList(entries, "Suites", SuitePaths);
        AddList(entries, "Automation status", AutomationStatuses);
        AddList(entries, "Source", Sources);
        if (From is not null || To is not null)
        {
            var from = From is { } start ? UtcInstantJsonConverter.Format(start) : "the beginning";
            var to = To is { } end ? UtcInstantJsonConverter.Format(end) : "now";
            entries.Add(new("Executed between", $"{from} and {to} (upper bound excluded)"));
        }

        return entries;
    }

    /// <summary>Matched by name only: <c>Enum.TryParse</c> would also take <c>0</c>.</summary>
    private static AggregationPolicy PolicyOf(string? requested)
    {
        if (requested is null)
        {
            return AggregationPolicy.LATEST;
        }

        foreach (var policy in Enum.GetValues<AggregationPolicy>())
        {
            if (string.Equals(policy.ToString(), requested.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return policy;
            }
        }

        throw ReportRefusal.Because(
            $"'{requested}' is not an aggregation policy. Use one of: {string.Join(", ", Enum.GetNames<AggregationPolicy>())}");
    }

    private static void AddArray<T>(List<NpgsqlParameter> parameters, string name, IReadOnlyList<T> values)
    {
        if (values.Count > 0)
        {
            parameters.Add(new NpgsqlParameter<T[]>(name, [.. values]));
        }
    }

    private static void AddCount(List<ReportModel.Entry> entries, string label, int count)
    {
        if (count > 0)
        {
            entries.Add(new(label, FormattableString.Invariant($"{count} selected")));
        }
    }

    private static void AddList(List<ReportModel.Entry> entries, string label, IReadOnlyList<string> values)
    {
        if (values.Count > 0)
        {
            entries.Add(new(label, string.Join(", ", values)));
        }
    }
}
