namespace Tcms.Work.Home;

/// <summary>The contract's <c>DigestInput</c> as bound: every member nullable, so a missing one is a field error.</summary>
internal sealed record DigestBody(string? Body, DateTimeOffset? PeriodFrom, DateTimeOffset? PeriodTo);
