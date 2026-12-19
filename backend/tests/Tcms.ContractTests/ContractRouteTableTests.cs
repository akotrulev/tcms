using Tcms.Server;
using Tcms.Server.UnitTests;

namespace Tcms.ContractTests;

/// <summary>
/// Plan 025 D9: the app's endpoint table against <c>docs/specs/openapi.yaml</c>. Every contract operation
/// is mapped exactly once, by a module or by the 501 stub; nothing under <c>/api/v1</c> is mapped that the
/// contract lacks; outside it there is only health.
/// </summary>
[TestFixture]
public sealed class ContractRouteTableTests
{
    /// <summary>
    /// Plan 034 (two project roles): contracted by C1, answering <c>501</c> until B4 builds them and empties this list.
    /// </summary>
    private static readonly string[] AwaitingPlan034 =
    [
        RouteKey.Of("POST", TcmsApp.ApiPrefix + "/projects/{projectId}/invitations"),
        RouteKey.Of("PATCH", TcmsApp.ApiPrefix + "/role-assignments/{assignmentId}"),
        RouteKey.Of("GET", TcmsApp.ApiPrefix + "/projects/{projectId}/ci-credentials"),
        RouteKey.Of("POST", TcmsApp.ApiPrefix + "/projects/{projectId}/ci-credentials"),
        RouteKey.Of("DELETE", TcmsApp.ApiPrefix + "/projects/{projectId}/ci-credentials/{tokenId}"),
    ];

    [Test]
    public async Task Should_MapEveryContractOperationExactlyOnce_When_TheAppIsBuilt()
    {
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);
        var mapped = RouteTable.Endpoints(app).SelectMany(RouteTable.Keys)
            .GroupBy(key => key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var contract = await ContractOnDiskAsync();

        var counts = contract.Select(op => (Operation: op, Count: mapped.GetValueOrDefault(ApiKey(op)))).ToList();
        await TestContext.Out.WriteLineAsync(
            $"contract operations {contract.Count}, mapped {counts.Count(c => c.Count > 0)}, unmapped {counts.Count(c => c.Count == 0)}");

        Assert.Multiple(() =>
        {
            Assert.That(contract, Is.Not.Empty);
            Assert.That(counts.Where(c => c.Count == 0).Select(c => c.Operation.ToString()), Is.Empty, "unmapped");
            Assert.That(counts.Where(c => c.Count > 1).Select(c => c.Operation.ToString()), Is.Empty, "mapped twice");
        });
    }

    [Test]
    public async Task Should_MapNothingTheContractLacks_When_TheRouteIsUnderTheApiPrefix()
    {
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);
        var contract = (await ContractOnDiskAsync()).Select(ApiKey).ToHashSet(StringComparer.Ordinal);

        var outsideTheContract = RouteTable.Endpoints(app).SelectMany(RouteTable.Keys)
            .Where(key => IsUnderApiPrefix(key) && !contract.Contains(key));

        Assert.That(outsideTheContract, Is.Empty);
    }

    [Test]
    public async Task Should_MapOnlyHealth_When_TheRouteIsOutsideTheApiPrefix()
    {
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);

        var operational = RouteTable.Endpoints(app).SelectMany(RouteTable.Keys).Where(key => !IsUnderApiPrefix(key));

        Assert.That(operational, Is.EquivalentTo(new[]
        {
            "GET /actuator/health", "HEAD /actuator/health",
            "GET /actuator/health/liveness", "HEAD /actuator/health/liveness",
            "GET /actuator/health/readiness", "HEAD /actuator/health/readiness",
        }));
    }

    [Test]
    public async Task Should_AccountForEveryOperation_When_StubbedAndPortedAreCounted()
    {
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);
        var api = RouteTable.Endpoints(app).Where(endpoint => RouteTable.Keys(endpoint).Any(IsUnderApiPrefix)).ToList();
        var stubbed = api.Where(endpoint => endpoint.Metadata.GetMetadata<ContractStub>() is not null)
            .SelectMany(RouteTable.Keys)
            .ToList();
        var contract = await ContractOnDiskAsync();

        await TestContext.Out.WriteLineAsync($"stubbed {stubbed.Count} of {contract.Count}; ported {api.Count - stubbed.Count}");

        Assert.Multiple(() =>
        {
            Assert.That(api, Has.Count.EqualTo(contract.Count));
            Assert.That(stubbed, Is.EquivalentTo(AwaitingPlan034));
        });
    }

    [Test]
    public async Task Should_DeclareNoRouteConstraint_When_TheOperationIsStubbed()
    {
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);

        var constrained = RouteTable.Endpoints(app)
            .Where(endpoint => endpoint.Metadata.GetMetadata<ContractStub>() is not null)
            .Where(endpoint => endpoint.RoutePattern.Parameters.Any(parameter => parameter.ParameterPolicies.Count > 0))
            .Select(endpoint => endpoint.RoutePattern.RawText);

        Assert.That(constrained, Is.Empty);
    }

    private static async Task<IReadOnlyList<ContractOperation>> ContractOnDiskAsync() =>
        ContractDocument.ReadOperations(await File.ReadAllTextAsync(
            Path.Combine(TestContext.CurrentContext.TestDirectory, "openapi.yaml")));

    private static string ApiKey(ContractOperation operation) =>
        RouteKey.Of(operation.Method, TcmsApp.ApiPrefix + operation.Path);

    private static bool IsUnderApiPrefix(string key) =>
        key.Contains(" " + TcmsApp.ApiPrefix + "/", StringComparison.Ordinal);
}
