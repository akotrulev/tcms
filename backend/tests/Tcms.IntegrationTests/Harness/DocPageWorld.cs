namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The two companies the documentation tests stand on (plan 029 Q1). Acme has Banking, where Lead (Manager), Engineer (Member)
/// and Reader (Automation Service) are granted and NoGrant is not, and Locked, its sibling project; Umbra has its own Banking and Outsider, a
/// Manager there. Every account signs in with its own password.
/// </summary>
public sealed record DocPageWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Locked,
    Guid UmbraBanking,
    SeededAccount Lead,
    SeededAccount Engineer,
    SeededAccount Reader,
    SeededAccount NoGrant,
    SeededAccount Outsider);

/// <summary>
/// The cases the coverage marker counts, one per way a case can stand: a recorded pass, fail and block, never executed (no
/// <c>case_health</c> row), soft-deleted though green, and green but the sibling project's. <see cref="Suite"/> holds the first five.
/// </summary>
public sealed record CoverageCases(
    Guid Suite, Guid Passing, Guid Failing, Guid Blocked, Guid Unexecuted, Guid Deleted, Guid SiblingProjects);

/// <summary>
/// The plans and cases of the plan document tests: <see cref="Plan"/> (<c>TP-1</c>) and <see cref="OtherPlan"/> (<c>TP-3</c>) in
/// Banking, <see cref="SiblingPlan"/> (<c>TP-2</c>) and <see cref="SiblingCase"/> in the sibling project.
/// </summary>
public sealed record PlanDocumentCatalogue(Guid Plan, Guid SiblingPlan, Guid OtherPlan, Guid Case, Guid SiblingCase);
