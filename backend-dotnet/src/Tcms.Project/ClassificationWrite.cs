using ValueView = Tcms.Http.Contract.ClassificationValue;

namespace Tcms.Project;

/// <summary>What a classification value write came to — the Java <c>ClassificationValueWriteService.Outcome</c>.</summary>
internal abstract record ClassificationWrite
{
    private ClassificationWrite()
    {
    }

    /// <summary>The project is unreachable, or the dimension or value names nothing this project has.</summary>
    public sealed record NotFound : ClassificationWrite;

    public sealed record Forbidden : ClassificationWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ClassificationWrite;

    /// <summary>A retire refused: <paramref name="Children"/> live values sit under the one named.</summary>
    public sealed record HasChildren(int Children) : ClassificationWrite;

    public sealed record Created(ValueView View) : ClassificationWrite;

    public sealed record Updated(ValueView View) : ClassificationWrite;

    public sealed record Retired : ClassificationWrite;
}
