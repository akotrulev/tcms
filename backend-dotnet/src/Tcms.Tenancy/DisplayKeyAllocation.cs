using System.Globalization;

namespace Tcms.Tenancy;

/// <summary>A reserved block of display-key numbers, and the keys they spell (the Java <c>DisplayKeys.Allocation</c>).</summary>
/// <param name="Prefix">From the <c>key_sequence</c> row — <c>TC-</c>.</param>
/// <param name="FirstValue">The first reserved number, inclusive.</param>
/// <param name="Count">How many were reserved.</param>
public sealed record DisplayKeyAllocation(string Prefix, long FirstValue, int Count)
{
    /// <summary>The <c>key_seq</c> at <paramref name="index"/> — the only column that may order the key.</summary>
    public long SeqAt(int index)
    {
        if (index < 0 || index >= Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index), index, $"Reserved {Count} keys from {FirstValue}, asked for index {index}.");
        }

        return FirstValue + index;
    }

    /// <summary>The display key at <paramref name="index"/> — <c>TC-1</c>. Never zero-padded: <c>key_seq</c> sorts.</summary>
    public string KeyAt(int index) => Prefix + SeqAt(index).ToString(CultureInfo.InvariantCulture);
}
