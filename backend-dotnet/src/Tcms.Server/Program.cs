using Tcms.Server;

var verbs = new OperatorVerbs(new Dictionary<string, OperatorVerb>(StringComparer.Ordinal)
{
    [MigrateVerb.Name] = new MigrateVerb(Console.Error).RunAsync,
});
if (await verbs.DispatchAsync(args, Console.Error, CancellationToken.None) is { } verbExitCode)
{
    return verbExitCode;
}

await using var app = await TcmsApp.BuildAsync(args, CancellationToken.None);
await app.RunAsync();
return 0;

/// <summary>The entry point, public for the integration suite's <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
public partial class Program;
