using Microsoft.EntityFrameworkCore;
using ScheduleView = Tcms.Http.Contract.RunSchedule;

namespace Tcms.Execution.Schedules;

/// <summary>What a run-schedule write came to — the Java <c>RunScheduleService.Outcome</c>.</summary>
internal abstract record RunScheduleWrite
{
    private RunScheduleWrite()
    {
    }

    /// <summary>The refusal a project gate answers with, or null when it let the caller through.</summary>
    public static RunScheduleWrite? RefusedBy(ProjectScope.Gate gate) => gate switch
    {
        ProjectScope.Gate.Allowed => null,
        ProjectScope.Gate.Denied => new Forbidden(),
        _ => new NotFound(),
    };

    /// <summary>A write that lost the race on <c>lock_version</c> — another save, or a fire — answers <see cref="Stale"/>.</summary>
    public static async Task<RunScheduleWrite> OrStaleAsync(Func<Task<RunScheduleWrite>> write)
    {
        try
        {
            return await write();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new Stale();
        }
    }

    internal sealed record NotFound : RunScheduleWrite;

    internal sealed record Forbidden : RunScheduleWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RunScheduleWrite;

    internal sealed record Created(ScheduleView View) : RunScheduleWrite;

    internal sealed record Updated(ScheduleView View) : RunScheduleWrite;

    internal sealed record Deleted : RunScheduleWrite;

    internal sealed record Stale : RunScheduleWrite;
}
