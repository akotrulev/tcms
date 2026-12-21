using System.Security.Cryptography;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Tcms.Http.Contract;

namespace Tcms.Assist.UnitTests;

/// <summary><c>GET /assist</c>, and the sealing of a server agent's key.</summary>
[TestFixture]
public sealed class AssistStatusAndKeyTests
{
    private static readonly AssistOptions On = new()
    {
        Enabled = true,
        SecretKey = Convert.ToBase64String(new byte[32]),
        Models = [new() { Provider = "openrouter", Id = "openrouter/auto", Label = "Auto" }],
    };

    [Test]
    public void Should_ListTheModels_When_AiIsOn()
    {
        var status = ((Ok<AssistStatus>)AssistEndpoints.Status(Options.Create(On))).Value;

        Assert.Multiple(() =>
        {
            Assert.That(status?.Enabled, Is.True);
            Assert.That(status?.Models, Is.EqualTo(new[] { new AssistModel("openrouter/auto", "Auto", AssistModelProvider.Openrouter) }));
        });
    }

    [Test]
    public void Should_ListNoModels_When_AiIsOff()
    {
        var off = new AssistOptions { Models = On.Models };

        var status = ((Ok<AssistStatus>)AssistEndpoints.Status(Options.Create(off))).Value;

        Assert.That(status?.Models, Is.Empty);
    }

    [Test]
    public void Should_HintTheLastFourAndOpenWithTheSameKey()
    {
        var keys = new ServerAgentKeys(Options.Create(On));

        var sealedKey = keys.Seal("sk-ant-abcdWXYZ");

        Assert.Multiple(() =>
        {
            Assert.That(sealedKey.Hint, Is.EqualTo("WXYZ"));
            Assert.That(keys.Open(sealedKey.Ciphertext), Is.EqualTo("sk-ant-abcdWXYZ"));
        });
    }

    [Test]
    public void Should_Refuse_When_NoSecretKeyIsSet() =>
        Assert.That(() => new ServerAgentKeys(Options.Create(new AssistOptions())).Seal("sk-12345678"), Throws.InvalidOperationException);
}
