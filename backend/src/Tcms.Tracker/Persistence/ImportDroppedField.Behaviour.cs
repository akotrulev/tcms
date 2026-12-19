using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writer of the Java <c>ImportDroppedField</c>.</summary>
public sealed partial class ImportDroppedField
{
    /// <param name="position">The source's own field order: the report lists the rows as the preview did.</param>
    internal static ImportDroppedField Of(Guid id, Guid companyId, Guid importRunId, DroppedField dropped, int position) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ImportRunId = importRunId,
            FieldName = dropped.Name,
            FieldType = dropped.FieldType,
            ValueCount = dropped.ValueCount,
            Reason = dropped.Reason,
            Position = position,
        };
}
