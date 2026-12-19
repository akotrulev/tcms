namespace Tcms.Staffing.Persistence;

/// <summary>The Java <c>Skill.create</c>. No operation renames or removes a skill.</summary>
public sealed partial class Skill
{
    internal static Skill Create(Guid id, Guid companyId, string name, DateTimeOffset now) =>
        new() { Id = id, CompanyId = companyId, Name = name, CreatedAt = now.UtcDateTime };
}
