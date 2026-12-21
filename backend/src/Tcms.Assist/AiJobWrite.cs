using Tcms.Http.Contract;
using AiJobView = Tcms.Http.Contract.AiJob;

namespace Tcms.Assist;

/// <summary>What became of a person's write to a job.</summary>
internal abstract record AiJobWrite
{
    private AiJobWrite()
    {
    }

    public sealed record Written(AiJobView View) : AiJobWrite;

    public sealed record Claimed(AiJobRun Run) : AiJobWrite;

    /// <summary>The project has no such job.</summary>
    public sealed record Missing : AiJobWrite;

    /// <summary>The job's state does not allow it.</summary>
    public sealed record Refused : AiJobWrite;
}
