using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>
/// Turns a signed-in person into their in-app assistant: a fifteen-minute credential naming the token row that caps it at a
/// Member's reach, bound to one project when the person asks for one.
/// </summary>
internal sealed partial class AssistantSessionService(
    IProjectAccess access,
    IAiTokens tokens,
    IAssistantCredentials credentials,
    ICompanyContext companyContext,
    ILogger<AssistantSessionService> logger)
{
    /// <returns>Null for a session with no company, or a project the caller cannot read, absent ones alike.</returns>
    public async Task<AssistantCredential?> OpenAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken)
    {
        if (companyContext.CompanyId is not { } companyId
            || (projectId is { } wanted && !await access.CanViewAsync(userId, wanted, cancellationToken)))
        {
            return null;
        }

        var tokenId = await tokens.InAppAsync(userId, projectId, cancellationToken);
        var credential = credentials.Issue(userId, companyId, tokenId);
        AssistTelemetry.Sessions.Add(1, new KeyValuePair<string, object?>("bound", projectId is not null));
        LogOpened(logger, userId, projectId);
        return credential;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Assistant session opened for user {UserId}, project {ProjectId}")]
    private static partial void LogOpened(ILogger logger, Guid userId, Guid? projectId);
}
