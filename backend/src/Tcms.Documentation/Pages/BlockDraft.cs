namespace Tcms.Documentation.Pages;

/// <summary>A submitted block that passed <see cref="PageContent"/>: <paramref name="Id"/> is null for a new one.</summary>
internal sealed record BlockDraft(Guid? Id, string BlockType, BlockContent Content);
