using Microsoft.AspNetCore.Builder;

namespace Tcms.Storage;

public static class UploadLimits
{
    /// <summary>
    /// Caps an upload endpoint at <see cref="StorageOptions.MaxFileBytes"/> per multipart section and
    /// <see cref="StorageOptions.MaxRequestBytes"/> per request — the Java <c>spring.servlet.multipart</c> pair, per
    /// endpoint here so a JSON body elsewhere is not held to a file's limit. Each upload endpoint calls it.
    /// </summary>
    public static TBuilder WithUploadLimits<TBuilder>(this TBuilder builder, StorageOptions limits)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(limits);
        return builder
            .WithFormOptions(multipartBodyLengthLimit: limits.MaxFileBytes)
            .WithMetadata(new RequestSizeLimit(limits.MaxRequestBytes));
    }
}
