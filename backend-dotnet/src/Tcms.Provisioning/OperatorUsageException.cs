namespace Tcms.Provisioning;

/// <summary>A missing or malformed argument. The message names it, and the operator sees it above the usage text.</summary>
internal sealed class OperatorUsageException(string message) : Exception(message);
