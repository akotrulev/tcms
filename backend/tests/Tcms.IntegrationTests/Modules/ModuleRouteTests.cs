using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Billing;
using Tcms.Crm;
using Tcms.Identity;
using Tcms.Staffing;
using Tcms.Tenancy;
using Tcms.Time;

namespace Tcms.IntegrationTests.Modules;

/// <summary>
/// Every route a module's assembly serves is behind that module's switch (plan 050 D5), read from the running host, so a
/// route mapped outside the module's group fails here.
/// </summary>
[TestFixture]
public sealed class ModuleRouteTests
{
    private static readonly TestCaseData[] ModuleAssemblies =
    [
        new(typeof(TimeEntryEndpoints).Assembly, CompanyModule.Time),
        new(typeof(StaffingEndpoints).Assembly, CompanyModule.Staffing),
        new(typeof(ClientEndpoints).Assembly, CompanyModule.Clients),
        new(typeof(BudgetEndpoints).Assembly, CompanyModule.Billing),
    ];

    [TestCaseSource(nameof(ModuleAssemblies))]
    public void Should_PutEveryRouteBehindItsSwitch_When_TheModulesAssemblyServesIt(Assembly assembly, CompanyModule module)
    {
        var served = SuiteSetup.Current.App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<MethodInfo>()?.DeclaringType?.Assembly == assembly)
            .ToList();

        Assert.That(served, Is.Not.Empty, "no route was found: the check would pass on nothing");
        Assert.That(
            served.Where(endpoint => endpoint.Metadata.GetMetadata<ModuleMetadata>()?.Module != module)
                .Select(endpoint => endpoint.DisplayName),
            Is.Empty,
            $"routes of {module} not behind its switch");
    }
}
