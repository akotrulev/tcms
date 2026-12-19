namespace Tcms.IntegrationTests.Harness;

/// <summary>A message the test relay received: its recipients, subject and decoded plain-text body.</summary>
public sealed record ReceivedMail(IReadOnlyList<string> To, string Subject, string Body);
