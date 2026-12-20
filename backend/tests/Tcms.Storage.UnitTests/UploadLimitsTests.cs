using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Tcms.Storage.UnitTests;

/// <summary>
/// The limits as endpoint metadata. That the routing middleware then refuses an oversized body is framework
/// behaviour, proven over HTTP by the upload endpoints' own tests.
/// </summary>
[TestFixture]
public sealed class UploadLimitsTests
{
    [Test]
    public void Should_CarryBothLimits_When_AnEndpointTakesUploads()
    {
        var conventions = new Conventions();
        conventions.WithUploadLimits(new StorageOptions());
        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/upload"), 0);

        conventions.ApplyTo(endpoint);

        Assert.Multiple(() =>
        {
            Assert.That(endpoint.Metadata.OfType<IFormOptionsMetadata>().Single().MultipartBodyLengthLimit, Is.EqualTo(104_857_600));
            Assert.That(endpoint.Metadata.OfType<IFormOptionsMetadata>().Single().MemoryBufferThreshold, Is.EqualTo(1_048_576));
            Assert.That(endpoint.Metadata.OfType<IRequestSizeLimitMetadata>().Single().MaxRequestBodySize, Is.EqualTo(110_100_480));
        });
    }

    private sealed class Conventions : IEndpointConventionBuilder
    {
        private readonly List<Action<EndpointBuilder>> conventions = [];

        public void Add(Action<EndpointBuilder> convention) => conventions.Add(convention);

        public void ApplyTo(EndpointBuilder endpoint) => conventions.ForEach(convention => convention(endpoint));
    }
}
