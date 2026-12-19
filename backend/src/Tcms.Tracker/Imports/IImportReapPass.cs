namespace Tcms.Tracker.Imports;

/// <summary>One sweep for stranded runs across every company; the seam <see cref="ImportReaperJob"/>'s timing is tested over.</summary>
internal interface IImportReapPass
{
    Task RunAsync(CancellationToken cancellationToken);
}
