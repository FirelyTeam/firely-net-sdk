/* 
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.Fhir.ElementModel.Tests
{
    [TestClass]
    public class DateTimeTest
    {
        [TestMethod]
        public void DateTimeConstructor()
        {
            var plusOne = new TimeSpan(1, 0, 0);

            accept("2012", 2012);
            accept("2012Z", 2012, o: TimeSpan.Zero);
            accept("2012-03", 2012, 3);
            accept("2012-03+01:00", 2012, 3, o: plusOne);
            accept("2012-03-04", 2012, 3, 4);
            accept("2012-03-04-01:00", 2012, 3, 4, o: new TimeSpan(-1, 0, 0));
            accept("2012-03-04T12Z", 2012, 3, 4, 12, o: TimeSpan.Zero);
            accept("2012-03-04T12Z", 2012, 3, 4, 12, o: TimeSpan.Zero);
            accept("2012-03-04T12:34Z", 2012, 3, 4, 12, 34, o: TimeSpan.Zero);
            accept("2012-03-04T12:34:35", 2012, 3, 4, 12, 34, 35);
            accept("2012-03-04T12:34:35.2323+01:00", 2012, 3, 4, 12, 34, 35, 232, plusOne);

            reject("2012-03-04T");
            reject("2012-03-04TZ");
            reject("2012-3-4");
            reject("2012-03T12:34");
            reject("2012-03TT");
            reject("20120304");
            reject("2012-45-01");
            reject("2012-03-04T12:34:35+99:00");
            reject("2019-02-29");
            reject("T12:04:45Z");
            reject("12:04:45Z");

            // A trailing line break must not be accepted (see #3659)
            accept("2012-03-04T12:34:35Z", 2012, 3, 4, 12, 34, 35, o: TimeSpan.Zero);
            reject("2012-03-04T12:34:35Z\n");
            reject("2012-03-04\n");
            reject("2012\n");

            static void accept(string testValue, int? y = default, int? mo = default, int? d = default,
                int? h = default, int? m = default, int? s = default, int? ms = default, TimeSpan? o = default)
            {
                Assert.IsTrue(P.DateTime.TryParse(testValue, out P.DateTime parsed), "TryParse");
                Assert.AreEqual(y, parsed.Years, "years");
                Assert.AreEqual(mo, parsed.Months, "months");
                Assert.AreEqual(d, parsed.Days, "days");
                Assert.AreEqual(h, parsed.Hours, "hours");
                Assert.AreEqual(m, parsed.Minutes, "minutes");
                Assert.AreEqual(s, parsed.Seconds, "seconds");
                Assert.AreEqual(ms, parsed.Millis, "millis");
                Assert.AreEqual(o, parsed.Offset, "offset");
                Assert.AreEqual(testValue, parsed.ToString(), "ToString");
            }

            static void reject(string testValue)
            {
                Assert.IsFalse(P.DateTime.TryParse(testValue, out _));
            }
        }


        [TestMethod]
        public void ToDateTimeOffset()
        {
            var plusOne = new TimeSpan(1, 0, 0);
            var plusTwo = new TimeSpan(2, 0, 0);

            var pt = P.DateTime.Parse("2019-07-23T13:45:56");
            var dto = pt.ToDateTimeOffset(plusOne);
            Assert.AreEqual(2019, dto.Year);
            Assert.AreEqual(7, dto.Month);
            Assert.AreEqual(23, dto.Day);
            Assert.AreEqual(13, dto.Hour);
            Assert.AreEqual(45, dto.Minute);
            Assert.AreEqual(56, dto.Second);
            Assert.AreEqual(plusOne, dto.Offset);

            pt = P.DateTime.Parse("2019-07-23T13:45:56.456+02:00");
            dto = pt.ToDateTimeOffset(plusOne);
            Assert.AreEqual(13, dto.Hour);
            Assert.AreEqual(45, dto.Minute);
            Assert.AreEqual(56, dto.Second);
            Assert.AreEqual(456, dto.Millisecond);
            Assert.AreEqual(plusTwo, dto.Offset);

            pt = P.DateTime.Parse("2019-07-23T13+02:00");
            dto = pt.ToDateTimeOffset(plusOne);
            Assert.AreEqual(13, dto.Hour);
            Assert.AreEqual(0, dto.Minute);
            Assert.AreEqual(0, dto.Second);
            Assert.AreEqual(plusTwo, dto.Offset);
        }

        [TestMethod]
        public void GetToday()
        {
            var today = P.DateTime.Today();
            var today2 = DateTimeOffset.Now;   // just don't run this unit test a split second before midnight

            Assert.AreEqual(today2.Year, today.Years);
            Assert.AreEqual(today2.Month, today.Months);
            Assert.AreEqual(today2.Day, today.Days);
            Assert.AreEqual(P.DateTimePrecision.Day, today.Precision);
        }

        [TestMethod]
        public void FromDateTimeOffset()
        {
            var plusOne = new TimeSpan(1, 0, 0);

            var dto = new DateTimeOffset(2019, 7, 23, 13, 45, 56, 567, plusOne);
            var pt = P.DateTime.FromDateTimeOffset(dto);

            Assert.AreEqual(2019, pt.Years);
            Assert.AreEqual(7, pt.Months);
            Assert.AreEqual(23, pt.Days);
            Assert.AreEqual(13, pt.Hours);
            Assert.AreEqual(45, pt.Minutes);
            Assert.AreEqual(56, pt.Seconds);
            Assert.AreEqual(567, pt.Millis);
            Assert.AreEqual(plusOne, pt.Offset);
        }

        [TestMethod]
        public void CanCastDateToDateTime()
        {
            var pdt = P.Date.Parse("2018-04").ToDateTime();
            Assert.AreEqual(P.DateTimePrecision.Month, pdt.Precision);
            Assert.AreEqual(2018, pdt.Years);
            Assert.AreEqual(4, pdt.Months);
            Assert.AreEqual("2018-04", pdt.ToString());
        }

        [TestMethod]
        [DataRow("2001")]
        [DataRow("2001-04")]
        [DataRow("2001-04-06")]
        [DataRow("2001-04-06+01:30")]
        [DataRow("2001-04-06T13")]
        [DataRow("2001-04-06T13:01")]
        [DataRow("2001-04-06T13:01+02:00")]
        [DataRow("2001-04-06T13:01:02")]
        [DataRow("2001-04-06T13:01:02-04:00")]
        [DataRow("2001-04-06T13:01:02.1234-04:00")]
        [DataRow("2001-04-06T13:01:02.890-04:00")]
        [DataRow("2001-04-06T13:01:02+00:00")]
        [DataRow("2001-04-06T13:01:02Z")]
        public void CanConvertToOriginalString(string format)
        {
            var parsed = P.DateTime.Parse(format);
            parsed.ToString().Should().Be(format);
        }

        [TestMethod]
        [DataRow(P.DateTimePrecision.Year, false, "2001")]
        [DataRow(P.DateTimePrecision.Month, false, "2001-04")]
        [DataRow(P.DateTimePrecision.Day, false, "2001-04-06")]
        [DataRow(P.DateTimePrecision.Day, true, "2001-04-06+01:00")]
        [DataRow(P.DateTimePrecision.Hour, false, "2001-04-06T13")]
        [DataRow(P.DateTimePrecision.Minute, false, "2001-04-06T13:01")]
        [DataRow(P.DateTimePrecision.Second, false, "2001-04-06T13:01:02")]
        [DataRow(P.DateTimePrecision.Second, true, "2001-04-06T13:01:02+01:00")]
        [DataRow(P.DateTimePrecision.Fraction, true, "2001-04-06T13:01:02.89+01:00")]
        public void CanConvertFromDTO(P.DateTimePrecision p, bool hasOffset, string expected)
        {
            CultureInfo current = CultureInfo.CurrentCulture;

            try
            {
                // Use Danish locale, since they use '.' as a time separator
                CultureInfo.CurrentCulture = new CultureInfo("da");

                var dt = new DateTimeOffset(2001, 4, 6, 13, 1, 2, 890, TimeSpan.FromHours(1));
                var parsed = P.DateTime.FromDateTimeOffset(dt, p, hasOffset);
                parsed.ToString().Should().Be(expected);
            }
            finally
            {
                CultureInfo.CurrentCulture = current;
            }

        }


        [TestMethod]
        [DataRow(P.DateTimePrecision.Year, false, "2001-01-01T00:00:00+00:00")]
        [DataRow(P.DateTimePrecision.Month, false, "2001-04-01T00:00:00+00:00")]
        [DataRow(P.DateTimePrecision.Day, false, "2001-04-06T00:00:00+00:00")]
        [DataRow(P.DateTimePrecision.Day, true, "2001-04-06T00:00:00+01:00")]
        [DataRow(P.DateTimePrecision.Hour, false, "2001-04-06T13:00:00+00:00")]
        [DataRow(P.DateTimePrecision.Minute, false, "2001-04-06T13:01:00+00:00")]
        [DataRow(P.DateTimePrecision.Second, false, "2001-04-06T13:01:02+00:00")]
        [DataRow(P.DateTimePrecision.Second, true, "2001-04-06T13:01:02+01:00")]
        [DataRow(P.DateTimePrecision.Fraction, true, "2001-04-06T13:01:02.89+01:00")]
        public void CanRound(P.DateTimePrecision p, bool hasOffset, string expected)
        {
            var dt = new DateTimeOffset(2001, 4, 6, 13, 1, 2, 890, TimeSpan.FromHours(1));
            var rounded = P.DateTime.RoundToPrecision(dt, p, hasOffset);
            P.DateTime.FormatDateTimeOffset(rounded).Should().Be(expected);
        }

        [TestMethod]
        public void RetainsFractions()
        {
            var input = @"2020-04-17T10:24:13.1882432-05:00";
            var datetime = Types.DateTime.Parse(input);
            var offset = datetime.ToDateTimeOffset(TimeSpan.Zero);
            var output = Types.DateTime.FormatDateTimeOffset(offset);

            output.Should().Be(input);
        }

        [TestMethod]
        [DataRow("1973-12-25T00:00:00.000+10:00", 7, "days", "1974-01-01T00:00:00.000+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", 1, "hour", "1973-12-25T01:00:00.000+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", 10, "ms", "1973-12-25T00:00:00.010+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", 0.1, "s", "1973-12-25T00:00:00.100+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", 1.5, "ms", "1973-12-25T00:00:00.001+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", 2.3, "s", "1973-12-25T00:00:02.300+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", -1.5, "s", "1973-12-24T23:59:58.500+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", -0.0019, "s", "1973-12-24T23:59:59.999+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", -1.9, "ms", "1973-12-24T23:59:59.999+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", -1.9, "hours", "1973-12-24T23:00:00.000+10:00")]
        [DataRow("1973-12-25T00:00:00+10:00", 0.5, "s", "1973-12-25T00:00:00+10:00")]
        [DataRow("1973-12-25T00:00:00+10:00", 1.5, "s", "1973-12-25T00:00:01+10:00")]
        [DataRow("1973-12-25T00:00:00+10:00", 500, "ms", "1973-12-25T00:00:00+10:00")]
        [DataRow("1973-12-25T00:00:00+10:00", 1500, "ms", "1973-12-25T00:00:01+10:00")]
        [DataRow("1973-12-25T00:00:00.000+10:00", 1.5, "hours", "1973-12-25T01:00:00.000+10:00")]
        [DataRow("1973-12-25T00:00:00.000", -1, "second", "1973-12-24T23:59:59.000")]
        [DataRow("1973-12-25T00:00:00.000Z", 1, "minute", "1973-12-25T00:01:00.000+00:00")]
        [DataRow("1973-12-25T00:00:00.1", 13, "ms", "1973-12-25T00:00:00.113")]
        [DataRow("2015-02-04T10:00:00.5", 500, "ms", "2015-02-04T10:00:01.0")]
        [DataRow("2015-02-04T10:00:00.1234567", 876, "ms", "2015-02-04T10:00:00.9994567")]
        [DataRow("1973-12-25T00:00:00Z", 1, "s", "1973-12-25T00:00:01+00:00")]
        [DataRow("1973-12-25T00:00:00.123456789+10:00", 1, "s", "1973-12-25T00:00:01.1234568+10:00")]
        [DataRow("2000-01-01T00:00:00Z", 3000000000, "s", "2095-01-24T05:20:00+00:00")]
        [DataRow("1973-12-25T00:00:00.999Z", 1, "ms", "1973-12-25T00:00:01.000+00:00")]
        public void ArithmeticKeepsPrecisionAndOffset(string input, double value, string unit, string expected)
        {
            var result = P.DateTime.Parse(input) + new P.Quantity((decimal)value, unit);
            result.ToString().Should().Be(expected);
        }

        [TestMethod]
        public void SubtractionKeepsPrecisionAndAppliesDecimalSeconds()
        {
            var result = P.DateTime.Parse("1973-12-25T00:00:00.000+10:00") - new P.Quantity(1.5m, "s");
            result.ToString().Should().Be("1973-12-24T23:59:58.500+10:00");
        }

        [TestMethod]
        public void ArithmeticOnConstructedValueOmitsTrailingZeros()
        {
            var dto = new DateTimeOffset(2001, 4, 6, 13, 1, 2, 500, TimeSpan.Zero);
            var result = P.DateTime.FromDateTimeOffset(dto) + new P.Quantity(1m, "s");
            result.ToString().Should().Be("2001-04-06T13:01:03.5+00:00");
        }

        [TestMethod]
        public void ChainedArithmeticOnConstructedValueKeepsFractionPrecision()
        {
            var dto = new DateTimeOffset(2013, 4, 3, 15, 30, 10, TimeSpan.FromHours(1));
            var intermediate = P.DateTime.FromDateTimeOffset(dto) + new P.Quantity(1m, "hour");
            intermediate.ToString().Should().Be("2013-04-03T16:30:10.0+01:00");
            var result = intermediate + new P.Quantity(0.5m, "s");
            result.ToString().Should().Be("2013-04-03T16:30:10.5+01:00");
        }

        [TestMethod]
        public void IsNullWhenInvalid()
        {
            P.DateTime.TryParse("hi", out var parsed).Should().BeFalse();
            parsed.Should().BeNull();
        }

        [TestMethod]
        [DataRow("2020-01-01T13:01:44.5", true)]
        [DataRow("2020-01-01T13:01:44.123+01:00", true)]
        [DataRow("2020-01-01T13:01:44,5", false)]
        [DataRow("2020-01-01T13:01:44,123+01:00", false)]
        [DataRow("2020-01-01T13:01:44:5", false)]
        [DataRow("2020-01-01T13:01:44-5", false)]
        [DataRow("2020-01-01T13:01:44 5", false)]
        [DataRow("2020-01-01T13:01:44x5", false)]
        public void FractionSeparatorMustBeADot(string input, bool valid)
        {
            P.DateTime.TryParse(input, out _).Should().Be(valid);
        }

        [TestMethod]
        [DataRow("2015-02-04T10Z", 1, "hour", "2015-02-04T11+00:00")]
        [DataRow("2015-02-04T10:00Z", 1, "hour", "2015-02-04T11:00+00:00")]
        [DataRow("2015-02-04T10:00Z", -1, "day", "2015-02-03T10:00+00:00")]
        [DataRow("2015-02-04T23:30+02:00", 45, "minutes", "2015-02-05T00:15+02:00")]
        [DataRow("2015-02-04-05:00", 1, "day", "2015-02-05-05:00")]
        [DataRow("2015-02-04T10:00", 1, "hour", "2015-02-04T11:00")]
        [DataRow("2015-02-04T10", 90, "minutes", "2015-02-04T11")]
        [DataRow("2015-02", 1, "month", "2015-03")]
        [DataRow("2015Z", 1, "year", "2016+00:00")]
        [DataRow("2015-12-05:00", 1, "month", "2016-01-05:00")]
        [DataRow("2015-02-04-05:00", 25, "hours", "2015-02-05-05:00")]
        [DataRow("2015-02-04+05:00", -1, "hour", "2015-02-04+05:00")]
        [DataRow("2015-12Z", 1000, "hours", "2016-01+00:00")]
        [DataRow("2015-02-04+14:00", 1440, "minutes", "2015-02-05+14:00")]
        [DataRow("2015-03-31-12:00", -86400, "s", "2015-03-30-12:00")]
        [DataRow("2015-02-04+05:00", 86400000, "ms", "2015-02-05+05:00")]
        [DataRow("2015-02-04T10:00+05:30", -1, "second", "2015-02-04T10:00+05:30")]
        [DataRow("2015-02-04T10:00+05:30", -60, "seconds", "2015-02-04T09:59+05:30")]
        [DataRow("2015-02-04T10:00Z", -1, "ms", "2015-02-04T10:00+00:00")]
        [DataRow("2015-02-04T10-05:00", -1, "minute", "2015-02-04T10-05:00")]
        [DataRow("2015-02-04T10-05:00", -3600, "s", "2015-02-04T09-05:00")]
        [DataRow("2015-02-04T10+05:30", -59, "minutes", "2015-02-04T10+05:30")]
        public void CanAddToPartialDateTime(string input, int value, string unit, string expected)
        {
            var result = P.DateTime.Parse(input) + new P.Quantity(value, unit);
            result.ToString().Should().Be(expected);
        }
    }
}
