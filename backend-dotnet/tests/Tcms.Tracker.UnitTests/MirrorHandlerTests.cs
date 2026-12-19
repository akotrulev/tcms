using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Tenancy;
using Tcms.Tracker.DocLinks;
using Tcms.Tracker.Facts;

namespace Tcms.Tracker.UnitTests;

/// <summary>The two consumers that keep the tracker's mirrors current.</summary>
[TestFixture]
public sealed class MirrorHandlerTests
{
    [TestCase(OutboxEvents.IssuesChanged, typeof(IssueFactOnIssuesChanged))]
    [TestCase(OutboxEvents.DocLinksChanged, typeof(DocLinkRefreshOnLinksChanged))]
    public async Task Should_ClaimTheEvent_When_TheModuleIsAdded(string eventType, Type handler)
    {
        await using var provider = TrackerServices.Build();

        var claimants = provider.GetServices<OutboxHandlerRegistration>()
            .Where(registration => registration.EventType == eventType)
            .Select(registration => registration.HandlerType);

        Assert.That(claimants, Is.EqualTo(new[] { handler }));
    }

    [Test]
    public async Task Should_ReprojectTheFacts_When_IssuesChanged()
    {
        var projection = Substitute.For<IIssueFactProjection>();

        await new IssueFactOnIssuesChanged(projection).HandleAsync(null!, new StateChanged(), CancellationToken.None);

        await projection.Received(1).RefreshAsync(CancellationToken.None);
    }

    [Test]
    public async Task Should_RebuildTheMirror_When_DocumentationLinksChanged()
    {
        var projection = Substitute.For<IDocLinkProjection>();

        await new DocLinkRefreshOnLinksChanged(projection).HandleAsync(null!, new StateChanged(), CancellationToken.None);

        await projection.Received(1).RefreshAsync(CancellationToken.None);
    }
}
