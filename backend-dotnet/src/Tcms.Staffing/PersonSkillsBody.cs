namespace Tcms.Staffing;

/// <summary><c>PersonSkillsInput</c>: an absent list is not an empty one, and a null in it is a skill nobody has.</summary>
internal sealed record PersonSkillsBody(IReadOnlyList<Guid?>? SkillIds);
