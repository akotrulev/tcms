using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using ProjectEntity = Tcms.Project.Persistence.Project;
using TokenEntity = Tcms.Identity.Persistence.ApiToken;
using TokenView = Tcms.Http.Contract.ApiToken;

namespace Tcms.Identity;

/// <summary>
/// A person's own AI assistants — the Java <c>AssistantService</c>. An assistant is an Agent token its owner issues for
/// themselves, at no permission (the token can do no more than Agent, capped again by the owner's own reach), with an
/// expiry the server sets and the caller never chooses. The list and the revoke are the caller's own Agent tokens only.
/// </summary>
internal sealed class AssistantService(TcmsDbContext db, ApiTokenService tokens, TimeProvider time)
{
    /// <summary>How long an assistant's token lives: long enough not to nag, short enough that a forgotten one dies.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    public async Task<AssistantOutcome> ListAsync(Guid callerId, CancellationToken cancellationToken)
    {
        var owned = await db.Set<TokenEntity>().AsNoTracking()
            .Where(row => row.OwnerId == callerId && row.RoleId == PersistedRole.AgentId && row.Purpose == ApiTokenPurpose.Api)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var projectIds = owned.Select(row => row.ProjectId).OfType<Guid>().Distinct().ToList();
        var keys = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => projectIds.Contains(project.Id))
            .ToDictionaryAsync(project => project.Id, project => project.Key, cancellationToken);
        return new AssistantOutcome.Listed(owned
            .Select(row => new Assistant(
                UtcInstant.Of(row.CreatedAt),
                row.Id,
                UtcInstant.Of(row.LastUsedAt),
                row.Name,
                row.ProjectId,
                row.ProjectId is { } projectId ? keys.GetValueOrDefault(projectId) : null,
                UtcInstant.Of(row.RevokedAt)))
            .ToList());
    }

    public async Task<AssistantOutcome> ConnectAsync(Guid callerId, AssistantInput? input, CancellationToken cancellationToken)
    {
        if (input is null)
        {
            return new AssistantOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["name"] = ["Give the assistant a name."] });
        }

        var request = new ApiTokenRequest(input.Name, PersistedRole.AgentId, input.ProjectId, time.GetUtcNow() + Lifetime);
        return await tokens.MintOwnedAsync(callerId, request, cancellationToken) switch
        {
            ApiTokenOutcome.NotFound => new AssistantOutcome.NotFound(),
            ApiTokenOutcome.Invalid invalid => new AssistantOutcome.Invalid(invalid.Errors),
            ApiTokenOutcome.Issued issued => new AssistantOutcome.Connected(new IssuedAssistant(
                ViewOf(issued.View.Token, await ProjectKeyOfAsync(issued.View.Token.ProjectId, cancellationToken)), issued.View.Secret)),
            var outcome => throw new InvalidOperationException($"Minting an owned token answered {outcome.GetType().Name}."),
        };
    }

    public async Task<AssistantOutcome> RevokeAsync(Guid callerId, Guid assistantId, CancellationToken cancellationToken) =>
        await tokens.RevokeOwnedAsync(callerId, assistantId, cancellationToken) switch
        {
            ApiTokenOutcome.NotFound => new AssistantOutcome.NotFound(),
            ApiTokenOutcome.Revoked => new AssistantOutcome.Revoked(),
            var outcome => throw new InvalidOperationException($"Revoking an owned token answered {outcome.GetType().Name}."),
        };

    private static Assistant ViewOf(TokenView token, string? projectKey) =>
        new(token.CreatedAt, token.Id, token.LastUsedAt, token.Name, token.ProjectId, projectKey, token.RevokedAt);

    private async Task<string?> ProjectKeyOfAsync(Guid? projectId, CancellationToken cancellationToken) =>
        projectId is { } id
            ? await db.Set<ProjectEntity>().AsNoTracking().Where(project => project.Id == id).Select(project => project.Key).SingleOrDefaultAsync(cancellationToken)
            : null;
}
