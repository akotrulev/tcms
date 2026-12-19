namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases of Java's <c>CaseDeleteEndpointTest</c>, by who wrote them: two by the engineer, two by the colleague (the first
/// titled with a quote and a backslash, the audit escaper's input, and keyed <see cref="ColleagueKey"/>), one with no recorded author
/// (older than <c>POST</c>), one in the locked project and one in Umbra.
/// </summary>
public sealed record CaseDeleteWorld(
    CaseLifecycleWorld Crew,
    Guid EngineerCase,
    Guid EngineerCase2,
    Guid ColleagueCase,
    Guid ColleagueCase2,
    Guid OrphanCase,
    Guid LockedCase,
    Guid UmbraCase);

public sealed class CaseDeleteSeeder(Seed seed)
{
    public const string ColleagueKey = "TC-903";

    public const string ColleagueTitle = "The \"colleague\" case \\ v2";

    public async Task<CaseDeleteWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("DL", cancellationToken);

        var engineerCase = await Written(crew, "TC-901", 901, "Engineer's case", crew.Engineer, cancellationToken);
        var engineerCase2 = await Written(crew, "TC-902", 902, "Engineer's other case", crew.Engineer, cancellationToken);
        var colleagueCase = await Written(crew, ColleagueKey, 903, ColleagueTitle, crew.Colleague, cancellationToken);
        var colleagueCase2 = await Written(crew, "TC-904", 904, "The colleague's other case", crew.Colleague, cancellationToken);
        var orphanCase = await Written(crew, "TC-905", 905, "Written before authorship was recorded", null, cancellationToken);
        var lockedCase = await seed.CaseAsync(
            crew.Acme,
            crew.Locked,
            new CaseRow("TC-906", 906, "In the locked project") { SuiteId = crew.LockedSuite, CreatedBy = crew.Lead },
            cancellationToken);
        var umbraCase = await seed.CaseAsync(
            crew.Umbra,
            crew.UmbraBanking,
            new CaseRow("TC-901", 901, "Engineer's case") { SuiteId = crew.UmbraSuite },
            cancellationToken);

        return new CaseDeleteWorld(crew, engineerCase, engineerCase2, colleagueCase, colleagueCase2, orphanCase, lockedCase, umbraCase);
    }

    private Task<Guid> Written(CaseLifecycleWorld crew, string key, long keySeq, string title, Guid? author, CancellationToken cancellationToken) =>
        seed.CaseAsync(
            crew.Acme,
            crew.Banking,
            new CaseRow(key, keySeq, title) { SuiteId = crew.Payments, CreatedBy = author },
            cancellationToken);
}
