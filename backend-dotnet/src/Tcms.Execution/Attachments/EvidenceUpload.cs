using Tcms.Storage;

namespace Tcms.Execution.Attachments;

/// <summary>The file and the caption of one piece of evidence, and the step it documents when it names one.</summary>
public sealed record EvidenceUpload(BlobUpload File, string? Caption, Guid? StepId);
