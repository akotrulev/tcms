using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Integration.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ConnectionRow = Tcms.Integration.Persistence.GithubConnection;
using ConnectionView = Tcms.Http.Contract.GithubConnection;
using RepositoryEntity = Tcms.Project.Persistence.ProjectRepo;

namespace Tcms.Integration.GitHub;

/// <summary>
/// A repository's GitHub webhook (plan 038): connect, a new secret on the same address, disconnect, and the project's list. Each costs
/// <c>project:settings</c>; a repository of another project is a <c>404</c>. The secret is 32 random bytes, sealed with
/// <see cref="SecretCipher"/>, returned once by the call that made it and in no audit row, log line or later read.
/// </summary>
internal sealed class GitHubConnectionService(
    TcmsDbContext db,
    ProjectScope scope,
    SecretCipher cipher,
    IOptions<InvitationOptions> publicOrigin,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    public const string Manage = "project:settings";

    public const string Connected = "repository.github_connected";

    public const string SecretRotated = "repository.github_secret_rotated";

    public const string Disconnected = "repository.github_disconnected";

    private const string RepositoryIndex = "uq_github_connection_repository";

    private const int SecretBytes = 32;

    public async Task<GatedRead<IReadOnlyList<ConnectionView>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return new(gate);
        }

        var rows = await db.Set<ConnectionRow>().AsNoTracking()
            .Where(connection => connection.ProjectId == projectId)
            .OrderBy(connection => connection.CreatedAt).ThenBy(connection => connection.Id)
            .ToListAsync(cancellationToken);
        return new(gate, rows.Select(ViewOf).ToList());
    }

    public async Task<GitHubConnectionWrite> ConnectAsync(
        Guid userId, Guid projectId, Guid repositoryId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, repositoryId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var existing = await FindAsync(repositoryId, cancellationToken);
        if (existing is null)
        {
            try
            {
                return await CreateAsync(userId, projectId, repositoryId, cancellationToken);
            }
            catch (DbUpdateException exception)
                when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: RepositoryIndex })
            {
                db.ChangeTracker.Clear();
                existing = await FindAsync(repositoryId, cancellationToken);
            }
        }

        return existing is null ? new GitHubConnectionWrite.NotFound() : await RotateAsync(existing, userId, cancellationToken);
    }

    /// <summary>Idempotent: a repository with no connection answers as one that has just lost it.</summary>
    public async Task<GitHubConnectionWrite> DisconnectAsync(
        Guid userId, Guid projectId, Guid repositoryId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, repositoryId, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await FindAsync(repositoryId, cancellationToken) is { } connection)
        {
            db.Remove(connection);
            db.Add(Audit(userId, projectId, repositoryId, Disconnected));
            await db.SaveChangesAsync(cancellationToken);
        }

        return new GitHubConnectionWrite.Disconnected();
    }

    private async Task<GitHubConnectionWrite> CreateAsync(
        Guid userId, Guid projectId, Guid repositoryId, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var now = time.GetUtcNow();
        var secret = NewSecret();
        var connection = ConnectionRow.Connect(ids.NewId(), companyId, projectId, repositoryId, cipher.Encrypt(secret), userId, now);
        db.Add(connection);
        db.Add(GithubHookLookup.For(connection.Id, companyId));
        db.Add(Audit(userId, projectId, repositoryId, Connected));
        await db.SaveChangesAsync(cancellationToken);
        return new GitHubConnectionWrite.Shown(new GithubConnectionSecret(ViewOf(connection), secret), true);
    }

    private async Task<GitHubConnectionWrite> RotateAsync(ConnectionRow connection, Guid userId, CancellationToken cancellationToken)
    {
        var secret = NewSecret();
        connection.Rotate(cipher.Encrypt(secret), userId, time.GetUtcNow());
        db.Add(Audit(userId, connection.ProjectId, connection.RepositoryId, SecretRotated));
        await db.SaveChangesAsync(cancellationToken);
        return new GitHubConnectionWrite.Shown(new GithubConnectionSecret(ViewOf(connection), secret), false);
    }

    private static string NewSecret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes));

    private Task<ConnectionRow?> FindAsync(Guid repositoryId, CancellationToken cancellationToken) =>
        db.Set<ConnectionRow>().FirstOrDefaultAsync(connection => connection.RepositoryId == repositoryId, cancellationToken);

    /// <summary>The gate, then the repository: another project's is as absent as an unknown one.</summary>
    private async Task<GitHubConnectionWrite?> RefusalAsync(
        Guid userId, Guid projectId, Guid repositoryId, CancellationToken cancellationToken)
    {
        switch (await scope.CheckAsync(userId, projectId, Manage, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new GitHubConnectionWrite.NotFound();
            case ProjectScope.Gate.Denied:
                return new GitHubConnectionWrite.Forbidden();
        }

        var inProject = await db.Set<RepositoryEntity>().AsNoTracking()
            .AnyAsync(repository => repository.Id == repositoryId && repository.ProjectId == projectId, cancellationToken);
        return inProject ? null : new GitHubConnectionWrite.NotFound();
    }

    private AuditEventEntity Audit(Guid userId, Guid projectId, Guid repositoryId, string action) =>
        AuditEventEntity.Record(
            ids.NewId(),
            companyContext.CompanyId ?? throw new CompanyContextMissingException(),
            projectId,
            userId,
            token.Token?.TokenId,
            action,
            "repository",
            [repositoryId],
            new JsonObject().ToJsonString(),
            time.GetUtcNow());

    private ConnectionView ViewOf(ConnectionRow connection) => new(
        Instant.Of(connection.CreatedAt),
        connection.RepositoryFullName,
        $"{publicOrigin.Value.BaseUrl.ToString().TrimEnd('/')}{GitHubHookEndpoints.PublicPath}/{connection.Id:D}",
        Instant.Of(connection.LastDeliveryAt),
        Instant.Of(connection.LastRefusedAt),
        connection.RepositoryId);
}
