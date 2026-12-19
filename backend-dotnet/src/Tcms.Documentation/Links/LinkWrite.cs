namespace Tcms.Documentation.Links;

/// <summary>What a write of one of the three link resources came to — the Java services' <c>Outcome</c>s.</summary>
/// <typeparam name="TView">The link as that resource serves it.</typeparam>
internal abstract record LinkWrite<TView> : LinkOutcome
{
    private LinkWrite()
    {
    }

    /// <summary>The project, page, block, case, source or link is not reachable here: one bodiless 404 (§6t).</summary>
    internal sealed record NotFound : LinkWrite<TView>;

    internal sealed record Forbidden : LinkWrite<TView>;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : LinkWrite<TView>;

    /// <summary>The issue is already linked to the case.</summary>
    internal sealed record Duplicate : LinkWrite<TView>;

    /// <summary>Somebody else changed or removed the link between the read and the write.</summary>
    internal sealed record Stale : LinkWrite<TView>;

    internal sealed record Created(TView View) : LinkWrite<TView>
    {
        public override bool Wrote => true;
    }

    /// <summary>The same claim was already recorded, and nothing was written.</summary>
    internal sealed record Existing(TView View) : LinkWrite<TView>;

    /// <param name="Changed">False when the link already said it.</param>
    internal sealed record Relabelled(TView View, bool Changed) : LinkWrite<TView>
    {
        public override bool Wrote => Changed;
    }

    internal sealed record Deleted : LinkWrite<TView>
    {
        public override bool Wrote => true;
    }
}

internal static class LinkGate
{
    /// <summary>The refusal the project gate settles for a link write or read, or null when the caller may go on.</summary>
    public static async Task<LinkWrite<TView>?> RefusalAsync<TView>(
        this ProjectScope scope, Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, permission, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new LinkWrite<TView>.Forbidden(),
            _ => new LinkWrite<TView>.NotFound(),
        };

    public static LinkWrite<TView> InvalidRelationship<TView>() =>
        new LinkWrite<TView>.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["relationship"] = [LinkRelationships.Choose],
        });
}
