namespace Tcms.Staffing.UnitTests;

/// <summary>The port of the Java <c>CapacityTest</c>: its literals are the specification of plan 032 D5's arithmetic.</summary>
[TestFixture]
public sealed class CapacityTests
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);

    [Test]
    public void Should_BeFortyHours_When_AFortyHourWeekCoversFiveWorkingDays() =>
        Assert.That(Window(Mon, Fri).CapacityHours, Is.EqualTo(40.00m));

    [Test]
    public void Should_StillBeFortyHours_When_TheWindowRunsOverTheWeekend() =>
        Assert.That(Window(Mon, Mon.AddDays(6)).CapacityHours, Is.EqualTo(40.00m));

    [Test]
    public void Should_RemoveEightHours_When_AWholeDayIsAbsent()
    {
        var window = Window(Mon, Fri, absences: [new AbsentSpan(Mon, Mon, 1.00m)]);

        Assert.Multiple(() =>
        {
            Assert.That(window.CapacityHours, Is.EqualTo(32.00m));
            Assert.That(window.AbsenceHours, Is.EqualTo(8.00m));
        });
    }

    [Test]
    public void Should_RemoveFourHours_When_HalfADayIsAbsent() =>
        Assert.That(Window(Mon, Fri, absences: [new AbsentSpan(Mon, Mon, 0.50m)]).CapacityHours, Is.EqualTo(36.00m));

    [Test]
    public void Should_FlagTheDailyPeak_When_OverlappingAllocationsTotalAHundredAndOne()
    {
        var window = Window(Mon, Fri, [new AllocatedSpan(Mon, Fri, 50), new AllocatedSpan(Mon, Fri, 51)]);

        Assert.Multiple(() =>
        {
            Assert.That(window.PeakPercent, Is.EqualTo(101));
            Assert.That(window.OverAllocated, Is.True);
            Assert.That(window.PeakOn, Is.EqualTo(Mon));
        });
    }

    [Test]
    public void Should_NotSum_When_TwoWholeAllocationsFollowEachOther()
    {
        var window = Window(
            Mon, Fri, [new AllocatedSpan(Mon, Mon.AddDays(1), 100), new AllocatedSpan(Mon.AddDays(2), Fri, 100)]);

        Assert.Multiple(() =>
        {
            Assert.That(window.PeakPercent, Is.EqualTo(100));
            Assert.That(window.OverAllocated, Is.False);
        });
    }

    [Test]
    public void Should_RaiseNoPeak_When_TheBookedDayIsWhollyAbsent()
    {
        var window = Window(Mon, Mon, [new AllocatedSpan(Mon, Mon, 120)], [new AbsentSpan(Mon, Mon, 1.00m)]);

        Assert.Multiple(() =>
        {
            Assert.That(window.OverAllocated, Is.False);
            Assert.That(window.PeakPercent, Is.Zero);
            Assert.That(window.PeakOn, Is.Null);
        });
    }

    [Test]
    public void Should_HaveNoFreeDay_When_EveryDayIsFullyBooked() =>
        Assert.That(Window(Mon, Fri, [new AllocatedSpan(Mon, Fri, 100)]).FreeFrom, Is.Null);

    [Test]
    public void Should_BeFreeFromTheFirstDayUnderAHundred_When_TheBookingEndsEarly() =>
        Assert.That(
            Window(Mon, Fri, [new AllocatedSpan(Mon, Mon.AddDays(1), 100)]).FreeFrom, Is.EqualTo(Mon.AddDays(2)));

    [Test]
    public void Should_AllocateAShareOfWhatSurvivesAbsence_When_AnAllocatedPersonIsAway()
    {
        var window = Window(Mon, Fri, [new AllocatedSpan(Mon, Fri, 50)], [new AbsentSpan(Mon, Mon, 1.00m)]);

        Assert.Multiple(() =>
        {
            Assert.That(window.AllocatedCapacityHours, Is.EqualTo(16.00m));
            Assert.That(window.AllocatedPercent, Is.EqualTo(50));
        });
    }

    [Test]
    public void Should_CapTheDayAtWhole_When_AbsencesOverlap()
    {
        var half = new AbsentSpan(Mon, Mon, 0.50m);

        var window = Window(Mon, Mon, absences: [half, half, half]);

        Assert.Multiple(() =>
        {
            Assert.That(window.CapacityHours, Is.EqualTo(0.00m));
            Assert.That(window.AbsenceHours, Is.EqualTo(8.00m));
        });
    }

    [Test]
    public void Should_AnswerZero_When_TheWindowHoldsNoWorkingDay()
    {
        var saturday = Mon.AddDays(-2);

        var window = Window(saturday, saturday.AddDays(1), [new AllocatedSpan(saturday, saturday.AddDays(1), 100)]);

        Assert.Multiple(() =>
        {
            Assert.That(window.CapacityHours, Is.EqualTo(0.00m));
            Assert.That(window.AllocatedPercent, Is.Zero);
            Assert.That(window.PeakPercent, Is.Zero);
            Assert.That(window.FreeFrom, Is.Null);
        });
    }

    [Test]
    public void Should_TruncateTheMean_When_ThePercentagesDoNotDivideByTheDays() =>
        Assert.That(Window(Mon, Fri, [new AllocatedSpan(Mon, Mon.AddDays(2), 33)]).AllocatedPercent, Is.EqualTo(19));

    [Test]
    public void Should_RoundAtFourPlacesThenTwo_When_AWeekDoesNotDivideIntoFiveDays() =>
        Assert.That(Capacity.Of(37.57m, Mon, Mon, [], []).CapacityHours, Is.EqualTo(7.51m));

    [Test]
    public void Should_EndTheWalk_When_TheWindowEndsOnTheLastDayThereIs() =>
        Assert.That(Window(new DateOnly(9999, 12, 30), DateOnly.MaxValue).CapacityHours, Is.EqualTo(16.00m));

    [Test]
    public void Should_TakeTheMeanOfOneProjectsBars_When_HoursAndAbsencesPlayNoPart() =>
        Assert.That(Capacity.MeanPercentOf([new AllocatedSpan(Mon, Mon.AddDays(1), 50)], Mon, Fri), Is.EqualTo(20));

    private static CapacityWindow Window(
        DateOnly from,
        DateOnly to,
        IReadOnlyList<AllocatedSpan>? allocations = null,
        IReadOnlyList<AbsentSpan>? absences = null) =>
        Capacity.Of(40m, from, to, allocations ?? [], absences ?? []);
}
