namespace Tcms.Execution.UnitTests.Runs;

/// <summary>Distinct, repeatable ids: <c>Guid.NewGuid()</c> is banned here.</summary>
internal static class TestIds
{
    public static Guid Of(int number) => new(number, 0, 0, new byte[8]);
}
