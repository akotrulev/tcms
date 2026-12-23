using Tcms.Http.Contract;

namespace Tcms.Repository.Proposals;

/// <summary>
/// What a proposal operation did (the Java <c>AiProposalService.Outcome</c> and <c>AiProposalDecisionService.Outcome</c>), one sealed family so
/// each endpoint maps it exhaustively and a new shape cannot be defaulted.
/// </summary>
public abstract record ProposalWrite
{
    private ProposalWrite()
    {
    }

    /// <summary>Unreachable project, or no such proposal in it: one bodiless 404.</summary>
    public sealed record NotFound : ProposalWrite;

    /// <summary>Reachable, and <c>case:create</c> is not held.</summary>
    public sealed record Forbidden : ProposalWrite;

    /// <summary>
    /// A decision made with an API token. No permission can express this: a token's effective set is its owner's intersected with its role's, so
    /// every key a token holds is one its owner holds, and the only fact that separates a person from the person's agent is that a token is in play.
    /// </summary>
    public sealed record CredentialRefused : ProposalWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ProposalWrite;

    /// <summary>The proposal is decided the other way, or accepted into a case that has since been deleted.</summary>
    public sealed record AlreadyDecided(string Status) : ProposalWrite;

    /// <summary>The issue already has this title waiting or rejected.</summary>
    public sealed record AlreadyProposed : ProposalWrite;

    /// <summary>The issue already has <see cref="ProposalFiling.MaxWaitingPerIssue"/> proposals waiting.</summary>
    public sealed record TooMany : ProposalWrite;

    public sealed record Filed(AiProposalView View) : ProposalWrite;

    /// <summary>A retry of a filing that already succeeded: 200 and no <c>Location</c>, since this request filed nothing.</summary>
    public sealed record Replayed(AiProposalView View) : ProposalWrite;

    public sealed record Found(AiProposalView View) : ProposalWrite;

    public sealed record Listed(AiProposalPageView Page) : ProposalWrite;

    /// <summary>The case the proposal became (201).</summary>
    public sealed record Accepted(TestCase Case) : ProposalWrite;

    /// <summary>A second accept answers with the case the first made: the state asked for is the state it is in.</summary>
    public sealed record AlreadyAccepted(TestCase Case) : ProposalWrite;

    public sealed record Rejected(AiProposalView View) : ProposalWrite;

    public string Name => GetType().Name.ToLowerInvariant();
}
