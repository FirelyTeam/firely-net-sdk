using FluentAssertions;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Model;
using Hl7.FhirPath;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HL7.FhirPath.Tests
{
    [TestClass]
    public class OperationsTests
    {
        private static IEnumerable<object[]> EmptyCollectionOperatorTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                 {
                     ("({} = {}).empty()", true, false),
                     ("(true > {}).empty()", true, false),
                     ("({} != 'dummy').empty()", true, false),
                 }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> EqualityOperatorTestcases() =>
            new (string expression, bool? expected, bool invalid)[]
                 {
                    ("(@2012 + 1 year) = @2013", true, false),
                    ("(@2012-02 + 1 year) = @2013-02", true, false),
                    ("(@2012-02-13 + 13 month) = @2013-03-13", true, false),
                    ("(@2012 + 1 month) = @2012", true, false),
                    ("(@2012 + 12 month) = @2013", true, false),
                    ("(@2012-02-27 + 5 days) = @2012-03-03", true, false),

                    ("(@2014 + 23 months) = @2015", true, false),
                    ("(@2016 + 365 days) = @2017", true, false),
                    ("(@2016-01 + 29 weeks) = @2016-07", true, false),
                    ("(@2016-01 + 30 weeks) = @2016-08", true, false),
                    ("(@2016-01 + 31 weeks) = @2016-08", true, false),
                    
                    ("(@2012 - 1 year) = @2011", true, false),
                    ("(@2012-02 - 1 year) = @2011-02", true, false),
                    ("(@2012-02-13 - 13 month) = @2011-01-13", true, false),
                    ("(@2012 - 1 month) = @2012", true, false),
                    ("(@2012 - 12 month) = @2011", true, false),
                    ("(@2012-03-03 - 5 days) = @2012-02-27", true, false),

                    ("(@2014 - 23 months) = @2013", true, false),
                    ("(@2016 - 365 days) = @2015", true, false),
                    ("(@2016-07 - 29 weeks) = @2016-01", true, false),
                    ("(@2016-08 - 30 weeks) = @2016-01", true, false),
                    ("(@2016-08 - 31 weeks) = @2016-01", true, false),

                    // FHIRPath 3.1.0, Date/Time Arithmetic: examples from the specification
                    ("(@1973-12-25 + 7 days) = @1974-01-01", true, false),
                    ("(@1973-12-25 + 7.9 days) = @1974-01-01", true, false),
                    ("(@1973-12-25 + 1 week) = @1974-01-01", true, false),
                    ("(@2019-03-01 + 24 months) = @2021-03-01", true, false),
                    ("(@2014 + 24 months) = @2016", true, false),
                    ("(@2014 + 11 months) = @2014", true, false),
                    ("(@2026-02 + 5 weeks) = @2026-03", true, false),
                    ("(@2026-02 + 4 weeks) = @2026-02", true, false),
                    ("(@2014 - 24 months) = @2012", true, false),
                    ("(@2019-03-01 - 24 months) = @2017-03-01", true, false),
                    ("(@2014 - 1 month) = @2014", true, false),
                    ("(@2026-02 - 1 day) = @2026-02", true, false),

                    // Partial dates: weeks are converted to days (7 per week), then to years (365 days)
                    // or months (30 days), ignoring the remainder and the decimal part of the quantity.
                    ("(@2015 + 52 weeks) = @2015", true, false),
                    ("(@2015 + 53 weeks) = @2016", true, false),
                    ("(@2015 - 52 weeks) = @2015", true, false),
                    ("(@2015 - 53 weeks) = @2014", true, false),
                    ("(@2015 + 52.9 weeks) = @2015", true, false),
                    ("(@2015 + 104 weeks) = @2016", true, false),
                    ("(@2026-02 + 4.5 weeks) = @2026-02", true, false),
                    ("(@2026-02 + 29 days) = @2026-02", true, false),
                    ("(@2026-02 + 30 days) = @2026-03", true, false),
                    ("(@2015T + 52 weeks) = @2015T", true, false),
                    ("(@2015T + 53 weeks) = @2016T", true, false),
                    ("(@2016T + 365 days) = @2017T", true, false),
                    ("(@2026-02T + 4 weeks) = @2026-02T", true, false),
                    ("(@2026-02T + 5 weeks) = @2026-03T", true, false),
                    ("(@2026-02T - 1 day) = @2026-02T", true, false),
                    ("(@2015T - 53 weeks) = @2014T", true, false),
                    ("(@2015 + 53 'wk') = @2016", true, false),
                    ("(@2026-02 + 30 'd') = @2026-03", true, false),
                    ("(@2026-12 + 5 weeks) = @2027-01", true, false),
                    ("(@2026-02 + 365 days) = @2027-02", true, false),
                    ("(@2015 - 52.9 weeks) = @2015", true, false),
                    ("(@2026-03 - 4.5 weeks) = @2026-03", true, false),
                    ("(@2012-02-27 + 1.9 weeks) = @2012-03-05", true, false),

                    // Partial dateTimes without a time: time-based quantities are converted to whole days (24 hours), and from there
                    // to months (30 days) or years (365 days), ignoring the remainder.
                    ("(@2015-02-04T + 25 hours) = @2015-02-05T", true, false),
                    ("(@2015-02-04T + 23 hours) = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 23.9 hours) = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 24 'h') = @2015-02-05T", true, false),
                    ("(@2015-02-04T - 1 hour) = @2015-02-04T", true, false),
                    ("(@2015-02-04T - 24 hours) = @2015-02-03T", true, false),
                    ("(@2015-02-04T - 47 hours) = @2015-02-03T", true, false),
                    ("(@2015-02-28T + 24 hours) = @2015-03-01T", true, false),
                    ("(@2015-02-04T + 1439 minutes) = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 1440 minutes) = @2015-02-05T", true, false),
                    ("(@2015-02-04T + 1440 'min') = @2015-02-05T", true, false),
                    ("(@2015-02-04T + 86399 seconds) = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 86399.9999999999999999999999 's') = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 86400 seconds) = @2015-02-05T", true, false),
                    ("(@2015-02-04T + 86400 's') = @2015-02-05T", true, false),
                    ("(@2015-02-04T + 86399999 milliseconds) = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 86400000 milliseconds) = @2015-02-05T", true, false),
                    ("(@2015-02-04T - 86400000 'ms') = @2015-02-03T", true, false),
                    ("(@2015-02T + 1000 hours) = @2015-03T", true, false),
                    ("(@2015-02T + 719 hours) = @2015-02T", true, false),
                    ("(@2015-02T + 720 hours) = @2015-03T", true, false),
                    ("(@2015-02T - 720 hours) = @2015-01T", true, false),
                    ("(@2015-12T + 43200 minutes) = @2016-01T", true, false),
                    ("(@2015-02T + 2592000 seconds) = @2015-03T", true, false),
                    ("(@2016T + 8759 hours) = @2016T", true, false),
                    ("(@2016T + 8760 hours) = @2017T", true, false),
                    ("(@2016T - 8760 hours) = @2015T", true, false),
                    ("(@2016T + 31536000 seconds) = @2017T", true, false),
                    ("(@2016T + 31536000000.0 milliseconds) = @2017T", true, false),
                    ("(@2015-02-04T - 23.9 hours) = @2015-02-04T", true, false),
                    ("(@2015-02-04T + 0.5 's') = @2015-02-04T", true, false),
                    ("(@2015-12-31T + 24 hours) = @2016-01-01T", true, false),
                    ("(@2015-02T - 719 hours) = @2015-02T", true, false),
                    ("(@2015-02T + 2592000000.0 'ms') = @2015-03T", true, false),
                    ("(@2016T - 8759 hours) = @2016T", true, false),

                    // DateTimes with hour, minute or second precision: a more precise quantity is converted to that precision, ignoring the remainder.
                    ("(@2015-02-04T10:00 - 1 second) = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 1 's') = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 0.5 's') = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 59 seconds) = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 59.9999999999999999999999999 's') = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 60 seconds) = @2015-02-04T09:59", true, false),
                    ("(@2015-02-04T10:00 - 90 seconds) = @2015-02-04T09:59", true, false),
                    ("(@2015-02-04T10:00 + 59 seconds) = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 + 60 's') = @2015-02-04T10:01", true, false),
                    ("(@2015-02-04T10:00 + 119.9 's') = @2015-02-04T10:01", true, false),
                    ("(@2015-02-04T10:00 - 1 millisecond) = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 59999 'ms') = @2015-02-04T10:00", true, false),
                    ("(@2015-02-04T10:00 - 60000 'ms') = @2015-02-04T09:59", true, false),
                    ("(@2015-02-04T10:00 + 60000 milliseconds) = @2015-02-04T10:01", true, false),
                    ("(@2015-02-04T10:00 - 1.9 minutes) = @2015-02-04T09:59", true, false),
                    ("(@2015-02-04T10:00 - 1 hour) = @2015-02-04T09:00", true, false),
                    ("(@2015-02-04T10 - 1 minute) = @2015-02-04T10", true, false),
                    ("(@2015-02-04T10 - 59 'min') = @2015-02-04T10", true, false),
                    ("(@2015-02-04T10 - 60 minutes) = @2015-02-04T09", true, false),
                    ("(@2015-02-04T10 - 90 minutes) = @2015-02-04T09", true, false),
                    ("(@2015-02-04T10 + 119 minutes) = @2015-02-04T11", true, false),
                    ("(@2015-02-04T10 - 1 second) = @2015-02-04T10", true, false),
                    ("(@2015-02-04T10 - 3599 seconds) = @2015-02-04T10", true, false),
                    ("(@2015-02-04T10 - 3600 seconds) = @2015-02-04T09", true, false),
                    ("(@2015-02-04T10 + 3600 's') = @2015-02-04T11", true, false),
                    ("(@2015-02-04T10 - 1 'ms') = @2015-02-04T10", true, false),
                    ("(@2015-02-04T10 - 3599999 'ms') = @2015-02-04T10", true, false),
                    ("(@2015-02-04T10 - 3600000 'ms') = @2015-02-04T09", true, false),
                    ("(@2015-02-04T10 - 1.9 hours) = @2015-02-04T09", true, false),
                    ("(@2015-02-04T10:00:00 - 999 'ms') = @2015-02-04T10:00:00", true, false),
                    ("(@2015-02-04T10:00:00 - 1000 'ms') = @2015-02-04T09:59:59", true, false),
                    ("(@2015-02-04T10:00:00 - 0.5 's') = @2015-02-04T10:00:00", true, false),
                    ("(@2015-01-01T00:00 - 1 second) = @2015-01-01T00:00", true, false),
                    ("(@0001-01-01T00:00 - 1 second) = @0001-01-01T00:00", true, false),
                    ("(@2015-01-01T00:00 - 60 seconds) = @2014-12-31T23:59", true, false),

                    ("(@2012-02-13T10:45:31.1 + 30 minutes) = @2012-02-13T11:15:31.1", true, false),
                    ("(@2012-02-13T10:45:31.1 + 25 hours) = @2012-02-14T11:45:31.1", true, false),
                    ("(@2012-02-13T10:45:31.1 + 25 hours + 9 seconds) = @2012-02-14T11:45:40.1", true, false),
                    ("(@2012-02-13T10:45:31.1 + 13 'ms') = @2012-02-13T10:45:31.113", true, false),
                    ("(@2012-02-13T10:45:31.1 + 10 'ms') = @2012-02-13T10:45:31.110", true, false),

                    // https://hl7.org/fhirpath/#time-valued-quantities
                    ("'1 year'.toQuantity() = 1 'a'", null, false),
                    ("'1 day'.toQuantity() = 1 'd'", true, false),
                    ("'1 second'.toQuantity() = 1 's'", true, false),

                    ("'1 year'.toQuantity() ~ 1 'a'", true, false),
                    ("'1 day'.toQuantity() ~ 1 'd'", true, false),
                    ("'1 second'.toQuantity() ~ 1 's'", true, false),

                    ("@2012 = @2012", true, false),
                    ("@2012 = @2013", false, false),
                    ("(@2012-01 = @2012).empty()", true, false),
                    ("@2012-01-01T10:30 = @2012-01-01T10:30", true, false),
                    ("@2012-01-01T10:30 = @2012-01-01T10:31", false, false),
                    ("(@2012-01-01T10:30:31 = @2012-01-01T10:30).empty()", true, false),
                    ("@2012-01-01T10:30:31.0 = @2012-01-01T10:30:31", true, false),
                    ("@2012-01-01T10:30:31.1 = @2012-01-01T10:30:31", false, false)
                 }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> EquivalenceOperatorTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                 {
                    ("@2012 ~ @2012", true, false),
                    ("@2012 ~ @2013", false, false),
                    ("@2012-01 ~ @2012", false, false),
                    ("@2012-01-01T10:30 ~ @2012-01-01T10:30", true, false),
                    ("@2012-01-01T10:30 ~ @2012-01-01T10:31", false, false),
                    ("@2012-01-01T10:30:31 ~ @2012-01-01T10:30", false, false),
                    ("@2012-01-01T10:30:31.0 ~ @2012-01-01T10:30:31", true, false),
                    ("@2012-01-01T10:30:31.1 ~ @2012-01-01T10:30:31", false, false)
                 }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> GreaterThanOperatorTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                 {
                    ("10 > 5", true, false),
                    ("10 > 5.0", true, false),
                    ("'abc' > 'ABC'", true, false),
                    ("8 'm' > 4 'm'", true, false),
                    ("@2018-03-01 > @2018-01-01", true, false),
                    ("(@2018-03 > @2018-03-01).empty()", true, false),
                    ("@2018-03-01T10:30:00 > @2018-03-01T10:00:00", true, false),
                    ("(@2018-03-01T10 > @2018-03-01T10:30).empty()", true, false),
                    ("@2018-03-01T10:30:00 > @2018-03-01T10:30:00.0", false, false),
                    ("@T10:30:00 > @T10:00:00", true, false),
                    ("(@T10 > @T10:30).empty()", true, false),
                    ("@T10:30:00 > @T10:30:00.0", false, false)
                 }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> LessThanOperatorTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                 {
                    ("10 < 5", false, false),
                    ("10 < 5.0", false, false),
                    ("'abc' < 'ABC'", false, false),
                    ("8 'm' < 4 'm'", false, false),
                    ("@2018-03-01 < @2018-01-01", false, false),
                    ("(@2018-03 < @2018-03-01).empty()", true, false),
                    ("@2018-03-01T10:30:00 < @2018-03-01T10:00:00", false, false),
                    ("(@2018-03-01T10 < @2018-03-01T10:30).empty()", true, false),
                    ("@2018-03-01T10:30:00 < @2018-03-01T10:30:00.0", false, false),
                    ("@T10:30:00 < @T10:00:00", false, false),
                    ("(@T10 < @T10:30).empty()", true, false),
                    ("@T10:30:00 < @T10:30:00.0", false, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> LessOrEqualOperatorTestcases() =>
           new (string expression, bool expected, bool invalid)[]
                {
                    ("10 <= 5", false, false),
                    ("10 <= 5.0", false, false),
                    ("'abc' <= 'ABC'", false, false),
                    ("8 'm' <= 4 'm'", false, false),
                    ("@2018-03-01 <= @2018-01-01", false, false),
                    ("(@2018-03 <= @2018-03-01).empty()", true, false),
                    ("@2018-03-01T10:30:00 <= @2018-03-01T10:00:00", false, false),
                    ("(@2018-03-01T10 <= @2018-03-01T10:30).empty()", true, false),
                    ("@2018-03-01T10:30:00 <= @2018-03-01T10:30:00.0", true, false),
                    ("@T10:30:00 <= @T10:00:00", false, false),
                    ("(@T10 <= @T10:30).empty()", true, false),
                    ("@T10:30:00 <= @T10:30:00.0", true, false)
               }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> GreaterOrEqualOperatorTestcases() =>
           new (string expression, bool expected, bool invalid)[]
                {
                    ("10 >= 5", true, false),
                    ("10 >= 5.0", true, false),
                    ("'abc' >= 'ABC'", true, false),
                    ("8 'm' >= 4 'm'", true, false),
                    ("@2018-03-01 >= @2018-01-01", true, false),
                    ("(@2018-03 >= @2018-03-01).empty()", true, false),
                    ("@2018-03-01T10:30:00 >= @2018-03-01T10:00:00", true, false),
                    ("(@2018-03-01T10 >= @2018-03-01T10:30).empty()", true, false),
                    ("@2018-03-01T10:30:00 >= @2018-03-01T10:30:00.0", true, false),
                    ("@T10:30:00 >= @T10:00:00", true, false),
                    ("(@T10 >= @T10:30).empty()", true, false),
                    ("@T10:30:00 >= @T10:30:00.0", true, false)
               }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> IsTypeOperatorTestcases() =>
           new (string expression, bool expected, bool invalid)[]
                {
                    ("10 is Integer", true, false),
                    ("10.2 is Decimal", true, false),
                    ("true is Boolean", true, false),
                    ("false is Boolean", true, false),
                    ("'string' is String", true, false),
                    ("@2021-01-26 is Date", true, false),
                    ("@2021-01-26T13:30 is DateTime", true, false),
                    ("@T14:30:14.559 is Time", true, false),
                    ("4 'kg' is Quantity", true, false),
                    // backwards compatible with previous implementations of FhirPath
                    ("10.is(Integer)", true, false),
                    ("10.2.is(Decimal)", true, false),
                    ("true.is(Boolean)", true, false),
                    ("false.is(Boolean)", true, false),
                    ("'string'.is(String)", true, false),
                    ("@2021-01-26.is(Date)", true, false),
                    ("@2021-01-26T13:30.is(DateTime)", true, false),
                    ("@T14:30:14.559.is(Time)", true, false),
                    ("(4 'kg').is(Quantity)", true, false),
               }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        private static IEnumerable<object[]> AsTypeOperatorTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    ("10 as Integer = 10", true, false),
                    ("{}.empty() as Boolean = true", true, false),
                    ("'abcde'.length() as Integer = 5", true, false),
                    // backwards compatible with previous implementations of FhirPath
                    ("10.as(Integer) = 10", true, false),
                    ("{}.empty().as(Boolean) = true", true, false),
                    ("'abcde'.length().as(Integer) = 5", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        // https://hl7.org/fhirpath/#collections-2
        // The empty cases match the upstream fhir-test-cases testInEmptyValue, testInEmptyBoth and testContainsCollectionEmpty4.
        private static IEnumerable<object[]> MembershipOperatorTestcases() =>
            new (string expression, bool? expected, bool invalid)[]
                {
                    ("1 in (1 | 2)", true, false),
                    ("3 in (1 | 2)", false, false),
                    ("1 in {}", false, false),
                    ("{} in (1 | 2)", null, false),
                    ("{} in {}", null, false),
                    ("(1 | 2) contains 1", true, false),
                    ("(1 | 2) contains 3", false, false),
                    ("{} contains 1", false, false),
                    ("(1 | 2) contains {}", null, false),
                    ("{} contains {}", null, false),
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        // FHIRPath §6.6 (Math): operations that cause arithmetic overflow result in empty ({}) instead of an error.
        // https://github.com/FirelyTeam/firely-net-sdk/issues/3803
        private static IEnumerable<object[]> ArithmeticOverflowTestcases() =>
            new (string expression, bool? expected, bool invalid)[]
                {
                    ("79228162514264337593543950335.0 * 2", null, false),
                    ("-79228162514264337593543950335.0 * 2", null, false),
                    ("79228162514264337593543950335.0 + 1", null, false),
                    ("-79228162514264337593543950335.0 - 1", null, false),
                    ("79228162514264337593543950335.0 / 0.5", null, false),
                    ("79228162514264337593543950335.0 * 1 = 79228162514264337593543950335.0", true, false),
                    ("-79228162514264337593543950335.0 + 1 = -79228162514264337593543950334.0", true, false),
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> AllFunctionTestcases()
        {
            return
                Enumerable.Empty<object[]>()
                .Union(EmptyCollectionOperatorTestcases())
                .Union(MembershipOperatorTestcases())
                .Union(ArithmeticOverflowTestcases())
                .Union(EqualityOperatorTestcases())
                .Union(EquivalenceOperatorTestcases())
                .Union(GreaterThanOperatorTestcases())
                .Union(LessThanOperatorTestcases())
                .Union(LessOrEqualOperatorTestcases())
                .Union(GreaterOrEqualOperatorTestcases())
                .Union(IsTypeOperatorTestcases())
                .Union(AsTypeOperatorTestcases())
                ;
        }

        [TestMethod]
        [DynamicData(nameof(AllFunctionTestcases))]
        public void AssertTestcases(string expression, bool? expected, bool invalid = false)
        {
            ITypedElement dummy = ElementNode.ForPrimitive(true);

            if (invalid)
            {
                Action act = () => dummy.IsBoolean(expression, expected.Value);
                act.Should().Throw<Exception>();
            }
            if (expected is null)
            {
                dummy.Select(expression).Should().BeEmpty();
            }
            else
            {
                dummy.IsBoolean(expression, expected.Value)
                    .Should().BeTrue(because: $"The expression was supposed to result in {expected}.");
            }
        }

        [TestMethod]
        [DataRow("@2015-02-04 + 25 hours")]
        [DataRow("@2015-02 + 1000 hours")]
        public void AddingTimeBasedQuantityToDateIsAnError(string expression)
        {
            var act = () => ElementNode.ForPrimitive(true).Select(expression).ToList();
            act.Should().Throw<InvalidOperationException>().WithMessage("*'hour' is not a valid time-valued unit*");
        }

        [TestMethod]
        [DataRow("@9999-12-31T + 24 hours")]
        [DataRow("@0001-01T - 720 hours")]
        [DataRow("@0001-01-01T00:00 - 60 seconds")]
        [DataRow("@9999-12-31T23 + 60 minutes")]
        [DataRow("@2015-02-04T10:00 + 80000000000000000000000000.0 's'")]
        public void AddingTimeBasedQuantityOutOfRangeIsAnError(string expression)
        {
            var act = () => ElementNode.ForPrimitive(true).Select(expression).ToList();
            act.Should().Throw<Exception>();
        }

        [TestMethod]
        public void MembershipOperatorWithEmptyElement()
        {
            var noGender = new DynamicResource { DynamicTypeName = "Patient" }.ToPocoNode();
            var male = new DynamicResource { DynamicTypeName = "Patient", ["gender"] = new Code("male") }.ToPocoNode();

            noGender.Select("Patient.gender in ('male' | 'female')").Should().BeEmpty();
            noGender.Select("('male' | 'female') contains Patient.gender").Should().BeEmpty();
            male.IsBoolean("Patient.gender in ('male' | 'female')", true).Should().BeTrue();
            male.IsBoolean("('male' | 'female') contains Patient.gender", true).Should().BeTrue();
        }
    }
}
