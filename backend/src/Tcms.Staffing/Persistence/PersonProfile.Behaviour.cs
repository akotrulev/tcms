namespace Tcms.Staffing.Persistence;

/// <summary>The Java <c>PersonProfile</c>'s factory and its one mutator: a <c>PUT</c> replaces all four fields.</summary>
public sealed partial class PersonProfile
{
    /// <param name="companyId">The open company, never a request value.</param>
    internal static PersonProfile Create(Guid id, Guid companyId, Guid userId, ProfileEdit edit, DateTimeOffset now)
    {
        var profile = new PersonProfile { Id = id, CompanyId = companyId, UserId = userId, CreatedAt = now.UtcDateTime };
        profile.Set(edit, now);
        return profile;
    }

    internal void Replace(ProfileEdit edit, DateTimeOffset now)
    {
        Set(edit, now);
        LockVersion++;
    }

    private void Set(ProfileEdit edit, DateTimeOffset now)
    {
        WeeklyHours = edit.WeeklyHours;
        JobTitle = edit.JobTitle;
        Location = edit.Location;
        ExperienceSince = edit.ExperienceSince;
        UpdatedAt = now.UtcDateTime;
    }
}
