namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The two companies the integration tests share, fresh on every seed: Acme's Online Banking and its sibling Payments (the Lead is
/// a Manager on both, the Engineer and the <c>Viewer</c> persona both Members on the first), and Umbra's own Online Banking with
/// its Outsider as Manager — the Java <c>TrackerConnectionTest</c> and <c>NotificationChannelTest</c> fixtures.
/// </summary>
public sealed record IntegrationWorld(
    Guid Acme, Guid Umbra, Guid Banking, Guid Payments, Guid UmbraBanking, Guid Lead, Guid Engineer, Guid Viewer, Guid Outsider)
{
    public ServiceCaller AsLead => new(Acme, Lead);

    public ServiceCaller AsEngineer => new(Acme, Engineer);

    /// <summary>Umbra's Manager, asking inside Umbra.</summary>
    public ServiceCaller AsOutsider => new(Umbra, Outsider);
}
