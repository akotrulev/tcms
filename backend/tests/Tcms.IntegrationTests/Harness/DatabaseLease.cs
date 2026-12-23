namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A fixture's hold on a database of its own, taken by its base class before its first one-time setup and given back
/// after its last teardown. Holds nothing for a fixture without <see cref="OwnDatabaseAttribute"/>.
/// </summary>
public sealed class DatabaseLease
{
    /// <summary>The database held, or <c>null</c> for a fixture on the run's.</summary>
    public IntegrationSuite? Held { get; private set; }

    public async Task TakeForAsync(object fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        if (fixture.GetType().IsDefined(typeof(OwnDatabaseAttribute), inherit: true))
        {
            Held = await SuiteSetup.Databases.RentAsync(cancellationToken);
        }
    }

    public void GiveBack()
    {
        if (Held is { } held)
        {
            Held = null;
            SuiteSetup.Databases.Return(held);
        }
    }
}
