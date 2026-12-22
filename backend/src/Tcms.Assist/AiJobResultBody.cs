namespace Tcms.Assist;

/// <summary><c>AiJobResult</c> as received: every member nullable, so an absent one is told from a zero.</summary>
internal sealed record AiJobResultBody(
    string? Outcome, string? ErrorCode, string? Summary, string? Model, long? InputTokens, long? OutputTokens);
