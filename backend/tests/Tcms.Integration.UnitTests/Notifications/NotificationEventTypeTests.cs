using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Integration.Notifications;
using Tcms.Tenancy;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>The Java <c>NotificationEventTypeTest</c>: the contract's vocabulary is the server's.</summary>
public sealed class NotificationEventTypeTests
{
    private static List<string> Declared() =>
        Enum.GetValues<NotificationEventType>()
            .Select(value => JsonSerializer.SerializeToElement(value, TcmsJson.Options).GetString()!)
            .ToList();

    [Test]
    public void Should_MatchTheContract_When_ListingWhatAChannelMaySubscribeTo() =>
        Assert.That(NotificationEvents.Deliverable, Is.EquivalentTo(Declared()));

    [Test]
    public void Should_NameOnlyOutboxEvents_When_TheContractDeclaresThem() =>
        Assert.That(
            Declared(),
            Is.EquivalentTo(new[]
            {
                OutboxEvents.RunCompleted,
                OutboxEvents.ItemAssigned,
                OutboxEvents.ReviewRequested,
                OutboxEvents.ReviewEndorsed,
                OutboxEvents.ReviewChangesRequested,
                OutboxEvents.ReviewApproved,
            }));
}
