namespace Tcms.Assist;

/// <summary>
/// Where the next gateway claim starts: after the company that got the last one, so one with a long queue cannot starve the
/// rest. Held in memory for fairness only; losing it starts at the first company again.
/// </summary>
internal sealed class ClaimRotation
{
    private readonly Lock gate = new();
    private Guid? last;

    /// <summary><paramref name="companies"/> in their order, beginning after the last one served.</summary>
    public IReadOnlyList<Guid> Order(IReadOnlyList<Guid> companies)
    {
        ArgumentNullException.ThrowIfNull(companies);
        lock (gate)
        {
            var start = last is { } served ? companies.ToList().IndexOf(served) + 1 : 0;
            return [.. companies.Skip(start), .. companies.Take(start)];
        }
    }

    public void Served(Guid companyId)
    {
        lock (gate)
        {
            last = companyId;
        }
    }
}
