namespace Tcms.Assist;

/// <summary><c>ServerAgentInput</c> as received: every member nullable, so an absent one is told from a false or a zero.</summary>
internal sealed record ServerAgentBody(string? Provider, string? Model, string? ApiKey, bool? Enabled, long? MonthlyTokenBudget);
