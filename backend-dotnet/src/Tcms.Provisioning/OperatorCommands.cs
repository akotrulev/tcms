namespace Tcms.Provisioning;

/// <summary>
/// The operator verbs this module answers to — the Java <c>OperatorCommands</c>. The host registers every name in
/// <see cref="All"/>, and <see cref="OperatorCommandRunner"/> finds the command that carries it, so a verb is added in two
/// places a unit test compares.
/// </summary>
/// <remarks><c>seed-demo-data</c> and <c>migrate-gherkin-source</c> are plan 033's.</remarks>
public static class OperatorCommands
{
    public const string ProvisionCompany = "provision-company";

    public const string GrantInstanceAdmin = "grant-instance-admin";

    public const string IssueInvitation = "issue-invitation";

    public const string ExportCompany = "export-company";

    public static readonly IReadOnlyList<string> All = [ProvisionCompany, GrantInstanceAdmin, IssueInvitation, ExportCompany];
}
