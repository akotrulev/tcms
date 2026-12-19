using System.Globalization;

namespace Tcms.Repository.Cases;

/// <summary>
/// <c>java.util.UUID</c>'s natural order: the two halves as <em>signed</em> 64-bit integers, most significant first. A classification
/// set is sorted before it is hashed, and the sort has to agree with the Java's or the first save of every case a Java instance wrote
/// would look like a change and write a version whose diff is empty. <see cref="Guid"/>'s own order is a different one.
/// </summary>
internal sealed class JavaUuidOrder : IComparer<Guid>
{
    public static JavaUuidOrder Instance { get; } = new();

    public int Compare(Guid x, Guid y)
    {
        var (xHigh, xLow) = Halves(x);
        var (yHigh, yLow) = Halves(y);
        var high = xHigh.CompareTo(yHigh);
        return high != 0 ? high : xLow.CompareTo(yLow);
    }

    private static (long High, long Low) Halves(Guid value)
    {
        var hex = value.ToString("N", CultureInfo.InvariantCulture);
        return (
            unchecked((long)ulong.Parse(hex.AsSpan(0, 16), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)),
            unchecked((long)ulong.Parse(hex.AsSpan(16, 16), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)));
    }
}
