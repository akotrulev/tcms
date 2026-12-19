namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The tree Java's <c>FeatureImportTest</c> imports into (plan 027 Q5), in a fresh company with no suite but these five: Banking
/// holds <c>Payments</c> (TS-1), the two <c>Twins</c> (TS-2, TS-3) and <c>Everything</c> (TS-4); the sibling project <c>FPAY</c>, granted to the
/// lead alone, holds <c>Platform</c> (TS-5). <c>TC-900</c> is the orphan in Payments, <c>TC-901</c> in Platform holds the key
/// <c>sibling.feature</c> wants. <c>Libraryless</c> holds every key the import asks about except <c>library:manage</c>.
/// </summary>
public sealed record FeatureImportWorld(
    CaseLifecycleWorld Crew, Guid Pay, Guid Libraryless, Guid LibrarylessRole, Guid PaymentsSuite, Guid TargetSuite, Guid OrphanCase);

public sealed class FeatureImportSeeder(Seed seed)
{
    public async Task<FeatureImportWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedWithoutSuitesAsync("FI", cancellationToken);

        var pay = await seed.NamedProjectAsync(crew.Acme, "FPAY", "Payments platform", cancellationToken);
        await seed.ProjectDefaultsAsync(crew.Acme, pay, cancellationToken);
        await seed.ProjectGrantAsync(crew.Acme, RoleIds.TestLead, crew.Lead, pay, cancellationToken);

        var libraryless = await seed.AccountAsync($"nolib@{crew.Acme:N}.test", "N. Olib", null, cancellationToken);
        await seed.MembershipAsync(crew.Acme, libraryless, "N. Olib", MembershipState.Active, cancellationToken);
        var role = await seed.CustomRoleAsync(
            $"Fixture — import without library:manage {crew.Acme:N}",
            ["project:read", "case:read", "case:create", "case:edit", "suite:manage"],
            cancellationToken);
        await seed.ProjectGrantAsync(crew.Acme, role, libraryless, crew.Banking, cancellationToken);

        var payments = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-2", 2, "Twins", "APPROVED"), cancellationToken);
        await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-3", 3, "Twins", "APPROVED"), cancellationToken);
        var target = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-4", 4, "Everything", "APPROVED"), cancellationToken);
        var platform = await seed.SuiteAsync(crew.Acme, pay, new SuiteRow("TS-5", 5, "Platform", "APPROVED"), cancellationToken);
        await seed.SuiteKeyCounterAsync(crew.Acme, 6, cancellationToken);

        var orphan = await Automated(crew.Acme, crew.Banking, payments, "TC-900", 900, "Retired runner", "Payments#Retired long ago", cancellationToken);
        await Automated(crew.Acme, pay, platform, "TC-901", 901, "Owns the key", "Sibling#Taken", cancellationToken);

        return new FeatureImportWorld(crew, pay, libraryless, role, payments, target, orphan);
    }

    private Task<Guid> Automated(
        Guid company, Guid project, Guid suite, string key, long keySeq, string title, string automationKey, CancellationToken cancellationToken) =>
        seed.CaseAsync(
            company,
            project,
            new CaseRow(key, keySeq, title) { SuiteId = suite, Automation = "AUTOMATED", AutomationKey = automationKey },
            cancellationToken);
}
