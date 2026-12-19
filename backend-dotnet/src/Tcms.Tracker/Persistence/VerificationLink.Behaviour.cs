namespace Tcms.Tracker.Persistence;

/// <summary>The constants and the one writer of the Java <c>VerificationLink</c>.</summary>
public sealed partial class VerificationLink
{
    /// <summary>The <c>target_type</c> of a link to a test case.</summary>
    internal const string TestCase = "TEST_CASE";

    /// <summary>The issue is verified by the case. <c>target_id</c> has no foreign key: the caller checks the case exists.</summary>
    internal static VerificationLink ToCase(Guid companyId, Guid issueId, Guid caseId) =>
        new() { CompanyId = companyId, IssueId = issueId, TargetType = TestCase, TargetId = caseId };
}
