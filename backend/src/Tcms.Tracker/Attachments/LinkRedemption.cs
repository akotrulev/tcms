using Tcms.Tracker.Persistence;
using AttachmentView = Tcms.Http.Contract.Attachment;

namespace Tcms.Tracker.Attachments;

/// <summary>Where one send to an upload link ended. Only <see cref="Stored"/> spends the link.</summary>
internal abstract record LinkRedemption
{
    private LinkRedemption()
    {
    }

    /// <summary>The link may take a file. Never an answer: the step before the body is read.</summary>
    public sealed record Open(UploadLink Link) : LinkRedemption;

    public sealed record Unknown : LinkRedemption;

    /// <summary>Past its lifetime, or already spent.</summary>
    public sealed record Expired : LinkRedemption;

    /// <summary>Whoever issued it may no longer write issues of the project.</summary>
    public sealed record Forbidden : LinkRedemption;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : LinkRedemption;

    public sealed record TooLarge : LinkRedemption;

    public sealed record Stored(AttachmentView View) : LinkRedemption;
}
