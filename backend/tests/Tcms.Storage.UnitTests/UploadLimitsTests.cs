using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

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

    [TestCase(150L)]
    [TestCase(null)]
    public async Task Should_LetTheUploadThrough_When_ItsDeclaredLengthLeavesTheFloorFree(long? contentLength)
    {
        var (pipeline, request) = Filtered(free: 200, contentLength);

        Assert.That(await pipeline(request), Is.EqualTo("handled"));
    }

    [TestCase(200L, 151L)]
    [TestCase(49L, null)]
    public void Should_RefuseBeforeTheBodyIsRead_When_TheDeclaredLengthWouldBreachTheFloor(long free, long? contentLength)
    {
        var (pipeline, request) = Filtered(free, contentLength);

        Assert.That(async () => await pipeline(request), Throws.InstanceOf<DiskNearlyFullException>());
    }

    /// <summary>The endpoint's filter over a disk of 1,000 bytes with the default floor of 5%.</summary>
    private static (EndpointFilterDelegate Pipeline, EndpointFilterInvocationContext Request) Filtered(long free, long? contentLength)
    {
        var conventions = new Conventions();
        conventions.WithUploadLimits(new StorageOptions());
        var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/upload"), 0);
        conventions.ApplyTo(endpoint);
        var services = new ServiceCollection().AddSingleton<IDiskSpace>(new FakeDisk(1_000, () => free)).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.ContentLength = contentLength;
        var method = new EndpointFilterFactoryContext
        {
            MethodInfo = typeof(UploadLimitsTests).GetMethod(nameof(Handle), BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new InvalidOperationException("No handler to filter."),
        };
        var pipeline = endpoint.FilterFactories.Single()(method, _ => ValueTask.FromResult<object?>("handled"));
        return (pipeline, EndpointFilterInvocationContext.Create(http));
    }

    private static void Handle()
    {
    }

    private sealed class Conventions : IEndpointConventionBuilder
    {
        private readonly List<Action<EndpointBuilder>> conventions = [];

        public void Add(Action<EndpointBuilder> convention) => conventions.Add(convention);

        public void ApplyTo(EndpointBuilder endpoint) => conventions.ForEach(convention => convention(endpoint));
    }
}
