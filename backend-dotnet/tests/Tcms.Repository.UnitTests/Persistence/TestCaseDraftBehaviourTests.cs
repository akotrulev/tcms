using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Persistence;

/// <summary>One buffer per person per case, replaced wholesale by each autosave.</summary>
[TestFixture]
public sealed class TestCaseDraftBehaviourTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Should_KeyTheBufferByCaseAndPerson_When_Buffered()
    {
        var caseId = Guid.Parse("0193f000-0000-7000-8000-00000000f101");
        var userId = Guid.Parse("0193f000-0000-7000-8000-00000000f102");
        var companyId = Guid.Parse("0193f000-0000-7000-8000-00000000f103");

        var row = TestCaseDraft.Buffer(caseId, userId, companyId, "{\"title\":\"A\"}", Now);

        Assert.That((row.CaseId, row.UserId, row.CompanyId, row.Content, row.UpdatedAt), Is.EqualTo((caseId, userId, companyId, "{\"title\":\"A\"}", Now.UtcDateTime)));
    }

    [Test]
    public void Should_ReplaceTheContentAndRestampTheClock_When_Overwritten()
    {
        var row = TestCaseDraft.Buffer(Guid.Empty, Guid.Empty, Guid.Empty, "old", Now);

        row.Overwrite("new", Now.AddMinutes(5));

        Assert.That((row.Content, row.UpdatedAt), Is.EqualTo(("new", Now.AddMinutes(5).UtcDateTime)));
    }
}
