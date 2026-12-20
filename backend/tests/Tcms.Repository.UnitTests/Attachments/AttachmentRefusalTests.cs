using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Repository.Attachments;

namespace Tcms.Repository.UnitTests.Attachments;

/// <summary>The one mapping of a refused attachment write to its answer.</summary>
[TestFixture]
public sealed class AttachmentRefusalTests
{
    [Test]
    public void Should_NameTheActionAndNoPermissionKey_When_Forbidden() =>
        Assert.That(
            ((ProblemResult)CaseAttachmentEndpoints.Refusal(new AttachmentWrite.Forbidden())).Problem.Detail,
            Is.EqualTo("You do not have permission to edit cases in this project."));

    [Test]
    public void Should_Answer400_When_TheWriteIsInvalid() =>
        Assert.That(((ProblemResult)CaseAttachmentEndpoints.Refusal(new AttachmentWrite.Invalid("file", "Choose a file to attach."))).Problem.Status, Is.EqualTo(400));

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheCaseOrFileIsUnreachable() =>
        Assert.That(CaseAttachmentEndpoints.Refusal(new AttachmentWrite.NotFound()), Is.InstanceOf<NotFound>());

    [Test]
    public void Should_RefuseToMapASuccess_When_ACallSiteRoutesWrongly() =>
        Assert.Throws<InvalidOperationException>(() => CaseAttachmentEndpoints.Refusal(new AttachmentWrite.Deleted()));
}
