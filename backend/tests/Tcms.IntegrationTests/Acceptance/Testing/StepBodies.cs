using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>The request bodies of these tests, member by member: an optional member that is null is left off the wire.</summary>
public static class StepBodies
{
    /// <summary>A <c>ReleaseStepInput</c>: the keys the dialog showed as not passed, the needs gone on without, the releases taken too.</summary>
    public static CaseBody Step(
        IReadOnlyList<string> unpassedKeys,
        IReadOnlyList<(string Key, string NeedsKey)>? acknowledged = null,
        IReadOnlyList<(Guid ReleaseId, IReadOnlyList<string> UnpassedKeys)>? also = null)
    {
        var body = new CaseBody().With("unpassedKeys", unpassedKeys);
        if (acknowledged is not null)
        {
            body.With("acknowledgedNeeds", acknowledged.Select(pair => new CaseBody().With("key", pair.Key).With("needsKey", pair.NeedsKey)));
        }

        if (also is not null)
        {
            body.With(
                "also",
                also.Select(other => new CaseBody().With("releaseId", other.ReleaseId).With("unpassedKeys", other.UnpassedKeys)));
        }

        return body;
    }

    public static CaseBody Smoke(string result, string? note = null, Guid? replaces = null)
    {
        var body = new CaseBody().With("result", result);
        if (note is not null)
        {
            body.With("note", note);
        }

        return replaces is null ? body : body.With("replaces", replaces);
    }

    public static CaseBody Passed(string checkedSurface, Guid? replaces) => Verdict("PASS", checkedSurface, null, replaces);

    public static CaseBody Failed(string checkedSurface, string note, Guid? replaces) => Verdict("FAIL", checkedSurface, note, replaces);

    public static CaseBody NotTested(string note, Guid? replaces) => Verdict("NOT_TESTED", null, note, replaces);

    public static CaseBody MustTest(bool value) => new CaseBody().With("mustTest", value);

    private static CaseBody Verdict(string result, string? checkedSurface, string? note, Guid? replaces)
    {
        var body = new CaseBody().With("result", result);
        if (checkedSurface is not null)
        {
            body.With("checked", checkedSurface);
        }

        if (note is not null)
        {
            body.With("note", note);
        }

        return replaces is null ? body : body.With("replaces", replaces);
    }
}
