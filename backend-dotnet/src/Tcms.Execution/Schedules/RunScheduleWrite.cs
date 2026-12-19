using Microsoft.EntityFrameworkCore;
using ScheduleView = Tcms.Http.Contract.RunSchedule;

namespace Tcms.Execution.Schedules;

/// <summary>What a run-schedule write came to — the Java <c>RunScheduleService.Outcome</c>.</summary>
public abstract record RunScheduleWrite
{
    private RunScheduleWrite()
    {
    }

    /// <summary>The refusal a project gate answers with, or null when it let the caller through.</summary>
    internal static RunScheduleWrite? RefusedBy(ProjectScope.Gate gate) => gate switch
    {
        ProjectScope.Gate.Allowed => null,
        ProjectScope.Gate.Denied => new Forbidden(),
        _ => new NotFound(),
    };

    /// <summary>A write that lost the race on <c>lock_version</c> — another save, or a fire — answers <see cref="Stale"/>.</summary>
    internal static async Task<RunScheduleWrite> OrStaleAsync(Func<Task<RunScheduleWrite>> write)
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

    public sealed record NotFound : RunScheduleWrite;

    public sealed record Forbidden : RunScheduleWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RunScheduleWrite;

    public sealed record Created(ScheduleView View) : RunScheduleWrite;

    public sealed record Updated(ScheduleView View) : RunScheduleWrite;

    public sealed record Deleted : RunScheduleWrite;

    public sealed record Stale : RunScheduleWrite;
}
