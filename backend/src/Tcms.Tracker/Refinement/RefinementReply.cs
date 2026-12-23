using Tcms.Http.Contract;
using RefinementView = Tcms.Http.Contract.Refinement;

namespace Tcms.Tracker.Refinement;

/// <summary>What a call on an issue's refinement came to.</summary>
internal abstract record RefinementReply
{
    private RefinementReply()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Read(RefinementView Refinement) : RefinementReply;

    public sealed record Material(RefinementMaterial Content) : RefinementReply;

    public sealed record Filed(RefinementOutcome Outcome) : RefinementReply;

    public sealed record Accepted(RefinementAcceptResult Result) : RefinementReply;

    /// <summary>No such issue, or one the caller cannot see.</summary>
    public sealed record NotFound : RefinementReply;

    public sealed record Forbidden : RefinementReply;

    /// <summary>An API token asked for what only a signed-in person does.</summary>
    public sealed record PersonRequired : RefinementReply;

    public sealed record Blocked(RefinementBlocker Why, string Detail) : RefinementReply;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RefinementReply;

    /// <summary>A newer round replaced an item.</summary>
    public sealed record Superseded : RefinementReply;

    /// <summary>An item was decided the other way.</summary>
    public sealed record AlreadyDecided : RefinementReply;

    /// <summary>The issue changed between the read and the lock of an accept.</summary>
    public sealed record Stale : RefinementReply;
}
