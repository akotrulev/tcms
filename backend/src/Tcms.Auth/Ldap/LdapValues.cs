using System.Globalization;
using System.Text;

namespace Tcms.Auth.Ldap;

/// <summary>The pure halves of a directory conversation: filter escaping and attribute rendering.</summary>
internal static class LdapValues
{
    private static readonly int[] GuidByteOrder = [3, 2, 1, 0, 5, 4, 7, 6, 8, 9, 10, 11, 12, 13, 14, 15];

    /// <summary>
    /// RFC 4515 escaping of a value substituted into a filter: <c>*</c>, <c>(</c>, <c>)</c>, <c>\</c> and NUL. Without it an
    /// address of <c>*</c> matches the whole tree, on an endpoint anyone can reach.
    /// </summary>
    public static string EscapeFilterValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var escaped = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            escaped.Append(character switch
            {
                '*' => @"\2a",
                '(' => @"\28",
                ')' => @"\29",
                '\\' => @"\5c",
                '\0' => @"\00",
                _ => character.ToString(),
            });
        }

        return escaped.ToString();
    }

    /// <summary>The configured filter with the escaped identifier in every <c>{0}</c>.</summary>
    public static string FilterFor(string template, string identifier)
    {
        ArgumentNullException.ThrowIfNull(template);
        return template.Replace("{0}", EscapeFilterValue(identifier), StringComparison.Ordinal);
    }

    /// <summary>The attribute Active Directory keeps its binary identifier in.</summary>
    public const string ObjectGuid = "objectGUID";

    /// <summary>
    /// A subject attribute's value. An <c>objectGUID</c>'s sixteen raw bytes are rendered in Active Directory's own string
    /// form (the first three groups little-endian), so the subject matches what an administrator sees in their console;
    /// any other attribute is text. Decided by the attribute's name, not the value's length: a sixteen-character
    /// <c>uid</c> is text, which the Java, given strings for every non-binary attribute, never confused either.
    /// </summary>
    public static string? SubjectOf(string attribute, byte[]? raw)
    {
        if (raw is null || raw.Length == 0)
        {
            return null;
        }

        return string.Equals(attribute, ObjectGuid, StringComparison.OrdinalIgnoreCase) && raw.Length == 16
            ? GuidOf(raw)
            : Encoding.UTF8.GetString(raw);
    }

    private static string GuidOf(byte[] bytes)
    {
        var guid = new StringBuilder(36);
        for (var index = 0; index < GuidByteOrder.Length; index++)
        {
            if (index is 4 or 6 or 8 or 10)
            {
                guid.Append('-');
            }

            guid.Append(bytes[GuidByteOrder[index]].ToString("x2", CultureInfo.InvariantCulture));
        }

        return guid.ToString();
    }
}
