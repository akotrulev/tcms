namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture runs on a database and a host of its own, a copy of the migrated database, so what its tests do across
/// companies meets no other fixture's rows while the two run side by side: deleting or counting every company's rows,
/// re-qualifying a built-in role, an operator verb that walks the instance. <c>SuiteSetup.Current</c> answers with that
/// database for the fixture's whole run, one-time setup included. Inherited by derived fixtures.
/// </summary>
/// <remarks>
/// It isolates the database and the run's host only. State of the process (the console, activity and meter listeners,
/// environment variables) is still shared: a fixture that depends on one is <c>[NonParallelizable]</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Class)]
public sealed class OwnDatabaseAttribute : Attribute;
