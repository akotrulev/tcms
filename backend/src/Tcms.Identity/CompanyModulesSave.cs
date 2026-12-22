using Tcms.Tenancy;

namespace Tcms.Identity;

/// <summary>What a save of the module switches came to.</summary>
internal abstract record CompanyModulesSave
{
    private CompanyModulesSave()
    {
    }

    /// <summary>The switches as stored, whether this save changed them or not.</summary>
    public sealed record Saved(ModuleSwitches Switches) : CompanyModulesSave;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : CompanyModulesSave;

    /// <summary>The session has no company open, so there is no row to write.</summary>
    public sealed record NoCompany : CompanyModulesSave;
}
