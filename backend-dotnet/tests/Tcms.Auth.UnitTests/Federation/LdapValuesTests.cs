using System.Text;
using Tcms.Auth.Ldap;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>
/// The pure halves of <c>backend/src/test/java/com/tcms/auth/LdapDirectoryTest.java</c>: the filter a typed address becomes,
/// and how a subject attribute is rendered. Its bind cases need a directory and live in <c>LdapLoginEndpointTests</c>
/// (plan 026 D32).
/// </summary>
[TestFixture]
public sealed class LdapValuesTests
{
    [TestCase("kim@acme.test", "kim@acme.test")]
    [TestCase("*", @"\2a")]
    [TestCase("kim)(uid=*", @"kim\29\28uid=\2a")]
    [TestCase(@"back\slash", @"back\5cslash")]
    [TestCase("nul\0byte", @"nul\00byte")]
    public void Should_EscapeTheFilterSpecials_When_AValueIsSubstituted(string typed, string escaped) =>
        Assert.That(LdapValues.EscapeFilterValue(typed), Is.EqualTo(escaped));

    [Test]
    public void Should_SubstituteEveryPlaceholder_When_TheFilterNamesItTwice() =>
        Assert.That(
            LdapValues.FilterFor("(|(mail={0})(userPrincipalName={0}))", "*"),
            Is.EqualTo(@"(|(mail=\2a)(userPrincipalName=\2a))"));

    [Test]
    public void Should_RenderActiveDirectorysForm_When_TheSubjectIsAnObjectGuid()
    {
        byte[] raw = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0a, 0x0b, 0x0c, 0x0d, 0x0e, 0x0f, 0x10];

        Assert.That(LdapValues.SubjectOf("objectGUID", raw), Is.EqualTo("04030201-0605-0807-090a-0b0c0d0e0f10"));
    }

    [Test]
    public void Should_ReadText_When_ASixteenCharacterUidIsTheSubject() =>
        Assert.That(LdapValues.SubjectOf("uid", Encoding.UTF8.GetBytes("abcdefghijklmnop")), Is.EqualTo("abcdefghijklmnop"));

    [Test]
    public void Should_ReadText_When_TheSubjectIsAnEntryUuid() =>
        Assert.That(
            LdapValues.SubjectOf("entryUUID", Encoding.UTF8.GetBytes("6f1d3c2e-0b7a-4d61-9a3e-6c1f0e2d4b5a")),
            Is.EqualTo("6f1d3c2e-0b7a-4d61-9a3e-6c1f0e2d4b5a"));

    [Test]
    public void Should_AnswerNoSubject_When_TheAttributeIsAbsent() => Assert.That(LdapValues.SubjectOf("entryUUID", null), Is.Null);

    [Test]
    public void Should_AnswerNoSubject_When_TheAttributeIsEmpty() => Assert.That(LdapValues.SubjectOf("entryUUID", []), Is.Null);
}
