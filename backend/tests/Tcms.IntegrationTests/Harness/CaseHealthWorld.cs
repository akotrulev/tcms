namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of the world <see cref="CaseHealthSeeder"/> wrote: two companies, Acme's two projects and Umbra's one, the documentation fixtures the link
/// tests name, and every case by the marker the Java constant's name gives it (<c>never</c> is <c>NEVER</c>, <c>approvedThenEdited</c> is
/// <c>APPROVED_THEN_EDITED</c>). <see cref="Now"/> is the target's clock when the world was written: every dated row is an offset from it.
/// </summary>
public sealed record CaseHealthWorld(
    Guid Acme,
    Guid Umbra,
    Guid AcmeProject,
    Guid UmbraProject,
    Guid AcmeSuite,
    Guid SpecBlock,
    Guid LongBlock,
    Guid EmptyBlock,
    Guid MovedBlock,
    Guid LinkedLink,
    Guid GitLink,
    Guid UrlLink,
    Guid LateLink,
    Guid Contractor,
    DateTimeOffset Now,
    IReadOnlyDictionary<string, Guid> Cases)
{
    /// <summary>The case the world calls <paramref name="marker"/>.</summary>
    public Guid Case(string marker) => Cases[marker];

    /// <summary>The company a case of the world belongs to: Umbra's three are the ones named <c>foreign…</c>.</summary>
    public Guid CompanyOf(string marker) => marker.StartsWith("foreign", StringComparison.Ordinal) ? Umbra : Acme;
}
