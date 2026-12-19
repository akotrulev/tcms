using System.Text.Json;
using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Who a service is called as: the company its scope is set to, and the user it is told is asking.</summary>
public sealed record ServiceCaller(Guid CompanyId, Guid UserId);

/// <summary>A gated read's three answers, the Java <c>GateResult</c>'s.</summary>
public enum Reading
{
    /// <summary>No project the caller can reach.</summary>
    NotFound,

    /// <summary>Visible, and the permission is not held.</summary>
    Denied,

    Allowed,
}

/// <summary>A gated read: <see cref="Value"/> is set on <see cref="Reading.Allowed"/>, and may be null there for a row that is not the project's.</summary>
public sealed record Gated<T>(Reading Reading, T? Value)
    where T : class;

/// <summary>Every arm of the integration services' sealed <c>Outcome</c> types, one name each.</summary>
public enum Answered
{
    Saved,
    Deleted,
    Connected,
    Disconnected,
    Checked,
    Filed,
    NotFound,
    Forbidden,
    Invalid,
    Stale,
    Conflict,
    Duplicate,
    NotConnected,
    Unavailable,
}

/// <summary>
/// What a service write answered. <see cref="Served"/> is the service's view written with <see cref="TcmsJson.Options"/>, as the
/// endpoint would send it — so a test reads the keys it carries, not only the type it was generated from;
/// <see cref="Created"/> is the arm's flag (201 against 200); <see cref="InvalidFields"/> the <c>Invalid</c> arm's field names.
/// </summary>
public sealed record Written<T>(Answered Outcome, string? Served = null, bool Created = false, IReadOnlyList<string>? InvalidFields = null)
    where T : class
{
    /// <summary>The served view's text; throws, naming the arm, when the answer carried none.</summary>
    public string Body => Served ?? throw new InvalidOperationException($"{Outcome} carries no {typeof(T).Name}.");

    /// <summary>The served view, read as <typeparamref name="T"/>.</summary>
    public T View => JsonSerializer.Deserialize<T>(Body, TcmsJson.Options) ?? throw new InvalidOperationException($"{Outcome} served JSON null.");
}

/// <summary>A served JSON array and its rows, for a read whose test reads the keys as well as the values.</summary>
public sealed record ServedList<T>(string Served)
{
    public IReadOnlyList<T> Rows =>
        JsonSerializer.Deserialize<List<T>>(Served, TcmsJson.Options) ?? throw new InvalidOperationException("The read served JSON null.");
}
