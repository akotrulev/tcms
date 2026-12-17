namespace Tcms.Repository.Conditions;

/// <summary>
/// <c>POST</c> and <c>PUT</c> on a library entry, read with every member nullable: the contract's <c>ConditionInput.title</c> and
/// <c>type</c> are non-nullable, so <c>{}</c> would bind as an empty title and the first enum member rather than "absent", and the
/// form could not be told which fields it left out. <c>type</c> is the caller's spelling, so an unknown one is a field error.
/// </summary>
internal sealed record ConditionBody(string? Title, string? Type, IReadOnlyList<string?>? Body);
