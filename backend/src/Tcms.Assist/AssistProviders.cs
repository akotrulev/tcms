namespace Tcms.Assist;

/// <summary>The model vendors a person or a server agent can bring a key for: the values of <c>server_agent.provider</c>'s check.</summary>
public static class AssistProviders
{
    public const string Anthropic = "anthropic";
    public const string OpenAi = "openai";
    public const string Google = "google";
    public const string OpenRouter = "openrouter";

    public static IReadOnlyList<string> All { get; } = [Anthropic, OpenAi, Google, OpenRouter];
}
