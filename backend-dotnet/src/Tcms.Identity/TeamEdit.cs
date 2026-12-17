using Tcms.Http.Contract;
using TeamEntity = Tcms.Identity.Persistence.Team;

namespace Tcms.Identity;

/// <summary>
/// A validated team write — the Java <c>TeamEdit</c>. Every field error at once; the name is unique per company,
/// case-insensitively, and the message names the stored spelling; a parent must be this company's and must not sit below
/// the team, or the branch would point at itself.
/// </summary>
internal sealed record TeamEdit(string Name, string? Description, Guid? ParentTeamId)
{
    public const int MaxName = 200;
    public const int MaxDescription = 2000;

    /// <param name="existing">Every team of the open company: the name and parent are judged against this list only.</param>
    public static Outcome ValidateCreate(TeamInput input, IReadOnlyList<TeamEntity> existing) => Validate(input, null, existing);

    public static Outcome ValidateEdit(TeamInput input, TeamEntity team, IReadOnlyList<TeamEntity> existing) =>
        Validate(input, team, existing);

    private static Outcome Validate(TeamInput input, TeamEntity? team, IReadOnlyList<TeamEntity> existing)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(existing);
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var name = ValidName(input.Name, team?.Id, existing, errors);
        var description = ValidDescription(input.Description, errors);
        var parentTeamId = ValidParent(input.ParentTeamId, team, existing, errors);
        return errors.Count == 0 && name is not null
            ? new Outcome.Valid(new TeamEdit(name, description, parentTeamId))
            : new Outcome.Invalid(errors);
    }

    private static string? ValidName(
        string? requested, Guid? selfId, IReadOnlyList<TeamEntity> existing, Dictionary<string, IReadOnlyList<string>> errors)
    {
        var name = requested?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            errors["name"] = ["Enter a name for the team."];
            return null;
        }

        if (name.Length > MaxName)
        {
            errors["name"] = [$"Keep the name to {MaxName} characters or fewer."];
            return null;
        }

        var clash = existing.FirstOrDefault(
            candidate => candidate.Id != selfId && string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (clash is not null)
        {
            errors["name"] = [$"This company already has a team called \"{clash.Name}\"."];
            return null;
        }

        return name;
    }

    private static string? ValidDescription(string? requested, Dictionary<string, IReadOnlyList<string>> errors)
    {
        var description = requested?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            return null;
        }

        if (description.Length > MaxDescription)
        {
            errors["description"] = [$"Keep the description to {MaxDescription} characters or fewer."];
            return null;
        }

        return description;
    }

    private static Guid? ValidParent(
        Guid? parentTeamId, TeamEntity? team, IReadOnlyList<TeamEntity> existing, Dictionary<string, IReadOnlyList<string>> errors)
    {
        if (parentTeamId is not { } parentId)
        {
            return null;
        }

        if (team is not null && parentId == team.Id)
        {
            errors["parentTeamId"] = ["A team cannot be its own parent."];
            return null;
        }

        var parent = existing.FirstOrDefault(candidate => candidate.Id == parentId);
        if (parent is null)
        {
            errors["parentTeamId"] = ["That parent team is not in this company."];
            return null;
        }

        if (team is not null && Descends(parent, team.Id, existing))
        {
            errors["parentTeamId"] =
            [
                $"\"{parent.Name}\" is below this team in the org chart, so moving it there would leave the branch pointing at itself.",
            ];
            return null;
        }

        return parentId;
    }

    /// <summary>Walks up from <paramref name="candidate"/>; a visited set stops a cycle already in the data from looping.</summary>
    private static bool Descends(TeamEntity candidate, Guid ancestorId, IReadOnlyList<TeamEntity> existing)
    {
        var byId = existing.ToDictionary(team => team.Id);
        var visited = new HashSet<Guid>();
        for (TeamEntity? current = candidate; current is not null && visited.Add(current.Id);)
        {
            if (current.Id == ancestorId)
            {
                return true;
            }

            current = current.ParentTeamId is { } parentId ? byId.GetValueOrDefault(parentId) : null;
        }

        return false;
    }

    /// <summary>What validating came to — the Java <c>TeamEdit.Outcome</c>.</summary>
    public abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        public sealed record Valid(TeamEdit Edit) : Outcome;
    }
}
