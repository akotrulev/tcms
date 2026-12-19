using System.Text.Json;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The bodies of <c>PUT /cases/{caseId}/draft</c> the draft tests send (plan 027 Q4): an autosave carrying a title at a stated base
/// version, the half-written ones the buffer must accept, and the one over the ceiling.
/// </summary>
public static class DraftBodies
{
    /// <summary>The ceiling on one draft's content, in bytes (<c>CaseDraftService.MAX_CONTENT_BYTES</c>, 256 KiB).</summary>
    public const int MaxContentBytes = 256 * 1024;

    /// <summary>One autosave carrying <paramref name="title"/>, written against <paramref name="lockVersion"/>.</summary>
    public static string Titled(long lockVersion, string title) =>
        JsonSerializer.Serialize(new { lockVersion, content = new { title } });

    /// <summary>A draft whose title is empty and whose objective is half a sentence.</summary>
    public static string HalfWritten() =>
        JsonSerializer.Serialize(new { lockVersion = 0, content = new { title = string.Empty, objective = "Half a thou" } });

    /// <summary>A draft with a title, an objective and two steps, in that order.</summary>
    public static string WithSteps() =>
        JsonSerializer.Serialize(
            new
            {
                lockVersion = 0,
                content = new
                {
                    title = "Checkout, revised",
                    objective = "Prove the saved card path",
                    steps = new[] { new { action = "Open the basket" }, new { action = "Pay with the saved card" } },
                },
            });

    /// <summary>A draft with an objective and no more.</summary>
    public static string WithObjective(string title, string objective) =>
        JsonSerializer.Serialize(new { lockVersion = 0, content = new { title, objective } });

    /// <summary>A content with no <c>lockVersion</c> at all.</summary>
    public static string WithoutLockVersion() => JsonSerializer.Serialize(new { content = new { title = "No version" } });

    /// <summary>A title one byte over <see cref="MaxContentBytes"/>.</summary>
    public static string OverTheCeiling() =>
        JsonSerializer.Serialize(new { lockVersion = 0, content = new { title = new string('x', MaxContentBytes + 1) } });

    /// <summary>
    /// A complete save, which is what a real save has to be: the editor submits every field it renders, because an absent member
    /// and a nulled one read alike. A body carrying only a title is a different request, not a smaller one.
    /// </summary>
    public static CaseBody CaseEdit(string title, Guid suiteId) =>
        CaseBody.NewCase(title, suiteId).With("steps", new[] { CaseBody.Step(null, "Open the basket") });
}
