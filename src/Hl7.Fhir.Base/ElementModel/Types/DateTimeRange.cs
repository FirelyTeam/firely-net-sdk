/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;

namespace Hl7.Fhir.ElementModel.Types;

/// <summary>
/// The range of time covered by a <see cref="Date"/> or <see cref="DateTime"/> at its precision:
/// a half-open <see cref="Interval{T}"/> of instants [<see cref="Start"/>, <see cref="End"/>),
/// together with the precision and lexical value it came from.
/// A <c>null</c> bound means that side of the range is unbounded.
/// </summary>
/// <remarks>
/// Two ranges are equal when their bounds denote the same instants; <see cref="Precision"/> and <see cref="OriginalValue"/>
/// are not compared. Bounds are compared as instants, ignoring their offsets, so <c>[10:00+01:00, 10:00:01+01:00)</c>
/// and <c>[09:00Z, 09:00:01Z)</c> are equal although they print differently.
/// <para>A bound that falls outside what <see cref="DateTimeOffset"/> can represent, such as the end of
/// <c>9999-12-31</c>, makes that side unbounded. This is exact for every representable instant, whereas clamping to
/// <see cref="DateTimeOffset.MaxValue"/> would wrongly exclude that instant from a half-open range, and throwing would
/// make valid values (often used as an "indefinitely" sentinel) unusable. When both bounds fall outside, the range is
/// unbounded on both sides: it then contains every representable instant.</para>
/// </remarks>
public sealed class DateTimeRange : IEquatable<DateTimeRange>
{
    /// <summary>
    /// Creates a range whose sides have their own precision. A <c>null</c> side precision marks a side for which
    /// no value was given.
    /// </summary>
    private DateTimeRange(string? originalValue, DateTimePrecision precision, DateTimePrecision? startPrecision,
        DateTimePrecision? endPrecision, DateTimeOffset? start, DateTimeOffset? end)
    {
        OriginalValue = originalValue;
        Precision = precision;
        StartPrecision = startPrecision;
        EndPrecision = endPrecision;
        Interval = Interval<DateTimeOffset>.Create(start is not null, start.GetValueOrDefault(), true,
            end is not null, end.GetValueOrDefault(), false);
    }

    /// <summary>
    /// The coarser of two precisions, the one that is given when the other is <c>null</c>, or <c>null</c> when both are.
    /// </summary>
    private static DateTimePrecision? coarser(DateTimePrecision? left, DateTimePrecision? right) =>
        (left, right) switch
        {
            ({ } l, { } r) => l < r ? l : r,
            _ => left ?? right
        };

    /// <summary>
    /// Creates the range of instants from <paramref name="start"/> (inclusive) to <paramref name="end"/> (exclusive).
    /// A <c>null</c> bound leaves that side unbounded; when both are <c>null</c>, the range contains every instant.
    /// <see cref="OriginalValue"/> is <c>null</c>, since the range comes from no lexical value.
    /// <see cref="StartPrecision"/> and <see cref="EndPrecision"/> are <paramref name="precision"/> for a bound that
    /// is given and <c>null</c> for a bound that is <c>null</c>.
    /// </summary>
    /// <param name="precision">The precision the range stands for, such as <see cref="DateTimePrecision.Day"/> for a range covering whole days.</param>
    /// <param name="start">The first instant covered, or <c>null</c> for a range unbounded below.</param>
    /// <param name="end">The first instant after the range, or <c>null</c> for a range unbounded above.</param>
    /// <exception cref="ArgumentException"><paramref name="end"/> lies at or before <paramref name="start"/>.</exception>
    public DateTimeRange(DateTimePrecision precision, DateTimeOffset? start, DateTimeOffset? end)
        : this(null, precision, start is null ? null : precision, end is null ? null : precision,
            start, endAfterStart(start, end))
    {
    }

    private static DateTimeOffset? endAfterStart(DateTimeOffset? start, DateTimeOffset? end) =>
        start is { } lower && end is { } upper && upper <= lower
            ? throw new ArgumentException($"The end of the range ({upper:o}) must lie after its start ({lower:o}).", nameof(end))
            : end;

    /// <summary>
    /// The lexical value this range was created from, or <c>null</c> for a range created by <see cref="Between"/>,
    /// which spans two values and so has no single lexical value of its own, or by
    /// <see cref="DateTimeRange(DateTimePrecision, DateTimeOffset?, DateTimeOffset?)"/>.
    /// </summary>
    public string? OriginalValue { get; }

    /// <summary>
    /// The precision of the value, or the precision given to
    /// <see cref="DateTimeRange(DateTimePrecision, DateTimeOffset?, DateTimeOffset?)"/>. For a range created by
    /// <see cref="Between"/> it is the coarser of <see cref="StartPrecision"/> and <see cref="EndPrecision"/>, or the
    /// one that is not <c>null</c>.
    /// </summary>
    /// <remarks>
    /// When <see cref="Between"/> leaves both sides without a precision, this is the coarser
    /// <see cref="Precision"/> of its arguments. It then describes neither side, and code that compares per side
    /// should ignore it.
    /// </remarks>
    public DateTimePrecision Precision { get; }

    /// <summary>
    /// The precision of the start of the range, or <c>null</c> when no value was given for the start.
    /// </summary>
    /// <remarks>
    /// A side has a precision exactly when a value was given for it: the range of a <see cref="Date"/> or
    /// <see cref="DateTime"/> has its precision on both sides, the constructor gives its precision to each bound that
    /// is not <c>null</c>, and <see cref="Between"/> takes it from the <see cref="StartPrecision"/> of its start argument.
    /// <para><c>null</c> does not mean the same as unbounded below: a start that falls outside what
    /// <see cref="DateTimeOffset"/> can represent leaves <see cref="Start"/> <c>null</c> but keeps its precision.</para>
    /// </remarks>
    public DateTimePrecision? StartPrecision { get; }

    /// <summary>
    /// The precision of the end of the range, or <c>null</c> when no value was given for the end.
    /// </summary>
    /// <remarks>
    /// A side has a precision exactly when a value was given for it: the range of a <see cref="Date"/> or
    /// <see cref="DateTime"/> has its precision on both sides, the constructor gives its precision to each bound that
    /// is not <c>null</c>, and <see cref="Between"/> takes it from the <see cref="EndPrecision"/> of its end argument.
    /// <para><c>null</c> does not mean the same as unbounded above: an end that falls outside what
    /// <see cref="DateTimeOffset"/> can represent, such as the end of <c>9999-12-31</c>, leaves <see cref="End"/>
    /// <c>null</c> but keeps its precision.</para>
    /// </remarks>
    public DateTimePrecision? EndPrecision { get; }

    /// <summary>
    /// The instants covered, as an interval closed below and open above.
    /// </summary>
    public Interval<DateTimeOffset> Interval { get; }

    /// <summary>
    /// The first instant covered (inclusive), or <c>null</c> when the range is unbounded below.
    /// </summary>
    public DateTimeOffset? Start => Interval.HasLow ? Interval.Low : null;

    /// <summary>
    /// The first instant after the range (exclusive), or <c>null</c> when the range is unbounded above.
    /// </summary>
    public DateTimeOffset? End => Interval.HasHigh ? Interval.High : null;

    /// <summary>
    /// <see cref="Start"/>, or <see cref="DateTimeOffset.MinValue"/> when the range is unbounded below.
    /// </summary>
    /// <remarks>
    /// For code that compares instants, such as a query over stored values, and does not need to tell an unbounded
    /// side from the calendar's limit. <see cref="Contains"/>, <see cref="Overlaps"/> and <see cref="Covers"/> keep
    /// the distinction.
    /// </remarks>
    public DateTimeOffset StartOrMinValue => Start ?? DateTimeOffset.MinValue;

    /// <summary>
    /// <see cref="End"/>, or <see cref="DateTimeOffset.MaxValue"/> when the range is unbounded above.
    /// </summary>
    /// <remarks>
    /// For code that compares instants, such as a query over stored values, and does not need to tell an unbounded
    /// side from the calendar's limit. <see cref="Contains"/>, <see cref="Overlaps"/> and <see cref="Covers"/> keep
    /// the distinction: a range unbounded above contains <see cref="DateTimeOffset.MaxValue"/>, where the comparison
    /// <c>instant &lt; EndOrMaxValue</c> excludes it.
    /// </remarks>
    public DateTimeOffset EndOrMaxValue => End ?? DateTimeOffset.MaxValue;

    /// <summary>
    /// The last instant covered (inclusive): one tick before <see cref="End"/>, or <c>null</c> when the range is
    /// unbounded above or no representable instant lies before <see cref="End"/>.
    /// </summary>
    /// <remarks>
    /// Use it where an inclusive upper bound is needed, such as the end of a FHIR <c>Period</c> that stands for this
    /// range. A consumer that keeps instants at a coarser resolution, such as milliseconds, truncates it to that
    /// resolution itself.
    /// </remarks>
    public DateTimeOffset? LastInstant => End is { Ticks: > 0, UtcTicks: > 0 } end ? end.AddTicks(-1) : null;

    /// <summary>
    /// <see cref="Start"/>, or, when the range is unbounded below, the earliest instant whose wall-clock time can be
    /// written at <paramref name="offset"/>.
    /// </summary>
    /// <remarks>
    /// A wall-clock time cannot precede <c>0001-01-01T00:00</c>, so at a negative offset this is that wall-clock time,
    /// and at a positive offset it is <see cref="DateTimeOffset.MinValue"/> seen at that offset. Use it where a value
    /// is needed that keeps the offset of the value the range came from, such as the FHIRPath <c>lowBoundary()</c>.
    /// </remarks>
    /// <param name="offset">The offset at which the earliest instant is written when the range is unbounded below.</param>
    /// <exception cref="ArgumentException"><paramref name="offset"/> is not a whole number of minutes.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> exceeds 14 hours.</exception>
    public DateTimeOffset StartOrEarliest(TimeSpan offset) =>
        Start ?? (offset <= TimeSpan.Zero
            ? new DateTimeOffset(System.DateTime.MinValue, offset)
            : DateTimeOffset.MinValue.ToOffset(offset));

    /// <summary>
    /// <see cref="LastInstant"/>, or, when the range is unbounded above, the latest instant whose wall-clock time can be
    /// written at <paramref name="offset"/>.
    /// </summary>
    /// <remarks>
    /// A wall-clock time cannot pass <c>9999-12-31T23:59:59.9999999</c>, so at a positive offset this is that wall-clock
    /// time, and at a negative offset it is <see cref="DateTimeOffset.MaxValue"/> seen at that offset. Use it where a
    /// value is needed that keeps the offset of the value the range came from, such as the FHIRPath <c>highBoundary()</c>.
    /// </remarks>
    /// <param name="offset">The offset at which the latest instant is written when the range is unbounded above.</param>
    /// <exception cref="ArgumentException"><paramref name="offset"/> is not a whole number of minutes.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> exceeds 14 hours.</exception>
    /// <exception cref="InvalidOperationException">The range ends at the calendar's first instant, so it covers no instant.</exception>
    public DateTimeOffset LastInstantOrLatest(TimeSpan offset) =>
        End is null
            ? offset >= TimeSpan.Zero
                ? new DateTimeOffset(System.DateTime.MaxValue, offset)
                : DateTimeOffset.MaxValue.ToOffset(offset)
            : LastInstant ?? throw new InvalidOperationException("The range covers no representable instant, so it has no last instant.");

    /// <summary>
    /// Whether <paramref name="instant"/> lies within this range.
    /// </summary>
    public bool Contains(DateTimeOffset instant) => Interval.Contains(instant);

    /// <summary>
    /// Whether this range and <paramref name="other"/> share at least one instant.
    /// </summary>
    public bool Overlaps(DateTimeRange other) =>
        Interval.Overlaps((other ?? throw new ArgumentNullException(nameof(other))).Interval);

    /// <summary>
    /// Whether every instant of <paramref name="other"/> lies within this range.
    /// </summary>
    public bool Covers(DateTimeRange other) =>
        Interval.Covers((other ?? throw new ArgumentNullException(nameof(other))).Interval);

    /// <summary>
    /// Creates a range from the lower bound of <paramref name="start"/> to the upper bound of
    /// <paramref name="end"/>. A <c>null</c> argument leaves that side unbounded.
    /// Use <see cref="TryBetween"/> where the bounds come from input that may be reversed.
    /// </summary>
    /// <remarks>
    /// Each side keeps the precision of the bound it takes: <see cref="StartPrecision"/> is the
    /// <see cref="StartPrecision"/> of <paramref name="start"/> and <see cref="EndPrecision"/> the
    /// <see cref="EndPrecision"/> of <paramref name="end"/>. The <see cref="Precision"/> of an argument and the
    /// precision of its other side are not used. A side precision is <c>null</c> when that argument is <c>null</c>,
    /// or when the argument itself has no precision on that side: <c>Between(Between(null, a), b)</c> has a start
    /// argument but no <see cref="StartPrecision"/>.
    /// <para><see cref="Precision"/> is the coarser of the two side precisions, or the one that is not <c>null</c>.
    /// When both are <c>null</c>, as for <c>Between(Between(null, a), null)</c>, it is the coarser
    /// <see cref="Precision"/> of the arguments and describes neither side.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">Both arguments are <c>null</c>, or the end lies at or before the start.</exception>
    public static DateTimeRange Between(DateTimeRange? start, DateTimeRange? end)
    {
        if (start is null && end is null)
            throw new ArgumentException("At least one of start and end must be given.");
        if (endsAtOrBeforeStart(start, end, out var lower, out var upper))
            throw new ArgumentException($"The end of the range ({upper:o}) lies at or before its start ({lower:o}).", nameof(end));

        return between(start, end);
    }

    /// <summary>
    /// Creates a range from the lower bound of <paramref name="start"/> to the upper bound of
    /// <paramref name="end"/>, as <see cref="Between"/> does, with the same <see cref="StartPrecision"/>,
    /// <see cref="EndPrecision"/> and <see cref="Precision"/>. Fails instead of throwing when both arguments are
    /// <c>null</c> or the end lies at or before the start.
    /// </summary>
    /// <returns><c>true</c> when <paramref name="range"/> was created.</returns>
    public static bool TryBetween(DateTimeRange? start, DateTimeRange? end, [NotNullWhen(true)] out DateTimeRange? range)
    {
        range = null;
        if ((start is null && end is null) || endsAtOrBeforeStart(start, end, out _, out _))
            return false;

        range = between(start, end);
        return true;
    }

    private static bool endsAtOrBeforeStart(DateTimeRange? start, DateTimeRange? end, out DateTimeOffset lower, out DateTimeOffset upper)
    {
        lower = start?.Start ?? default;
        upper = end?.End ?? default;
        return start?.Start is not null && end?.End is not null && upper <= lower;
    }

    private static DateTimeRange between(DateTimeRange? start, DateTimeRange? end)
    {
        // Each side keeps the precision of the bound it takes; the side of an argument that is not used does not count.
        var startPrecision = start?.StartPrecision;
        var endPrecision = end?.EndPrecision;

        // Neither side has a precision when every argument was itself given no value on the side used here, such as
        // Between(Between(null, x), null). The range then keeps the coarser precision of its arguments; the callers
        // make sure there is at least one.
        var precision = coarser(startPrecision, endPrecision) ?? coarser(start?.Precision, end?.Precision)!.Value;

        // A range built from two values has no single lexical value of its own.
        return new DateTimeRange(null, precision, startPrecision, endPrecision, start?.Start, end?.End);
    }

    public bool Equals(DateTimeRange? other) =>
        other is not null && Interval.Equals(other.Interval);

    public override bool Equals(object? obj) => obj is DateTimeRange other && Equals(other);

    public static bool operator ==(DateTimeRange? left, DateTimeRange? right) => left is null ? right is null : left.Equals(right);

    public static bool operator !=(DateTimeRange? left, DateTimeRange? right) => !(left == right);

    public override int GetHashCode() => Interval.GetHashCode();

    public override string ToString() => Interval.ToString(v => v.ToString("o"));

    /// <summary>
    /// Builds the range for a value whose start has already been rounded to its precision.
    /// <paramref name="start"/> keeps its own offset when <paramref name="zone"/> is <c>null</c>.
    /// Otherwise it is a wall-clock time and each bound gets the offset <paramref name="zone"/> has at that moment,
    /// so a range that crosses a daylight saving change ends with a different offset than it starts.
    /// </summary>
    /// <remarks>
    /// A wall-clock time that a daylight saving change skips or repeats has two candidate offsets.
    /// The start takes the one giving the earlier instant and the end the one giving the later instant,
    /// so the range is widened, never narrowed.
    /// The widening depends on the transition being present in the platform's time-zone data. Windows omits some
    /// historical transitions (the 2011 Samoa date-line shift among them), and for those dates the range is returned unwidened.
    /// </remarks>
    internal static DateTimeRange Create(string? originalValue, DateTimePrecision precision, int fractionDigits,
        DateTimeOffset start, TimeZoneInfo? zone)
    {
        var end = addUnit(start, precision, fractionDigits);

        return zone is null
            ? new DateTimeRange(originalValue, precision, precision, precision, start, end)
            : new DateTimeRange(originalValue, precision, precision, precision,
                inZone(start.DateTime, zone, earliest: true),
                end is { } e ? inZone(e.DateTime, zone, earliest: false) : null);
    }

    /// <summary>
    /// The offset of the most eastern time zone in use (UTC+14:00, Line Islands). A wall-clock time there is the
    /// earliest instant at which that wall-clock time occurs anywhere.
    /// </summary>
    public static readonly TimeSpan EarliestZoneOffset = TimeSpan.FromHours(14);

    /// <summary>
    /// The offset of the most western time zone in use (UTC-12:00, Baker Island). A wall-clock time there is the
    /// latest instant at which that wall-clock time occurs anywhere.
    /// </summary>
    public static readonly TimeSpan LatestZoneOffset = TimeSpan.FromHours(-12);

    /// <summary>
    /// Builds the range of every instant a value without an offset can denote in some time zone: from its start at
    /// <see cref="EarliestZoneOffset"/> to its end at <see cref="LatestZoneOffset"/>.
    /// </summary>
    internal static DateTimeRange CreateInAnyZone(string? originalValue, DateTimePrecision precision, int fractionDigits,
        DateTimeOffset start)
    {
        var earliest = Create(originalValue, precision, fractionDigits, start, EarliestZoneOffset);
        var latest = Create(originalValue, precision, fractionDigits, start, LatestZoneOffset);
        return new DateTimeRange(originalValue, precision, earliest.Start, latest.End);
    }

    /// <summary>
    /// Builds the range for a value whose start has already been rounded to its precision, reading
    /// <paramref name="start"/> as a wall-clock time at the fixed <paramref name="offset"/>.
    /// </summary>
    internal static DateTimeRange Create(string? originalValue, DateTimePrecision precision, int fractionDigits,
        DateTimeOffset start, TimeSpan offset)
    {
        var startAtOffset = at(start.DateTime, offset);
        var end = addUnit(start.DateTime, precision, fractionDigits) is { } e ? at(e, offset) : null;
        return new DateTimeRange(originalValue, precision, precision, precision, startAtOffset, end);
    }

    private static DateTimeOffset? inZone(System.DateTime wallClock, TimeZoneInfo zone, bool earliest)
    {
        var local = System.DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);

        var current = zone.GetUtcOffset(local);
        // Compare with the offsets one day before and after. This catches gaps of up to a day (such as Pacific/Apia
        // skipping 2011-12-30, which TimeZoneInfo.IsInvalidTime does not report on every platform) and assumes
        // no zone has two transitions within a day.
        // The probes are clamped to the calendar's limits.
        var before = zone.GetUtcOffset(local.Ticks >= TimeSpan.TicksPerDay ? local.AddDays(-1) : System.DateTime.MinValue);
        var after = zone.GetUtcOffset(System.DateTime.MaxValue.Ticks - local.Ticks >= TimeSpan.TicksPerDay ? local.AddDays(1) : System.DateTime.MaxValue);
        if (before == current && after == current) return at(local, current);

        // Keep the candidates under which this wall-clock time really occurs; if there are none, the time was skipped
        // and both surrounding offsets are candidates.
        var validBefore = occursAt(local, before, zone);
        var validAfter = occursAt(local, after, zone);
        var (a, b) = (validBefore, validAfter) switch
        {
            (true, false) => (before, before),
            (false, true) => (after, after),
            _ => (before, after)
        };

        // A larger offset gives an earlier instant for the same wall-clock time.
        return at(local, earliest ? (a > b ? a : b) : (a < b ? a : b));
    }

    private static bool occursAt(System.DateTime local, TimeSpan offset, TimeZoneInfo zone) =>
        at(local, offset) is { } instant && zone.GetUtcOffset(instant.UtcDateTime) == offset;

    /// <summary>
    /// The instant of wall-clock time <paramref name="local"/> at <paramref name="offset"/>, or <c>null</c> when it lies
    /// outside the range of <see cref="DateTimeOffset"/>, which leaves that side of the range unbounded.
    /// </summary>
    private static DateTimeOffset? at(System.DateTime local, TimeSpan offset)
    {
        var utcTicks = local.Ticks - offset.Ticks;
        return utcTicks < 0 || utcTicks > System.DateTime.MaxValue.Ticks
            ? null
            : new DateTimeOffset(System.DateTime.SpecifyKind(local, DateTimeKind.Unspecified), offset);
    }

    /// <summary>
    /// The start of the next unit at <paramref name="precision"/>, or <c>null</c> when it lies beyond the calendar's
    /// limits, which leaves the end of the range unbounded.
    /// </summary>
    private static DateTimeOffset? addUnit(DateTimeOffset start, DateTimePrecision precision, int fractionDigits) =>
        addUnit(start.DateTime, precision, fractionDigits) is { } end ? at(end, start.Offset) : null;

    private static System.DateTime? addUnit(System.DateTime start, DateTimePrecision precision, int fractionDigits)
    {
        try
        {
            return addUnitUnchecked(start, precision, fractionDigits);
        }
        catch (ArgumentOutOfRangeException) when (precision is >= DateTimePrecision.Year and <= DateTimePrecision.Fraction)
        {
            return null;
        }
    }

    private static System.DateTime addUnitUnchecked(System.DateTime start, DateTimePrecision precision, int fractionDigits) => precision switch
    {
        DateTimePrecision.Year => start.AddYears(1),
        DateTimePrecision.Month => start.AddMonths(1),
        DateTimePrecision.Day => start.AddDays(1),
        DateTimePrecision.Hour => start.AddHours(1),
        DateTimePrecision.Minute => start.AddMinutes(1),
        DateTimePrecision.Second => start.AddSeconds(1),
        // .0 spans 100 ms, .000 spans 1 ms, .0000000 (and beyond) spans one tick of 100 ns.
        DateTimePrecision.Fraction => start.AddTicks(fractionTicks(fractionDigits)),
        _ => throw new ArgumentOutOfRangeException(nameof(precision))
    };

    private static long fractionTicks(int digits)
    {
        long ticks = TimeSpan.TicksPerSecond;
        for (var i = 0; i < Math.Min(digits, 7); i++) ticks /= 10;
        return Math.Max(ticks, 1);
    }
}
