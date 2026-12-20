using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Tcms.Storage;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>Bytes go after their rows are committed as gone, so one that cannot be deleted must not cost the rest.</summary>
[TestFixture]
public sealed class IssueFileBytesTests
{
    [Test]
    public async Task Should_DeleteTheRest_When_OneFilesBytesCannotBeDeleted()
    {
        var store = Substitute.For<IAttachmentStore>();
        store.When(port => port.Delete("first")).Throw(new IOException("read-only volume"));
        await using var provider = TrackerServices.Build(services => services.AddSingleton(store));
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IssueFiles>().DeleteBytes(["first", "second"]);

        store.Received(1).Delete("second");
    }

    [Test]
    public void Should_ServeAFileThroughItsIssue_When_ItsAddressIsBuilt() =>
        Assert.That(
            IssueFiles.Url("MED-1", new Guid("0193c000-0000-7000-8000-000000000001")),
            Is.EqualTo("/api/v1/issues/MED-1/attachments/0193c000-0000-7000-8000-000000000001/content"));
}
