using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tcms.Http;

namespace Tcms.Repository.Suites;

/// <summary>
/// The composition of one suite at one moment: the <em>resolved</em> membership, in <c>key_seq</c> order. Not the suite's
/// definition, which would be a second implementation of "in this suite" that disagrees with the tree's counts, and not the view,
/// whose name and counts change without the composition changing. The member name <c>caseIds</c> is the Java record's, because
/// the digest is over these bytes and a stored snapshot must hash the same on either backend.
/// </summary>
internal sealed record SuiteComposition(IReadOnlyList<Guid> CaseIds)
{
    /// <summary>The snapshot as stored: compact JSON, <c>{"caseIds":["…"]}</c>.</summary>
    public string Serialize() => JsonSerializer.Serialize(this, TcmsJson.Options);

    /// <summary>SHA-256 over the snapshot's UTF-8 bytes, lower-case hex.</summary>
    public string Hash() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Serialize())));

    /// <summary>
    /// Whether this composition is a new version of the suite, and which number it takes. Compared against the
    /// <em>newest</em> stored version only: a membership that came back to what v3 held is a real change from v9. A suite with
    /// no stored version is a change by definition and takes <c>current + 1</c>, so its v1 stays absent.
    /// </summary>
    public Decision Decide(string? newestHash, int currentVersionNo)
    {
        var hash = Hash();
        return newestHash == hash
            ? new Decision(currentVersionNo, IsNew: false, hash)
            : new Decision(currentVersionNo + 1, IsNew: true, hash);
    }

    public sealed record Decision(int VersionNo, bool IsNew, string ContentHash);
}
