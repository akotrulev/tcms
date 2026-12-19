using System.Security.Cryptography;
using System.Text;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>A stable id for a name, so an assertion can say which row it means.</summary>
internal static class Ids
{
    public static Guid Of(string name) => new(SHA256.HashData(Encoding.UTF8.GetBytes(name))[..16]);
}
