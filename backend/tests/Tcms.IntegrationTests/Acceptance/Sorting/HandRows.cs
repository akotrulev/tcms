using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// The confirmed marks as stored (spec, <c>## Data model</c>). An empty value is never listed in <c>suggested</c>, so "confirmed
/// empty" and "unconfirmed empty" differ only here until sorting runs.
/// </summary>
public static class HandRows
{
    /// <summary>The area, audience, stack and summary marks of <paramref name="key"/>, in that order, each <c>t</c> or <c>f</c>.</summary>
    public static async Task<string> MarksAsync(Guid companyId, string key, CancellationToken cancellationToken)
    {
        await using var session = await SqlSession.SuperuserAsync(new DbConnectionFactory(SuiteSetup.Current.Postgres), cancellationToken);
        var rows = await session.StringsAsync(
            """
            SELECT concat_ws(' ', area_confirmed, audience_confirmed, stack_confirmed, summary_confirmed)
              FROM issue
             WHERE company_id = @company AND issue_key = @key
            """,
            cancellationToken,
            ("company", companyId),
            ("key", key));
        return rows.Single();
    }
}
