using System.Globalization;
using Tcms.Project;

namespace Tcms.Integration.Notifications;

/// <summary>What each notice says — the Java <c>NotificationTexts</c>, its sentences verbatim.</summary>
internal static class NotificationTexts
{
    private const string Nobody = "someone who is no longer on the instance";

    public static RenderedNotification RunCompleted(RunCompletedPayload payload, string projectName)
    {
        var verdict = payload.Failed switch
        {
            0 => "all green",
            1 => "1 failure",
            _ => $"{Number(payload.Failed)} failures",
        };
        return new(
            $"{payload.RunKey} completed — {verdict}",
            payload.RunName,
            [
                new("Project", projectName),
                new("Passed", Number(payload.Passed)),
                new("Failed", Number(payload.Failed)),
                new("Blocked", Number(payload.Blocked)),
                new("Executions", Number(payload.Total)),
            ]);
    }

    public static RenderedNotification ItemAssigned(ItemAssignedPayload payload, string projectName, string? assignee)
    {
        var who = assignee ?? Nobody;
        return new($"Task assigned to {who}", payload.Title, [new("Project", projectName), new("Assignee", who)]);
    }

    public static RenderedNotification ReviewRequested(
        ReviewRequestedPayload payload, string projectName, ReviewSubject? subject, string? askedOf, string? askedBy)
    {
        var who = askedOf ?? Nobody;
        var asker = askedBy ?? Nobody;
        var artifact = SubjectOf(subject, payload.SubjectType);
        return new(
            $"Review requested from {who}",
            $"{asker} asked for a review of {artifact}",
            [
                new("Project", projectName),
                new("Reviewer", who),
                new("Asked by", asker),
                new(Capitalized(NounOf(payload.SubjectType)), artifact),
            ]);
    }

    public static RenderedNotification ReviewEndorsed(
        ReviewVerdictPayload payload, string projectName, ReviewSubject? subject, string? reviewer, string? submitter)
    {
        var who = reviewer ?? Nobody;
        var artifact = SubjectOf(subject, payload.SubjectType);
        return Verdict(
            payload, projectName, artifact, who, submitter, $"Looks good to {who}", $"{who} thinks {artifact} looks good");
    }

    public static RenderedNotification ReviewChangesRequested(
        ReviewVerdictPayload payload, string projectName, ReviewSubject? subject, string? reviewer, string? submitter)
    {
        var who = reviewer ?? Nobody;
        var artifact = SubjectOf(subject, payload.SubjectType);
        return Verdict(
            payload, projectName, artifact, who, submitter, $"Changes requested by {who}", $"{who} asked for changes to {artifact}");
    }

    public static RenderedNotification ReviewApproved(
        ReviewApprovedPayload payload, string projectName, ReviewSubject? subject, string? approver, string? submitter)
    {
        var who = approver ?? Nobody;
        var artifact = SubjectOf(subject, payload.SubjectType);
        var noun = Capitalized(NounOf(payload.SubjectType));
        List<NotificationFact> facts =
        [
            new("Project", projectName),
            new(noun, artifact),
            new("Approved by", who),
            new("Version", $"v{Number(payload.SubjectVersionNo)}"),
        ];
        if (submitter is not null)
        {
            facts.Add(new("Submitted by", submitter));
        }

        return new($"{noun} approved — {artifact}", $"{who} signed off {artifact}", facts);
    }

    private static RenderedNotification Verdict(
        ReviewVerdictPayload payload,
        string projectName,
        string artifact,
        string reviewer,
        string? submitter,
        string title,
        string summary)
    {
        List<NotificationFact> facts =
        [
            new("Project", projectName),
            new(Capitalized(NounOf(payload.SubjectType)), artifact),
            new("Reviewer", reviewer),
        ];
        if (submitter is not null)
        {
            facts.Add(new("Submitted by", submitter));
        }

        if (!string.IsNullOrWhiteSpace(payload.Comment))
        {
            facts.Add(new("Comment", payload.Comment));
        }

        return new(title, summary, facts);
    }

    private static string SubjectOf(ReviewSubject? subject, ReviewSubjectType type) =>
        subject is null ? $"a {NounOf(type)} that has since been deleted" : $"{subject.Key} — {subject.Title}";

    private static string NounOf(ReviewSubjectType type) => type switch
    {
        ReviewSubjectType.Case => "test case",
        ReviewSubjectType.Suite => "suite",
        ReviewSubjectType.Plan => "test plan",
        ReviewSubjectType.Doc => "documentation page",
        _ => throw new InvalidOperationException($"{type} is not a review subject."),
    };

    private static string Capitalized(string noun) => char.ToUpperInvariant(noun[0]) + noun[1..];

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
