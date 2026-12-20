namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <c>doc_link</c> rows written past the API (plan 029 Q1): the Java tests wrote them by SQL, so what a page serves off a link and what
/// it refuses because of one can be asserted before, and apart from, the endpoint that writes links.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A link from <paramref name="sourceId"/> (<c>TEST_CASE</c> or <c>SUITE</c>) to the block <paramref name="blockId"/>.</summary>
    public Task DocLinkAsync(
        Guid companyId, Guid blockId, string sourceType, Guid sourceId, string relationship, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO doc_link (id, company_id, source_type, source_id, target_kind, target_block_id, relationship)
            VALUES (@id, @company, @type, @source, 'DOC_BLOCK', @block, @relationship)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("type", sourceType),
            ("source", sourceId),
            ("block", blockId),
            ("relationship", relationship));
}
