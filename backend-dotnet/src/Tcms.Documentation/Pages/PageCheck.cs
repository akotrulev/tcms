namespace Tcms.Documentation.Pages;

/// <summary>What <see cref="PageContent"/> made of a submitted page.</summary>
internal abstract record PageCheck
{
    private PageCheck()
    {
    }

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : PageCheck;

    /// <param name="Title">Trimmed.</param>
    /// <param name="Blocks">Null when the request left the member out, which leaves the stored blocks alone; empty empties the page.</param>
    internal sealed record Valid(string Title, IReadOnlyList<BlockDraft>? Blocks) : PageCheck;
}
