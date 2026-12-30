/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using FluentAssertions;
using Hl7.Fhir.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.Fhir.Tests.Model
{
    [TestClass]
    public class DateTimeRangeTests
    {
        private static TimeZoneInfo amsterdam() =>
            TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Amsterdam", out var tz) ? tz
            : TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");

        private static P.DateTimeRange range(DateTimeOffset? start, DateTimeOffset? end) =>
            P.DateTimeRange.Between(
                start is null ? null : P.DateTime.Parse(start.Value.ToString("o")).GetRange(TimeZoneInfo.Utc),
                end is null ? null : P.DateTime.Parse(end.Value.AddTicks(-1).ToString("o")).GetRange(TimeZoneInfo.Utc));

        private static DateTimeOffset utc(int y, int m, int d, int h = 0) => new(y, m, d, h, 0, 0, TimeSpan.Zero);

        [TestMethod]
        [DataRow("2026-03-15T10:00:00+01:00", "2026-03-15T10:00:00+01:00", "2026-03-15T10:00:01+01:00")]
        [DataRow("2026-01-01T00:00:00Z", "2026-01-01T00:00:00+00:00", "2026-01-01T00:00:01+00:00")]
        [DataRow("2026-01-01T00:00:00.000+00:00", "2026-01-01T00:00:00+00:00", "2026-01-01T00:00:00.001+00:00")]
        [DataRow("2026-01-01T00:00:00.0+00:00", "2026-01-01T00:00:00+00:00", "2026-01-01T00:00:00.1+00:00")]
        [DataRow("2026-01-01T00:00:00.0000000+00:00", "2026-01-01T00:00:00+00:00", "2026-01-01T00:00:00.0000001+00:00")]
        [DataRow("2026-01-01T10:00+02:00", "2026-01-01T10:00:00+02:00", "2026-01-01T10:01:00+02:00")]
        [DataRow("2026-01-01T10-05:00", "2026-01-01T10:00:00-05:00", "2026-01-01T11:00:00-05:00")]
        public void DateTimeWithOffsetCoversItsPrecision(string value, string start, string end)
        {
            P.DateTime.Parse(value).TryGetRange(out var range).Should().BeTrue();
            range!.Start.Should().Be(DateTimeOffset.Parse(start));
            range.End.Should().Be(DateTimeOffset.Parse(end));
            range.Start!.Value.Offset.Should().Be(DateTimeOffset.Parse(start).Offset);
            range.OriginalValue.Should().Be(value);
        }

        [TestMethod]
        public void OverlongFractionSpansOneTick()
        {
            P.DateTime.Parse("2026-01-01T00:00:00.123456789Z").TryGetRange(out var range).Should().BeTrue();
            (range!.End - range.Start).Should().Be(TimeSpan.FromTicks(1));
        }

        [TestMethod]
        public void MissingOffsetIsRejectedOrAssumed()
        {
            var dt = P.DateTime.Parse("2026-03-15T10:00:00");
            dt.TryGetRange(out _).Should().BeFalse();

            var range = dt.GetRange(TimeSpan.FromHours(-5));
            range.Start.Should().Be(DateTimeOffset.Parse("2026-03-15T10:00:00-05:00"));
            range.End.Should().Be(DateTimeOffset.Parse("2026-03-15T10:00:01-05:00"));

            dt.GetRange(TimeZoneInfo.CreateCustomTimeZone("minus5", TimeSpan.FromHours(-5), "minus5", "minus5"))
                .Should().Be(range);
        }

        [TestMethod]
        public void OffsetOfValueWinsOverAssumedOffset()
        {
            var dt = P.DateTime.Parse("2026-03-15T10:00:00+01:00");
            dt.GetRange(TimeSpan.FromHours(5)).Start.Should().Be(DateTimeOffset.Parse("2026-03-15T10:00:00+01:00"));
            dt.GetRange(TimeZoneInfo.Utc).Start.Should().Be(DateTimeOffset.Parse("2026-03-15T10:00:00+01:00"));
        }

        [TestMethod]
        [DataRow("2026", "2026-01-01", "2027-01-01", P.DateTimePrecision.Year)]
        [DataRow("2026-02", "2026-02-01", "2026-03-01", P.DateTimePrecision.Month)]
        [DataRow("2024-02", "2024-02-01", "2024-03-01", P.DateTimePrecision.Month)]
        [DataRow("2024-02-29", "2024-02-29", "2024-03-01", P.DateTimePrecision.Day)]
        public void DateCoversItsPrecision(string value, string start, string end, P.DateTimePrecision precision)
        {
            var date = P.Date.Parse(value);
            date.TryGetRange(out _).Should().BeFalse();

            var range = date.GetRange(TimeZoneInfo.Utc);
            range.Start.Should().Be(DateTimeOffset.Parse(start + "T00:00:00Z"));
            range.End.Should().Be(DateTimeOffset.Parse(end + "T00:00:00Z"));
            range.Precision.Should().Be(precision);
        }

        [TestMethod]
        public void DateWithOffsetHasRangeWithoutAssumption()
        {
            var date = P.Date.FromDateTimeOffset(new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.FromHours(2)), includeOffset: true);

            date.TryGetRange(out var range).Should().BeTrue();
            range!.Start.Should().Be(new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.FromHours(2)));
            range.End.Should().Be(new DateTimeOffset(2026, 3, 16, 0, 0, 0, TimeSpan.FromHours(2)));
        }

        [TestMethod]
        [DataRow("2026-03-29", 23)]
        [DataRow("2026-10-25", 25)]
        [DataRow("2026-06-01", 24)]
        public void DayCrossingDaylightSavingChangeHasItsRealLength(string day, int hours)
        {
            var range = P.Date.Parse(day).GetRange(amsterdam());
            (range.End - range.Start).Should().Be(TimeSpan.FromHours(hours));
        }

        [TestMethod]
        public void SkippedWallClockTimeWidensRange()
        {
            // 02:30 does not exist in Amsterdam on 2026-03-29: clocks go from 02:00 +01:00 to 03:00 +02:00.
            var range = P.DateTime.Parse("2026-03-29T02:30").GetRange(amsterdam());

            range.Start.Should().Be(utc(2026, 3, 29, 0).AddMinutes(30));  // 02:30 at +02:00
            range.End.Should().Be(utc(2026, 3, 29, 1).AddMinutes(31));    // 02:31 at +01:00
            range.Covers(P.DateTime.Parse("2026-03-29T02:30:00+01:00").GetRange(TimeZoneInfo.Utc)).Should().BeTrue();
            range.Covers(P.DateTime.Parse("2026-03-29T02:30:00+02:00").GetRange(TimeZoneInfo.Utc)).Should().BeTrue();
        }

        [TestMethod]
        public void RepeatedWallClockTimeWidensRange()
        {
            // 02:30 happens twice in Amsterdam on 2026-10-25: first at +02:00, then at +01:00.
            var range = P.DateTime.Parse("2026-10-25T02:30").GetRange(amsterdam());

            range.Start.Should().Be(utc(2026, 10, 25, 0).AddMinutes(30)); // first 02:30, at +02:00
            range.End.Should().Be(utc(2026, 10, 25, 1).AddMinutes(31));   // second 02:31, at +01:00
        }

        [TestMethod]
        public void SkippedDayIsWidenedAcrossTheWholeGap()
        {
            // The OS time-zone data for Pacific/Apia does not model the 2011 shift on every platform
            // (Windows lacks it), so build an equivalent zone: -10:00 before 2011-12-30, +14:00 from then on.
            var shift = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                new System.DateTime(2011, 12, 30), System.DateTime.MaxValue.Date, TimeSpan.Zero,
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(System.DateTime.MinValue, 1, 1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(System.DateTime.MinValue, 1, 2),
                TimeSpan.FromHours(24));
            var apia = TimeZoneInfo.CreateCustomTimeZone("Test/Apia", TimeSpan.FromHours(-10), "Apia", "Apia",
                "Apia", [shift]);

            // Samoa skipped all of 2011-12-30, moving from -10:00 to +14:00.
            var range = P.DateTime.Parse("2011-12-30T12:00").GetRange(apia);

            range.Start.Should().Be(new DateTimeOffset(2011, 12, 30, 12, 0, 0, TimeSpan.FromHours(14)));
            range.End.Should().Be(new DateTimeOffset(2011, 12, 30, 12, 1, 0, TimeSpan.FromHours(-10)));
        }

        [TestMethod]
        public void InvertedRangeIsRejected()
        {
            var later = P.Date.Parse("2026-03-16").GetRange(TimeZoneInfo.Utc);
            var earlier = P.Date.Parse("2026-03-14").GetRange(TimeZoneInfo.Utc);

            FluentActions.Invoking(() => P.DateTimeRange.Between(later, earlier)).Should().Throw<ArgumentException>();
            new Period(new FhirDateTime("2026-03-16"), new FhirDateTime("2026-03-14"))
                .TryGetRange(TimeZoneInfo.Utc, out _).Should().BeFalse();
        }

        [TestMethod]
        public void ComparisonsRejectNull()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            FluentActions.Invoking(() => day.Overlaps(null!)).Should().Throw<ArgumentNullException>();
            FluentActions.Invoking(() => day.Covers(null!)).Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void BetweenTakesOuterBoundsAndCoarserPrecision()
        {
            var range = P.DateTimeRange.Between(
                P.DateTime.Parse("2026-01-01T00:00:00Z").GetRange(TimeZoneInfo.Utc),
                P.Date.Parse("2026-12").GetRange(TimeZoneInfo.Utc));

            range.Start.Should().Be(utc(2026, 1, 1));
            range.End.Should().Be(utc(2027, 1, 1));
            range.Precision.Should().Be(P.DateTimePrecision.Month);
            range.OriginalValue.Should().BeNull();
        }

        [TestMethod]
        public void EqualityIgnoresPrecision()
        {
            var end = P.DateTime.Parse("2024-12-31T23:59:59.999Z").GetRange(TimeZoneInfo.Utc);
            var byYear = P.DateTimeRange.Between(P.Date.Parse("2024").GetRange(TimeZoneInfo.Utc), end);
            var byDay = P.DateTimeRange.Between(P.Date.Parse("2024-01-01").GetRange(TimeZoneInfo.Utc), end);

            byYear.Precision.Should().NotBe(byDay.Precision);
            byYear.Should().Be(byDay);
            byYear.GetHashCode().Should().Be(byDay.GetHashCode());
        }

        [TestMethod]
        public void BetweenKeepsThePrecisionOfEachSide()
        {
            var end = P.DateTime.Parse("2024-12-31T23:59:59.999Z").GetRange(TimeZoneInfo.Utc);
            var byYear = P.DateTimeRange.Between(P.Date.Parse("2024").GetRange(TimeZoneInfo.Utc), end);
            var byDay = P.DateTimeRange.Between(P.Date.Parse("2024-01-01").GetRange(TimeZoneInfo.Utc), end);

            byYear.StartPrecision.Should().Be(P.DateTimePrecision.Year);
            byYear.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            byYear.Precision.Should().Be(P.DateTimePrecision.Year);

            byDay.StartPrecision.Should().Be(P.DateTimePrecision.Day);
            byDay.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            byDay.Precision.Should().Be(P.DateTimePrecision.Day);
        }

        [TestMethod]
        public void BetweenLeavesThePrecisionOfAMissingSideNull()
        {
            var input = P.DateTimeRange.Between(
                P.Date.Parse("2024").GetRange(TimeZoneInfo.Utc),
                P.DateTime.Parse("2024-12-31T23:59:59.999Z").GetRange(TimeZoneInfo.Utc));

            var openEnd = P.DateTimeRange.Between(input, null);
            openEnd.StartPrecision.Should().Be(P.DateTimePrecision.Year);
            openEnd.EndPrecision.Should().BeNull();
            openEnd.Precision.Should().Be(P.DateTimePrecision.Year);

            var openStart = P.DateTimeRange.Between(null, input);
            openStart.StartPrecision.Should().BeNull();
            openStart.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            openStart.Precision.Should().Be(P.DateTimePrecision.Fraction);
        }

        [TestMethod]
        public void TryBetweenKeepsThePrecisionOfEachSide()
        {
            var start = P.Date.Parse("2024-01-01").GetRange(TimeZoneInfo.Utc);
            var end = P.DateTime.Parse("2024-12-31T23:59:59.999Z").GetRange(TimeZoneInfo.Utc);

            P.DateTimeRange.TryBetween(start, end, out var range).Should().BeTrue();
            range!.StartPrecision.Should().Be(P.DateTimePrecision.Day);
            range.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            range.Precision.Should().Be(P.DateTimePrecision.Day);

            P.DateTimeRange.TryBetween(null, end, out range).Should().BeTrue();
            range!.StartPrecision.Should().BeNull();
            range.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            range.Precision.Should().Be(P.DateTimePrecision.Fraction);
        }

        [TestMethod]
        public void BetweenWithoutAValueOnEitherSideHasNoSidePrecision()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            var openStart = P.DateTimeRange.Between(null, day);

            // The start argument is given, but has no precision on the side that is used.
            var reopened = P.DateTimeRange.Between(openStart, P.DateTime.Parse("2026-03-15T10:00:00Z").GetRange(TimeZoneInfo.Utc));
            reopened.StartPrecision.Should().BeNull();
            reopened.EndPrecision.Should().Be(P.DateTimePrecision.Second);
            reopened.Precision.Should().Be(P.DateTimePrecision.Second);

            // Neither side has a precision; Precision is then that of the argument.
            var everything = P.DateTimeRange.Between(openStart, null);
            everything.StartPrecision.Should().BeNull();
            everything.EndPrecision.Should().BeNull();
            everything.Precision.Should().Be(P.DateTimePrecision.Day);
        }

        [TestMethod]
        public void ConstructorGivesItsPrecisionToEachBoundThatIsGiven()
        {
            var bounded = new P.DateTimeRange(P.DateTimePrecision.Day, utc(2026, 1, 1), utc(2026, 1, 2));
            bounded.StartPrecision.Should().Be(P.DateTimePrecision.Day);
            bounded.EndPrecision.Should().Be(P.DateTimePrecision.Day);

            var fromStart = new P.DateTimeRange(P.DateTimePrecision.Fraction, utc(2026, 1, 1), null);
            fromStart.StartPrecision.Should().Be(P.DateTimePrecision.Fraction);
            fromStart.EndPrecision.Should().BeNull();
            fromStart.Precision.Should().Be(P.DateTimePrecision.Fraction);

            var untilEnd = new P.DateTimeRange(P.DateTimePrecision.Fraction, null, utc(2026, 1, 2));
            untilEnd.StartPrecision.Should().BeNull();
            untilEnd.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            untilEnd.Precision.Should().Be(P.DateTimePrecision.Fraction);

            var everything = new P.DateTimeRange(P.DateTimePrecision.Year, null, null);
            everything.StartPrecision.Should().BeNull();
            everything.EndPrecision.Should().BeNull();
            everything.Precision.Should().Be(P.DateTimePrecision.Year);
        }

        [TestMethod]
        public void RangeOfASingleValueHasItsPrecisionOnBothSides()
        {
            var month = P.Date.Parse("2026-03").GetRange(TimeZoneInfo.Utc);
            month.StartPrecision.Should().Be(P.DateTimePrecision.Month);
            month.EndPrecision.Should().Be(P.DateTimePrecision.Month);
            month.Precision.Should().Be(P.DateTimePrecision.Month);

            var minute = P.DateTime.Parse("2026-03-15T10:00").GetRange(TimeSpan.FromHours(2));
            minute.StartPrecision.Should().Be(P.DateTimePrecision.Minute);
            minute.EndPrecision.Should().Be(P.DateTimePrecision.Minute);
            minute.Precision.Should().Be(P.DateTimePrecision.Minute);

            P.DateTime.Parse("2026-03-15T10:00:00.000Z").TryGetRange(out var fraction).Should().BeTrue();
            fraction!.StartPrecision.Should().Be(P.DateTimePrecision.Fraction);
            fraction.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            fraction.Precision.Should().Be(P.DateTimePrecision.Fraction);
        }

        [TestMethod]
        public void BoundBeyondTheCalendarKeepsItsPrecision()
        {
            var lastDay = P.Date.Parse("9999-12-31").GetRange(TimeZoneInfo.Utc);
            lastDay.End.Should().BeNull();
            lastDay.EndPrecision.Should().Be(P.DateTimePrecision.Day);
            lastDay.StartPrecision.Should().Be(P.DateTimePrecision.Day);

            var firstDay = P.Date.Parse("0001-01-01").GetRange(TimeSpan.FromHours(1));
            firstDay.Start.Should().BeNull();
            firstDay.StartPrecision.Should().Be(P.DateTimePrecision.Day);
            firstDay.EndPrecision.Should().Be(P.DateTimePrecision.Day);
        }

        [TestMethod]
        public void PeriodKeepsThePrecisionOfEachBound()
        {
            var period = new Period { Start = "2024-01-01", End = "2024-12-31T23:59:59.999Z" };

            period.TryGetRange(TimeZoneInfo.Utc, out var range).Should().BeTrue();
            range!.StartPrecision.Should().Be(P.DateTimePrecision.Day);
            range.EndPrecision.Should().Be(P.DateTimePrecision.Fraction);
            range.Precision.Should().Be(P.DateTimePrecision.Day);
        }

        [TestMethod]
        public void BetweenHandlesOpenSides()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);

            var openStart = P.DateTimeRange.Between(null, day);
            openStart.Start.Should().BeNull();
            openStart.End.Should().Be(utc(2026, 3, 16));

            var reopened = P.DateTimeRange.Between(openStart, day);
            reopened.Start.Should().BeNull();
            reopened.End.Should().Be(utc(2026, 3, 16));

            var openEnd = P.DateTimeRange.Between(day, null);
            openEnd.Start.Should().Be(utc(2026, 3, 15));
            openEnd.End.Should().BeNull();

            var everything = P.DateTimeRange.Between(openStart, null);
            everything.Start.Should().BeNull();
            everything.End.Should().BeNull();
            FluentActions.Invoking(() => P.DateTimeRange.Between(null, null)).Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void TryBetweenFailsForAReversedPairOrTwoNullArguments()
        {
            var earlier = P.Date.Parse("2026-03-14").GetRange(TimeZoneInfo.Utc);
            var later = P.Date.Parse("2026-03-16").GetRange(TimeZoneInfo.Utc);

            P.DateTimeRange.TryBetween(later, earlier, out var range).Should().BeFalse();
            range.Should().BeNull();
            P.DateTimeRange.TryBetween(null, null, out range).Should().BeFalse();
            range.Should().BeNull();

            P.DateTimeRange.TryBetween(earlier, later, out range).Should().BeTrue();
            range.Should().Be(P.DateTimeRange.Between(earlier, later));
            range!.Precision.Should().Be(P.DateTimePrecision.Day);

            P.DateTimeRange.TryBetween(null, later, out range).Should().BeTrue();
            range!.Start.Should().BeNull();
            range.End.Should().Be(utc(2026, 3, 17));
        }

        [TestMethod]
        public void TryBetweenAcceptsAdjacentRangesAndRejectsThemReversed()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            var nextDay = P.Date.Parse("2026-03-16").GetRange(TimeZoneInfo.Utc);

            P.DateTimeRange.TryBetween(day, nextDay, out var range).Should().BeTrue();
            range!.Start.Should().Be(utc(2026, 3, 15));
            range.End.Should().Be(utc(2026, 3, 17));

            // The end is exclusive, so a pair whose end lies at the start would be an empty range, and is rejected
            // like one whose end lies before the start.
            P.DateTimeRange.TryBetween(nextDay, day, out _).Should().BeFalse();
        }

        [TestMethod]
        public void BoundsOffTheCalendarGiveTheUnboundedRangeAndAreStillOrdered()
        {
            // Both bounds fall outside what DateTimeOffset holds, so neither side is bounded, but the pair is still
            // ordered: reversed, it is rejected like any other.
            var firstDay = P.Date.Parse("0001-01-01").GetRange(TimeSpan.FromHours(1));
            var lastDay = P.Date.Parse("9999-12-31").GetRange(TimeZoneInfo.Utc);

            P.DateTimeRange.TryBetween(firstDay, lastDay, out var everything).Should().BeTrue();
            everything!.Start.Should().BeNull();
            everything.End.Should().BeNull();
            P.DateTimeRange.Between(firstDay, lastDay).Should().Be(everything);

            P.DateTimeRange.TryBetween(lastDay, firstDay, out _).Should().BeFalse();
            FluentActions.Invoking(() => P.DateTimeRange.Between(lastDay, firstDay)).Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void ConstructorBuildsARangeFromInstants()
        {
            var range = new P.DateTimeRange(P.DateTimePrecision.Day, utc(2026, 1, 1), utc(2026, 1, 2));

            range.Start.Should().Be(utc(2026, 1, 1));
            range.End.Should().Be(utc(2026, 1, 2));
            range.Precision.Should().Be(P.DateTimePrecision.Day);
            range.OriginalValue.Should().BeNull();
            range.Should().Be(P.Date.Parse("2026-01-01").GetRange(TimeZoneInfo.Utc));

            var fromStart = new P.DateTimeRange(P.DateTimePrecision.Fraction, utc(2026, 1, 1), null);
            fromStart.End.Should().BeNull();
            fromStart.Contains(DateTimeOffset.MaxValue).Should().BeTrue();

            var untilEnd = new P.DateTimeRange(P.DateTimePrecision.Fraction, null, utc(2026, 1, 2));
            untilEnd.Start.Should().BeNull();
            untilEnd.Contains(DateTimeOffset.MinValue).Should().BeTrue();

            var everything = new P.DateTimeRange(P.DateTimePrecision.Year, null, null);
            everything.Start.Should().BeNull();
            everything.End.Should().BeNull();
        }

        [TestMethod]
        public void ConstructorRejectsAnEmptyRange()
        {
            FluentActions.Invoking(() => new P.DateTimeRange(P.DateTimePrecision.Day, utc(2026, 1, 2), utc(2026, 1, 1)))
                .Should().Throw<ArgumentException>()
                .WithMessage("The end of the range (2026-01-01T00:00:00.0000000+00:00) must lie after its start (2026-01-02T00:00:00.0000000+00:00).*")
                .And.ParamName.Should().Be("end");
            FluentActions.Invoking(() => new P.DateTimeRange(P.DateTimePrecision.Day, utc(2026, 1, 1), utc(2026, 1, 1)))
                .Should().Throw<ArgumentException>()
                .WithMessage("The end of the range (2026-01-01T00:00:00.0000000+00:00) must lie after its start (2026-01-01T00:00:00.0000000+00:00).*");
        }

        [TestMethod]
        public void BetweenNamesBothBoundsWhenTheEndLiesAtOrBeforeTheStart()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            var nextDay = P.Date.Parse("2026-03-16").GetRange(TimeZoneInfo.Utc);

            FluentActions.Invoking(() => P.DateTimeRange.Between(nextDay, day))
                .Should().Throw<ArgumentException>()
                .WithMessage("The end of the range (2026-03-16T00:00:00.0000000+00:00) lies at or before its start (2026-03-16T00:00:00.0000000+00:00).*")
                .And.ParamName.Should().Be("end");
        }

        [TestMethod]
        public void ClampedBoundsStandInForUnboundedSides()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            day.StartOrMinValue.Should().Be(utc(2026, 3, 15));
            day.EndOrMaxValue.Should().Be(utc(2026, 3, 16));

            var untilDay = P.DateTimeRange.Between(null, day);
            untilDay.StartOrMinValue.Should().Be(DateTimeOffset.MinValue);
            untilDay.EndOrMaxValue.Should().Be(utc(2026, 3, 16));

            var fromDay = P.DateTimeRange.Between(day, null);
            fromDay.StartOrMinValue.Should().Be(utc(2026, 3, 15));
            fromDay.EndOrMaxValue.Should().Be(DateTimeOffset.MaxValue);

            P.Date.Parse("9999-12-31").GetRange(TimeZoneInfo.Utc).EndOrMaxValue.Should().Be(DateTimeOffset.MaxValue);
            P.Date.Parse("0001-01-01").GetRange(TimeSpan.FromHours(1)).StartOrMinValue.Should().Be(DateTimeOffset.MinValue);
        }

        [TestMethod]
        public void LastInstantIsOneTickBeforeTheEnd()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            day.LastInstant.Should().Be(utc(2026, 3, 16).AddTicks(-1));
            day.Contains(day.LastInstant!.Value).Should().BeTrue();
            day.Contains(day.LastInstant.Value.AddTicks(1)).Should().BeFalse();

            P.DateTime.Parse("2026-01-01T00:00:00.000Z").GetRange(TimeZoneInfo.Utc).LastInstant
                .Should().Be(utc(2026, 1, 1).AddMilliseconds(1).AddTicks(-1));

            P.DateTimeRange.Between(day, null).LastInstant.Should().BeNull();
            P.Date.Parse("9999-12-31").GetRange(TimeZoneInfo.Utc).LastInstant.Should().BeNull();
        }

        [TestMethod]
        public void LastInstantIsNullWhenNoInstantLiesBeforeTheEnd()
        {
            // A range that ends at the calendar's first instant covers no representable instant, so it has no last one.
            new P.DateTimeRange(P.DateTimePrecision.Day, null, DateTimeOffset.MinValue).LastInstant.Should().BeNull();
            P.DateTime.Parse("0001-01-01T00").GetRange(TimeSpan.FromHours(1)).LastInstant.Should().BeNull();

            // An end whose clock time is the calendar's first instant, behind UTC, has a positive UtcTicks but no clock time before it.
            new P.DateTimeRange(P.DateTimePrecision.Day, null, new DateTimeOffset(System.DateTime.MinValue, TimeSpan.FromHours(-5))).LastInstant.Should().BeNull();
            // An end at the UTC minimum, ahead of UTC, has a positive clock time but no instant before it.
            new P.DateTimeRange(P.DateTimePrecision.Day, null, new DateTimeOffset(System.DateTime.MinValue.AddHours(1), TimeSpan.FromHours(1))).LastInstant.Should().BeNull();
        }

        [TestMethod]
        public void LastInstantKeepsTheOffsetOfTheEnd()
        {
            // 02:30 does not exist in Amsterdam on 2026-03-29, so the range is widened and ends at a different offset
            // than it starts; the last instant carries the offset of the end.
            var range = P.DateTime.Parse("2026-03-29T02:30").GetRange(amsterdam());

            range.LastInstant.Should().Be(range.End!.Value.AddTicks(-1));
            range.LastInstant!.Value.Offset.Should().Be(TimeSpan.FromHours(1));
        }

        [TestMethod]
        public void ContainsIsHalfOpen()
        {
            var r = range(utc(2026, 1, 1), utc(2026, 1, 2));
            r.Contains(utc(2026, 1, 1)).Should().BeTrue();
            r.Contains(utc(2026, 1, 2).AddTicks(-1)).Should().BeTrue();
            r.Contains(utc(2026, 1, 2)).Should().BeFalse();
            r.Contains(utc(2025, 12, 31)).Should().BeFalse();

            range(null, utc(2026, 1, 2)).Contains(DateTimeOffset.MinValue).Should().BeTrue();
            range(utc(2026, 1, 1), null).Contains(DateTimeOffset.MaxValue).Should().BeTrue();
        }

        [TestMethod]
        public void OverlapsAndCovers()
        {
            var jan = range(utc(2026, 1, 1), utc(2026, 2, 1));
            var feb = range(utc(2026, 2, 1), utc(2026, 3, 1));
            var midJanToMidFeb = range(utc(2026, 1, 15), utc(2026, 2, 15));
            var untilFeb = range(null, utc(2026, 2, 1));
            var fromJan = range(utc(2026, 1, 1), null);

            jan.Overlaps(feb).Should().BeFalse(); // adjacent half-open ranges share no instant
            jan.Overlaps(midJanToMidFeb).Should().BeTrue();
            untilFeb.Overlaps(feb).Should().BeFalse();
            fromJan.Overlaps(untilFeb).Should().BeTrue();

            fromJan.Covers(feb).Should().BeTrue();
            jan.Covers(midJanToMidFeb).Should().BeFalse();
            jan.Covers(untilFeb).Should().BeFalse(); // an unbounded side is never covered by a bounded one
            untilFeb.Covers(jan).Should().BeTrue();
            jan.Covers(jan).Should().BeTrue();
        }

        [TestMethod]
        public void EqualityIgnoresOriginalValue()
        {
            var a = P.DateTime.Parse("2026-01-01T00:00:00Z").GetRange(TimeZoneInfo.Utc);
            var b = P.DateTime.Parse("2026-01-01T01:00:00+01:00").GetRange(TimeZoneInfo.Utc);

            a.Should().Be(b);
            (a == b).Should().BeTrue();
            (a != b).Should().BeFalse();
            (a == null).Should().BeFalse();
            ((P.DateTimeRange?)null == null).Should().BeTrue();
            a!.GetHashCode().Should().Be(b.GetHashCode());
            a.Should().NotBe(P.DateTime.Parse("2026-01-01T00:00Z").GetRange(TimeZoneInfo.Utc));
        }

        [TestMethod]
        public void ToStringMarksOpenSides()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);

            day.ToString().Should().Be("[2026-03-15T00:00:00.0000000+00:00, 2026-03-16T00:00:00.0000000+00:00)");
            P.DateTimeRange.Between(null, day).ToString().Should().Be("(-∞, 2026-03-16T00:00:00.0000000+00:00)");
            P.DateTimeRange.Between(day, null).ToString().Should().Be("[2026-03-15T00:00:00.0000000+00:00, +∞)");
        }

        [TestMethod]
        public void PeriodWithMissingEndIsOpen()
        {
            var period = new Period(new FhirDateTime("2026-03-15"), null);

            period.TryGetRange(TimeZoneInfo.Utc, out var range).Should().BeTrue();
            range!.Start.Should().Be(utc(2026, 3, 15));
            range.End.Should().BeNull();

            period.TryGetRange(out _).Should().BeFalse(); // a date has no offset
            new Period().TryGetRange(TimeZoneInfo.Utc, out _).Should().BeFalse();
        }

        [TestMethod]
        public void PeriodWithOnlyEndIsOpenAtStart()
        {
            var period = new Period(null, new FhirDateTime("2026-03-15T10:00:00Z"));

            period.TryGetRange(out var range).Should().BeTrue();
            range!.Start.Should().BeNull();
            range.End.Should().Be(utc(2026, 3, 15, 10).AddSeconds(1));
        }

        [TestMethod]
        public void BoundsBeyondTheCalendarAreUnbounded()
        {
            P.DateTime.Parse("9999-12-31T23:59:59Z").TryGetRange(out var last).Should().BeTrue();
            last!.Start.Should().Be(new DateTimeOffset(9999, 12, 31, 23, 59, 59, TimeSpan.Zero));
            last.End.Should().BeNull();
            last.Contains(DateTimeOffset.MaxValue).Should().BeTrue();

            var lastDay = P.Date.Parse("9999-12-31").GetRange(TimeSpan.FromHours(-5));
            lastDay.End.Should().BeNull();

            var first = P.Date.Parse("0001-01-01").GetRange(TimeSpan.FromHours(1));
            first.Start.Should().BeNull();
            first.End.Should().Be(new DateTimeOffset(1, 1, 2, 0, 0, 0, TimeSpan.FromHours(1)));
        }

        [TestMethod]
        public void ProbesAreClampedAtTheCalendarLimits()
        {
            var first = P.Date.Parse("0001-01-01").GetRange(TimeZoneInfo.Utc);
            first.Start.Should().Be(DateTimeOffset.MinValue);
            first.End.Should().Be(new DateTimeOffset(1, 1, 2, 0, 0, 0, TimeSpan.Zero));

            var almostLast = P.Date.Parse("9999-12-30").GetRange(TimeZoneInfo.Utc);
            almostLast.End.Should().Be(new DateTimeOffset(9999, 12, 31, 0, 0, 0, TimeSpan.Zero));

            P.Date.Parse("9999-12-31").GetRange(TimeZoneInfo.Utc).End.Should().BeNull();
        }

        [TestMethod]
        public void PeriodAtTheUpperLimitHasAnUnboundedEnd()
        {
            new Period { Start = "2026-01-01T00:00:00Z", End = "9999-12-31T23:59:59Z" }
                .TryGetRange(out var range).Should().BeTrue();
            range!.End.Should().BeNull();
        }

        [TestMethod]
        public void PeriodWithANonStringBoundFails()
        {
            var period = new Period { StartElement = new FhirDateTime { JsonValue = 123 } };
            period.TryGetRange(out var range).Should().BeFalse();
            range.Should().BeNull();
            period.TryGetRange(TimeZoneInfo.Utc, out range).Should().BeFalse();
        }

        [TestMethod]
        public void BothBoundsBeyondTheCalendarGiveTheUnboundedRange()
        {
            foreach (var (value, offset) in new[] { ("0001-01-01T00:00:00", 2), ("9999-12-31T20:00:00", -5), ("9999-12-31T23", -5) })
            {
                var range = P.DateTime.Parse(value).GetRange(TimeSpan.FromHours(offset));
                range.Start.Should().BeNull();
                range.End.Should().BeNull();
                range.Contains(DateTimeOffset.MaxValue).Should().BeTrue();
            }

            var plus2 = TimeZoneInfo.CreateCustomTimeZone("plus2", TimeSpan.FromHours(2), "plus2", "plus2");
            P.DateTime.Parse("0001-01-01T00:00:00").GetRange(plus2).Start.Should().BeNull();
        }

        [TestMethod]
        public void PeriodWhoseOnlyBoundIsBeyondTheCalendarIsUnbounded()
        {
            new Period { End = "9999-12-31" }.TryGetRange(TimeZoneInfo.Utc, out var range).Should().BeTrue();
            range!.Start.Should().BeNull();
            range.End.Should().BeNull();

            var plus2 = TimeZoneInfo.CreateCustomTimeZone("plus2", TimeSpan.FromHours(2), "plus2", "plus2");
            new Period { Start = "0001-01-01", End = "9999-12-31" }.TryGetRange(plus2, out range).Should().BeTrue();
            range!.Start.Should().BeNull();
        }

        [TestMethod]
        public void RangeInAnyZoneSpansFromTheEarliestToTheLatestZone()
        {
            var range = P.DateTime.Parse("2014-01-01T08:05").GetRangeInAnyZone();
            range.Start.Should().Be(DateTimeOffset.Parse("2014-01-01T08:05:00+14:00"));
            range.Start!.Value.Offset.Should().Be(P.DateTimeRange.EarliestZoneOffset);
            range.End.Should().Be(DateTimeOffset.Parse("2014-01-01T08:06:00-12:00"));
            range.End!.Value.Offset.Should().Be(P.DateTimeRange.LatestZoneOffset);
            range.Precision.Should().Be(P.DateTimePrecision.Minute);
            range.OriginalValue.Should().Be("2014-01-01T08:05");

            // A value with an offset covers only its own range.
            P.DateTime.Parse("2014-01-01T08:05+02:00").GetRangeInAnyZone()
                .Should().Be(P.DateTime.Parse("2014-01-01T08:05+02:00").GetRange(TimeZoneInfo.Utc));

            // The range respects the fraction digits: .5 spans 100 ms.
            P.DateTime.Parse("2014-01-01T08:05:30.5Z").GetRangeInAnyZone().End
                .Should().Be(DateTimeOffset.Parse("2014-01-01T08:05:30.6Z"));

            var day = P.Date.Parse("2014-01-01").GetRangeInAnyZone();
            day.Start.Should().Be(DateTimeOffset.Parse("2014-01-01T00:00:00+14:00"));
            day.End.Should().Be(DateTimeOffset.Parse("2014-01-02T00:00:00-12:00"));

            // A side beyond the calendar is unbounded.
            P.Date.Parse("0001-01-01").GetRangeInAnyZone().Start.Should().BeNull();
            P.Date.Parse("9999-12-31").GetRangeInAnyZone().End.Should().BeNull();
        }

        [TestMethod]
        public void StartOrEarliestAndLastInstantOrLatestKeepTheOffset()
        {
            var day = P.Date.Parse("2026-03-15").GetRange(TimeZoneInfo.Utc);
            day.StartOrEarliest(TimeSpan.FromHours(5)).Should().Be(utc(2026, 3, 15));
            day.LastInstantOrLatest(TimeSpan.FromHours(5)).Should().Be(day.LastInstant!.Value);

            var unbounded = new P.DateTimeRange(P.DateTimePrecision.Day, null, null);

            // Behind UTC, the earliest instant is the calendar's first wall-clock time; ahead of UTC, it is the UTC minimum.
            unbounded.StartOrEarliest(TimeSpan.FromHours(-5)).Should().Be(new DateTimeOffset(System.DateTime.MinValue, TimeSpan.FromHours(-5)));
            unbounded.StartOrEarliest(TimeSpan.FromHours(5)).Should().Be(DateTimeOffset.MinValue);
            unbounded.StartOrEarliest(TimeSpan.FromHours(5)).Offset.Should().Be(TimeSpan.FromHours(5));
            unbounded.StartOrEarliest(TimeSpan.Zero).Should().Be(DateTimeOffset.MinValue);

            // Ahead of UTC, the latest instant is the calendar's last wall-clock time; behind UTC, it is the UTC maximum.
            unbounded.LastInstantOrLatest(TimeSpan.FromHours(5)).Should().Be(new DateTimeOffset(System.DateTime.MaxValue, TimeSpan.FromHours(5)));
            unbounded.LastInstantOrLatest(TimeSpan.FromHours(-5)).Should().Be(DateTimeOffset.MaxValue);
            unbounded.LastInstantOrLatest(TimeSpan.FromHours(-5)).Offset.Should().Be(TimeSpan.FromHours(-5));
            unbounded.LastInstantOrLatest(TimeSpan.Zero).Should().Be(DateTimeOffset.MaxValue);

            // A range that ends at the calendar's first instant has no last instant at all.
            var act = () => new P.DateTimeRange(P.DateTimePrecision.Day, null, DateTimeOffset.MinValue).LastInstantOrLatest(TimeSpan.Zero);
            act.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        [DataRow("2014", P.DateTimePrecision.Fraction, "2014-01-01T00:00:00.000+14:00", "2014-12-31T23:59:59.999-12:00")]
        [DataRow("2014-02", P.DateTimePrecision.Day, "2014-02-01", "2014-02-28")]
        [DataRow("2020-02", P.DateTimePrecision.Day, "2020-02-01", "2020-02-29")]
        [DataRow("2014-01-15", P.DateTimePrecision.Month, "2014-01", "2014-01")]
        [DataRow("2014-01-01T08:05+08:00", P.DateTimePrecision.Day, "2014-01-01", "2014-01-01")]
        [DataRow("2014-01-01T08:05Z", P.DateTimePrecision.Second, "2014-01-01T08:05:00Z", "2014-01-01T08:05:59Z")]
        [DataRow("2014-01-01T08:05", P.DateTimePrecision.Minute, "2014-01-01T08:05+14:00", "2014-01-01T08:05-12:00")]
        [DataRow("2014-01-01T08:05", P.DateTimePrecision.Hour, "2014-01-01T08+14:00", "2014-01-01T08-12:00")]
        [DataRow("2014-01-01", P.DateTimePrecision.Hour, "2014-01-01T00+14:00", "2014-01-01T23-12:00")]
        [DataRow("2014-01-01T08", P.DateTimePrecision.Fraction, "2014-01-01T08:00:00.000+14:00", "2014-01-01T08:00:59.999-12:00")]
        [DataRow("2014-01-01T08:05:30.5Z", P.DateTimePrecision.Fraction, "2014-01-01T08:05:30.500Z", "2014-01-01T08:05:30.599Z")]
        [DataRow("2014-01-01T08:05:30.12345+01:00", P.DateTimePrecision.Fraction, "2014-01-01T08:05:30.123+01:00", "2014-01-01T08:05:30.123+01:00")]
        [DataRow("9999-12-31T13:00", P.DateTimePrecision.Fraction, "9999-12-31T13:00:00.000+14:00", "9999-12-31T23:59:59.999+00:00")]
        [DataRow("0001-01-01T05:00", P.DateTimePrecision.Fraction, "0001-01-01T00:00:00.000+00:00", "0001-01-01T05:00:59.999-12:00")]
        [DataRow("9999-12-31T18:59-05:00", P.DateTimePrecision.Fraction, "9999-12-31T18:59:00.000-05:00", "9999-12-31T18:59:59.999-05:00")]
        public void DateTimeBoundaries(string value, P.DateTimePrecision precision, string low, string high)
        {
            var dt = P.DateTime.Parse(value);
            dt.LowBoundary(precision).ToString().Should().Be(low);
            dt.HighBoundary(precision).ToString().Should().Be(high);
            dt.LowBoundary(precision).Precision.Should().Be(precision);
        }

        [TestMethod]
        public void DateBoundaries()
        {
            var date = P.Date.Parse("2014-02");
            date.LowBoundary(P.DateTimePrecision.Day).ToString().Should().Be("2014-02-01");
            date.HighBoundary(P.DateTimePrecision.Day).ToString().Should().Be("2014-02-28");
            date.LowBoundary(P.DateTimePrecision.Fraction).ToString().Should().Be("2014-02-01T00:00:00.000+14:00");
            date.HighBoundary(P.DateTimePrecision.Fraction).ToString().Should().Be("2014-02-28T23:59:59.999-12:00");
            P.Date.Parse("9999-12-31").HighBoundary(P.DateTimePrecision.Fraction).ToString().Should().Be("9999-12-31T23:59:59.999+00:00");
        }

        [TestMethod]
        public void BoundaryRejectsAnUnknownPrecision()
        {
            var act = () => P.DateTime.Parse("2014").LowBoundary((P.DateTimePrecision)99);
            act.Should().Throw<ArgumentOutOfRangeException>();
        }
    }
}
