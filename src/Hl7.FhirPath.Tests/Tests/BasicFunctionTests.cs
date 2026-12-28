/*
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

// To introduce the DSTU2 FHIR specification
//extern alias dstu2;

using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Model;
using Hl7.FhirPath.Functions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.FhirPath.Tests
{
    [TestClass]
    public class BasicFunctionsTest
    {
        private static void isB(string expr, object value = null)
        {
            var dummyOrValue = PocoNode.ForAnyPrimitive(value ?? true);
            var compiler = new FhirPathCompiler();
            var evaluator = compiler.Compile(expr, true);
            Assert.IsTrue(evaluator.IsBoolean(true, dummyOrValue!, new EvaluationContext() { DebugTracer = new DiagnosticsDebugTracer() }));
        }

        private static object scalar(string expr)
        {
            var compiler = new FhirPathCompiler();
            var evaluator = compiler.Compile(expr, true);
            return evaluator.Scalar(null!, new EvaluationContext() { DebugTracer = new DiagnosticsDebugTracer() });
        }

        private static object scalar(PocoNode focus, string expr)
        {
            var compiler = new FhirPathCompiler();
            var evaluator = compiler.Compile(expr, true);
            return evaluator.Scalar(focus, new EvaluationContext() { DebugTracer = new DiagnosticsDebugTracer() });
        }

        [TestMethod]
        public void TestDynaBinding()
        {
#pragma warning disable CS0618 // Type or member is internal
            var input = SourceNode.Node("root",
                    SourceNode.Valued("child", "Hello world!"),
                    SourceNode.Valued("child", "4")).ToTypedElementLegacy();
#pragma warning restore CS0618 // Type or member is internal
            Assert.AreEqual("ello", input.Scalar(@"$this.child[0].substring(1,%context.child[1].toInteger())"));
        }

        [TestMethod]
        public void TestIndexer()
        {
            isB(@"(10 | 20 | 30)[0] = 10");
            isB(@"(10 | 20 | 30)[2] = 30");
            isB(@"(10 | 20 | 30)[3].empty()");
            isB(@"(10 | 20 | 30)[-1].empty()");
            isB(@"(10 | 20 | 30)[-3].empty()");
            isB(@"(10 | 20 | 30)['2147483648'.toLong()].empty()");
            isB(@"(10 | 20 | 30)['-4294967295'.toLong()].empty()");
            isB(@"{}[0].empty()");
        }

        [TestMethod]
        [DataRow("(10 | 20 | 30)['1']")]
        [DataRow("(10 | 20 | 30)[1.5]")]
        [DataRow("(10 | 20 | 30)[(1 | 2)]")]
        public void TestIndexerRequiresSingleInteger(string expr)
        {
            // The spec defines the indexer as [index : Integer]. Unlike the Java reference engine, which
            // converts the index to a string first, a non-integer or multi-item index is an error here.
            Assert.Throws<InvalidOperationException>(() => scalar(expr));
        }

        [TestMethod]
        public void TestLongLiteral()
        {
            Assert.AreEqual(45L, scalar("45L"));
            Assert.AreEqual(9223372036854775807L, scalar("9223372036854775807L"));
            isB("45L is Long");
            isB("-5L + 5L = 0L");
            isB("2L + 3L = 5L");
            isB("42L.toInteger() = 42");
            isB("1L = 1");
            isB("(1 + 1L) is Long");
            isB("(1L + 1.5) is Decimal");
            isB("1L + 1.5 = 2.5");
            Assert.AreEqual("10", scalar("10L.toString()"));
        }

        [TestMethod]
        public void TestQuantityAddAndSubtract()
        {
            isB("(1 'mg' + 2 'mg') = 3 'mg'");
            isB("(5 'mg' - 2 'mg') = 3 'mg'");
            isB("(1.5 'm' - 2 'm') = -0.5 'm'");
            isB("(1 day + 2 days) = 3 days");
            isB("(3 'm' + 3 'kg').empty()");
            isB("(3 'm' - 3 'kg').empty()");
            isB("(-1 day + 2 days) = 1 day");
            isB("(2 days - -1 day) = 3 days");
        }

        [TestMethod]
        public void TestQuantityElementAddAndSubtract()
        {
            // A FHIR Quantity element, not a System.Quantity literal
            var element = new Quantity { Value = 5m, Code = "mg", System = "http://unitsofmeasure.org" }.ToPocoNode();

            Assert.AreEqual(true, scalar(element, "($this + 1 'mg') = 6 'mg'"));
            Assert.AreEqual(true, scalar(element, "(1 'mg' + $this) = 6 'mg'"));
            Assert.AreEqual(true, scalar(element, "($this + $this) = 10 'mg'"));
            Assert.AreEqual(true, scalar(element, "($this - 2 'mg') = 3 'mg'"));
            Assert.AreEqual(true, scalar(element, "($this + 1 'kg').empty()"));
            Assert.AreEqual(true, scalar(element, "$this.abs() = 5 'mg'"));
        }

        [TestMethod]
        public void TestQuantityAbsKeepsUnitSystem()
        {
            isB("(1 year).abs() = 1 year");
            isB("(-2 days).abs() = 2 days");
            isB("(-2 'mg').abs() = 2 'mg'");
        }

        [TestMethod]
        public void TestDateAndTimePlusQuantityElement()
        {
            // #3755: a Date or Time plus a FHIR Quantity element used to pick the (DateTime, Quantity) overload
            var days = new Quantity { Value = 2m, Code = "d", System = "http://unitsofmeasure.org" }.ToPocoNode();
            Assert.AreEqual(true, scalar(days, "(@2020-01-01 + $this) = @2020-01-03"));
            Assert.AreEqual(true, scalar(days, "(@2020-01-03 - $this) = @2020-01-01"));
            Assert.AreEqual(true, scalar(days, "(@2020-01-01T10:00:00 + $this) = @2020-01-03T10:00:00"));

            var minutes = new Quantity { Value = 30m, Code = "min", System = "http://unitsofmeasure.org" }.ToPocoNode();
            Assert.AreEqual(true, scalar(minutes, "(@T10:00 + $this) = @T10:30"));
            Assert.AreEqual(true, scalar(minutes, "(@T10:00 - $this) = @T09:30"));

            // UCUM 'mo' and 'a' are not valid time-valued units on a Date, so a Quantity element with them still throws
            foreach (var code in new[] { "mo", "a" })
            {
                var element = new Quantity { Value = 1m, Code = code, System = "http://unitsofmeasure.org" }.ToPocoNode();
                Assert.Throws<InvalidOperationException>(() => scalar(element, "@2020-01-01 + $this"));
            }
        }

        [TestMethod]
        public void TestTimeAddNearDateLimits()
        {
            // A Time built through the API can carry any date; adding must not leave the DateTimeOffset range,
            // even when the UTC instant of the result would.
            var early = P.Time.FromDateTimeOffset(new DateTimeOffset(1, 1, 1, 5, 0, 0, TimeSpan.FromHours(2)), P.DateTimePrecision.Second, includeOffset: true);
            Assert.AreEqual(P.Time.Parse("04:00:00+02:00"), early - new P.Quantity(1, "h"));
            Assert.AreEqual(P.Time.Parse("01:00:00+02:00"), early - new P.Quantity(4, "h"));
            Assert.AreEqual(P.Time.Parse("01:00:00+02:00").GetHashCode(), (early - new P.Quantity(4, "h")).GetHashCode());

            var late = P.Time.FromDateTimeOffset(new DateTimeOffset(9999, 12, 31, 10, 0, 0, TimeSpan.FromHours(-5)), P.DateTimePrecision.Second, includeOffset: true);
            Assert.AreEqual(P.Time.Parse("11:00:00-05:00"), late + new P.Quantity(1, "h"));
            Assert.AreEqual(P.Time.Parse("19:00:00-05:00"), late + new P.Quantity(9, "h"));
            Assert.AreEqual(P.Time.Parse("19:00:00-05:00").GetHashCode(), (late + new P.Quantity(9, "h")).GetHashCode());
        }

        [TestMethod]
        public void TestTimeAddAndSubtract()
        {
            isB("(@T01:00:00 + 2 hours) = @T03:00:00");
            isB("(@T23:00:00 + 2 hours) = @T01:00:00");
            isB("(@T23:30:00 + 1 hour) = @T00:30:00");
            isB("(@T01:00:00 - 2 hours) = @T23:00:00");
            isB("(@T10:00 + 30 minutes) = @T10:30");
            isB("(@T10:00:00 + 90 'min') = @T11:30:00");
            isB("(@T10:00:00 - 30 seconds) = @T09:59:30");
            isB("(@T10:00:00.000 + 1500 'ms') = @T10:00:01.500");

            // A time that wraps around midnight is the same value as the time written directly
            isB("(@T23:00:00 + 2 hours | @T01:00:00).count() = 1");
            isB("(@T23:00:00 + 2 hours).combine(@T01:00:00).distinct().count() = 1");
            isB("(@T01:00:00 - 2 hours).combine(@T23:00:00).isDistinct() = false");

            // Time is cyclic, so large durations do not overflow
            isB("(@T10:00:00 + 100000000 hours) = @T02:00:00");
            isB("(@T10:00:00 - 100000000 hours) = @T18:00:00");
            isB("(@T10:00:00 + 1440 minutes) = @T10:00:00");

            // The decimal part of hours and minutes is ignored
            isB("(@T10:00:00 + 1.5 hours) = @T11:00:00");
            isB("(@T10:00:00 + 1.5 minutes) = @T10:01:00");

            // A time with milliseconds keeps sub-second results
            isB("(@T10:00:00.000 + 500 milliseconds) = @T10:00:00.500");
            isB("(@T10:00:00.000 + 1.5 seconds) = @T10:00:01.500");
            isB("(@T10:00:00.000 - 1 'ms') = @T09:59:59.999");
            isB("(@T10:00:00.000 + 1.5 'ms') = @T10:00:00.001");
            isB("(@T10:00:00.000 - 1.5 'ms') = @T09:59:59.999");

            // The duration is first converted to the precision of the time, truncating
            isB("(@T10:00 - 30 seconds) = @T10:00");
            isB("(@T10:00 + 90 seconds) = @T10:01");
            isB("(@T10:00 - 90 seconds) = @T09:59");
            isB("(@T10 + 90 minutes) = @T11");
            isB("(@T10 - 90 minutes) = @T09");

            // At seconds precision too. Compare the text, because @T10:00:00 = @T10:00:00.000
            isB("(@T10:00:00 + 500 milliseconds).toString() = '10:00:00'");
            isB("(@T10:00:00 + 999 'ms').toString() = '10:00:00'");
            isB("(@T10:00:00 + 1000 'ms').toString() = '10:00:01'");
            isB("(@T10:00:00 + 1500 'ms').toString() = '10:00:01'");
            isB("(@T10:00:00 + 1.5 seconds).toString() = '10:00:01'");
            isB("(@T10:00:00 + 0.5 's').toString() = '10:00:00'");
            isB("(@T10:00:00 - 1 'ms').toString() = '10:00:00'");
            isB("(@T10:00:00 - 999 'ms').toString() = '10:00:00'");
            isB("(@T10:00:00 - 1000 'ms').toString() = '09:59:59'");
            isB("(@T10:00:00 - 1.5 seconds).toString() = '09:59:59'");
            isB("(@T23:59:59 + 1999 'ms').toString() = '00:00:00'");
            isB("(@T00:00:00 - 1 'ms').toString() = '00:00:00'");
            isB("(@T10:00:00 + 500 'ms' + 500 'ms').toString() = '10:00:00'");

            // The duration can also be a FHIR Quantity element
            var millis = new Quantity { Value = 1500m, Code = "ms", System = "http://unitsofmeasure.org" }.ToPocoNode();
            Assert.IsTrue(millis.IsTrue("(@T10:00:00 + $this).toString() = '10:00:01'"));
            Assert.IsTrue(millis.IsTrue("(@T10:00:00 - $this).toString() = '09:59:59'"));

            // And the time a FHIR time element
            var time = new Hl7.Fhir.Model.Time("10:00:00").ToPocoNode();
            Assert.IsTrue(time.IsTrue("($this + 1500 'ms').toString() = '10:00:01'"));
            Assert.IsTrue(time.IsTrue("($this - 1 'ms').toString() = '10:00:00'"));

            // The offset is kept. A literal cannot have one, so use the operator directly
            var withOffset = P.Time.Parse("10:00:00+02:00") - new P.Quantity(1500m, "ms");
            Assert.AreEqual("09:59:59+02:00", withOffset.ToString());
            Assert.AreEqual(P.DateTimePrecision.Second, withOffset.Precision);

            Assert.Throws<InvalidOperationException>(() => isB("(@T10:00:00 + 1 day).empty()"));
        }

        [TestMethod]
        public void TestGreaterThan()
        {
            isB(@"4.5 > 0");
            isB(@"'ewout' > 'alfred'");
            isB(@"2016-04-01 > 2015-04-01");
            isB(@"5 > 6 = false");
            isB(@"(5 > {}).empty()");
        }

        [TestMethod]
        public void TestMath()
        {
            isB(@"-4.5 + 4.5 = 0");
            isB(@"4/2 = 2");
            isB(@"2/4 = 0.5");
            isB(@"10/4 = 2.5");
            isB(@"10.0/4 = 2.5");
            isB(@"4.0/2.0 = 2");
            isB(@"2.0/4 = 0.5");
            isB(@"2.0 * 4 = 8");
            isB(@"2 * 4.1 = 8.2");
            isB(@"-0.5 * 0.5 = -0.25");
            isB(@"5 - 4.5 = 0.5");
            isB(@"9.5 - 4.5 = 5");
            isB(@"5 + 4.5 = 9.5");
            isB(@"9.5 + 0.5 = 10");

            isB(@"103 mod 5 = 3");
            isB(@"101.4 mod 5.2 = 2.6");
            isB(@"103 div 5 = 20");
            isB(@"20.0 div 5.5 = 3");

            isB(@"'offic'+'ial' = 'official'");

            isB(@"12/(2+2) - (3 div 2) = 2");
            isB(@"-4.5 + 4.5 * 2 * 4 / 4 - 1.5 = 3");
        }


        [TestMethod]
        public void Test3VLBoolean()
        {
            isB(@"true and true");
            isB(@"(true and false) = false");
            isB(@"(true and {}).empty()");
            isB(@"(false and true) = false");
            isB(@"(false and false) = false");
            isB(@"(false and {}) = false");
            isB(@"({} and true).empty()");
            isB(@"({} and false) = false");
            isB(@"({} and {}).empty()");

            isB(@"true or true");
            isB(@"true or false");
            isB(@"true or {}");
            isB(@"false or true");
            isB(@"(false or false) = false");
            isB(@"(false or {}).empty()");
            isB(@"{} or true");
            isB(@"({} or false).empty()");
            isB(@"({} or {}).empty()");

            isB(@"(true xor true)=false");
            isB(@"true xor false");
            isB(@"(true xor {}).empty()");
            isB(@"false xor true");
            isB(@"(false xor false) = false");
            isB(@"(false xor {}).empty()");
            isB(@"({} xor true).empty()");
            isB(@"({} xor false).empty()");
            isB(@"({} xor {}).empty()");

            isB(@"true implies true");
            isB(@"(true implies false) = false");
            isB(@"(true implies {}).empty()");
            isB(@"false implies true");
            isB(@"false implies false");
            isB(@"false implies {}");
            isB(@"{} implies true");
            isB(@"({} implies false).empty()");
            isB(@"({} implies {}).empty()");
        }

        [TestMethod]
        public void TestConversions()
        {
            isB(@"'654321'.toDecimal() = 654321");

            isB(@"(4.1).toString() = '4.1'");
            isB(@"true.toString() = 'true'");
            isB(@"true.toDecimal() = 1");
            isB(@"@2014-12-14T.toString() = '2014-12-14'");
            isB(@"@2014-12-14.toString() = '2014-12-14'");

            isB(@"1.convertsToInteger()");
            isB(@"'14:34:28'.convertsToTime()");
            isB(@"1.convertsToQuantity()");
        }

        [TestMethod]
        public void TestDateTimeEquality()
        {
            isB(@"@2015-01-01 = @2015-01-01");
            isB(@"@2015-01-01T = @2015-01-01T");
            isB(@"(@2015-01-01 != @2015-01).empty()");
            isB(@"(@2015-01-01T != @2015-01T).empty()");

            isB(@"@2015-01-01T13:40:50+00:00 = @2015-01-01T13:40:50Z");

            isB(@"@T13:45:02 = @T13:45:02");
            isB(@"@T13:45:02 != @T14:45:02");
        }

        [TestMethod]
        public void TestDateTimeEquivalence()
        {
            isB("@2012-04-15T !~ @2012-04-15T10:00:00");
            isB("@T10:01:02 !~ @T10:01:55");
        }

        [TestMethod]
        public void TestSubstring()
        {
            isB("substring(0,6) = 'Donald'", "Donald");
            isB("substring(2,6) = 'nald'", "Donald");
            isB("substring(2,4) = 'nald'", "Donald");

            isB("substring(2,length()-3) = 'nal'", "Donald");

            isB("substring(-1,8).empty()", "Donald");
            isB("substring(999,1).empty()", "Donald");
            isB("''.substring(0,1).empty()");
            isB("{}.substring(0,10).empty()");
            isB("{}.substring(0,10).empty()");
        }

        [TestMethod]
        public void TestExpressionTodayFunction()
        {
            // Check that date comes in
            Assert.AreEqual(P.Date.Today(), scalar("today()"));

            // Check greater than
            isB("today() < @" + P.Date.FromDateTimeOffset(DateTimeOffset.UtcNow.AddDays(2), includeOffset: false));

            // Check less than
            isB("today() > @" + P.Date.FromDateTimeOffset(DateTimeOffset.UtcNow.AddDays(-1), includeOffset: false));

            // Check ==
            isB("today() = @" + P.Date.Today());

            // This unit-test will fail if you are working between midnight
            // and start-of-day in GMT:
            // e.g. 2018-08-10T01:00T+02:00 > 2018-08-10 will fail, which is then
            // test on the next line
            //isB("now() > @" + DateTime.Today());
            isB("now() >= @" + P.DateTime.Now());
        }

        [TestMethod]
        public void TestLogicalShortcut()
        {
            isB(@"true or (1/0 = 0)");
            isB(@"(false and (1/0 = 0)) = false");
        }


        [TestMethod]
        public void StringConcatenationAndEmpty()
        {
            PocoNode dummy = PocoNode.ForAnyPrimitive(true);

            Assert.AreEqual("ABCDEF", scalar(dummy, "'ABC' + '' + 'DEF'"));
            Assert.AreEqual("DEF", scalar(dummy, "'' + 'DEF'"));
            Assert.AreEqual("DEF", scalar(dummy, "'DEF' + ''"));

            Assert.IsNull(scalar(dummy, "{} + 'DEF'"));
            Assert.IsNull(scalar(dummy, "'ABC' + {} + 'DEF'"));
            Assert.IsNull(scalar(dummy, "'ABC' + {}"));

            Assert.AreEqual("ABCDEF", scalar(dummy, "'ABC' & '' & 'DEF'"));
            Assert.AreEqual("DEF", scalar(dummy, "'' & 'DEF'"));
            Assert.AreEqual("DEF", scalar(dummy, "'DEF' & ''"));

            Assert.AreEqual("DEF", scalar(dummy, "{} & 'DEF'"));
            Assert.AreEqual("ABCDEF", scalar(dummy, "'ABC' & {} & 'DEF'"));
            Assert.AreEqual("ABC", scalar(dummy, "'ABC' & {}"));

            Assert.IsNull(scalar(dummy, "'ABC' & {} & 'DEF' + {}"));
        }

        [TestMethod]
        public void TestStringSplit()
        {
            ITypedElement dummy = ElementNode.ForPrimitive("a,b,c,d");
            var result = dummy.Select("split(',')");
            Assert.IsNotNull(result);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, result.Select(r => r.Value.ToString()).ToArray());

            dummy = ElementNode.ForPrimitive("a,,b,c,d"); // Empty element should be removed
            result = dummy.Select("split(',')");
            Assert.IsNotNull(result);
            CollectionAssert.AreEqual(new[] { "a", "", "b", "c", "d" }, result.Select(r => r.Value.ToString()).ToArray());

            dummy = ElementNode.ForPrimitive("");
            result = dummy.Select("split(',')");
            Assert.IsNotNull(result);

            dummy = ElementNode.ForPrimitive("[stop]ONE[stop][stop]TWO[stop][stop][stop]THREE[stop][stop]");
            result = dummy.Select("split('[stop]')");
            Assert.IsNotNull(result);
            CollectionAssert.AreEqual(new[] { "", "ONE", "", "TWO", "", "", "THREE", "", "" }, result.Select(r => r.Value.ToString()).ToArray());
        }

        [TestMethod]
        [DataRow("(1 | 2 | 3).indexOf(3)", 2)]
        [DataRow("((1 | 2 | 3).combine(2)).indexOf(2, 2)", 3)]
        [DataRow("((1 | 2 | 3).combine(2)).lastIndexOf(2)", 3)]
        [DataRow("(1 | 2).combine(2 | 1).lastIndexOf(1, 2)", 0)]
        public void TestStringIndexOf(string expr, int expected)
        {
            Assert.AreEqual(expected, scalar(expr));
        }

        [TestMethod]
        public void TestDivZero()
        {
            Assert.IsNull(scalar("1 / 0"));
            Assert.IsNull(scalar("1.0 / 0"));
            Assert.IsNull(scalar("1 mod 0"));
            Assert.IsNull(scalar("1 mod 0.0"));
            Assert.IsNull(scalar("1 div 0"));
            Assert.IsNull(scalar("1.0 div 0"));
        }

        [TestMethod]
        [DataRow("2147483647 + 1")]
        [DataRow("-2147483647 - 2")]
        [DataRow("2147483647 * 2")]
        [DataRow("-(-2147483647 - 1)")]
        [DataRow("(-2147483647 - 1) div -1")]
        [DataRow("9223372036854775807L + 1L")]
        [DataRow("-9223372036854775807L - 2L")]
        [DataRow("9223372036854775807L * 2L")]
        [DataRow("-(-9223372036854775807L - 1L)")]
        [DataRow("(-9223372036854775807L - 1L) div -1L")]
        [DataRow("9223372036854775807L + 1")]
        public void TestArithmeticOverflowIsEmpty(string expr)
        {
            isB($"({expr}).empty()");
        }

        [TestMethod]
        [DataRow("79228162514264337593543950335.0 div 0.5")]
        [DataRow("-79228162514264337593543950335.0 div 0.5")]
        public void TestDecimalDivOverflowIsEmpty(string expr)
        {
            isB($"({expr}).empty()");
        }

        [TestMethod]
        public void TestDecimalDivReturnsDecimal()
        {
            isB("(5.5 div 0.7) is Decimal");
            isB("(7 div 2.0) is Decimal");
            isB("(7L div 2.0) is Decimal");
            isB("(7.0 div 2) is Decimal");
            isB("(7 div 2) is Integer");
            isB("(7L div 2L) is Long");
            isB("(7.9 div 1).toString() = '7'");
            isB("5.5 div 0.7 = 7.0");
            isB("10.0 div 3 = 3.0");
            isB("-10.0 div 3 = -3.0");
            isB("(1.0 div 0.0000000000000000000000000001).toString() = '10000000000000000000000000000'");
            isB("(100000000000000000000.0 div 1).toString() = '100000000000000000000'");
            isB("((-9223372036854775807L - 1L) div -1.0).toString() = '9223372036854775808'");
        }

        [TestMethod]
        public void TestArithmeticAtLimits()
        {
            isB("2147483646 + 1 = 2147483647");
            isB("(-2147483647 - 1).toString() = '-2147483648'");
            isB("2147483647 - 1 = 2147483646");
            isB("-(-2147483647) = 2147483647");
            isB("2147483647 + 1L = 2147483648L");
            isB("9223372036854775806L + 1L = 9223372036854775807L");
            isB("(-9223372036854775807L - 1L).toString() = '-9223372036854775808'");
            isB("(-9223372036854775807L).toString() = '-9223372036854775807'");
            isB("(-2147483647 - 1) mod -1 = 0");
            isB("(-9223372036854775807L - 1L) mod -1L = 0L");
            isB("7 div -1 = -7");
            isB("7 mod -1 = 0");
            isB("7L div -1L = -7L");
            isB("7L mod -1L = 0L");
        }

        [TestMethod]
        public void TestStringJoin()
        {
            var dummy = PocoNode.FromList<FhirString>(["This ", "is ", "one ", "sentence", "."]);
            var result = dummy.FpJoin(string.Empty);
            Assert.IsNotNull(result);
            Assert.AreEqual("This is one sentence.", result);

            dummy = PocoNode.FromList<FhirString>(["a", "b", "c"]);
            result = dummy.FpJoin();
            Assert.IsNotNull(result);
            Assert.AreEqual("abc", result);

            dummy = PocoNode.FromList<FhirString>([]);
            result = dummy.FpJoin(string.Empty);
            Assert.AreEqual(string.Empty, result);

            dummy = PocoNode.FromList<FhirString>(["This", "is", "a", "separated", "sentence."]);
            result = dummy.FpJoin(";");
            Assert.IsNotNull(result);
            Assert.AreEqual("This;is;a;separated;sentence.", result);
        }

        [TestMethod]
        public void TestStringJoinError()
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                var dummy = PocoNode.FromList<FhirString>(["This", "is", "sentence", "with", 1, "number."]);
                dummy.FpJoin(string.Empty);
            });
        }
    }

}