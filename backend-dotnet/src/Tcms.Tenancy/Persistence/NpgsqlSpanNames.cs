using System.Collections.Frozen;
using Npgsql;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Names Npgsql's command spans by their SQL operation (<c>SELECT</c>, <c>UPDATE</c>) rather than Npgsql's default, the
/// database name, which names every span the same. The name comes from a fixed list, never from the text itself.
/// </summary>
internal static class NpgsqlSpanNames
{
    /// <summary>A command whose first keyword is not on the list, or a batch with no command.</summary>
    public const string Fallback = "postgresql";

    private static readonly FrozenSet<string> Operations = FrozenSet.Create(
        StringComparer.Ordinal,
        "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "WITH", "BEGIN", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE",
        "SET", "SHOW", "LOCK", "CALL", "COPY", "CREATE", "ALTER", "DROP", "TRUNCATE", "GRANT", "REVOKE");

    public static string ForCommand(NpgsqlCommand command) => For(command.CommandText);

    public static string ForBatch(NpgsqlBatch batch) =>
        batch.BatchCommands.Count == 0 ? Fallback : For(batch.BatchCommands[0].CommandText);

    internal static string For(string? sql)
    {
        var text = sql.AsSpan().TrimStart();
        var end = text.IndexOfAny(" \t\r\n(;");
        var keyword = (end < 0 ? text : text[..end]).ToString().ToUpperInvariant();
        return Operations.Contains(keyword) ? keyword : Fallback;
    }
}
