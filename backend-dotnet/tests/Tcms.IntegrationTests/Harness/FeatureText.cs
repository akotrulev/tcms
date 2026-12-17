namespace Tcms.IntegrationTests.Harness;

/// <summary>A rendered <c>.feature</c> document read line by line (plan 027 Q5).</summary>
public static class FeatureText
{
    /// <summary>
    /// How many of <paramref name="expected"/> appear in <paramref name="text"/> as whole lines, in that order, with any lines between
    /// them: the Java's <c>containsSubsequence</c>. A document that holds them all answers <c>expected.Length</c>.
    /// </summary>
    public static int MatchedInOrder(string text, params string[] expected)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(expected);
        var matched = 0;
        foreach (var line in text.Split('\n'))
        {
            if (matched < expected.Length && line == expected[matched])
            {
                matched++;
            }
        }

        return matched;
    }
}
