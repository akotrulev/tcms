using Microsoft.Extensions.DependencyInjection;
using Tcms.Identity;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Asks <see cref="IInvitationService"/> what the Java <c>InvitationServiceTest</c> and <c>InvitationMailTest</c> asked
/// their bean (plan 026 Q3), each call one DI scope of <paramref name="host"/>. Issuing runs in the company's scope, as
/// provisioning and <c>POST /users</c> call it; preview and redemption run in a scope with nothing set, as the
/// pre-authentication request does, and open the invitation's company themselves.
/// </summary>
public sealed class InvitationFlow(TcmsAppFactory host)
{
    public Task<InvitationIssue> IssueAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InScopeAsync(
            context => context.EnterCompany(companyId),
            (service, _) => service.IssueIfPendingAsync(companyId, userId, null, cancellationToken));

    /// <summary>Issues inside a transaction that is then rolled back — the Java test's <c>setRollbackOnly</c>.</summary>
    public Task<InvitationIssue> IssueAndRollBackAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InScopeAsync(
            context => context.EnterCompany(companyId),
            async (service, db) =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                var issued = await service.IssueIfPendingAsync(companyId, userId, null, cancellationToken);
                await transaction.RollbackAsync(cancellationToken);
                return issued;
            });

    public Task<InvitationDescription?> PreviewAsync(string? secret, CancellationToken cancellationToken) =>
        InScopeAsync(_ => { }, (service, _) => service.PreviewAsync(secret, cancellationToken));

    public Task<InvitationAcceptance> AcceptAsync(string? secret, string? password, CancellationToken cancellationToken) =>
        InScopeAsync(_ => { }, (service, _) => service.AcceptAsync(secret, password, cancellationToken));

    /// <summary>The secret in an issued link's <c>token</c> query value, the way an invitee's browser reads it.</summary>
    public static string SecretOf(InvitationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var link = issue.AcceptUrl ?? throw new InvalidOperationException("This issue minted no link.");
        return Uri.UnescapeDataString(link[(link.IndexOf("?token=", StringComparison.Ordinal) + "?token=".Length)..]);
    }

    private async Task<T> InScopeAsync<T>(Action<CompanyContext> enter, Func<IInvitationService, TcmsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        enter(scope.ServiceProvider.GetRequiredService<CompanyContext>());
        return await work(
            scope.ServiceProvider.GetRequiredService<IInvitationService>(),
            scope.ServiceProvider.GetRequiredService<TcmsDbContext>());
    }
}
