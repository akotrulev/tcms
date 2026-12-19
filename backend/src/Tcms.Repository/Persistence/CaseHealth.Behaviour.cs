using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Persistence;

public sealed partial class CaseHealth
{
    /// <summary>What a last result written before the column existed says its configuration was: no name anybody can have given one.</summary>
    private const string UnknownConfiguration = "";

    /// <summary>The signals raised, most severe first.</summary>
    internal IReadOnlyList<RaisedSignal> Signals() => HealthSignals.Rank(HealthSignals.All.Where(entry => entry.IsRaised(this)));

    internal LastResult? LastResult() => ResultOf(CaseId, LastExecutedAt, LastStatusKind, LastReleaseVersion, LastConfigurationName);

    /// <summary>
    /// The last result, keyed on the moment rather than the kind: a row with a moment and no kind is an incomplete real result,
    /// where keying the other way would call it "never run". A row from before <c>last_configuration_name</c> answers
    /// <see cref="UnknownConfiguration"/>, so a required wire field is never null.
    /// </summary>
    internal static LastResult? ResultOf(
        Guid caseId, DateTime? executedAt, string? statusKind, string? releaseVersion, string? configurationName) =>
        executedAt is { } moment
            ? new LastResult(
                configurationName ?? UnknownConfiguration,
                Wire.Instant(moment),
                releaseVersion,
                ContractEnum.Parse<StatusKind>(
                    statusKind ?? throw new InvalidOperationException($"Case {caseId} has a last execution time and no status kind.")))
            : null;
}
