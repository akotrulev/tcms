using Tcms.Http.Contract;

namespace Tcms.Integration.GitHub;

/// <summary>What a connect or a disconnect answered.</summary>
internal abstract record GitHubConnectionWrite
{
    private GitHubConnectionWrite()
    {
    }

    internal sealed record NotFound : GitHubConnectionWrite;

    internal sealed record Forbidden : GitHubConnectionWrite;

    /// <summary>The connection and its new secret, shown now and never again; <paramref name="Created"/> is false for a new secret on an old address.</summary>
    internal sealed record Shown(GithubConnectionSecret Secret, bool Created) : GitHubConnectionWrite;

    /// <summary>Gone, or never there: a disconnect is the same either way.</summary>
    internal sealed record Disconnected : GitHubConnectionWrite;
}
