using ImportRunView = Tcms.Http.Contract.ImportRun;

namespace Tcms.Tracker.Imports;

/// <summary>What a permitted caller's <c>POST /imports</c> came to — the Java <c>ImportRunService.Outcome</c>.</summary>
internal abstract record ImportStart
{
    private ImportStart()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ImportStart;

    /// <summary>A completed run already brought this source project into this one: there is no delta import.</summary>
    public sealed record AlreadyImported(string SourceProjectKey) : ImportStart;

    public sealed record Accepted(ImportRunView View) : ImportStart;

    /// <summary>The <c>Idempotency-Key</c> had already started this run.</summary>
    public sealed record Replayed(ImportRunView View) : ImportStart;
}
