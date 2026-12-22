using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>One result of an <c>apply</c> body: a member left null here is absent on the wire, which leaves the field alone.</summary>
public static class ApplyAnswers
{
    public static CaseBody Answer(
        string key,
        string? area = null,
        string? audience = null,
        string? stack = null,
        string? summary = null,
        string? revision = null)
    {
        var body = new CaseBody().With("key", key);
        foreach (var (name, value) in new[]
                 {
                     ("area", area), ("audience", audience), ("stack", stack), ("summary", summary), ("revision", revision),
                 }.Where(member => member.Item2 is not null))
        {
            body.With(name, value);
        }

        return body;
    }
}
