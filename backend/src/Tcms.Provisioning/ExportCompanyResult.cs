namespace Tcms.Provisioning;

/// <summary>What one export produced: an archive, and whether it is complete.</summary>
/// <param name="Archive">The finished file, as the operator named it.</param>
internal sealed record ExportCompanyResult(
    string Archive, long Bytes, int Tables, long Rows, int Files, IReadOnlyList<ExportManifest.MissingBlob> Missing, int Orphans)
{
    /// <summary>Every row's bytes were found. False is exit 3: there is a file, and it is worth keeping.</summary>
    public bool IsComplete => Missing.Count == 0;
}
