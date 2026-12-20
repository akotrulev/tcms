namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// The files a company holds on the shared host's disk. A storage key leads with the company, so this stays one test's own
/// while other fixtures write beside it.
/// </summary>
public static class StoredFiles
{
    public static IReadOnlyList<string> Of(string storageDirectory, Guid companyId)
    {
        var root = Path.Combine(storageDirectory, "evidence", companyId.ToString());
        return Directory.Exists(root) ? Directory.GetFiles(root, "*", SearchOption.AllDirectories) : [];
    }
}
