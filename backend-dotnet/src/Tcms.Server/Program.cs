using Tcms.Provisioning;
using Tcms.Server;
using Tcms.Server.Seeding;
using Tcms.Server.Verbs;

var verbs = new Dictionary<string, OperatorVerb>(StringComparer.Ordinal)
{
    [MigrateVerb.Name] = new MigrateVerb(Console.Error).RunAsync,
    [MigrateGherkinSourceVerb.Name] = (arguments, cancellationToken) =>
        MigrateGherkinSourceVerb.RunAsync(arguments, Console.Out, Console.Error, cancellationToken),
    [SeedDemoDataCommand.Name] = (arguments, cancellationToken) =>
        SeedDemoDataCommand.RunAsync(arguments, Console.Out, Console.Error, cancellationToken),
};
foreach (var name in OperatorCommands.All)
{
    verbs.Add(name, new ProvisioningVerb(name, Console.Out, Console.Error).RunAsync);
}

if (await new OperatorVerbs(verbs).DispatchAsync(args, Console.Error, CancellationToken.None) is { } verbExitCode)
{
    return verbExitCode;
}

await using var app = await TcmsApp.BuildAsync(args, CancellationToken.None);
await app.RunAsync();
return 0;

/// <summary>The entry point, public for the integration suite's <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
public partial class Program;
