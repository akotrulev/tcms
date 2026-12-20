namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>A seeded person or credential: who it is and the bearer it sends (a session, or an assistant's or CI job's secret).</summary>
public sealed record StackActor(Guid Id, string Token);
