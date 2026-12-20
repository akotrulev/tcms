namespace Tcms.Provisioning;

/// <summary>
/// The export will not write an archive that would look complete and not be. The message is the operator's, and no file
/// exists when it is thrown.
/// </summary>
internal sealed class ExportRefusedException(string message) : Exception(message);
