using System.Text.Json;

namespace Tcms.Project;

/// <summary>What a repository write said about the stack: nothing, to clear it, or which one (plan 036).</summary>
internal abstract record RepoStackChoice
{
    private RepoStackChoice()
    {
    }

    /// <summary>The body carried no <c>stackId</c>: the stored stack stays, and a new repository has none.</summary>
    public sealed record Unsaid : RepoStackChoice;

    public sealed record Clear : RepoStackChoice;

    public sealed record Set(Guid StackId) : RepoStackChoice;

    /// <summary>A <c>stackId</c> that is neither <c>null</c> nor a UUID.</summary>
    public sealed record Unreadable : RepoStackChoice;

    public static RepoStackChoice Of(JsonElement sent) => sent.ValueKind switch
    {
        JsonValueKind.Undefined => new Unsaid(),
        JsonValueKind.Null => new Clear(),
        JsonValueKind.String when Guid.TryParse(sent.GetString(), out var id) => new Set(id),
        _ => new Unreadable(),
    };
}
