namespace Tcms.Tenancy;

/// <summary>
/// Reserves consecutive display-key numbers for the scope's company — the Java <c>DisplayKeys.allocate</c>.
/// B5 implements it; until then the registered implementation throws <see cref="NotImplementedException"/>.
/// </summary>
public interface IDisplayKeys
{
    /// <summary>
    /// Reserves <paramref name="count"/> numbers inside the caller's transaction: the row lock must be held
    /// until the rows that use the numbers commit, and a rollback must give the numbers back.
    /// </summary>
    Task<DisplayKeyAllocation> AllocateAsync(DisplayKeyEntityType type, int count, CancellationToken cancellationToken);
}
