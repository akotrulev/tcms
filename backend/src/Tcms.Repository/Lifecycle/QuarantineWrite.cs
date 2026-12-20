using Tcms.Http.Contract;

namespace Tcms.Repository.Lifecycle;

/// <summary>What a quarantine did (the Java <c>CaseQuarantineService.Outcome</c>), sealed so the endpoint's mapping is exhaustive.</summary>
internal abstract record QuarantineWrite
{
    private QuarantineWrite()
    {
    }

    /// <summary>Unreachable project, a case that is not in it, or a deleted case: one bodiless 404.</summary>
    public sealed record NotFound : QuarantineWrite;

    /// <summary>Reachable, and <c>project:contribute</c> is not held.</summary>
    public sealed record Forbidden : QuarantineWrite;

    /// <summary>A quarantine with no reason: the board card is only actionable next to why, and by whom.</summary>
    public sealed record Invalid(string Field, string Message) : QuarantineWrite;

    /// <summary>Recorded, already rendered, so the decider is named inside the service's transaction.</summary>
    public sealed record Done(CaseFlake Flake) : QuarantineWrite;
}
