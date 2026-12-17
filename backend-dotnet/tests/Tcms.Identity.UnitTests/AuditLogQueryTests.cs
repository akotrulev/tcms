namespace Tcms.Identity.UnitTests;

/// <summary>The Java <c>AuditLogQuery</c>'s paging: out-of-range values are corrected, never refused.</summary>
[TestFixture]
public sealed class AuditLogQueryTests
{
    [TestCase(null, null, 0, 50)]
    [TestCase(-3, 0, 0, 50)]
    [TestCase(2, -1, 2, 50)]
    [TestCase(1, 1, 1, 1)]
    [TestCase(0, 200, 0, 200)]
    [TestCase(0, 201, 0, 200)]
    public void Should_ClampPageAndSize_When_TheyAreOutOfRange(int? page, int? size, int expectedPage, int expectedSize)
    {
        var query = new AuditLogQuery(null, null, null, null, null, page, size);

        Assert.Multiple(() =>
        {
            Assert.That(query.Page, Is.EqualTo(expectedPage));
            Assert.That(query.Size, Is.EqualTo(expectedSize));
        });
    }
}
