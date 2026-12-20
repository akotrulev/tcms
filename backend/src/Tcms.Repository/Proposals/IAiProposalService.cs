namespace Tcms.Repository.Proposals;

/// <summary>Filing an AI proposal. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IAiProposalService
{
    Task<ProposalWrite> FileAsync(
        Guid userId, Guid projectId, AiProposalBody? request, string? idempotencyKey, CancellationToken cancellationToken);
}
