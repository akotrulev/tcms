using Tcms.Http.Contract;

namespace Tcms.Assist;

/// <summary>What a save came to.</summary>
internal abstract record ServerAgentSave
{
    private ServerAgentSave()
    {
    }

    public sealed record Saved(ServerAgent View) : ServerAgentSave;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ServerAgentSave;
}
