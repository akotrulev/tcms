namespace Tcms.Server.Seeding;

/// <summary>The two things <see cref="DemoCompanySeeder"/> asks of the database context itself.</summary>
public interface IDemoStore
{
    /// <summary>The project holding <paramref name="key"/> in the company the scope is entered in, or null.</summary>
    Task<Guid?> ProjectIdByKeyAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets every tracked row. The Java ran every service call in its own persistence context; a service here expects one
    /// request's: staffing, asked a second time about the same person, refuses to track the rows the previous project left.
    /// </summary>
    void Forget();
}
