using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Storage;

/// <summary><c>Tcms.Storage</c>'s instruments (plan 026 §4, plan 035).</summary>
public static class StorageTelemetry
{
    private static readonly Counter<long> Refused = TcmsTelemetry.For("Storage").Meter.CreateCounter<long>(
        "tcms.storage.upload.refused", "{upload}", "Uploads refused because the disk is nearly full.");

    public static void UploadRefusedForDisk() => Refused.Add(1);
}
