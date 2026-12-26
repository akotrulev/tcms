using System.Collections.Concurrent;
using System.Diagnostics;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Counts the SQL statements the in-process host runs for one trace, from Npgsql's own spans. Every request of an
/// <see cref="ApiClient"/> carries that client's trace id, so fixtures running in parallel never count each other's.
/// </summary>
/// <remarks><c>set_config('app.current_company', …)</c> is counted apart: one runs per connection opened, not per query.</remarks>
public sealed class StatementCounter : IDisposable
{
    private readonly ConcurrentQueue<string> statements = new();
    private readonly ActivityListener listener;

    public StatementCounter(string traceId)
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Npgsql" or "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                if (span.Source.Name == "Npgsql"
                    && span.TraceId.ToHexString() == traceId
                    && span.GetTagItem("db.query.text") is string sql)
                {
                    statements.Enqueue(sql);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
    }

    /// <summary>The queries and writes, without the company set on each connection.</summary>
    public IReadOnlyList<string> Queries => statements.Where(sql => sql != CompanyConnectionInterceptor.SetCompanySql).ToList();

    /// <summary>How many connections were opened and given their company.</summary>
    public int ConnectionsOpened => statements.Count(sql => sql == CompanyConnectionInterceptor.SetCompanySql);

    /// <summary>Forgets what was counted, so a warm-up request is not part of the next count.</summary>
    public void Reset() => statements.Clear();

    public void Dispose() => listener.Dispose();
}
