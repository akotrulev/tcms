using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Sets <c>app.current_company</c>, the GUC every RLS policy reads, on each connection the context opens
/// (plan 025 §5, D7): the scope's company, or <c>''</c> for the instance scope — the second spelling of
/// "unset", which the policies' <c>nullif(…, '')</c> reads as zero rows. A scope with no company at all
/// throws <see cref="CompanyContextMissingException"/> instead of running anything.
/// </summary>
/// <remarks>
/// Session-level (<c>is_local = false</c>), because it is set per connection rather than per transaction,
/// and Npgsql's pool reset (<c>DISCARD ALL</c>) clears it when the connection goes back. The Java set it per
/// transaction, so a query outside one ran with no company and silently read zero rows.
/// </remarks>
public sealed class CompanyConnectionInterceptor(ICompanyContext companyContext) : DbConnectionInterceptor
{
    public const string SetCompanySql = "SELECT set_config('app.current_company', @company, false)";

    public const string CompanyParameter = "company";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = SetCompanyCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = SetCompanyCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand SetCompanyCommand(DbConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var value = GucValue();
        var command = connection.CreateCommand();
        command.CommandText = SetCompanySql;
        var parameter = command.CreateParameter();
        parameter.ParameterName = CompanyParameter;
        parameter.DbType = DbType.String;
        parameter.Value = value;
        command.Parameters.Add(parameter);
        return command;
    }

    private string GucValue() =>
        companyContext switch
        {
            { CompanyId: { } companyId } => companyId.ToString("D", CultureInfo.InvariantCulture),
            { IsInstance: true } => string.Empty,
            _ => throw new CompanyContextMissingException(),
        };
}
