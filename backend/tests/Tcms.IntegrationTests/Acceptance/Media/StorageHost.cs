using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// A host of its own over the run's database, with its own storage settings and its own empty storage directory: how the
/// disk floor and the low-space flag are reached without faking a filesystem (plan 035 D11).
/// </summary>
public sealed class StorageHost : IAsyncDisposable
{
    private readonly TcmsAppFactory factory;

    private StorageHost(TcmsAppFactory factory)
    {
        this.factory = factory;
    }

    public static StorageHost Start(string appConnectionString, params (string Key, string Value)[] settings)
    {
        var factory = TcmsAppFactory.WithSettings(appConnectionString, settings);
        factory.Start();
        return new StorageHost(factory);
    }

    /// <summary>Any upload here would leave less than the floor free, so every upload is refused.</summary>
    public static StorageHost Full(string appConnectionString) => Start(appConnectionString, ("Storage:MinFreePercent", "100"));

    public ApiClient NewClient() => ApiClient.ForHost(factory);

    /// <summary>A session this host accepts: each host signs with its own key.</summary>
    public string SessionFor(MediaPerson person, int permissionVersion, Guid tokenId)
    {
        ArgumentNullException.ThrowIfNull(person);
        return factory.SessionFor(person.Id, person.CompanyId, permissionVersion, tokenId);
    }

    /// <summary>How many files this host's storage holds, temporary ones included.</summary>
    public int StoredFileCount() => Directory.EnumerateFiles(factory.StorageDirectory, "*", SearchOption.AllDirectories).Count();

    public ValueTask DisposeAsync() => factory.DisposeAsync();
}
