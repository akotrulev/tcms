using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Execution;

/// <summary>A query parameter that names one of a closed set, in any case.</summary>
internal static class QueryChoice
{
    /// <summary>False for a value outside the set, a number included. Blank is <paramref name="fallback"/>.</summary>
    public static bool TryParse<TChoice>(string? value, TChoice fallback, out TChoice choice)
        where TChoice : struct, Enum
    {
        var name = value?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            choice = fallback;
            return true;
        }

        var found = Enum.GetNames<TChoice>().FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase));
        choice = found is null ? fallback : Enum.Parse<TChoice>(found);
        return found is not null;
    }

    public static IResult Unknown<TChoice>(string title, string noun, string? rejected)
        where TChoice : struct, Enum =>
        ProblemResults.BadRequest(title, $"'{rejected}' is not {noun}. Valid values: {string.Join(", ", Enum.GetNames<TChoice>())}.");
}
