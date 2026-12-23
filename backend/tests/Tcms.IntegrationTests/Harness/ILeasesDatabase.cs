namespace Tcms.IntegrationTests.Harness;

/// <summary>A fixture base that can hold a database of its own, which <c>SuiteSetup.Current</c> reads.</summary>
public interface ILeasesDatabase
{
    DatabaseLease Lease { get; }
}
