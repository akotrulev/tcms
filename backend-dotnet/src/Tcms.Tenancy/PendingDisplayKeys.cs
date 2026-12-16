namespace Tcms.Tenancy;

/// <summary>Display keys until B5 ports them: every call fails loudly rather than inventing a number.</summary>
internal sealed class PendingDisplayKeys : IDisplayKeys
{
    public Task<DisplayKeyAllocation> AllocateAsync(DisplayKeyEntityType type, int count, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");
}
