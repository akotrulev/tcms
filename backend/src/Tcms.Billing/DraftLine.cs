namespace Tcms.Billing;

/// <summary>One priced line of a draft and the hours behind it, as ids.</summary>
internal sealed record DraftLine(LineKey Key, decimal Hours, decimal Amount, IReadOnlyList<ApprovedEntry> Entries);
