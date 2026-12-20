namespace Tcms.Execution.Persistence;

public sealed partial class DefectLink
{
    /// <summary>What <see cref="Provider"/> says for a link a person typed: nobody verified which tracker it names.</summary>
    internal const string ExternalProvider = "EXTERNAL";

    /// <summary>
    /// One execution's link to a defect. There is no edit: correcting the key or the address makes it a link to another
    /// defect. <paramref name="provider"/> is what the server established, never a string the caller sent.
    /// </summary>
    internal static DefectLink To(
        Guid id,
        Guid companyId,
        Guid executionId,
        string provider,
        string externalKey,
        string url,
        Guid? userId,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ExecutionId = executionId,
            Provider = provider,
            ExternalKey = externalKey,
            Url = url,
            CreatedBy = userId,
            CreatedAt = now.UtcDateTime,
        };
}
