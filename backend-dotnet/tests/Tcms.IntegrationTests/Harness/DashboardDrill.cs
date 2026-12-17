using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>What one drill-down checked, and every tile or segment whose count and whose own link disagreed.</summary>
public sealed record DrillResult(int Checked, IReadOnlyList<string> Disagreements);

/// <summary>
/// Follows a dashboard's links (plan 027 Q7): every count is the entrance to the list behind it, so the number is compared with the case list's
/// <c>total</c> for the filter the tile or segment emitted, not with a literal both could agree on while both were wrong. A key the case list does not
/// bind is ignored by the server — which is precisely the silent failure this exists to see.
/// </summary>
public sealed class DashboardDrill(CaseClient cases, Guid projectId)
{
    public async Task<long> ListTotalAsync(object filter, CancellationToken cancellationToken) =>
        (await cases.ListAsync(projectId, DashboardPanels.QueryOf(filter), HttpStatusCode.OK, cancellationToken)).Total;

    public async Task<DrillResult> TilesAsync(IReadOnlyList<DashboardTile> tiles, CancellationToken cancellationToken)
    {
        var disagreements = new List<string>();
        foreach (var tile in tiles)
        {
            var listed = await ListTotalAsync(tile.Filter, cancellationToken);
            if (listed != tile.Count)
            {
                disagreements.Add($"tile {tile.Key} promises {tile.Count} cases; its own filter returns {listed}");
            }
        }

        return new DrillResult(tiles.Count, disagreements);
    }

    public async Task<DrillResult> BarsAsync(IReadOnlyList<DashboardBreakdown> bars, CancellationToken cancellationToken)
    {
        var disagreements = new List<string>();
        var checkedSegments = 0;
        foreach (var bar in bars)
        {
            foreach (var segment in bar.Segments)
            {
                var listed = await ListTotalAsync(segment.Filter, cancellationToken);
                checkedSegments++;
                if (listed != segment.Count)
                {
                    disagreements.Add($"bar '{bar.Label}' segment '{segment.Key}' promises {segment.Count} cases; its own filter returns {listed}");
                }
            }
        }

        return new DrillResult(checkedSegments, disagreements);
    }
}
