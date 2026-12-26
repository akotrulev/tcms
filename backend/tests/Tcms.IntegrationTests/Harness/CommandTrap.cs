using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Springs once on the host's next command whose SQL holds <see cref="Arm"/>'s marker, after the host's own command
/// interceptors, so the request is then holding whatever connection it holds while a query runs.
/// </summary>
public sealed class CommandTrap : DbCommandInterceptor
{
    private Armed? armed;

    public void Arm(string marker, Func<CancellationToken, Task> spring) => armed = new Armed(marker, spring);

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (armed is { } trap && command.CommandText.Contains(trap.Marker, StringComparison.Ordinal)
            && Interlocked.CompareExchange(ref armed, null, trap) == trap)
        {
            await trap.Spring(cancellationToken);
        }

        return result;
    }

    private sealed record Armed(string Marker, Func<CancellationToken, Task> Spring);
}
