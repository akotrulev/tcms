using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Narrows a host's company list, which every walk over the companies starts from, to those created since
/// <paramref name="since"/>. The run shares one database, so without it a gateway claim visits every company every earlier
/// test left behind, and near the end of a run outlasts the client's request limit (plan 044 D25).
/// </summary>
public sealed class OwnCompaniesOnly(DateTime since) : DbCommandInterceptor
{
    private const string Order = "ORDER BY c.created_at, c.id";

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CommandText.Contains("FROM company AS c", StringComparison.Ordinal)
            && command.CommandText.EndsWith(Order, StringComparison.Ordinal)
            && !command.CommandText.Contains("WHERE", StringComparison.Ordinal))
        {
            command.CommandText = command.CommandText.Replace(
                Order, $"WHERE c.created_at >= @own_since\n{Order}", StringComparison.Ordinal);
            command.Parameters.Add(new NpgsqlParameter("own_since", since));
        }

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
