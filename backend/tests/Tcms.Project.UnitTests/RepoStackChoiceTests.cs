using System.Text.Json;

namespace Tcms.Project.UnitTests;

/// <summary>Plan 036: a repository write's <c>stackId</c> is absent, <c>null</c>, an id, or unreadable.</summary>
[TestFixture]
public sealed class RepoStackChoiceTests
{
    private static readonly Guid Backend = new("00000000-0000-7000-8000-00000000000b");

    private static RepoStackChoice Of(string json) =>
        RepoStackChoice.Of(JsonDocument.Parse(json).RootElement);

    [Test]
    public void Should_LeaveTheStack_When_TheMemberIsAbsent() =>
        Assert.That(RepoStackChoice.Of(default), Is.TypeOf<RepoStackChoice.Unsaid>());

    [Test]
    public void Should_ClearTheStack_When_TheMemberIsNull() =>
        Assert.That(Of("null"), Is.TypeOf<RepoStackChoice.Clear>());

    [Test]
    public void Should_SetTheStack_When_TheMemberIsAnId() =>
        Assert.That(Of($"\"{Backend}\""), Is.EqualTo(new RepoStackChoice.Set(Backend)));

    [TestCase("\"backend\"")]
    [TestCase("7")]
    [TestCase("true")]
    [TestCase("{}")]
    public void Should_RefuseTheMember_When_ItIsNotAnIdOrNull(string json) =>
        Assert.That(Of(json), Is.TypeOf<RepoStackChoice.Unreadable>());
}
