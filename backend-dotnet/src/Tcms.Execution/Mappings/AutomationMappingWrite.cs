using Tcms.Http.Contract;

namespace Tcms.Execution.Mappings;

/// <summary>What a mapping request came to — the Java <c>AutomationMappingService.Outcome</c>.</summary>
internal abstract record AutomationMappingWrite
{
    private AutomationMappingWrite()
    {
    }

    internal sealed record NotFound : AutomationMappingWrite;

    internal sealed record Forbidden : AutomationMappingWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : AutomationMappingWrite;

    internal sealed record Listed(IReadOnlyList<AutomationMapping> Views) : AutomationMappingWrite;

    /// <summary>Created or moved.</summary>
    internal sealed record Confirmed(AutomationMapping View) : AutomationMappingWrite;

    internal sealed record Deleted : AutomationMappingWrite;
}
