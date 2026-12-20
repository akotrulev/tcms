using System.Text.Json;

namespace Tcms.Project;

/// <summary>
/// The repository writes' body, every member nullable: the contract's <c>ProjectRepositoryInput</c> declares all five
/// required, and a missing one must be a field error naming it, not a framework 400.
/// </summary>
/// <param name="StackId">
/// Kept as the JSON it arrived as, because an absent member (leave the stack), <c>null</c> (clear it) and an id (set it) are three
/// answers: <c>Undefined</c>, <c>Null</c> and <c>String</c> (plan 036).
/// </param>
internal sealed record ProjectRepoBody(
    string? Name, string? Url, string? DefaultBranch, string? Subdirectory, string? BuildCommand, JsonElement StackId = default);
