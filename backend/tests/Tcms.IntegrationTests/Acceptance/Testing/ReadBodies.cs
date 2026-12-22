using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary><c>TestVerdictInput</c> member by member: an optional member the case does not send is left out.</summary>
public static class ReadBodies
{
    public static CaseBody Pass(string checkedSurface, Guid? replaces) =>
        Replacing(new CaseBody().With("result", "PASS").With("checked", checkedSurface), replaces);

    public static CaseBody Fail(string checkedSurface, string note, Guid? replaces) =>
        Replacing(new CaseBody().With("result", "FAIL").With("checked", checkedSurface).With("note", note), replaces);

    public static CaseBody NotTested(string note, Guid? replaces) =>
        Replacing(new CaseBody().With("result", "NOT_TESTED").With("note", note), replaces);

    private static CaseBody Replacing(CaseBody body, Guid? replaces) =>
        replaces is { } current ? body.With("replaces", current) : body;
}
