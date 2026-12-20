namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>Orders for <c>reorderStacks</c> that are not every active stack exactly once (plan 036 Q1), each named for its flaw.</summary>
public static class StackOrders
{
    /// <summary>
    /// The active stacks are <paramref name="main"/> and <paramref name="backend"/>; <paramref name="archived"/> is archived and
    /// <paramref name="foreign"/> belongs to another company.
    /// </summary>
    public static IReadOnlyList<Guid> Flawed(string flaw, Guid main, Guid backend, Guid archived, Guid foreign) => flaw switch
    {
        "missing" => [backend],
        "repeated" => [backend, main, backend],
        "archived" => [backend, main, archived],
        "unknown" => [backend, main, Guid.Parse("22222222-2222-4222-8222-222222222222")],
        "foreign" => [backend, main, foreign],
        _ => throw new ArgumentOutOfRangeException(nameof(flaw), flaw, "No such flaw."),
    };
}
