using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

/// <summary>
/// <c>provision-company</c> — the Java <c>ProvisionCompanyCommand</c>. Exit 0 whether this run created the company or found
/// it: a top-up is a supported use.
/// </summary>
internal sealed class ProvisionCompanyCommand(CompanyLookup companies, ChildScopes scopes, IIdGenerator ids) : IOperatorCommand
{
    public string Name => OperatorCommands.ProvisionCompany;

    public string SpanName => ProvisioningTelemetry.ProvisionCompanySpan;

    public string Usage => """
        Usage:
          provision-company --slug=<slug> --name=<display name> \
                            --admin-email=<email> --admin-name=<display name> \
                            [--project-key=<KEY> --project-name=<name>]

        Creates a client company, its classification vocabularies and display-key
        counters, an optional first project, and invites the first Company Admin.

        Idempotent: re-running against an existing slug tops it up and changes nothing
        that already exists. It never renames or overwrites.

        """;

    public async Task<OperatorAnswer> RunAsync(OperatorOptions options, CancellationToken cancellationToken)
    {
        var request = Parse(options);
        var existing = await companies.BySlugAsync(request.Slug, cancellationToken);
        var result = await scopes.InCompanyAsync(
            existing?.Id ?? ids.NewId(),
            services => services.GetRequiredService<CompanyProvisioningService>().ProvisionAsync(request, cancellationToken));
        return new OperatorAnswer(OperatorExitCodes.Ok, Report(result));
    }

    /// <summary>
    /// The two project arguments go together: one alone would name a project after its key or key it from its name, a guess
    /// in a field that never changes afterwards.
    /// </summary>
    internal static ProvisionCompanyRequest Parse(OperatorOptions options)
    {
        var slug = options.Required("slug");
        var name = options.Required("name");
        var adminEmail = options.Required("admin-email");
        var adminName = options.Required("admin-name");
        var firstProject = (options.Optional("project-key"), options.Optional("project-name")) switch
        {
            (null, null) => null,
            ({ } key, { } projectName) => FirstProjectRequest.Create(key, projectName),
            _ => throw new OperatorUsageException(
                "--project-key and --project-name go together: give both to create a first project, or neither to provision "
                + "the company without one."),
        };
        return ProvisionCompanyRequest.Create(slug, name, adminEmail, adminName, firstProject);
    }

    /// <summary>
    /// Part by part rather than "done": an operator who meant a new client and reads "existed" everywhere typed a slug that
    /// belongs to another one.
    /// </summary>
    internal static IReadOnlyList<string> Report(ProvisionCompanyResult result)
    {
        var lines = new List<string> { $"Company id: {result.CompanyId}", $"Admin user id: {result.AdminUserId}" };
        if (result.ProjectId is { } projectId)
        {
            lines.Add($"Project id: {projectId}");
        }

        lines.Add(Part("company", result.CompanyCreated));
        lines.Add(Part("admin account", result.AdminUserCreated));
        lines.Add(Part("company membership (invited)", result.MembershipCreated));
        lines.Add(Part("Company Admin grant", result.AdminGrantCreated));
        if (result.ProjectId is not null)
        {
            lines.Add(Part("first project", result.ProjectCreated));
        }

        if (result.BaselineGrantsCreated > 0)
        {
            lines.Add($"  granted the company:read baseline to {result.BaselineGrantsCreated} member(s)");
        }

        if (result.WasNoOp)
        {
            lines.Add("");
            lines.Add("Nothing was created — this company was already provisioned. Vocabularies and key counters were topped up if any were missing.");
        }

        lines.Add("");
        lines.AddRange(InvitationLines(result));
        return lines;
    }

    private static string Part(string part, bool created) => $"  {(created ? "created" : "existed")} {part}";

    /// <summary>
    /// Printed although the invitation is also mailed: the mail can fail after the commit, and the only other copy of the
    /// link would be in it.
    /// </summary>
    private static IReadOnlyList<string> InvitationLines(ProvisionCompanyResult result) => (result.InvitationLink, result.InvitationExpiry) switch
    {
        ({ } link, { } expiry) =>
        [
            "The administrator is INVITED, not active: they hold no permission until they accept and set a password.",
            $"Give them this link — it is single-use and expires {UtcInstantJsonConverter.Format(expiry)}:",
            "",
            $"  {link}",
        ],
        (null, { } expiry) =>
        [
            "An invitation is already outstanding and was NOT replaced, so the link already sent still works. It expires "
                + $"{UtcInstantJsonConverter.Format(expiry)}; re-run after that to issue a fresh one.",
            "The existing link cannot be reprinted — only a digest of it is stored, which is what makes the database unable to hand out a working token.",
        ],
        _ => ["The administrator has already accepted; no invitation was issued. They sign in with their existing password."],
    };
}
