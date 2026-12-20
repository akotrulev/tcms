using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Tcms.Storage;

public static class UploadLimits
{
    /// <summary>The most one part of a form may hold in memory: a larger file goes to disk, a larger field is refused.</summary>
    internal const int MemoryThresholdBytes = 1024 * 1024;

    /// <summary>
    /// Caps an upload endpoint at <see cref="StorageOptions.MaxFileBytes"/> per multipart section and
    /// <see cref="StorageOptions.MaxRequestBytes"/> per request — the Java <c>spring.servlet.multipart</c> pair, per
    /// endpoint here so a JSON body elsewhere is not held to a file's limit. Each upload endpoint calls it. A multipart body is read by
    /// <see cref="UploadFormFeature"/>.
    /// </summary>
    public static TBuilder WithUploadLimits<TBuilder>(this TBuilder builder, StorageOptions limits)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(limits);
        return builder
            .WithFormOptions(multipartBodyLengthLimit: limits.MaxFileBytes, memoryBufferThreshold: MemoryThresholdBytes)
            .WithMetadata(new RequestSizeLimit(limits.MaxRequestBytes))
            .AddEndpointFilter((invocation, next) =>
            {
                var http = invocation.HttpContext;
                if (UploadFormFeature.Reads(http.Request))
                {
                    http.Features.Set<IFormFeature>(new UploadFormFeature(http.Request, limits.MaxFileBytes));
                }

                return next(invocation);
            });
    }
}
