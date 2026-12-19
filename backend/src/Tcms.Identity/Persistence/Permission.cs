// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Permission.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// Seeded reference data. Code checks permissions, never role names.
/// </summary>
public sealed partial class Permission
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Permission()
    {
    }
#pragma warning restore CS8618

    public string Key { get; private set; }

    public string Area { get; private set; }

    public string Description { get; private set; }
}
