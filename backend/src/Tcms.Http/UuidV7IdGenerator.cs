using System.Buffers.Binary;

namespace Tcms.Http;

/// <summary>
/// UUIDv7 from the injected clock. Version 7 leads with the creation millisecond, so ids sort by when
/// they were made and B-tree inserts land at the right edge of the index.
/// </summary>
/// <remarks>
/// <b>Monotonic within a millisecond</b> (RFC 9562 §6.2): an id that would not sort after the previous one is the previous one
/// plus one, counted across the 74 random bits and carrying into the timestamp. Without it two ids from one millisecond —
/// or from a stopped test clock — sort by their random tails, and every <c>ThenBy(id)</c> tie-break reads as creation order
/// half the time (plan 026 D35).
/// </remarks>
public sealed class UuidV7IdGenerator(TimeProvider time) : IIdGenerator
{
    private const int RandomBits = 74;
    private const int RandBBits = 62;
    private static readonly UInt128 RandBMask = (UInt128.One << RandBBits) - 1;
    private static readonly UInt128 RandAMask = (UInt128.One << 12) - 1;
    private static readonly UInt128 VersionBits = (UInt128)0x7 << 76;
    private static readonly UInt128 VariantBits = (UInt128)0x2 << 62;

    private readonly Lock gate = new();
    private UInt128 last;

    public Guid NewId()
    {
        var candidate = Pack(Guid.CreateVersion7(time.GetUtcNow()));
        lock (gate)
        {
            last = candidate > last ? candidate : last + 1;
            return Unpack(last);
        }
    }

    /// <summary>The 122 bits that vary — timestamp, rand_a, rand_b — as one counter, the version and variant set aside.</summary>
    private static UInt128 Pack(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);
        var value = BinaryPrimitives.ReadUInt128BigEndian(bytes);
        return ((value >> 80) << RandomBits) | (((value >> 64) & RandAMask) << RandBBits) | (value & RandBMask);
    }

    private static Guid Unpack(UInt128 counter)
    {
        var value = ((counter >> RandomBits) << 80) | VersionBits | (((counter >> RandBBits) & RandAMask) << 64) | VariantBits
                    | (counter & RandBMask);
        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteUInt128BigEndian(bytes, value);
        return new Guid(bytes, bigEndian: true);
    }
}
