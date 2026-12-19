using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using CaseView = Tcms.Http.Contract.TestCase;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>
/// A case's version history on the write side (the Java <c>CaseVersions</c>): whether a save is a new version, and the row that
/// records it. A new version is a change in authored content, decided by a SHA-256 of the <see cref="CaseEdit"/> — so a save that
/// changed nothing writes no version, and a status move or a tag writes none either, since neither is on the edit.
/// </summary>
/// <remarks>
/// The hash is a digest of the edit's JSON, which is deterministic because the record has no map and every collection keeps its order
/// or is sorted. <see cref="Hash"/> spells it as the Java's Jackson did (declaration order, camelCase, enum names, nulls written,
/// no whitespace), but a stored Java hash is not promised equal: a difference writes one version with an empty diff, once per case.
/// </remarks>
internal sealed class CaseVersions(TcmsDbContext db, ICompanyContext companyContext, IIdGenerator ids)
{
    private static readonly JsonSerializerOptions HashOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public sealed record Decision(int VersionNo, bool IsNew, string ContentHash);

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// Version 1 for a brand-new case. Not <see cref="DecideAsync"/>: its answer is "current + 1", and a created row's counter is already 1,
    /// so a new case would be numbered 2 with nothing before it.
    /// </summary>
    public static Decision Initial(CaseEdit edit) => new(1, true, Hash(edit));

    /// <summary>The next number is the stored counter + 1, not the newest row's: a case that predates versioning has a counter and no rows.</summary>
    public async Task<Decision> DecideAsync(TestCaseRow row, CaseEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var hash = Hash(edit);
        var newest = await db.Set<TestCaseVersion>().AsNoTracking()
            .Where(version => version.CaseId == row.Id)
            .OrderByDescending(version => version.VersionNo)
            .Select(version => version.ContentHash)
            .FirstOrDefaultAsync(cancellationToken);
        return newest == hash ? new Decision(row.CurrentVersionNo, false, hash) : new Decision(row.CurrentVersionNo + 1, true, hash);
    }

    /// <summary>Stages the version row in the caller's transaction; nothing for a decision that is not new. <paramref name="snapshot"/> is the whole rendered case.</summary>
    public void Write(TestCaseRow row, CaseEdit edit, Decision decision, CaseView snapshot, Guid authorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!decision.IsNew)
        {
            return;
        }

        db.Add(TestCaseVersion.Of(
            ids.NewId(),
            CompanyId,
            row.Id,
            decision.VersionNo,
            JsonSerializer.Serialize(snapshot, TcmsJson.Options),
            decision.ContentHash,
            edit.ChangeComment,
            authorId,
            now));
    }

    internal static string Hash(CaseEdit edit) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(edit, HashOptions)));
}
