using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

/// <summary>
/// <c>issue-invitation</c> — the Java <c>IssueInvitationCommand</c>. Exit 1 on "already active" as on every other refusal:
/// the operator asked for a link and did not get one, so a script must not read it as success.
/// </summary>
internal sealed class IssueInvitationCommand(CompanyLookup companies, ChildScopes scopes) : IOperatorCommand
{
    public string Name => OperatorCommands.IssueInvitation;

    public string SpanName => ProvisioningTelemetry.IssueInvitationSpan;

    public string Usage => """
        Usage:
          issue-invitation --slug=<slug> --email=<address>

        Issues a NEW activation link for a member who has been invited but has not
        accepted yet, and prints it.

        Any invitation already outstanding for that member is REPLACED — the previous
        link stops working immediately. That is the point: only a digest of a token is
        stored, so an existing link can never be reprinted, and re-issuing is the only
        way to produce one that works.

        Use this when the instance has no SMTP relay configured, or when a message did
        not arrive. It does nothing for a member who has already accepted; they need a
        password reset, not an invitation.

        """;

    public async Task<OperatorAnswer> RunAsync(OperatorOptions options, CancellationToken cancellationToken)
    {
        var slug = options.Required("slug");
        var email = options.Required("email");
        var company = await companies.BySlugAsync(slug, cancellationToken);
        var result = company is null
            ? new IssueInvitationResult.NoSuchCompany()
            : await scopes.InCompanyAsync(
                company.Id, services => services.GetRequiredService<IssueInvitationService>().IssueAsync(email, cancellationToken));
        return Report(result, slug, email);
    }

    internal static OperatorAnswer Report(IssueInvitationResult result, string slug, string email) => result switch
    {
        IssueInvitationResult.Issued issued => new OperatorAnswer(OperatorExitCodes.Ok,
        [
            $"Company id: {issued.CompanyId}",
            $"User id: {issued.UserId}",
            $"Name: {issued.DisplayName}",
            "",
            $"A NEW invitation was issued. Any link previously sent to {email} no longer works.",
            $"Give them this link — it is single-use and expires {UtcInstantJsonConverter.Format(issued.ExpiresAt)}:",
            "",
            $"  {issued.Link}",
            "",
            "This is the only time it can be read. Only a digest is stored, so it cannot be reprinted — re-run this command to issue another.",
        ]),
        IssueInvitationResult.NoSuchCompany => new OperatorAnswer(OperatorExitCodes.Failed,
        [
            $"No company has the slug '{slug}'. Nothing was issued.",
            "List them with: SELECT slug FROM company;",
        ]),
        IssueInvitationResult.NotAMember => new OperatorAnswer(OperatorExitCodes.Failed,
        [
            $"{email} is not a member of '{slug}'. Nothing was issued.",
            "Invite them from the UI first — this command re-issues a link for an existing invitation, it does not create memberships.",
        ]),
        IssueInvitationResult.AlreadyActive => new OperatorAnswer(OperatorExitCodes.Failed,
        [
            $"{email} has already accepted and is an ACTIVE member of '{slug}'. Nothing was issued.",
            "They sign in with their existing password. An invitation would not help, and issuing one for a live account is deliberately not possible.",
        ]),
        _ => throw new UnreachableException($"An issue answered {result.GetType().Name}."),
    };
}
