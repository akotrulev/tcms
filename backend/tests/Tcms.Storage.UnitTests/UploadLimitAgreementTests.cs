using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Storage.UnitTests;

/// <summary>
/// The lab proxy and the server cap the same upload: a file of <see cref="StorageOptions.MaxFileBytes"/> must pass both,
/// and nothing the server would refuse should get past the proxy. The two caps are not equal numbers — Caddy's
/// <c>MB</c> is decimal (plan 035 D20).
/// </summary>
[TestFixture]
public sealed class UploadLimitAgreementTests
{
    private const long CaddyMegabyte = 1_000_000;

    [TestCase("multipart")]
    [TestCase("uploadLink")]
    public async Task Should_PassAFullSizeFileAndNoMoreThanTheServerTakes_When_TheProxyCapsAnUpload(string matcher)
    {
        var lab = Path.Combine(TestContext.CurrentContext.TestDirectory, "repo", "deploy", "shanks");
        if (!Directory.Exists(lab))
        {
            Assert.Ignore("deploy/shanks is not part of the public copy of this repository.");
        }

        var caddyfile = await File.ReadAllTextAsync(Path.Combine(lab, "Caddyfile"));

        var cap = Regex.Match(caddyfile, $@"request_body @{matcher} \{{[^}}]*?max_size (?<size>\d+)MB");

        Assert.That(cap.Success, Is.True, $"the Caddyfile caps no request body for @{matcher}");
        var bytes = long.Parse(cap.Groups["size"].Value, CultureInfo.InvariantCulture) * CaddyMegabyte;
        var options = new StorageOptions();
        Assert.That(bytes, Is.GreaterThan(options.MaxFileBytes).And.LessThanOrEqualTo(options.MaxRequestBytes));
    }
}
