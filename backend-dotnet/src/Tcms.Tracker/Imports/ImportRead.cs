namespace Tcms.Tracker.Imports;

/// <summary>What a permitted caller's read of a source answered: the answer, or what was wrong with the request.</summary>
internal abstract record ImportRead<T>
{
    private ImportRead()
    {
    }

    public sealed record Answered(T Value) : ImportRead<T>;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ImportRead<T>;
}
