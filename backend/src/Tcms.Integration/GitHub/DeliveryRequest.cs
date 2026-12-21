namespace Tcms.Integration.GitHub;

/// <summary>What the receiver needs of a request: the two GitHub headers, the content type and length, and the body as it arrives.</summary>
internal sealed record DeliveryRequest(string? Event, string? Signature, string? ContentType, long? ContentLength, Stream Body);
