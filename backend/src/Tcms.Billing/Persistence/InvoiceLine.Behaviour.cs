namespace Tcms.Billing.Persistence;

/// <summary>The Java <c>InvoiceLine</c>'s factory. It has no mutator: a line is written once, at issue.</summary>
public sealed partial class InvoiceLine
{
    public static InvoiceLine Record(
        Guid id,
        Guid companyId,
        Guid invoiceId,
        Guid projectId,
        string scope,
        Guid? personId,
        Guid? roleId,
        string appliesTo,
        decimal hours,
        decimal rateApplied,
        decimal amount,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            InvoiceId = invoiceId,
            ProjectId = projectId,
            Scope = scope,
            PersonId = personId,
            RoleId = roleId,
            AppliesTo = appliesTo,
            Hours = hours,
            RateApplied = rateApplied,
            Amount = amount,
            CreatedAt = now.UtcDateTime,
        };
}
