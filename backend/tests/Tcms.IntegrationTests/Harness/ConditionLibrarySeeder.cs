namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The libraries of Java's <c>ConditionLibraryEndpointTest</c> (plan 027 Q6), deliberately hostile: two companies whose libraries carry identical titles, so only ids
/// prove the scoping, and two projects in one company, so a sibling library exists to leak in from. Banking holds one entry of each type including <c>BOTH</c>
/// (<c>Reset</c>), a retired one and, for each of the two <c>LIKE</c> metacharacters, a pair of titles that only an escaped search tells apart: <c>FullRefund</c>
/// ("A 100% refund is available") beside <c>Thousand</c> ("Refund 1000 EUR in full"), and <c>SnakeCase</c> ("Seed a user_account row") beside <c>Spaced</c>. The stored
/// <c>usage_count</c>s are no longer served and stay on purpose: they rank <c>LogOut</c> above <c>LogIn</c>, the real attachments the other way. <c>MobileLogIn</c> is the
/// sibling project's same-titled entry, <c>UmbraLogIn</c> the other client's, <c>Empty</c> a project with no conditions (the lifecycle crew's admin reaches it through a
/// company-scope grant). Attachments: <c>LogIn</c> by two live cases (one of them as both a pre- and a postcondition) and one soft-deleted case, <c>LogOut</c> by one
/// case, <c>Navigate</c> by one suite and no case.
/// </summary>
public sealed record ConditionLibraryWorld(
    CaseLifecycleWorld Crew,
    Guid Empty,
    Guid LogIn,
    Guid Navigate,
    Guid LogOut,
    Guid Reset,
    Guid Retired,
    Guid FullRefund,
    Guid SnakeCase,
    Guid Thousand,
    Guid Spaced,
    Guid MobileLogIn,
    Guid UmbraLogIn);

public sealed class ConditionLibrarySeeder(Seed seed)
{
    public async Task<ConditionLibraryWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedWithoutSuitesAsync("LB", cancellationToken);
        var empty = await seed.NamedProjectAsync(crew.Acme, "LBNEW", "Just Provisioned", cancellationToken);
        await seed.ProjectDefaultsAsync(crew.Acme, empty, cancellationToken);

        var logIn = await Entry(crew, "Log in as standard user", "PRE", "[\"Open the application\", \"Enter valid credentials\"]", 203, false, cancellationToken);
        var navigate = await Entry(crew, "Navigate to Billing", "PRE", "[\"Open the account menu\", \"Select Billing\"]", 156, false, cancellationToken);
        var logOut = await Entry(crew, "Log out", "POST", "[]", 412, false, cancellationToken);
        var reset = await Entry(crew, "Reset test payment data", "BOTH", "[\"Void any pending authorisations\"]", 71, false, cancellationToken);
        var retired = await Entry(crew, "Log in as the old admin", "PRE", "[\"Open the legacy console\"]", 9, true, cancellationToken);
        var fullRefund = await Entry(crew, "A 100% refund is available", "PRE", "[\"Seed a settled payment\"]", 12, false, cancellationToken);
        var snakeCase = await Entry(crew, "Seed a user_account row", "PRE", "[\"Insert the row\"]", 3, false, cancellationToken);
        var thousand = await Entry(crew, "Refund 1000 EUR in full", "PRE", "[\"Open the refund form\"]", 5, false, cancellationToken);
        var spaced = await Entry(crew, "Seed a user account row", "PRE", "[\"Insert the row\"]", 2, false, cancellationToken);

        var mobileLogIn = await seed.LibraryConditionAsync(
            crew.Acme, crew.Locked, "Log in as standard user", "PRE", "[\"Open the app\"]", false, cancellationToken);
        await seed.ConditionStoredUsageAsync(crew.Acme, mobileLogIn, 999, cancellationToken);
        var umbraLogIn = await seed.LibraryConditionAsync(
            crew.Umbra, crew.UmbraBanking, "Log in as standard user", "PRE", "[\"Open the portal\"]", false, cancellationToken);
        await seed.ConditionStoredUsageAsync(crew.Umbra, umbraLogIn, 888, cancellationToken);

        var suite = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var twice = await seed.CaseAsync(crew.Acme, crew.Banking, new CaseRow("TC-1", 1, "Refund a settled payment") { SuiteId = suite }, cancellationToken);
        var once = await seed.CaseAsync(crew.Acme, crew.Banking, new CaseRow("TC-2", 2, "Sign in and sign out") { SuiteId = suite }, cancellationToken);
        var abandoned = await seed.CaseAsync(
            crew.Acme, crew.Banking, new CaseRow("TC-3", 3, "An abandoned case") { SuiteId = suite, Deleted = true }, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, twice, "PRE", 0, logIn, null, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, twice, "POST", 0, logIn, null, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, once, "PRE", 0, logIn, null, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, abandoned, "PRE", 0, logIn, null, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, once, "POST", 1, logOut, null, cancellationToken);
        await seed.SuiteConditionAsync(crew.Acme, suite, "PRE", 0, navigate, null, cancellationToken);

        return new ConditionLibraryWorld(
            crew, empty, logIn, navigate, logOut, reset, retired, fullRefund, snakeCase, thousand, spaced, mobileLogIn, umbraLogIn);
    }

    private async Task<Guid> Entry(
        CaseLifecycleWorld crew, string title, string type, string bodyJson, int storedUsage, bool retired, CancellationToken cancellationToken)
    {
        var id = await seed.LibraryConditionAsync(crew.Acme, crew.Banking, title, type, bodyJson, retired, cancellationToken);
        await seed.ConditionStoredUsageAsync(crew.Acme, id, storedUsage, cancellationToken);
        return id;
    }
}
