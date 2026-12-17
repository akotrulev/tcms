namespace Tcms.Project;

/// <summary>
/// A reserved block of issue numbers and the keys they spell: <paramref name="Prefix"/> is the project's own key,
/// <paramref name="FirstValue"/> the first reserved number (inclusive), <paramref name="Count"/> how many.
/// </summary>
public sealed record ProjectKeyAllocation(string Prefix, long FirstValue, int Count)
{
    /// <summary>The sequence number at <paramref name="index"/>; outside the block is <see cref="ArgumentOutOfRangeException"/>.</summary>
    public long SeqAt(int index)
    {
        if (index < 0 || index >= Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index), index, $"Reserved {Count} keys from {FirstValue}, asked for index {index}.");
        }

        return FirstValue + index;
    }

    /// <summary>The display key at <paramref name="index"/> — <c>ACME-1</c>, never zero-padded.</summary>
    public string KeyAt(int index) => $"{Prefix}-{SeqAt(index)}";
}
