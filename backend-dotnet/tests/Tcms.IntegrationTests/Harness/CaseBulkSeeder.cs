namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases of Java's <c>CaseBulkEndpointTest</c> (plan 027 Q5): in Banking a draft (<c>TC-1</c>), a case in review (<c>TC-2</c>), an
/// approved one (<c>TC-3</c>), a second draft (<c>TC-5</c>), a stepless stub (<c>TC-7</c>), and <c>TC-6</c> alone in the
/// <c>Quarantine</c> suite, declining that folder's standing rule; <c>TC-4</c> in the project nobody is granted. Every case but the stub has one step.
/// </summary>
public sealed record CaseBulkWorld(
    CaseLifecycleWorld Crew,
    Guid Quarantine,
    Guid Precondition,
    Guid ForeignCondition,
    Guid Draft,
    Guid InReview,
    Guid Approved,
    Guid SecondDraft,
    Guid Mobile,
    Guid Declined,
    Guid Stub,
    Guid DraftStep);

public sealed class CaseBulkSeeder(Seed seed)
{
    public async Task<CaseBulkWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("BA", cancellationToken);
        var quarantine = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-4", 4, "Quarantine", "APPROVED"), cancellationToken);

        var draft = await Case(crew, crew.Banking, crew.Payments, "TC-1", 1, "Full refund to card", "DRAFT", cancellationToken);
        var inReview = await Case(crew, crew.Banking, crew.Payments, "TC-2", 2, "Partial refund", "IN_REVIEW", cancellationToken);
        var approved = await Case(crew, crew.Banking, crew.Payments, "TC-3", 3, "Refund to wallet", "APPROVED", cancellationToken);
        var mobile = await Case(crew, crew.Locked, crew.LockedSuite, "TC-4", 4, "Sign in", "DRAFT", cancellationToken);
        var secondDraft = await Case(crew, crew.Banking, crew.Payments, "TC-5", 5, "Refund a cancelled order", "DRAFT", cancellationToken);
        var declined = await Case(crew, crew.Banking, quarantine, "TC-6", 6, "Refund an expired voucher", "DRAFT", cancellationToken);
        var stub = await Case(crew, crew.Banking, crew.Payments, "TC-7", 7, "Cover the chargeback path", "DRAFT", cancellationToken);

        var draftStep = await seed.CaseStepAsync(crew.Acme, draft, new StepRow(0, null, "Open the payments screen"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, inReview, new StepRow(0, null, "Open the payments screen"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, approved, new StepRow(0, null, "Open the payments screen"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, mobile, new StepRow(0, null, "Open the app"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, secondDraft, new StepRow(0, null, "Open the payments screen"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, declined, new StepRow(0, null, "Open the vouchers screen"), cancellationToken);

        var precondition = await seed.LibraryConditionAsync(
            crew.Acme, crew.Banking, "A card is registered", "PRE", "[\"A card is registered\"]", false, cancellationToken);
        var foreign = await seed.LibraryConditionAsync(
            crew.Acme, crew.Locked, "The app is installed", "PRE", "[\"The app is installed\"]", false, cancellationToken);
        var attachment = await seed.SuiteConditionAsync(crew.Acme, quarantine, "PRE", 0, precondition, null, cancellationToken);
        await seed.CaseOptOutAsync(crew.Acme, declined, attachment, cancellationToken);

        return new CaseBulkWorld(crew, quarantine, precondition, foreign, draft, inReview, approved, secondDraft, mobile, declined, stub, draftStep);
    }

    private Task<Guid> Case(
        CaseLifecycleWorld crew, Guid project, Guid suite, string key, long keySeq, string title, string lifecycle, CancellationToken cancellationToken) =>
        seed.CaseAsync(
            crew.Acme,
            project,
            new CaseRow(key, keySeq, title)
            {
                SuiteId = suite,
                Priority = "CRITICAL",
                Severity = "HIGH",
                Lifecycle = lifecycle,
                LockVersion = 1,
            },
            cancellationToken);
}
