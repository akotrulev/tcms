namespace Tcms.Documentation.Pages;

/// <summary>
/// <c>DocPageInput</c> as it is read: every member nullable and every enum a string, so an absent title or a mistyped block type is a
/// named field error and not a failure to read the body.
/// </summary>
internal sealed record DocPageBody(string? Title, Guid? ParentId, IReadOnlyList<DocBlockBody?>? Blocks);

/// <summary><c>DocBlockInput</c> as it is read; see <see cref="DocPageBody"/>. There is no position: it is the array's order.</summary>
internal sealed record DocBlockBody(
    Guid? Id, string? BlockType, int? Level, string? Text, IReadOnlyList<IReadOnlyList<string?>?>? Rows, Guid? AttachmentId);

/// <summary><c>DocPageStatusInput</c> as it is read.</summary>
internal sealed record DocPageStatusBody(string? Status);
