using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>What a <c>/me/assistants</c> call came to — the Java <c>AssistantService.Outcome</c>. No Forbidden: it asks no permission.</summary>
internal abstract record AssistantOutcome
{
    private AssistantOutcome()
    {
    }

    public sealed record NotFound : AssistantOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : AssistantOutcome;

    public sealed record Connected(IssuedAssistant View) : AssistantOutcome;

    public sealed record Revoked : AssistantOutcome;

    public sealed record Listed(IReadOnlyList<Assistant> Views) : AssistantOutcome;
}
