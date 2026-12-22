using System.Globalization;
using Tcms.Server;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>The modules' migration, found by its name: its number can change at integration (plan 050 D7).</summary>
public static class ModulesMigration
{
    public static int Version()
    {
        var script = Path.GetFileName(Directory.EnumerateFiles(MigrateVerb.ScriptsDirectory, "V*__company_modules.sql").Single());
        return int.Parse(script[1..script.IndexOf("__", StringComparison.Ordinal)], CultureInfo.InvariantCulture);
    }
}
