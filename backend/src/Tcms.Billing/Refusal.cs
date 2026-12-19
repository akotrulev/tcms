namespace Tcms.Billing;

/// <summary>The first thing wrong with a body: the field it is filed under and the sentence.</summary>
internal sealed record Refusal(string Field, string Message);
