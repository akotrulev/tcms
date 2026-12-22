namespace Tcms.Identity.Persistence;

/// <summary>The Java <c>ApiToken</c>'s lifecycle questions, asked on the policed row inside its company.</summary>
public sealed partial class ApiToken
{
    /// <summary>How much of the secret is stored in the clear, to tell tokens apart in a list (the Java <c>PREFIX_LENGTH</c>).</summary>
    public const int PrefixLength = 12;

    /// <summary>
    /// A new token and the <c>api_token_lookup</c> row that resolves its secret's digest — the Java <c>ApiToken.issue</c>
    /// plus <c>ApiTokenLookup.of</c>. Only the digest and the prefix are kept; the secret is the caller's to show once.
    /// </summary>
    /// <param name="expiresAt">Null is an open-ended token, which every role but Agent may have: a CI credential that dies
    /// mid-release is worse than one an operator revokes on purpose.</param>
    public static MintedApiToken Issue(
        Guid id,
        Guid companyId,
        string name,
        ApiTokenSecret secret,
        Guid ownerId,
        Guid roleId,
        Guid? projectId,
        DateTimeOffset? expiresAt,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(secret);
        var token = new ApiToken
        {
            Id = id,
            CompanyId = companyId,
            Name = name,
            TokenPrefix = secret.Prefix,
            OwnerId = ownerId,
            RoleId = roleId,
            ProjectId = projectId,
            ExpiresAt = expiresAt?.UtcDateTime,
            CreatedAt = now.UtcDateTime,
            Purpose = ApiTokenPurpose.Api,
        };
        return new MintedApiToken(token, ApiTokenLookup.Of(secret.Hash, id, companyId));
    }

    /// <summary>
    /// The row behind a person's in-app assistant (plan 039): Agent, open-ended, and with no <c>api_token_lookup</c> row, so
    /// no secret opens it — the API signs a short credential that names it.
    /// </summary>
    public static ApiToken ForInAppAssistant(Guid id, Guid companyId, Guid ownerId, Guid? projectId, DateTimeOffset now) =>
        Assist(
            id, companyId, $"In-app assistant {ownerId:D}/{(projectId is { } project ? project.ToString("D") : "-")}",
            ownerId, projectId, ApiTokenPurpose.InAppAssistant, now);

    /// <summary>The row behind a project's server agent, owned by the server-agent account and, like the in-app one, secretless.</summary>
    public static ApiToken ForServerAgent(Guid id, Guid companyId, Guid projectId, DateTimeOffset now) =>
        Assist(
            id, companyId, $"Server agent {projectId:D}", ServerAgentAccount.UserId, projectId, ApiTokenPurpose.ServerAgent, now);

    private static ApiToken Assist(
        Guid id, Guid companyId, string name, Guid ownerId, Guid? projectId, string purpose, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            Name = name,
            TokenPrefix = "ai",
            OwnerId = ownerId,
            RoleId = Role.AgentId,
            ProjectId = projectId,
            CreatedAt = now.UtcDateTime,
            Purpose = purpose,
        };

    /// <summary>Not revoked and not expired at <paramref name="now"/>.</summary>
    public bool IsUsable(DateTimeOffset now) =>
        RevokedAt is null && (ExpiresAt is not { } expires || now.UtcDateTime < expires);

    /// <summary>
    /// Records a use at <paramref name="now"/> unless the last one is younger than <paramref name="resolution"/>, so a busy
    /// CI token writes its row once per window rather than once per request.
    /// </summary>
    /// <returns>Whether the row changed and needs saving.</returns>
    public bool MarkUsed(DateTimeOffset now, TimeSpan resolution)
    {
        if (LastUsedAt is { } last && last.Add(resolution) > now.UtcDateTime)
        {
            return false;
        }

        LastUsedAt = now.UtcDateTime;
        return true;
    }

    /// <summary>Stops the token. A second revoke keeps the first timestamp: the trail reports when it stopped working.</summary>
    /// <returns>Whether this call revoked it.</returns>
    public bool Revoke(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return false;
        }

        RevokedAt = now.UtcDateTime;
        return true;
    }
}
