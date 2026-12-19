namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The operator verbs of plan 026 B9 and plan 033 with the Java's flags (<c>provisioning/OperatorCommands.java</c>), each run
/// through <see cref="OperatorVerbRunner"/>. A <c>…Async</c> method returns the run as it came; <see cref="ProvisionedAsync"/>
/// is the precondition form — it asserts exit 0, carrying the run as evidence, and returns what the verb printed.
/// </summary>
public sealed class OperatorVerbFlow(OperatorVerbRunner runner)
{
    public const string ProvisionCompany = "provision-company";
    public const string GrantInstanceAdmin = "grant-instance-admin";
    public const string IssueInvitation = "issue-invitation";
    public const string ExportCompany = "export-company";
    public const string MigrateGherkinSource = "migrate-gherkin-source";
    public const string SeedDemoData = "seed-demo-data";

    public Task<VerbRun> ProvisionAsync(CompanyDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return runner.RunAsync(ProvisionCompany, draft.Arguments(), cancellationToken);
    }

    public async Task<VerbOutput> ProvisionedAsync(CompanyDraft draft, CancellationToken cancellationToken)
    {
        var run = await ProvisionAsync(draft, cancellationToken);
        Assert.That(run.ExitCode, Is.EqualTo(0), $"provisioning '{draft.Slug}':{Environment.NewLine}{run}");
        return new VerbOutput(run);
    }

    /// <summary><c>provision-company</c> with exactly <paramref name="arguments"/>, for the usage refusals.</summary>
    public Task<VerbRun> ProvisionWithAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        runner.RunAsync(ProvisionCompany, arguments, cancellationToken);

    public Task<VerbRun> GrantInstanceAdminAsync(string email, CancellationToken cancellationToken) =>
        runner.RunAsync(GrantInstanceAdmin, [$"--email={email}"], cancellationToken);

    public Task<VerbRun> GrantInstanceAdminWithAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        runner.RunAsync(GrantInstanceAdmin, arguments, cancellationToken);

    public Task<VerbRun> IssueInvitationAsync(string slug, string email, CancellationToken cancellationToken) =>
        runner.RunAsync(IssueInvitation, [$"--slug={slug}", $"--email={email}"], cancellationToken);

    public Task<VerbRun> ExportAsync(string slug, string archivePath, CancellationToken cancellationToken) =>
        runner.RunAsync(ExportCompany, [$"--slug={slug}", $"--out={archivePath}"], cancellationToken);

    public Task<VerbRun> ExportWithAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        runner.RunAsync(ExportCompany, arguments, cancellationToken);

    /// <summary><c>migrate-gherkin-source</c> with exactly <paramref name="arguments"/> (plan 033 Q1).</summary>
    public Task<VerbRun> MigrateGherkinSourceAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        runner.RunAsync(MigrateGherkinSource, arguments, cancellationToken);

    /// <summary><c>seed-demo-data</c> with exactly <paramref name="arguments"/> (plan 033 Q1).</summary>
    public Task<VerbRun> SeedDemoDataAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        runner.RunAsync(SeedDemoData, arguments, cancellationToken);

    /// <summary>A path under the runner's output directory, unique to <paramref name="name"/>.</summary>
    public string ArchivePath(string name) => Path.Combine(runner.OutputDirectory, name);
}
