namespace Tcms.Tracker.Imports;

/// <summary>The per-company half of the Java <c>ImportReaper</c>: the sweep over runs nothing is running any more.</summary>
public interface IImportReaper
{
    /// <summary>Fails the scope's company's runs still <c>RUNNING</c> past the run timeout; answers how many.</summary>
    Task<int> ReapOpenCompanyAsync(CancellationToken cancellationToken);
}
