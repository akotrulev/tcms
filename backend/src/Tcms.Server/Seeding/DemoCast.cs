namespace Tcms.Server.Seeding;

/// <summary>
/// Who is available to author the content of one project (the Java <c>DemoCast</c>). Several screens exist to show who, so each
/// seeder picks an author whose role could plausibly have done that thing.
/// </summary>
/// <param name="CompanyId">The company the content is in.</param>
/// <param name="AdminId">The Company Admin, and the fallback: the plan may place nobody else on a project.</param>
/// <param name="PeopleByEmail">Only the people who may write in this project.</param>
public sealed record DemoCast(Guid CompanyId, Guid AdminId, IReadOnlyDictionary<string, Guid> PeopleByEmail)
{
    /// <summary>The Test Lead, who approves things and closes runs.</summary>
    public Guid Lead => FirstMatching("lead@");

    /// <summary>The busier of the two engineers.</summary>
    public Guid Engineer => FirstMatching("engineer@");

    /// <summary>The second engineer, so a review has somebody other than the author to be reviewed by.</summary>
    public Guid Tester
    {
        get
        {
            var found = FirstMatching("tester@");
            return found == AdminId ? Engineer : found;
        }
    }

    /// <summary>The read-only stakeholder, who authors nothing.</summary>
    public Guid Viewer => FirstMatching("viewer@");

    private Guid FirstMatching(string emailPrefix)
    {
        foreach (var (email, id) in PeopleByEmail)
        {
            if (email.StartsWith(emailPrefix, StringComparison.Ordinal))
            {
                return id;
            }
        }

        return AdminId;
    }
}
