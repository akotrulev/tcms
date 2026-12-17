namespace Tcms.Project;

/// <summary>
/// The repository writes' body, every member nullable: the contract's <c>ProjectRepositoryInput</c> declares all five
/// required, and a missing one must be a field error naming it, not a framework 400.
/// </summary>
internal sealed record ProjectRepoBody(string? Name, string? Url, string? DefaultBranch, string? Subdirectory, string? BuildCommand);
