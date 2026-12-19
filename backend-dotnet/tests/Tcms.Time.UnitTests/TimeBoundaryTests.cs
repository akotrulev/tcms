using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;

namespace Tcms.Time.UnitTests;

/// <summary>How query parameters are read and outcomes answered.</summary>
[TestFixture]
public sealed class TimeBoundaryTests
{
    [TestCase(null, true, null)]
    [TestCase("", true, null)]
    [TestCase("2026-09-07", true, "2026-09-07")]
    [TestCase("07/09/2026", false, null)]
    [TestCase("2026-02-30", false, null)]
    public void Should_ReadADateOrRefuseIt_When_OnIsSent(string? sent, bool readable, string? date)
    {
        var read = TimeQuery.TryDate(sent, out var value);

        Assert.That(
            (read, value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
            Is.EqualTo((readable, date)));
    }

    [TestCase(null, true, null)]
    [TestCase("", true, null)]
    [TestCase("12", true, 12)]
    [TestCase("-1", true, -1)]
    [TestCase("six", false, null)]
    public void Should_ReadANumberOrRefuseIt_When_LimitIsSent(string? sent, bool readable, int? number)
    {
        var read = TimeQuery.TryNumber(sent, out var value);

        Assert.That((read, value), Is.EqualTo((readable, number)));
    }

    [TestCase(new[] { "" }, new string[0])]
    [TestCase(new[] { "A-1" }, new[] { "A-1" })]
    [TestCase(new[] { "A-1, A-2" }, new[] { "A-1", "A-2" })]
    [TestCase(new[] { "A-1,B", "A-2" }, new[] { "A-1,B", "A-2" })]
    [TestCase(new[] { "", "" }, new[] { "", "" })]
    public void Should_SplitASingleKeyParameterOnCommas_When_KeysAreRead(string[] sent, string[] keys) =>
        Assert.That(TimeQuery.List(sent), Is.EqualTo(keys));

    [Test]
    public void Should_AnswerEveryOutcomeWithItsStatus_When_Mapped()
    {
        IResult[] results =
        [
            TimeResults.Answer(new TimeOutcome<int>.Written(1), "no", StatusCodes.Status201Created),
            TimeResults.Answer(new TimeOutcome<int>.Removed(), "no"),
            TimeResults.Answer(new TimeOutcome<int>.Forbidden(), "no"),
            TimeResults.Answer(new TimeOutcome<int>.Missing(), "no"),
            TimeResults.Answer(new TimeOutcome<int>.Invalid("hours", "too many"), "no"),
            TimeResults.Answer(new TimeOutcome<int>.Conflict("closed", "APPROVED"), "no"),
            TimeResults.Answer(new TimeOutcome<int>.Stale("timesheet"), "no"),
        ];

        Assert.That(
            results.Select(result => (result as IStatusCodeHttpResult)?.StatusCode ?? (result as ProblemResult)?.Problem.Status),
            Is.EqualTo(new int?[] { 201, 204, 403, 404, 400, 409, 409 }));
    }
}
