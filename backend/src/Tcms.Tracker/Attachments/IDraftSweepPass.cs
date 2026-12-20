namespace Tcms.Tracker.Attachments;

/// <summary>One sweep of expired drafts across every company; the seam <see cref="DraftSweeper"/>'s timing is tested over.</summary>
internal interface IDraftSweepPass
{
    Task RunAsync(CancellationToken cancellationToken);
}
