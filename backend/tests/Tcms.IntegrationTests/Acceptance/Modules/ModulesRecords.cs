namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// One company's records in all four modules (the cases' <c>R-DATA</c>): a project with a client, a person with hours,
/// staffing and an allocation, a rate card, a budget, an expense and a draft invoice.
/// </summary>
public sealed record ModulesRecords
{
    public required Guid CompanyId { get; init; }

    public required Guid AdminId { get; init; }

    public required Guid ProjectId { get; init; }

    public required Guid ClientId { get; init; }

    public required Guid ContactId { get; init; }

    public required Guid PersonId { get; init; }

    public required Guid SkillId { get; init; }

    public required Guid AbsenceId { get; init; }

    public required Guid AllocationId { get; init; }

    public required Guid PeriodId { get; init; }

    public required Guid EntryId { get; init; }

    public required Guid RateCardId { get; init; }

    public required Guid InvoiceId { get; init; }

    public required Guid ExpenseId { get; init; }

    public string IssueKey { get; init; } = "MOD-1";

    public string EpicKey { get; init; } = "MOD-2";

    /// <summary>Puts this company's ids where <paramref name="template"/> names them in braces.</summary>
    public string Fill(string template) =>
        new[]
        {
            ("{projectId}", ProjectId.ToString("D")),
            ("{clientId}", ClientId.ToString("D")),
            ("{contactId}", ContactId.ToString("D")),
            ("{userId}", PersonId.ToString("D")),
            ("{absenceId}", AbsenceId.ToString("D")),
            ("{allocationId}", AllocationId.ToString("D")),
            ("{skillId}", SkillId.ToString("D")),
            ("{periodId}", PeriodId.ToString("D")),
            ("{entryId}", EntryId.ToString("D")),
            ("{rateCardId}", RateCardId.ToString("D")),
            ("{invoiceId}", InvoiceId.ToString("D")),
            ("{expenseId}", ExpenseId.ToString("D")),
            ("{issueKey}", IssueKey),
            ("{epicKey}", EpicKey),
        }.Aggregate(template, (filled, pair) => filled.Replace(pair.Item1, pair.Item2, StringComparison.Ordinal));
}
