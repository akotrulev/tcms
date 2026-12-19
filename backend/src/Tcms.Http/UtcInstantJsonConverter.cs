using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tcms.Http;

/// <summary>
/// Writes an instant as UTC ISO-8601 ending in <c>Z</c>, as Jackson's <c>Instant</c> does; System.Text.Json
/// alone writes a UTC <see cref="DateTimeOffset"/> as <c>+00:00</c>.
/// </summary>
/// <remarks>
/// The fraction follows <c>DateTimeFormatter.ISO_INSTANT</c>: none for a whole second, then three, six
/// or nine digits, whichever is the fewest that hold the value. Reading accepts any ISO-8601 offset and
/// returns the instant at offset zero.
/// </remarks>
public sealed class UtcInstantJsonConverter : JsonConverter<DateTimeOffset>
{
    private const long TicksPerMillisecond = 10_000;
    private const long TicksPerMicrosecond = 10;

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTimeOffset().ToUniversalTime();

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(Format(value));
    }

    public static string Format(DateTimeOffset value)
    {
        var utc = value.UtcDateTime;
        var whole = utc.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        return whole + Fraction(utc.Ticks % TimeSpan.TicksPerSecond) + "Z";
    }

    private static string Fraction(long ticks) => ticks switch
    {
        0 => "",
        _ when ticks % TicksPerMillisecond == 0 =>
            "." + (ticks / TicksPerMillisecond).ToString("D3", CultureInfo.InvariantCulture),
        _ when ticks % TicksPerMicrosecond == 0 =>
            "." + (ticks / TicksPerMicrosecond).ToString("D6", CultureInfo.InvariantCulture),
        _ => "." + (ticks * 100).ToString("D9", CultureInfo.InvariantCulture),
    };
}
