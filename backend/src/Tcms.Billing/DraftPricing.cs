namespace Tcms.Billing;

/// <summary>A draft's draftable hours split in two: on a line, or with no rate on the day worked. None is dropped (019 D-g).</summary>
internal sealed record DraftPricing(IReadOnlyList<DraftLine> Lines, IReadOnlyList<ApprovedEntry> Unpriced)
{
    public decimal Total => Lines.Aggregate(0.00m, (sum, line) => sum + line.Amount);

    public decimal Hours => Lines.Sum(line => line.Hours);
}
