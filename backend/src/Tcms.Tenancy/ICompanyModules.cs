namespace Tcms.Tenancy;

/// <summary>
/// Which modules the scope's company has on, read once per scope. The company is the one the scope is entered in, never a
/// parameter; with none open every module is off.
/// </summary>
public interface ICompanyModules
{
    Task<bool> IsOnAsync(CompanyModule module, CancellationToken cancellationToken);

    /// <summary>All four at once.</summary>
    Task<ModuleSwitches> ReadAsync(CancellationToken cancellationToken);
}
