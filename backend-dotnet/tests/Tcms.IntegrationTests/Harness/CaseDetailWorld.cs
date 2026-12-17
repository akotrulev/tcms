namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of the world <see cref="CaseDetailSeeder"/> wrote: the companies, projects and people, the suites, the library
/// conditions and attachments the assertions name, the first step of <c>full</c>, and every case by its Java marker
/// (<c>full</c>, <c>gherkin</c>, <c>legacy</c>, <c>bare</c>, <c>bystander</c>, <c>deleted</c>, <c>orphan</c>, <c>mobile</c>, <c>umbra</c>).
/// </summary>
public sealed record CaseDetailWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid UmbraBanking,
    Guid Lead,
    Guid NoGrant,
    Guid Admin,
    Guid Outsider,
    Guid Partial,
    Guid RetiredSuite,
    Guid Login,
    Guid PaymentsLoginAttachment,
    Guid FirstStepOfFull,
    IReadOnlyDictionary<string, Guid> Cases);
