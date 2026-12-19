namespace Tcms.Staffing.Persistence;

/// <summary>The Java <c>PersonSkill.held</c>. A chip is added or removed, never amended.</summary>
public sealed partial class PersonSkill
{
    internal static PersonSkill Held(Guid companyId, Guid userId, Guid skillId, DateTimeOffset now) =>
        new() { CompanyId = companyId, UserId = userId, SkillId = skillId, CreatedAt = now.UtcDateTime };
}
