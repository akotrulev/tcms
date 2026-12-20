using Tcms.Http.Contract;

namespace Tcms.Http.UnitTests;

/// <summary>A stored string becomes the generated enum by its wire name, which is not always the C# member name.</summary>
[TestFixture]
public sealed class ContractEnumTests
{
    [Test]
    public void Should_MapTheWireName_When_ItDiffersFromTheMemberName()
    {
        Assert.That(ContractEnum.Parse<PermissionKey>("project:read"), Is.EqualTo(PermissionKey.ProjectRead));
    }

    [Test]
    public void Should_MapTheWireName_When_ItIsTheMemberName()
    {
        Assert.That(ContractEnum.Parse<RoleScope>("COMPANY"), Is.EqualTo(RoleScope.COMPANY));
    }

    [Test]
    public void Should_Refuse_When_TheValueIsNoMember()
    {
        Assert.Throws<InvalidOperationException>(() => ContractEnum.Parse<RoleScope>("GALAXY"));
    }

    [Test]
    public void Should_Refuse_When_TheMemberNameIsGivenInsteadOfTheWireName()
    {
        Assert.Throws<InvalidOperationException>(() => ContractEnum.Parse<PermissionKey>("ProjectRead"));
    }

    [Test]
    public void Should_StayNull_When_ANullableColumnIsNull()
    {
        Assert.That(ContractEnum.ParseOrNull<IssueStatusRole>(null), Is.Null);
    }

    [Test]
    public void Should_MapTheWireName_When_ANullableColumnHoldsOne()
    {
        Assert.That(ContractEnum.ParseOrNull<IssueStatusRole>("IN_REVIEW"), Is.EqualTo(IssueStatusRole.IN_REVIEW));
    }

    [Test]
    public void Should_Refuse_When_ANullableColumnHoldsNoMember()
    {
        Assert.Throws<InvalidOperationException>(() => ContractEnum.ParseOrNull<IssueStatusRole>("REVIEWING"));
    }
}
