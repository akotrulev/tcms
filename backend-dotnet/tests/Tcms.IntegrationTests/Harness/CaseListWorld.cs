namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of the world <see cref="CaseListSeeder"/> wrote: two companies, three Acme projects and one Umbra project, the five
/// people, the suites and Feature values, and every case by the marker the Java fixture named it with (<c>tc1</c>, <c>tc10</c>,
/// <c>mob1</c>, <c>umb1</c>).
/// </summary>
public sealed record CaseListWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid Empty,
    Guid UmbraBanking,
    Guid Lead,
    Guid NoGrant,
    Guid Admin,
    Guid Outsider,
    Guid Former,
    string LeadEmail,
    Guid Payments,
    Guid Refunds,
    Guid Partial,
    Guid Checkout,
    Guid RetiredSuite,
    Guid FeaturePayments,
    Guid FeatureRefunds,
    Guid FeatureRetired,
    IReadOnlyDictionary<string, Guid> Cases);
