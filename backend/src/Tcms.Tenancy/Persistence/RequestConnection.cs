using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// An HTTP request's one database connection. After <see cref="Begin"/>, the connection the context opens for its next
/// command stays open for the commands after it, instead of one open per query. <see cref="ReleaseAsync"/> gives it back
/// before anything slow that is not the database, and the command after that keeps one again. Scoped: one per
/// <see cref="TcmsDbContext"/>, as the context's own interceptor. In a scope nothing began (a child scope, a job, the
/// outbox, a verb) a connection is opened per query, as EF Core does.
/// </summary>
/// <remarks>
/// <para>Isolation is unchanged: the connection opens through <see cref="CompanyConnectionInterceptor"/>, in a scope whose
/// company is set once, and Npgsql resets it when it goes back. Keeping it is one more count on EF Core's own open/close
/// counter, so a transaction or an open reader keeps the connection past a release.</para>
/// <para>The ambient value can only give a connection back. It chooses no company, which is why it may be an
/// <see cref="AsyncLocal{T}"/> where <see cref="CompanyContext"/> may not.</para>
/// </remarks>
public sealed class RequestConnection : DbCommandInterceptor
{
    private static readonly AsyncLocal<RequestConnection?> Current = new();

    private DbContext? kept;
    private bool keeping;

    /// <summary>Gives the current request's connection back to the pool. Does nothing outside a request.</summary>
    public static Task ReleaseAsync() => Current.Value?.GiveBackAsync() ?? Task.CompletedTask;

    /// <summary><see cref="ReleaseAsync"/> for a caller that cannot await.</summary>
    internal static void Release() => Current.Value?.GiveBack();

    /// <summary>From here the calling request keeps its connection.</summary>
    internal void Begin()
    {
        keeping = true;
        Current.Value = this;
    }

    /// <summary>Gives the connection back and keeps none after it: the request is over, or its response has started.</summary>
    internal Task EndAsync()
    {
        keeping = false;
        return GiveBackAsync();
    }

    internal Task GiveBackAsync() =>
        Interlocked.Exchange(ref kept, null) is { } context ? context.Database.CloseConnectionAsync() : Task.CompletedTask;

    internal void GiveBack() => Interlocked.Exchange(ref kept, null)?.Database.CloseConnection();

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await KeepAsync(eventData, cancellationToken);
        return result;
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        await KeepAsync(eventData, cancellationToken);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await KeepAsync(eventData, cancellationToken);
        return result;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Keep(eventData);
        return result;
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Keep(eventData);
        return result;
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Keep(eventData);
        return result;
    }

    private async ValueTask KeepAsync(CommandEventData eventData, CancellationToken cancellationToken)
    {
        if (keeping && kept is null && eventData.Context is { } context)
        {
            await context.Database.OpenConnectionAsync(cancellationToken);
            kept = context;
        }
    }

    private void Keep(CommandEventData eventData)
    {
        if (keeping && kept is null && eventData.Context is { } context)
        {
            context.Database.OpenConnection();
            kept = context;
        }
    }
}
