using System.Net;
using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// A real client's address, or unknown. Ported from <c>backend/src/test/java/com/tcms/auth/ClientAddressTest.java</c>.
/// </summary>
/// <remarks>
/// Not ported: the Java's <c>garbageIsUnknown</c> rows (hostnames, out-of-range octets, a zone id, two addresses in one
/// string). Their subject is the Java's hand parser of a string; here the framework hands over the socket's parsed
/// <see cref="IPAddress"/> and no string is read, so the only "garbage" left is no address, which is a row below.
/// </remarks>
[TestFixture]
public sealed class ClientAddressTests
{
    [TestCase("127.0.0.1")]
    [TestCase("::1")]
    [TestCase("172.28.0.1")]
    [TestCase("10.1.2.3")]
    [TestCase("192.168.1.50")]
    [TestCase("169.254.1.1")]
    [TestCase("fe80::1")]
    [TestCase("fec0::1")]
    [TestCase("0.0.0.0")]
    [TestCase("::")]
    [TestCase("::ffff:127.0.0.1")]
    public void Should_StandThePerAddressLimitsAside_When_TheAddressIsAnInternalHop(string address)
    {
        Assert.That(ClientAddress.KeyOf(IPAddress.Parse(address)), Is.Null);
    }

    [Test]
    public void Should_ReadUnknown_When_TheRequestHasNoAddress()
    {
        Assert.That(ClientAddress.KeyOf(null), Is.Null);
    }

    [TestCase("203.0.113.9", "203.0.113.9")]
    [TestCase("100.98.1.2", "100.98.1.2")]
    [TestCase("172.32.0.1", "172.32.0.1")]
    [TestCase("::ffff:203.0.113.9", "203.0.113.9")]
    public void Should_KeyAPublicIpv4AddressByItself_When_ItIsAClients(string address, string expected)
    {
        Assert.That(ClientAddress.KeyOf(IPAddress.Parse(address)), Is.EqualTo(expected));
    }

    [TestCase("2001:db8:1:2::1", "2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:3::1", "2001:db8:1:3::/64")]
    public void Should_KeyIpv6ByItsSlash64_When_TheInterfaceIdRotates(string address, string expected)
    {
        Assert.That(ClientAddress.KeyOf(IPAddress.Parse(address)), Is.EqualTo(expected));
    }

    [TestCase("127.0.0.1", "unknown")]
    [TestCase("203.0.113.9", "203.0.113.9")]
    public void Should_DescribeOnlyAClientsAddress_When_TheLogNamesIt(string address, string expected)
    {
        Assert.That(ClientAddress.Describe(IPAddress.Parse(address)), Is.EqualTo(expected));
    }
}
