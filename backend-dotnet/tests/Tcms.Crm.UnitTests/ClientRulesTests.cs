using Microsoft.AspNetCore.Http;
using Tcms.Crm.Persistence;
using Tcms.Http;

namespace Tcms.Crm.UnitTests;

/// <summary>The module's pure rules: what a body becomes on the row, the list's status filter and the outcome mapping.</summary>
[TestFixture]
public sealed class ClientRulesTests
{
    private static readonly DateTimeOffset Then = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Id = Guid.Parse("00000000-0000-7000-8000-000000000001");

    [Test]
    public void Should_TrimAndDropWhatWasCleared_When_AClientBodyIsTaken()
    {
        var edit = ClientEdit.Of(new ClientBody(null, "  ", " retail ", "", Id, null), "  Acme  ");

        Assert.That(edit, Is.EqualTo(new ClientEdit("Acme", null, "retail", null, "ACTIVE", Id)));
    }

    [Test]
    public void Should_KeepTheStatusSent_When_AClientBodyNamesOne()
    {
        var edit = ClientEdit.Of(new ClientBody(null, "Stockholm", null, null, null, "ARCHIVED"), "Acme");

        Assert.That(edit, Is.EqualTo(new ClientEdit("Acme", "Stockholm", null, null, "ARCHIVED", null)));
    }

    [Test]
    public void Should_TrimAndDropWhatWasCleared_When_AContactBodyIsTaken()
    {
        var edit = ContactEdit.Of(new ClientContactBody(null, " Sponsor ", "  ", null), " Hanna ");

        Assert.That(edit, Is.EqualTo(new ContactEdit("Hanna", "Sponsor", null, null)));
    }

    [TestCase(null, "ACTIVE")]
    [TestCase("", "ACTIVE")]
    [TestCase("ACTIVE", "ACTIVE")]
    [TestCase("ARCHIVED", "ARCHIVED")]
    [TestCase("ALL", null)]
    [TestCase("active", null)]
    public void Should_FilterOnAStatusTheRowCanHold_When_TheQueryNamesOne(string? sent, string? filter)
    {
        Assert.That(ClientEndpoints.StatusFilter(sent), Is.EqualTo(filter));
    }

    [Test]
    public void Should_TakeALockVersionOnlyOnAChange_When_AClientAndItsContactAreWritten()
    {
        var client = Client.Create(Id, Id, new ClientEdit("Acme", null, null, null, "ACTIVE", null), Then);
        var contact = ClientContact.Create(Id, Id, Id, new ContactEdit("Hanna", null, null, null), Then);
        var created = (client.LockVersion, contact.LockVersion);

        client.Apply(new ClientEdit("Acme", null, null, null, "ARCHIVED", null), Then.AddDays(1));
        contact.Apply(new ContactEdit("Hanna Berg", null, null, null), Then.AddDays(1));

        Assert.Multiple(() =>
        {
            Assert.That(created, Is.EqualTo((0L, 0L)));
            Assert.That((client.LockVersion, contact.LockVersion), Is.EqualTo((1L, 1L)));
            Assert.That(client.Status, Is.EqualTo("ARCHIVED"));
            Assert.That(client.UpdatedAt, Is.EqualTo(Then.AddDays(1).UtcDateTime));
            Assert.That(client.CreatedAt, Is.EqualTo(Then.UtcDateTime));
            Assert.That(contact.Name, Is.EqualTo("Hanna Berg"));
        });
    }

    [Test]
    public void Should_AnswerEachOutcomeWithItsStatus_When_Mapped()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Status(new CrmOutcome<string>.Written("x")), Is.EqualTo(200));
            Assert.That(Status(new CrmOutcome<string>.Removed()), Is.EqualTo(204));
            Assert.That(Status(new CrmOutcome<string>.Forbidden()), Is.EqualTo(403));
            Assert.That(Status(new CrmOutcome<string>.Missing()), Is.EqualTo(404));
            Assert.That(Status(new CrmOutcome<string>.Invalid("name", "no")), Is.EqualTo(400));
            Assert.That(Status(new CrmOutcome<string>.Conflict("title", "detail")), Is.EqualTo(409));
            Assert.That(Status(new CrmOutcome<string>.Stale("client")), Is.EqualTo(409));
        });
    }

    [Test]
    public void Should_AnswerTheSentenceUnderItsField_When_ABodyIsInvalid()
    {
        var answer = (ProblemResult)CrmResults.Answer(new CrmOutcome<string>.Invalid("name", "A client needs a name."), "no");

        Assert.That(answer.Problem.Errors?["name"], Is.EqualTo(new[] { "A client needs a name." }));
    }

    private static int? Status(CrmOutcome<string> outcome) =>
        ((IStatusCodeHttpResult)CrmResults.Answer(outcome, "no")).StatusCode;
}
