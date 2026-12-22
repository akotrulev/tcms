using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>The request bodies of these tests, member by member: an optional member that is null is left off the wire.</summary>
public static class VerdictBodies
{
    public static CaseBody Passed(Guid? replaces = null, string surface = "SCREEN", string? note = null) =>
        Of("PASS", surface, note, replaces);

    public static CaseBody Failed(string note, Guid? replaces = null, string surface = "SCREEN") => Of("FAIL", surface, note, replaces);

    public static CaseBody NotTested(string note, Guid? replaces = null) => Of("NOT_TESTED", null, note, replaces);

    public static CaseBody Of(string result, string? surface, string? note, Guid? replaces)
    {
        var body = new CaseBody().With("result", result);
        if (surface is not null)
        {
            body.With("checked", surface);
        }

        if (note is not null)
        {
            body.With("note", note);
        }

        return replaces is null ? body : body.With("replaces", replaces);
    }

    public static CaseBody MustTest(bool value) => new CaseBody().With("mustTest", value);
}
