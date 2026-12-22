using Tcms.Assist.Persistence;

namespace Tcms.Assist.UnitTests;

/// <summary>Jobs and server agents at chosen points of their lives.</summary>
internal static class AiJobBuilder
{
    public static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    public static AiJob Pending(bool unattended = true) => AiJob.Enqueue(
        Id(1), Id(2), Id(3), "agent.check", "Server agent check", "{}", null, unattended, null, Now);

    /// <summary>A job on its <paramref name="attempts"/>th run, claimed at <see cref="Now"/>.</summary>
    public static AiJob Running(int attempts = 1, Guid? paidBy = null)
    {
        var job = Pending();
        for (var run = 1; run < attempts; run++)
        {
            job.Claim(paidBy, null, null, Now);
            job.Retry("byo_provider_error", null, Now);
        }

        job.Claim(paidBy, null, null, Now);
        return job;
    }

    public static ServerAgent Agent(bool enabled = true, long budget = 1_000) => ServerAgent.SetUp(
        Id(4), Id(2), Id(3), "anthropic", "claude-sonnet-5-5", new SealedKey([1], "WXYZ"), enabled, budget, Id(5), Now);

    public static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");
}
