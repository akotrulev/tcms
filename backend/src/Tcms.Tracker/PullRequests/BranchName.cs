using System.Text;

namespace Tcms.Tracker.PullRequests;

/// <summary>
/// The branch name an issue offers to copy (plan 038 §2): its key lower-cased, <c>-</c>, then the title lower-cased with every run of
/// characters outside <c>a-z0-9</c> as one <c>-</c>, trimmed; sixty characters in all, a cut that leaves no trailing <c>-</c>. The key
/// alone when no word is left. Pure, and derived on every read, so a title edit shows on the next one.
/// </summary>
internal static class BranchName
{
    public const int MaxLength = 60;

    public static string Of(string issueKey, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issueKey);
        ArgumentNullException.ThrowIfNull(title);
        var key = issueKey.ToLowerInvariant();
        var words = WordsOf(title);
        if (words.Length == 0)
        {
            return key;
        }

        var name = $"{key}-{words}";
        return name.Length <= MaxLength ? name : name[..MaxLength].TrimEnd('-');
    }

    private static string WordsOf(string title)
    {
        var words = new StringBuilder(title.Length);
        var gap = false;
        foreach (var letter in title.ToLowerInvariant())
        {
            if (letter is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                if (gap && words.Length > 0)
                {
                    words.Append('-');
                }

                gap = false;
                words.Append(letter);
            }
            else
            {
                gap = true;
            }
        }

        return words.ToString();
    }
}
