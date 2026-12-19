using System.Text;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>PasswordPolicy</c>: at least <see cref="MinLength"/> characters and at most <see cref="MaxBytes"/> UTF-8
/// bytes — bcrypt reads no further, so a longer password is refused rather than silently truncated to the part that
/// would actually be checked.
/// </summary>
public sealed class PasswordPolicy
{
    public const int MinLength = 12;

    public const int MaxBytes = 72;

    /// <summary>Why <paramref name="password"/> is refused, or null when it is acceptable.</summary>
    public string? RejectionReason(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return "A password is required.";
        }

        if (password.Length < MinLength)
        {
            return $"The password must be at least {MinLength} characters.";
        }

        var bytes = Encoding.UTF8.GetByteCount(password);
        return bytes > MaxBytes
            ? $"The password must be at most {MaxBytes} bytes (this one is {bytes}). Longer passwords are rejected rather "
              + "than silently truncated to the part that would actually be checked."
            : null;
    }
}
