namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases and histories of Java's <c>CaseVersionEndpointTest</c>. <c>Historic</c> predates the write path (versions 2, 3, 4, written
/// 3, 2, 4, no v1; the author is <c>Author</c>, whose membership is named <c>A. Author</c> and whose account <c>A. Author (canonical)</c>),
/// <c>Created</c> has v1 only, <c>Unversioned</c> none, <c>Unattributed</c> two (an author nobody recorded, and <c>Ghost</c>, who names no
/// account); <c>LockedCase</c> and <c>DeletedCase</c> have two each and <c>UmbraCase</c> two whose comments carry
/// <see cref="Confidential"/>.
/// </summary>
public sealed record CaseVersionWorld(
    CaseLifecycleWorld Crew,
    Guid Author,
    Guid Ghost,
    Guid Historic,
    Guid Created,
    Guid Unversioned,
    Guid Unattributed,
    Guid LockedCase,
    Guid UmbraCase,
    Guid DeletedCase)
{
    public IReadOnlyList<Guid> EveryCase => [Historic, Created, Unversioned, Unattributed, LockedCase, UmbraCase, DeletedCase];
}

public sealed class CaseVersionSeeder(Seed seed)
{
    public const string Confidential = "UMBRA CO CONFIDENTIAL";

    public static readonly DateTimeOffset FirstWrite = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    public async Task<CaseVersionWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("VR", cancellationToken);
        var author = await seed.AccountAsync($"author@{crew.Acme:N}.test", "A. Author (canonical)", null, cancellationToken);
        await seed.MembershipAsync(crew.Acme, author, "A. Author", MembershipState.Active, cancellationToken);
        var ghost = seed.NewId();

        var historic = await Versioned(crew, "TC-901", 901, "Refund a partially captured payment", 4, false, cancellationToken);
        var created = await Versioned(crew, "TC-902", 902, "Created after the write path existed", 1, false, cancellationToken);
        var unversioned = await Versioned(crew, "TC-903", 903, "Never edited, and older than the writer", 1, false, cancellationToken);
        var unattributed = await Versioned(crew, "TC-904", 904, "Its authors cannot be named", 2, false, cancellationToken);
        var deleted = await Versioned(crew, "TC-906", 906, "Removed from the repository", 2, true, cancellationToken);
        var lockedCase = await seed.CaseAsync(
            crew.Acme,
            crew.Locked,
            new CaseRow("TC-905", 905, "In the project nobody here is granted") { SuiteId = crew.LockedSuite, CurrentVersionNo = 2 },
            cancellationToken);
        var umbraCase = await seed.CaseAsync(
            crew.Umbra,
            crew.UmbraBanking,
            new CaseRow("TC-901", 901, "Refund a partially captured payment") { SuiteId = crew.UmbraSuite, CurrentVersionNo = 2 },
            cancellationToken);

        await Write(crew.Acme, historic, 3, author, "Added the partial-capture step", true, 2, cancellationToken);
        await Write(crew.Acme, historic, 2, crew.Lead, null, false, 1, cancellationToken);
        await Write(crew.Acme, historic, 4, author, "Reworded step 2", false, 3, cancellationToken);
        await Write(crew.Acme, created, 1, crew.Lead, "Created", false, 0, cancellationToken);
        await Write(crew.Acme, unattributed, 1, null, "Imported", false, 0, cancellationToken);
        await Write(crew.Acme, unattributed, 2, ghost, "Edited by a departed account", false, 1, cancellationToken);
        await Write(crew.Acme, lockedCase, 1, crew.Lead, "Internal tooling note", false, 0, cancellationToken);
        await Write(crew.Acme, lockedCase, 2, crew.Lead, "Second internal note", false, 0, cancellationToken);
        await Write(crew.Acme, deleted, 1, crew.Lead, "Before the delete", false, 0, cancellationToken);
        await Write(crew.Acme, deleted, 2, crew.Lead, "Also before the delete", false, 0, cancellationToken);
        await Write(crew.Umbra, umbraCase, 1, null, Confidential + " — first", false, 0, cancellationToken);
        await Write(crew.Umbra, umbraCase, 2, null, Confidential + " — second", false, 1, cancellationToken);

        return new CaseVersionWorld(crew, author, ghost, historic, created, unversioned, unattributed, lockedCase, umbraCase, deleted);
    }

    private Task<Guid> Versioned(
        CaseLifecycleWorld crew, string key, long keySeq, string title, int currentVersionNo, bool deleted, CancellationToken cancellationToken) =>
        seed.CaseAsync(
            crew.Acme,
            crew.Banking,
            new CaseRow(key, keySeq, title) { SuiteId = crew.Payments, CurrentVersionNo = currentVersionNo, Deleted = deleted },
            cancellationToken);

    private Task Write(
        Guid company, Guid caseId, int versionNo, Guid? author, string? comment, bool pinned, int daysAfterFirst, CancellationToken cancellationToken) =>
        seed.CaseVersionAsync(company, caseId, new VersionRow(versionNo, author, comment, pinned, FirstWrite.AddDays(daysAfterFirst)), cancellationToken);
}
