using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// A confirmation whose shape holds. A class and not a record: the connection carries the token, and nothing may print it.
/// </summary>
internal sealed class ConfirmedImport(
    ImportConnection connection, string sourceProjectKey, IReadOnlyList<StatusMappingBody> mapping, ImportOptions options)
{
    public ImportConnection Connection { get; } = connection;

    public string SourceProjectKey { get; } = sourceProjectKey;

    public IReadOnlyList<StatusMappingBody> Mapping { get; } = mapping;

    public ImportOptions Options { get; } = options;
}
