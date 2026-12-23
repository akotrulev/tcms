using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>What reading one release issue's linked cases came to.</summary>
internal abstract record ReleaseCaseRead
{
    private ReleaseCaseRead()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Found(ReleaseIssueCases Cases) : ReleaseCaseRead;

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : ReleaseCaseRead;

    /// <summary>A task listed under its story, an epic, or an issue that is not in the release.</summary>
    public sealed record NotAReleaseIssue : ReleaseCaseRead;

    /// <summary>The project has no such issue.</summary>
    public sealed record NotFound : ReleaseCaseRead;
}
