namespace Tcms.Server.Seeding;

/// <summary>What the seeders ask of the database context itself: reads no module service serves, and forgetting.</summary>
public interface IDemoStore
{
    /// <summary>The project holding <paramref name="key"/> in the company the scope is entered in, or null.</summary>
    Task<Guid?> ProjectIdByKeyAsync(string key, CancellationToken cancellationToken);

    /// <summary>Whether the project already holds a case that is not deleted, which is what leaves it alone on a re-run.</summary>
    Task<bool> HasLiveCasesAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>The project's result statuses by name; of two with one name, the first in position order.</summary>
    Task<IReadOnlyDictionary<string, Guid>> ResultStatusIdsAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the issue Blocked with its reason, as <paramref name="userId"/> at <paramref name="now"/>, in the status it is in. The
    /// demo seed's one write of the mark, because no module service blocks an issue yet (plan 037 B3 adds one).
    /// </summary>
    Task MarkBlockedAsync(string issueKey, string reason, Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets every tracked row. The Java ran every service call in its own persistence context; a service here expects one
    /// request's: staffing, asked a second time about the same person, refuses to track the rows the previous project left.
    /// </summary>
    void Forget();
}
