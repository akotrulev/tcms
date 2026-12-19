using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

/// <summary>
/// <c>grant-instance-admin</c> — the Java <c>GrantInstanceAdminCommand</c>. Declarative: exit 0 for a fresh grant and for
/// an account that already held it, exit 1 when nothing was granted.
/// </summary>
internal sealed class GrantInstanceAdminCommand(ChildScopes scopes) : IOperatorCommand
{
    public string Name => OperatorCommands.GrantInstanceAdmin;

    public string SpanName => ProvisioningTelemetry.GrantInstanceAdminSpan;

    public string Usage => """
        Usage:
          grant-instance-admin --email=<address>

        Grants SYSTEM-scope Instance Admin to an account that ALREADY EXISTS. This
        command grants a role; it does not create people. On a fresh instance, run
        provision-company first — that creates the company and its first administrator,
        and this promotes that address to operator.

        Instance Admin holds every permission in every company on this instance,
        including reach into client content. That reach is a disclosed, audited
        capability, not a side effect — grant it to people, deliberately, one at a time.

        Re-running is safe and exits 0: an account that already holds the role is
        reported as such and nothing is written.

        An account that has been invited but has not accepted yet CAN be granted. The
        grant stays inert until the account is ACTIVE and needs no second command.

        """;

    public async Task<OperatorAnswer> RunAsync(OperatorOptions options, CancellationToken cancellationToken)
    {
        var email = options.Required("email");
        var result = await scopes.InInstanceAsync(
            services => services.GetRequiredService<GrantInstanceAdminService>().GrantAsync(email, null, cancellationToken));
        return Report(result, email);
    }

    internal static OperatorAnswer Report(GrantInstanceAdminResult result, string email) => result switch
    {
        GrantInstanceAdminResult.Granted granted => new OperatorAnswer(OperatorExitCodes.Ok,
        [
            $"User id: {granted.UserId}",
            $"Name: {granted.CanonicalName}",
            "",
            $"{email} is now an Instance Admin — every permission, every company on this instance.",
            .. PendingAcceptance(granted.Active),
        ]),
        GrantInstanceAdminResult.AlreadyHeld held => new OperatorAnswer(OperatorExitCodes.Ok,
        [
            $"User id: {held.UserId}",
            "",
            $"{email} already holds Instance Admin. Nothing was written, and nothing needed to be.",
            .. PendingAcceptance(held.Active),
        ]),
        GrantInstanceAdminResult.NoSuchUser => new OperatorAnswer(OperatorExitCodes.Failed,
        [
            $"No account on this instance has the address '{email}'. Nothing was granted.",
            "This command promotes an existing account. Create one first with:",
            "",
            @"  provision-company --slug=<slug> --name=<name> \",
            $"                    --admin-email={email} --admin-name=<name>",
        ]),
        GrantInstanceAdminResult.UserDeactivated => new OperatorAnswer(OperatorExitCodes.Failed,
        [
            $"{email} is DEACTIVATED. Nothing was granted.",
            "The grant would confer nothing today — SYSTEM permissions resolve only for an ACTIVE account — and everything "
                + "the moment anyone reactivated them, with no second look. Reactivate the account first if that is what you meant.",
        ]),
        _ => throw new UnreachableException($"A grant answered {result.GetType().Name}."),
    };

    private static IReadOnlyList<string> PendingAcceptance(bool active) => active
        ? []
        :
        [
            "",
            "NOTE: this account has not accepted its invitation yet, so the grant is inert until it does. No further command "
                + "is needed — it takes effect on acceptance.",
        ];
}
