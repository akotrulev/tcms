using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>
/// The rules of a page's content — the Java <c>PageContent</c>, with its messages. Pure: the caller supplies what is stored.
/// </summary>
/// <remarks>
/// The identity rule: a submitted id that is on the page is rewritten in place, an absent id is a new block, an id that is not on the
/// page is refused, a stored block that is not submitted is removed, and position is the array's order.
/// </remarks>
internal static class PageContent
{
    public const int MaxText = 20_000;
    public const int MaxBlocks = 500;
    public const int MaxTableRows = 100;
    public const int MaxTableColumns = 12;
    public const int MaxCell = 500;

    /// <param name="parentIsLive">Whether <c>body.ParentId</c> names a live page of the project.</param>
    public static PageCheck ValidateCreate(DocPageBody body, bool parentIsLive)
    {
        var errors = new FieldErrors();
        var title = Title(body.Title, errors);
        if (body.ParentId is not null && !parentIsLive)
        {
            errors.Add("parentId", "That page is not in this project.");
        }

        Blocks(body.Blocks, new HashSet<Guid>(), new HashSet<Guid>(), onCreate: true, errors);
        return Checked(title, body.Blocks, errors);
    }

    public static PageCheck ValidateEdit(
        DocPageBody body,
        Guid? currentParentId,
        IReadOnlySet<Guid> existingBlockIds,
        IReadOnlySet<Guid> pageAttachmentIds)
    {
        var errors = new FieldErrors();
        var title = Title(body.Title, errors);
        if (body.ParentId is not null && body.ParentId != currentParentId)
        {
            errors.Add("parentId", "Moving a page is not supported yet. Leave the parent unchanged.");
        }

        Blocks(body.Blocks, existingBlockIds, pageAttachmentIds, onCreate: false, errors);
        return Checked(title, body.Blocks, errors);
    }

    /// <summary>What an edit does to the stored blocks. Every id in <paramref name="drafts"/> is one of <paramref name="existing"/>'s.</summary>
    public static Reconciliation Reconcile(IReadOnlyList<DocBlockRow> existing, IReadOnlyList<BlockDraft> drafts)
    {
        var byId = existing.ToDictionary(block => block.Id);
        var rewrites = new List<Rewrite>();
        var additions = new List<Addition>();
        foreach (var (position, draft) in drafts.Index())
        {
            if (draft.Id is { } id)
            {
                rewrites.Add(new Rewrite(byId[id], position, draft));
            }
            else
            {
                additions.Add(new Addition(position, draft));
            }
        }

        var kept = rewrites.Select(rewrite => rewrite.Block.Id).ToHashSet();
        return new Reconciliation(rewrites, additions, [.. existing.Where(block => !kept.Contains(block.Id))]);
    }

    private static PageCheck Checked(string title, IReadOnlyList<DocBlockBody?>? blocks, FieldErrors errors) =>
        errors.IsEmpty
            ? new PageCheck.Valid(title, blocks is null ? null : [.. blocks.OfType<DocBlockBody>().Select(Draft)])
            : new PageCheck.Invalid(errors.ToDictionary());

    private static BlockDraft Draft(DocBlockBody block) =>
        new(
            block.Id,
            BlockTypes.Parse(block.BlockType) ?? throw new InvalidOperationException("A block with no type passed validation."),
            new BlockContent(
                block.Text ?? string.Empty,
                block.Level,
                block.Rows is null ? null : [.. block.Rows.Select(IReadOnlyList<string> (row) => [.. (row ?? []).OfType<string>()])],
                block.AttachmentId));

    private static string Title(string? submitted, FieldErrors errors)
    {
        var title = submitted?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors.Add("title", "Enter a title.");
        }
        else if (title.Length > DocPageRow.MaxTitle)
        {
            errors.Add("title", $"Keep the title under {DocPageRow.MaxTitle} characters.");
        }

        return title;
    }

    private static void Blocks(
        IReadOnlyList<DocBlockBody?>? submitted,
        IReadOnlySet<Guid> existingBlockIds,
        IReadOnlySet<Guid> pageAttachmentIds,
        bool onCreate,
        FieldErrors errors)
    {
        if (submitted is null)
        {
            return;
        }

        if (submitted.Count > MaxBlocks)
        {
            errors.Add("blocks", $"A page holds at most {MaxBlocks} blocks. Split it into child pages.");
            return;
        }

        var seen = new HashSet<Guid>();
        foreach (var (index, block) in submitted.Index())
        {
            var at = $"blocks[{index}]";
            if (block is null)
            {
                errors.Add(at, "Block is missing.");
                continue;
            }

            var type = BlockTypes.Parse(block.BlockType);
            if (type is null)
            {
                errors.Add($"{at}.blockType", "Choose a block type: heading, paragraph, list, code, table or image.");
            }

            Text(block, type, at, errors);
            Level(block, type, at, errors);
            Rows(block, type, at, errors);
            Image(block, type, at, pageAttachmentIds, onCreate, errors);
            Identity(block.Id, at, existingBlockIds, seen, onCreate, errors);
        }
    }

    private static void Text(DocBlockBody block, string? type, string at, FieldErrors errors)
    {
        if (block.Text is null)
        {
            errors.Add($"{at}.text", "Enter text.");
        }
        else if (type == BlockTypes.Image && string.IsNullOrWhiteSpace(block.Text))
        {
            errors.Add($"{at}.text", "Describe what this image shows. A reader who cannot see it has only these words.");
        }
        else if (block.Text.Length > MaxText)
        {
            errors.Add(
                $"{at}.text",
                $"Keep a block under {MaxText} characters. Split it into several blocks so cases can link to the part they verify.");
        }
    }

    private static void Level(DocBlockBody block, string? type, string at, FieldErrors errors)
    {
        var outOfRange = block.Level is < 1 or > 6;
        if (type == BlockTypes.Heading)
        {
            if (block.Level is null)
            {
                errors.Add($"{at}.level", "Choose a heading depth between 1 and 6.");
            }
            else if (outOfRange)
            {
                errors.Add($"{at}.level", "Heading depth is between 1 and 6.");
            }
        }
        else if (type == BlockTypes.List)
        {
            if (outOfRange)
            {
                errors.Add($"{at}.level", "Indent depth is between 1 and 6.");
            }
        }
        else if (block.Level is not null)
        {
            errors.Add($"{at}.level", "Only a heading or a list bullet has a depth.");
        }
    }

    private static void Rows(DocBlockBody block, string? type, string at, FieldErrors errors)
    {
        var rows = block.Rows;
        if (type != BlockTypes.Table)
        {
            if (rows is not null)
            {
                errors.Add($"{at}.rows", "Only a table has rows.");
            }

            return;
        }

        if (rows is null || rows.Count == 0)
        {
            errors.Add($"{at}.rows", "Add at least one row. The first row is the table's header.");
        }
        else if (rows.Count > MaxTableRows)
        {
            errors.Add($"{at}.rows", $"A table holds at most {MaxTableRows} rows. Attach the data as a file instead.");
        }
        else if (rows[0] is not { Count: > 0 } header)
        {
            errors.Add($"{at}.rows[0]", "Name the columns in the first row.");
        }
        else if (header.Count > MaxTableColumns)
        {
            errors.Add($"{at}.rows[0]", $"A table holds at most {MaxTableColumns} columns. Split it, or attach the data as a file.");
        }
        else
        {
            Cells(rows, header.Count, at, errors);
        }
    }

    private static void Cells(IReadOnlyList<IReadOnlyList<string?>?> rows, int width, string at, FieldErrors errors)
    {
        foreach (var (row, cells) in rows.Index())
        {
            var rowAt = $"{at}.rows[{row}]";
            if (cells is null || cells.Count != width)
            {
                errors.Add(rowAt, $"Every row needs {width} cells, to match the header.");
                continue;
            }

            foreach (var (cell, value) in cells.Index())
            {
                if (value is null)
                {
                    errors.Add($"{rowAt}[{cell}]", "Leave the cell empty rather than sending nothing.");
                }
                else if (value.Length > MaxCell)
                {
                    errors.Add(
                        $"{rowAt}[{cell}]",
                        $"Keep a cell under {MaxCell} characters. Anything longer is a paragraph, and a case cannot link to a cell.");
                }
            }
        }
    }

    private static void Image(
        DocBlockBody block, string? type, string at, IReadOnlySet<Guid> pageAttachmentIds, bool onCreate, FieldErrors errors)
    {
        var field = $"{at}.attachmentId";
        if (type != BlockTypes.Image)
        {
            if (block.AttachmentId is not null)
            {
                errors.Add(field, "Only an image block names a file.");
            }
        }
        else if (onCreate)
        {
            errors.Add(field, "A new page has no files yet. Create the page, attach the image, then add the block.");
        }
        else if (block.AttachmentId is not { } file)
        {
            errors.Add(field, "Choose one of this page's files.");
        }
        else if (!pageAttachmentIds.Contains(file))
        {
            errors.Add(field, "That file is not attached to this page. Attach it first, then reference it here.");
        }
    }

    private static void Identity(
        Guid? submitted, string at, IReadOnlySet<Guid> existingBlockIds, HashSet<Guid> seen, bool onCreate, FieldErrors errors)
    {
        if (submitted is not { } id)
        {
            return;
        }

        if (onCreate)
        {
            errors.Add($"{at}.id", "A new page's blocks are created with it; leave the id out.");
        }
        else if (!existingBlockIds.Contains(id))
        {
            errors.Add($"{at}.id", "That block is not on this page. Leave the id out to add a new block.");
        }
        else if (!seen.Add(id))
        {
            errors.Add($"{at}.id", "This block appears twice in the page.");
        }
    }

    internal sealed record Reconciliation(
        IReadOnlyList<Rewrite> Rewrites, IReadOnlyList<Addition> Additions, IReadOnlyList<DocBlockRow> Removed);

    internal sealed record Rewrite(DocBlockRow Block, int Position, BlockDraft Draft);

    internal sealed record Addition(int Position, BlockDraft Draft);
}
