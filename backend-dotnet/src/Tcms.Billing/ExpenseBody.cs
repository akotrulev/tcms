namespace Tcms.Billing;

/// <summary><c>ExpenseInput</c> with every member nullable, so that an absent one is answered under its own field.</summary>
public sealed record ExpenseBody(Guid? ProjectId, DateOnly? IncurredOn, string? Description, double? Amount, string? Currency);
