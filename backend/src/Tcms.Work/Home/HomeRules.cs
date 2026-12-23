using Tcms.Http.Contract;

namespace Tcms.Work.Home;

/// <summary>Whose an item of Home is, which items and periods a read holds, and how they are named (spec 049). Pure.</summary>
internal static class HomeRules
{
    /// <summary>The most items one needs-you list holds; its total counts the rest.</summary>
    public const int NeedsYouLimit = 200;

    /// <summary>How long a failed AI job stays listed.</summary>
    public static readonly TimeSpan FailedAiWorkWindow = TimeSpan.FromDays(7);

    /// <summary>The most issues in progress one read holds; its total counts the rest.</summary>
    public const int InProgressIssueLimit = 100;

    /// <summary>The most finished pieces of work one read holds; its total counts the rest.</summary>
    public const int DoneLimit = 200;

    /// <summary>A digest written this long ago, or longer, is no longer shown.</summary>
    public static readonly TimeSpan DigestShownFor = TimeSpan.FromDays(7);

    /// <summary>The period <c>since</c> names, <c>7d</c> when it is omitted; null for any other text.</summary>
    public static HomePeriod? PeriodOf(string? since) => since switch
    {
        null => HomePeriod._7d,
        "1d" => HomePeriod._1d,
        "7d" => HomePeriod._7d,
        "30d" => HomePeriod._30d,
        _ => null,
    };

    /// <summary>00:00 UTC of the period's first day: today is one of its days.</summary>
    public static DateTimeOffset PeriodStart(HomePeriod period, DateTimeOffset now)
    {
        var daysBefore = period switch
        {
            HomePeriod._1d => 0,
            HomePeriod._7d => 6,
            HomePeriod._30d => 29,
            _ => throw new ArgumentOutOfRangeException(nameof(period), period, "Not a period of Home."),
        };
        return new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddDays(-daysBefore);
    }

    /// <summary>The owners of something one person, or nobody, is answerable for.</summary>
    public static IReadOnlyList<Guid> OwnersOf(Guid? owner) => owner is { } id ? [id] : [];

    /// <summary>Whose the item is as <paramref name="caller"/> reads it; null when it waits on somebody else and is not listed.</summary>
    /// <param name="owners">Who it waits on; none when it waits on no one person.</param>
    public static NeedsYouOwner? OwnerOf(Guid caller, IReadOnlyCollection<Guid> owners)
    {
        ArgumentNullException.ThrowIfNull(owners);
        if (owners.Count == 0)
        {
            return NeedsYouOwner.ANYONE;
        }

        return owners.Contains(caller) ? NeedsYouOwner.YOU : null;
    }

    /// <summary>A run's outcomes and assumptions wait on the owner of its part, and with no owner on who started it.</summary>
    public static NeedsYouOwner? RunOwnerOf(Guid caller, Guid? partOwner, Guid startedBy) =>
        OwnerOf(caller, OwnersOf(partOwner ?? startedBy));

    /// <summary>A merge that needs a second person waits on anyone but the assignee, who cannot be that person.</summary>
    public static NeedsYouOwner? SecondPersonOwnerOf(Guid caller, Guid? assignee) =>
        assignee == caller ? null : NeedsYouOwner.ANYONE;

    /// <summary>A proposed area waits on the project's Managers and is shown to nobody else.</summary>
    public static NeedsYouOwner? ProposedAreaOwnerOf(bool manager) => manager ? NeedsYouOwner.YOU : null;

    /// <summary>
    /// What a refinement round proposed or asked waits on whoever asked for it; a round the server agent filed waits on anyone.
    /// </summary>
    public static NeedsYouOwner? RefinementOwnerOf(Guid caller, Guid filedBy, bool byServerAgent) =>
        OwnerOf(caller, OwnersOf(byServerAgent ? null : filedBy));

    /// <summary>
    /// An issue's waiting cases wait on the owner of its release part while a cut release holds it, a part with no owner on
    /// anyone; otherwise on its assignee.
    /// </summary>
    public static NeedsYouOwner? CaseReviewOwnerOf(Guid caller, bool inCutRelease, Guid? partOwner, Guid? assignee) =>
        OwnerOf(caller, OwnersOf(inCutRelease ? partOwner : assignee));

    /// <summary>
    /// Why an AI job that has not started waits, the first that applies; null when it is queued and will start by itself.
    /// </summary>
    /// <param name="unattended">Whether the project's server agent may run it.</param>
    /// <param name="agent">The project's server agent, or null when none is set up.</param>
    public static AiJobWaitingReason? WaitingReasonOf(bool unattended, ServerAgentStanding? agent)
    {
        if (!unattended)
        {
            return AiJobWaitingReason.NEEDS_A_PERSON;
        }

        return agent switch
        {
            null => AiJobWaitingReason.NO_SERVER_AGENT,
            { Enabled: false } => AiJobWaitingReason.SERVER_AGENT_OFF,
            { KeyRefused: true } => AiJobWaitingReason.KEY_REFUSED,
            _ when agent.TokensThisMonth >= agent.MonthlyTokenBudget => AiJobWaitingReason.BUDGET_SPENT,
            _ => null,
        };
    }

    /// <summary>
    /// Whose waiting AI work is. A job only a person can run is listed to whoever asked for it and nobody else, so it is
    /// theirs; a refused key and a spent budget are the Managers' and open to everyone else; the rest is open to anyone.
    /// </summary>
    public static NeedsYouOwner WaitingOwnerOf(AiJobWaitingReason reason, bool manager) =>
        reason == AiJobWaitingReason.NEEDS_A_PERSON
        || (manager && reason is AiJobWaitingReason.KEY_REFUSED or AiJobWaitingReason.BUDGET_SPENT)
            ? NeedsYouOwner.YOU
            : NeedsYouOwner.ANYONE;

    /// <summary>A release as an item names it.</summary>
    public static string ReleaseTitle(string stack, string version) => $"{stack} {version}";

    /// <summary>One area or part of a release as an item names it; only a later part is numbered.</summary>
    /// <param name="area">The area's name, or null for the issues with no area.</param>
    public static string PartTitle(string stack, string version, string? area, int part)
    {
        var title = $"{ReleaseTitle(stack, version)} · {area ?? "No area"}";
        return part > 1 ? $"{title}, part {part}" : title;
    }

    /// <summary>The oldest <see cref="NeedsYouLimit"/> of the items, oldest first, and how many there are in all.</summary>
    public static NeedsYou Listed(IReadOnlyCollection<NeedsYouItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var oldest = items
            .OrderBy(item => item.Since)
            .ThenBy(item => item.ProjectKey, StringComparer.Ordinal)
            .ThenBy(item => item.Kind)
            .ThenBy(item => item.IssueKey, StringComparer.Ordinal)
            .ThenBy(item => item.Title, StringComparer.Ordinal)
            .ThenBy(item => item.ReleaseId)
            .ThenBy(item => item.RunId)
            .ThenBy(item => item.FindingId)
            .ThenBy(item => item.ReviewId)
            .ThenBy(item => item.WaitingReason)
            .Take(NeedsYouLimit)
            .ToList();
        return new NeedsYou(oldest, items.Count);
    }
}
