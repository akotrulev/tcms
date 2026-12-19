using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AnnotationEntity = Tcms.Work.Persistence.CardAnnotation;
using CardAnnotationView = Tcms.Http.Contract.CardAnnotation;

namespace Tcms.Work;

/// <summary>
/// The caller's own note, personal due date and flag on a card. Keyed on the caller and on nobody else, and asked no
/// permission: annotating something is not editing it, and nobody else reads it.
/// </summary>
internal sealed class AnnotationService(TcmsDbContext db, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Every annotation <paramref name="userId"/> holds: one person's notes, not the cards of a board.</summary>
    public async Task<IReadOnlyList<(string SourceType, Guid SourceId, CardAnnotationView View)>> OfAsync(
        Guid userId, CancellationToken cancellationToken) =>
        (await db.Set<AnnotationEntity>().AsNoTracking()
            .Where(annotation => annotation.UserId == userId)
            .ToListAsync(cancellationToken))
        .ConvertAll(annotation => (
            annotation.SourceType,
            annotation.SourceId,
            ViewOf(annotation.Flagged, annotation.Note, annotation.PersonalDueDate)));

    /// <summary>
    /// Writes the members <paramref name="sent"/> names and leaves the rest as stored. One statement, so two first writes
    /// of one card both land instead of one failing on the key.
    /// </summary>
    public async Task<CardAnnotationView> PutAsync(
        Guid userId, string sourceType, Guid sourceId, AnnotationBody body, Func<string, bool> sent,
        CancellationToken cancellationToken)
    {
        using var activity = WorkTelemetry.Source.StartActivity(WorkTelemetry.AnnotationPutSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var noteSent = sent("note");
        var dueSent = sent("personalDueDate");
        try
        {
            var stored = await db.Database.SqlQuery<AnnotationRow>(
                $"""
                INSERT INTO derived_item_annotation
                       (company_id, user_id, source_type, source_id, note, personal_due_date, flagged)
                VALUES ({CompanyId}, {userId}, {sourceType}, {sourceId}, {body.Note}, {body.PersonalDueDate},
                        COALESCE({body.Flagged}, false))
                ON CONFLICT (user_id, source_type, source_id) DO UPDATE
                   SET note = CASE WHEN {noteSent} THEN EXCLUDED.note ELSE derived_item_annotation.note END,
                       personal_due_date = CASE WHEN {dueSent} THEN EXCLUDED.personal_due_date
                                                ELSE derived_item_annotation.personal_due_date END,
                       flagged = COALESCE({body.Flagged}, derived_item_annotation.flagged)
                RETURNING note AS "Note", personal_due_date AS "PersonalDueDate", flagged AS "Flagged"
                """).ToListAsync(cancellationToken);
            return ViewOf(stored[0].Flagged, stored[0].Note, stored[0].PersonalDueDate);
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private static CardAnnotationView ViewOf(bool flagged, string? note, DateOnly? due) =>
        new(flagged, note, Instant.Day(due));
}
