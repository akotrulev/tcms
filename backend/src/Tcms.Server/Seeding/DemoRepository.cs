using Tcms.Http.Contract;

namespace Tcms.Server.Seeding;

/// <summary>What one project's repository seed made, for the lifecycle and execution seeds to work on.</summary>
/// <param name="SuiteIds">In the order the suites are declared.</param>
/// <param name="Cases">In the order they were created.</param>
public sealed record DemoRepository(OrderedDictionary<string, Guid> SuiteIds, IReadOnlyList<TestCase> Cases);
