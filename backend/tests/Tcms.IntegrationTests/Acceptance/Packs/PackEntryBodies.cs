using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary><c>PackEntryInput</c> and <c>PackNoteInput</c> member by member: an optional member that is null is left off the wire.</summary>
public static class PackEntryBodies
{
    /// <summary>An entry with no open question, not evidence only; a null <paramref name="lockVersion"/> is a first or a token's write.</summary>
    public static CaseBody Entry(string body, long? lockVersion = null)
    {
        var entry = new CaseBody().With("body", body).With("questions", Array.Empty<CaseBody>()).With("evidenceOnly", false);
        return lockVersion is null ? entry : entry.With("lockVersion", lockVersion);
    }

    public static CaseBody Question(string question, string assume) => new CaseBody().With("question", question).With("assume", assume);

    public static CaseBody Note(Guid? areaId, int part, string note) =>
        new CaseBody().With("areaId", areaId).With("part", part).With("note", note);
}
