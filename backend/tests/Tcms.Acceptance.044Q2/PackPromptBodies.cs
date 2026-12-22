using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>The request bodies of these tests, member by member, so that a <c>null</c> is sent as one.</summary>
public static class PackPromptBodies
{
    /// <summary>A sheet entry with no question, no <c>materialVersion</c> and no <c>lockVersion</c>: a first write.</summary>
    public static CaseBody Entry(string body, bool evidenceOnly) =>
        new CaseBody().With("body", body).With("questions", Array.Empty<object>()).With("evidenceOnly", evidenceOnly);

    /// <summary>The tester note of one part; a null <paramref name="note"/> clears it.</summary>
    public static CaseBody Note(Guid areaId, int part, string? note) =>
        new CaseBody().With("areaId", areaId).With("part", part).With("note", note);

    /// <summary>A stack update that sends the procedure; <c>null</c> asks for the default again.</summary>
    public static CaseBody Procedure(string stackName, string? testProcedure) =>
        new CaseBody().With("name", stackName).With("testProcedure", testProcedure);

    /// <summary>A stack update that leaves <c>testProcedure</c> out.</summary>
    public static CaseBody Rename(string stackName) => new CaseBody().With("name", stackName);
}
