using System.Globalization;
using Microsoft.Extensions.Time.Testing;

namespace Tcms.Http.UnitTests;

[TestFixture]
public sealed class UuidV7IdGeneratorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 9, 30, 0, TimeSpan.Zero);

    [Test]
    public void Should_BeVersion7_When_Generated()
    {
        var ids = new UuidV7IdGenerator(new FakeTimeProvider(Start));

        Assert.That(ids.NewId().Version, Is.EqualTo(7));
    }

    [Test]
    public void Should_LeadWithTheClocksMillisecond_When_Generated()
    {
        var ids = new UuidV7IdGenerator(new FakeTimeProvider(Start));

        var millisecond = long.Parse(ids.NewId().ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        Assert.That(millisecond, Is.EqualTo(Start.ToUnixTimeMilliseconds()));
    }

    [Test]
    public void Should_SortByCreation_When_TheClockMovesOn()
    {
        var clock = new FakeTimeProvider(Start);
        var ids = new UuidV7IdGenerator(clock);

        var first = ids.NewId();
        clock.Advance(TimeSpan.FromMilliseconds(1));
        var second = ids.NewId();

        Assert.Multiple(() =>
        {
            Assert.That(first.CompareTo(second), Is.Negative);
            Assert.That(string.CompareOrdinal(first.ToString(), second.ToString()), Is.Negative);
        });
    }

    [Test]
    public void Should_SortByCreation_When_TheClockStandsStill()
    {
        var ids = new UuidV7IdGenerator(new FakeTimeProvider(Start));

        var made = Enumerable.Range(0, 64).Select(_ => ids.NewId()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(made, Is.Ordered.Using<Guid>(Comparer<Guid>.Default), "Guid order");
            Assert.That(made.Select(id => id.ToString()), Is.Ordered.Using<string>(StringComparer.Ordinal), "text order, which is Postgres's");
            Assert.That(made.Select(id => id.Version), Is.All.EqualTo(7), "still version 7");
            Assert.That(made.Select(id => id.Variant & 0xC), Is.All.EqualTo(0x8), "still the RFC 9562 variant");
        });
    }

    [Test]
    public void Should_KeepTheClocksMillisecond_When_ManyIdsShareIt()
    {
        var ids = new UuidV7IdGenerator(new FakeTimeProvider(Start));

        var lastOfMany = Enumerable.Range(0, 64).Select(_ => ids.NewId()).Last();

        Assert.That(
            long.Parse(lastOfMany.ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            Is.EqualTo(Start.ToUnixTimeMilliseconds()));
    }
}
