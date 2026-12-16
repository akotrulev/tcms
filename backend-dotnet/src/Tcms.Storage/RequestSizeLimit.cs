using Microsoft.AspNetCore.Http.Metadata;

namespace Tcms.Storage;

/// <summary>Endpoint metadata the routing middleware reads to cap one endpoint's request body.</summary>
internal sealed record RequestSizeLimit(long? MaxRequestBodySize) : IRequestSizeLimitMetadata;
