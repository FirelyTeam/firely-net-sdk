/* 
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using FluentAssertions;
using Hl7.Fhir.ElementModel.Types;
using Hl7.Fhir.Utility;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace Hl7.Fhir.ElementModel.Tests
{
    [TestClass]
    public class QuantityTests
    {
        [TestMethod]
        public void QuantityParsing()
        {
            Assert.AreEqual(new Quantity(75.5m, "kg"), Quantity.Parse("75.5 'kg'"));
            Assert.AreEqual(new Quantity(75.5m, "kg"), Quantity.Parse("75.5'kg'"));
            Assert.AreEqual(new Quantity(75m, "kg"), Quantity.Parse("75 'kg'"));
            Assert.AreEqual(new Quantity(40m, "wk"), Quantity.Parse("40 'wk'"));
            Assert.AreEqual(new Quantity(40m, "wk"), Quantity.Parse("40 weeks"));
            Assert.AreEqual(Quantity.ForCalendarDuration(2m, "year"), Quantity.Parse("2 year"));
            Assert.AreEqual(Quantity.ForCalendarDuration(6m, "month"), Quantity.Parse("6 months"));
            Assert.AreEqual(new Quantity(40.0m), Quantity.Parse("40.0"));
            Assert.AreEqual(new Quantity(1m), Quantity.Parse("1 '1'"));
            Assert.AreEqual(new Quantity(1m, "m/s"), Quantity.Parse("1 'm/s'"));

            reject("40,5 weeks");
            reject("40 weks");
            reject("40 decennia");
            reject("ab kg");
            reject("75 'kg");
            reject("75 kg");
            reject("'kg'");

            // A trailing line break must not be accepted (see #3659)
            Assert.AreEqual(new Quantity(1m, "mg"), Quantity.Parse("1 'mg'"));
            reject("1 'mg'\n");
            reject("40 weeks\n");

            // ... also not when there is no unit, where the whitespace before the (absent) unit used to swallow it
            Assert.AreEqual(new Quantity(40.0m), Quantity.Parse("40.0"));
            reject("40.0\n");
            reject("40.0\r\n");
            reject("40.0 \n");
            reject("40.0\n ");
            reject("1 'mg'\r\n");
        }

        [TestMethod]
        public void QuantityToString()
        {
            // UCUM units are quoted, calendar duration keywords are not (and are plural unless the value is 1)
            new Quantity(53m, "km").ToString().Should().Be("53 'km'");
            new Quantity(4m, "d").ToString().Should().Be("4 'd'");
            Quantity.Parse("1 week").ToString().Should().Be("1 week");
            Quantity.Parse("4 days").ToString().Should().Be("4 days");
            Quantity.Parse("1 day").ToString().Should().Be("1 day");
            Quantity.Parse("2.5 years").ToString().Should().Be("2.5 years");

            // only the calendar duration keywords lose their quotes
            new Quantity(3m, "wk", QuantityUnitSystem.CalendarDuration).ToString().Should().Be("3 'wk'");

            // and they round-trip through Parse
            Quantity.Parse(Quantity.Parse("4 days").ToString()).Should().Be(Quantity.Parse("4 days"));
        }

        [TestMethod]
        public void CompareDurations()
        {
            // calendar durations from week down are equal to their UCUM counterparts, and convert into each other
            Quantity.Parse("7 days").Should().Be(Quantity.Parse("1 week"));
            Quantity.Parse("7 days").Should().Be(Quantity.Parse("1 'wk'"));
            Quantity.Parse("1 week").Should().Be(Quantity.Parse("7 'd'"));
            Quantity.Parse("1 hour").Should().Be(Quantity.Parse("3600 's'"));
            Quantity.Parse("1500 'ms'").Should().Be(Quantity.Parse("1.5 seconds"));
            Quantity.Parse("1 'a'").Should().Be(Quantity.Parse("365.25 'd'"));
            Quantity.Parse("1 'a'").Should().Be(Quantity.Parse("12 'mo'"));

            ((ICqlOrderable)Quantity.Parse("6 days")).CompareTo(Quantity.Parse("1 week")).Should().Be(-1);
            ((ICqlOrderable)Quantity.Parse("8 days")).CompareTo(Quantity.Parse("1 'wk'")).Should().Be(1);

            // calendar years and months are not equal to, nor ordered with, UCUM durations (FHIRPath 3.1)...
            Quantity.Parse("1 year").TryEquals(Quantity.Parse("1 'a'"), Quantity.CQL_EQUALS_COMPARISON, out _).Should().BeFalse();
            Quantity.Parse("1 year").TryEquals(Quantity.Parse("12 'mo'"), Quantity.CQL_EQUALS_COMPARISON, out _).Should().BeFalse();
            ((ICqlOrderable)Quantity.Parse("1 year")).CompareTo(Quantity.Parse("1 'a'")).Should().BeNull();
            ((ICqlOrderable)Quantity.Parse("1 'a'")).CompareTo(Quantity.Parse("1 year")).Should().BeNull();
            ((ICqlOrderable)Quantity.Parse("1 month")).CompareTo(Quantity.Parse("1 'd'")).Should().BeNull();
            ((ICqlOrderable)Quantity.Parse("1 week")).CompareTo(Quantity.Parse("1 'a'")).Should().BeNull();
            ((ICqlOrderable)Quantity.Parse("1 day")).CompareTo(Quantity.Parse("1 'mo'")).Should().BeNull();

            // ... but they convert into other calendar durations: 1 year = 12 months = 365 days, 1 month = 30 days
            Quantity.Parse("1 year").Should().Be(Quantity.Parse("12 months"));
            Quantity.Parse("1 year").Should().Be(Quantity.Parse("365 days"));
            Quantity.Parse("2 months").Should().Be(Quantity.Parse("60 days"));
            Quantity.Parse("1 year").Should().Be(Quantity.Parse("8760 hours"));
            Quantity.Parse("1 year").Should().NotBe(Quantity.Parse("360 days")); // the conversions are not transitive
            Quantity.Parse("1 month").Should().NotBe(Quantity.Parse("4 weeks"));
            ((ICqlOrderable)Quantity.Parse("1 year")).CompareTo(Quantity.Parse("2 months")).Should().Be(1);
            ((ICqlOrderable)Quantity.Parse("6 months")).CompareTo(Quantity.Parse("1 year")).Should().Be(-1);
            ((ICqlOrderable)Quantity.Parse("1 year")).CompareTo(Quantity.Parse("2 days")).Should().Be(1);
            ((ICqlOrderable)Quantity.Parse("1 month")).CompareTo(Quantity.Parse("31 days")).Should().Be(-1);
            ((ICqlOrderable)Quantity.Parse("1 month")).CompareTo(Quantity.Parse("4 weeks")).Should().Be(1);

            // values too large for the more granular unit are compared in the coarser one
            ((ICqlOrderable)Quantity.Parse("7000000000000000000000000000.0 years")).CompareTo(Quantity.Parse("1 month")).Should().Be(1);
            ((ICqlOrderable)Quantity.Parse("1 day")).CompareTo(Quantity.Parse("70000000000000000000000000000.0 years")).Should().Be(-1);

            // UCUM units longer than a week are at the year/month level, so not comparable with calendar durations
            ((ICqlOrderable)Quantity.Parse("1 day")).CompareTo(Quantity.Parse("1 'mo_g'")).Should().BeNull();
            ((ICqlOrderable)Quantity.Parse("1 day")).CompareTo(Quantity.Parse("1 'mo_s'")).Should().BeNull();
            ((ICqlOrderable)Quantity.Parse("8 days")).CompareTo(Quantity.Parse("1 'wk'")).Should().Be(1);

            // ... and they are equivalent to their UCUM counterparts
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("1 'a'")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1 month")).IsEquivalentTo(Quantity.Parse("1 'mo'")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("12 'mo'")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("12 months")).Should().BeTrue();

            // equivalence converts to the least granular unit within each unit system, and rounds to the least precise value
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("11 months")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1.5 years")).IsEquivalentTo(Quantity.Parse("17 months")).Should().BeFalse();
            ((ICqlEquatable)Quantity.Parse("1.0 year")).IsEquivalentTo(Quantity.Parse("11 months")).Should().BeTrue(); // trailing zeroes don't count
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("365 days")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1.5 years")).IsEquivalentTo(Quantity.Parse("547.5 days")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1.5 years")).IsEquivalentTo(Quantity.Parse("500 days")).Should().BeFalse();
            ((ICqlEquatable)Quantity.Parse("1 month")).IsEquivalentTo(Quantity.Parse("30 days")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1.125 'a'")).IsEquivalentTo(Quantity.Parse("410.625 days")).Should().BeTrue(); // calendar: 1.125 year ~ 1.125 'a'
            ((ICqlEquatable)Quantity.Parse("410.625 days")).IsEquivalentTo(Quantity.Parse("1.125 'a'")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1.125 'a'")).IsEquivalentTo(Quantity.Parse("410.625 'd'")).Should().BeFalse(); // UCUM: 1.124 'a'
            ((ICqlEquatable)Quantity.Parse("1.125 year")).IsEquivalentTo(Quantity.Parse("410.90625 'd'")).Should().BeTrue(); // UCUM: 1.125 'a' ~ 1.125 year
            ((ICqlEquatable)Quantity.Parse("1.125 year")).IsEquivalentTo(Quantity.Parse("410.90625 days")).Should().BeFalse(); // calendar: 1.126 year
            ((ICqlEquatable)Quantity.Parse("1 month")).IsEquivalentTo(Quantity.Parse("30.4375 'd'")).Should().BeTrue();
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("1 day")).Should().BeFalse();
            ((ICqlEquatable)Quantity.Parse("1 month")).IsEquivalentTo(Quantity.Parse("1 day")).Should().BeFalse();
            ((ICqlEquatable)Quantity.Parse("1 year")).IsEquivalentTo(Quantity.Parse("1 'kg'")).Should().BeFalse();

            // converting does not hide differences below the rounding precision of the larger unit
            Quantity.Parse("1 'wk'").Should().NotBe(Quantity.Parse("604800001 'ms'"));
            ((ICqlOrderable)Quantity.Parse("604800001 'ms'")).CompareTo(Quantity.Parse("1 week")).Should().Be(1);
            ((ICqlOrderable)Quantity.Parse("1 'ms'")).CompareTo(Quantity.Parse("0 'a'")).Should().Be(1);
            Quantity.Parse("1 'd'").Should().NotBe(Quantity.Parse("0.14285714 'wk'"));
            ((ICqlOrderable)Quantity.Parse("-8 days")).CompareTo(Quantity.Parse("-1 week")).Should().Be(-1);

            // huge values do not overflow
            var huge = Quantity.Parse("79228162514264337593543950335 'd'");
            huge.Equals(Quantity.Parse("1 'wk'")).Should().BeFalse();
            ((ICqlOrderable)huge).CompareTo(Quantity.Parse("1 'wk'")).Should().Be(1);
            ((ICqlOrderable)Quantity.Parse("1 'wk'")).CompareTo(huge).Should().Be(-1);
            Quantity.Parse("3000000000000000000000 'a'").Should().Be(Quantity.Parse("1095750000000000000000000 'd'"));

            // equal durations have equal hash codes
            Quantity.Parse("7 days").GetHashCode().Should().Be(Quantity.Parse("1 week").GetHashCode());
            Quantity.Parse("7 'd'").GetHashCode().Should().Be(Quantity.Parse("1 'wk'").GetHashCode());
            Quantity.Parse("1 week").GetHashCode().Should().Be(Quantity.Parse("1 'wk'").GetHashCode());
            new HashSet<Quantity> { Quantity.Parse("7 'd'") }.Should().Contain(Quantity.Parse("1 'wk'"));
            Quantity.Parse("3000000000000000000000 'a'").GetHashCode().Should().Be(Quantity.Parse("1095750000000000000000000 'd'").GetHashCode());
            Quantity.Parse("1.000000001 'kg'").GetHashCode().Should().Be(Quantity.Parse("1 'kg'").GetHashCode());
            Quantity.Parse("-1 'wk'").GetHashCode().Should().Be(Quantity.Parse("-7 days").GetHashCode());
            Quantity.Parse("0 'wk'").GetHashCode().Should().Be(Quantity.Parse("0.00 'ms'").GetHashCode());
            Quantity.ForCalendarDuration(1m, "wk").GetHashCode().Should().Be(new Quantity(7m, "d").GetHashCode());

            // values whose product in milliseconds needs more than 28 digits are still compared exactly
            var precise = Quantity.Parse("1234567890123456789.12345678 'd'");
            precise.Should().Be(Quantity.Parse("1234567890123456789.12345678 day"));
            // (exactly 106666665706666666580266.665792 's', which has too many digits for a decimal)
            ((ICqlOrderable)precise).CompareTo(Quantity.Parse("106666665706666666580266.6658 's'")).Should().Be(-1);
            ((ICqlOrderable)precise).CompareTo(Quantity.Parse("106666665706666666580266.6657 's'")).Should().Be(1);
        }

        void reject(string testValue)
        {
            Assert.IsFalse(Quantity.TryParse(testValue, out _));
        }

        [TestMethod]
        public void QuantityFormatting()
        {
            Assert.AreEqual("75.6 'kg'", new Quantity(75.6m, "kg").ToString());
        }

        [TestMethod]
        public void QuantityConstructor()
        {
            var newq = new Quantity(3.14m, "kg");
            Assert.AreEqual("kg", newq.Unit);
            Assert.AreEqual(3.14m, newq.Value);
        }

        [TestMethod]
        public void QuantityEquals()
        {
            var newq = new Quantity(3.14m, "kg");

            Assert.AreEqual(newq, new Quantity(3.14m, "kg"));
            Assert.AreNotEqual(newq, new Quantity(3.15m, "kg"));
        }

        [TestMethod]
        public void QuantityComparison()
        {
            var smaller = new Quantity(3.14m, "kg");
            var bigger = new Quantity(4.0m, "kg");

            Assert.IsTrue(smaller < bigger);
#pragma warning disable CS1718 // Comparison made to same variable
            // ReSharper disable once EqualExpressionComparison
            Assert.IsTrue(smaller <= smaller);
#pragma warning restore CS1718 // Comparison made to same variable
            Assert.IsTrue(bigger >= smaller);

            Assert.AreEqual(-1, smaller.CompareTo(bigger));
            Assert.AreEqual(1, bigger.CompareTo(smaller));
            Assert.AreEqual(0, smaller.CompareTo(smaller));
        }


        [TestMethod]
        public void IncomparableUnitsNotSupported()
        {
            var a = new Quantity(3.14m, "kg");
            var b = new Quantity(30.5m, "m");
            
            Func<object> func = () => a < b;
            func.Should().Throw<InvalidOperationException>();
            func = () => a == b;
            func.Should().Throw<InvalidOperationException>();

            // Units that are not valid UCUM cannot be compared either
            a.TryCompareTo(new Quantity(3.14m, "tablets"), out _).Should().BeFalse();
            new Quantity(1m, "tablets").TryCompareTo(new Quantity(1m, "tablets"), out var same).Should().BeTrue();
            same.Should().Be(0);
        }

        [TestMethod]
        public void ComparesDifferentUcumUnits()
        {
            var kg = new Quantity(3.14m, "kg");

            kg.Should().Be(new Quantity(3140m, "g"));
            kg.Should().NotBe(new Quantity(3141m, "g"));
            (kg > new Quantity(30.5m, "g")).Should().BeTrue();
            (kg < new Quantity(3141m, "g")).Should().BeTrue();
            (new Quantity(1m, "[in_i]") == new Quantity(2.54m, "cm")).Should().BeTrue();
            (new Quantity(1m, "mg/dL") == new Quantity(10m, "mg/L")).Should().BeTrue();
            (new Quantity(50m, "%") == new Quantity(0.5m)).Should().BeTrue();
            // The UCUM library cannot convert between '1' (or an annotation) and other dimensionless units by itself
            (new Quantity(0.5m) == new Quantity(50m, "%")).Should().BeTrue();
            (new Quantity(2m, "{tablet}") == new Quantity(200m, "%")).Should().BeTrue();
            // ... nor between units with and without a unity factor or annotation
            (new Quantity(1m, "1/min") == new Quantity(1m, "/min")).Should().BeTrue();
            (new Quantity(2m, "{tbl}/d") == new Quantity(2m, "/d")).Should().BeTrue();
            (new Quantity(2m, "1/s") == new Quantity(2m, "/s")).Should().BeTrue();
            (new Quantity(60m, "{beats}/min") == new Quantity(1m, "/s")).Should().BeTrue();
            (new Quantity(5m, "mg/{tbl}") == new Quantity(0.005m, "g")).Should().BeTrue();
            (new Quantity(1m, "{a.b}/min") == new Quantity(1m, "/min")).Should().BeTrue();
            (new Quantity(1m, "1/1") == new Quantity(100m, "%")).Should().BeTrue();
            (new Quantity(24m, "mg/{tbl}/d") == new Quantity(1m, "mg/h")).Should().BeTrue();
            new Quantity(1m, "mg/{tbl}/d").TryCompareTo(new Quantity(1m, "mg"), out _).Should().BeFalse();
            new Quantity(1m, "kg/{x}.m").TryCompareTo(new Quantity(1m, "g"), out _).Should().BeFalse();
            (new Quantity(1m, "h") == new Quantity(60m, "min")).Should().BeTrue();

            // Small values must not be lost by rounding in the (larger) canonical unit
            new Quantity(1m, "ng").Should().NotBe(new Quantity(0.002m, "ug"));
            (new Quantity(1m, "ng") < new Quantity(0.002m, "ug")).Should().BeTrue();
            new Quantity(1m, "pg").Should().Be(new Quantity(0.001m, "ng"));

            // Very different scales: the conversion to the smaller unit overflows, so the other way around is used
            (new Quantity(1m, "Ym") > new Quantity(1m, "ym")).Should().BeTrue();

            // UCUM annotations are dimensionless
            (new Quantity(1m, "{score}") == new Quantity(1m)).Should().BeTrue();

            // Equal quantities must have the same hash code, also when their units differ
            kg.GetHashCode().Should().Be(new Quantity(3140m, "g").GetHashCode());
            new Quantity(1m, "d").GetHashCode().Should().Be(Quantity.ForCalendarDuration(1m, "day").GetHashCode());
            new Quantity(1000.000000004m, "kg").GetHashCode().Should().Be(new Quantity(1000.000000001m, "kg").GetHashCode());
            new Quantity(1m, "g", QuantityUnitSystem.CalendarDuration).Invoking(q => q.GetHashCode()).Should().NotThrow();
        }

        [TestMethod]
        public void IncomparableUcumUnits()
        {
            // Units that the UCUM library cannot convert linearly, or that have no canonical form, cannot be compared
            new Quantity(37m, "Cel").TryCompareTo(new Quantity(310m, "K"), out _).Should().BeFalse();
            new Quantity(1m, "g").TryCompareTo(new Quantity(1m, "[s]"), out _).Should().BeFalse();

            // Units with a different dimension cannot be compared, even though the UCUM library's TryConvertTo() converts them
            new Quantity(1m, "m").TryCompareTo(new Quantity(1m, "m2"), out _).Should().BeFalse();
            new Quantity(1m, "s").TryCompareTo(new Quantity(1m, "Hz"), out _).Should().BeFalse();
            new Quantity(1m, "mg/dL").TryCompareTo(new Quantity(4m, "kg/m2"), out _).Should().BeFalse();
            new Quantity(0.001m, "m").TryEquals(new Quantity(1m, "L"), Hl7.Fhir.ElementModel.Types.QuantityComparison.None, out _).Should().BeFalse();
            ((ICqlEquatable)new Quantity(1m, "cm")).IsEquivalentTo(new Quantity(1m, "cm3")).Should().BeFalse();

            // Calendar durations from week down convert like their UCUM counterparts, also to other UCUM time units
            Quantity.ForCalendarDuration(7m, "day").TryCompareTo(new Quantity(1m, "wk"), out var r).Should().BeTrue();
            r.Should().Be(0);
            Quantity.ForCalendarDuration(1m, "day").TryCompareTo(new Quantity(1m, "d"), out r).Should().BeTrue();
            r.Should().Be(0);
            Quantity.ForCalendarDuration(2m, "hour").TryCompareTo(new Quantity(7.2m, "ks"), out r).Should().BeTrue();
            r.Should().Be(0);
            Quantity.ForCalendarDuration(1m, "day").TryCompareTo(new Quantity(1m, "m"), out _).Should().BeFalse();
        }

        [TestMethod]
        public void EquivalenceRoundsToLeastPreciseValue()
        {
            ICqlEquatable fourGrams = new Quantity(4m, "g");

            fourGrams.IsEquivalentTo(new Quantity(4000m, "mg")).Should().BeTrue();
            fourGrams.IsEquivalentTo(new Quantity(4040m, "mg")).Should().BeTrue();
            fourGrams.IsEquivalentTo(new Quantity(4.4m, "g")).Should().BeTrue();
            fourGrams.IsEquivalentTo(new Quantity(4600m, "mg")).Should().BeFalse();
            ((ICqlEquatable)new Quantity(4.0m, "g")).IsEquivalentTo(new Quantity(4040m, "mg")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(4.01m, "g")).IsEquivalentTo(new Quantity(4040m, "mg")).Should().BeFalse();
            ((ICqlEquatable)new Quantity(1m, "cm")).IsEquivalentTo(new Quantity(1m, "mm")).Should().BeFalse();
            fourGrams.IsEquivalentTo(new Quantity(4m, "m")).Should().BeFalse();

            // The precision is that of the values as written: 1 'kg' is precise to the kilogram, as is 1400 'g' after rounding
            ((ICqlEquatable)new Quantity(1m, "kg")).IsEquivalentTo(new Quantity(1400m, "g")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1400m, "g")).IsEquivalentTo(new Quantity(1m, "kg")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1m, "kg")).IsEquivalentTo(new Quantity(1.4m, "kg")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1.0m, "kg")).IsEquivalentTo(new Quantity(1000.4m, "g")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1.000m, "kg")).IsEquivalentTo(new Quantity(1000.4m, "g")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1.001m, "kg")).IsEquivalentTo(new Quantity(1000.4m, "g")).Should().BeFalse();

            // Values with the same unit are not rounded in the (larger) canonical unit
            ((ICqlEquatable)new Quantity(4000m, "mg")).IsEquivalentTo(new Quantity(4400m, "mg")).Should().BeFalse();
            ((ICqlEquatable)new Quantity(100m, "mg")).IsEquivalentTo(new Quantity(149m, "mg")).Should().BeFalse();
            ((ICqlEquatable)new Quantity(1m, "ng")).IsEquivalentTo(new Quantity(2m, "ng")).Should().BeFalse();
            ((ICqlEquatable)new Quantity(1m, "ng")).IsEquivalentTo(new Quantity(0.001m, "ug")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1m, "[in_i]")).IsEquivalentTo(new Quantity(3m, "cm")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1.01m, "[in_i]")).IsEquivalentTo(new Quantity(2.5m, "cm")).Should().BeFalse();

            // Ratios that are not a power of ten: rounded in the unit of the least precise value
            ((ICqlEquatable)new Quantity(1m, "d")).IsEquivalentTo(new Quantity(15m, "h")).Should().BeTrue();   // 0.625 d
            ((ICqlEquatable)new Quantity(1m, "d")).IsEquivalentTo(new Quantity(30m, "h")).Should().BeTrue();   // 1.25 d
            ((ICqlEquatable)new Quantity(1m, "d")).IsEquivalentTo(new Quantity(40m, "h")).Should().BeFalse();  // 1.67 d
            ((ICqlEquatable)new Quantity(1m, "[lb_av]")).IsEquivalentTo(new Quantity(14m, "[oz_av]")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1m, "[lb_av]")).IsEquivalentTo(new Quantity(25m, "[oz_av]")).Should().BeFalse();
            ((ICqlEquatable)new Quantity(1.0625m, "[lb_av]")).IsEquivalentTo(new Quantity(17m, "[oz_av]")).Should().BeTrue();
            ((ICqlEquatable)new Quantity(1.0625m, "[lb_av]")).IsEquivalentTo(new Quantity(18m, "[oz_av]")).Should().BeFalse();
        }

        public enum Comparison
        {
            LessThan,
            Equals,
            GreaterThan
        }

        // public static IEnumerable<object?[]> ArithmeticTestdata => new[]
        //         {
        //             ["25 'kg'", "5 'kg'", "30 'kg'" , (object)Quantity.Add],
        //             ["25000 'g'", "1000 'g'", "26000 'g'", (object)Quantity.Add],
        //             ["3 '[in_i]'", "2 '[in_i]'", "5 '[in_i]'", (object)Quantity.Add],
        //             ["4.0 'kg.m/s2'", "2.0 'kg.m/s2'", "6.0 'kg.m/s2'", (object)Quantity.Add],
        //             ["3 'm'", "0.03 'm'", "3.03 'm'", (object)Quantity.Add],
        //             ["3 'm'", "0 'm'","3 'm'", (object)Quantity.Add],
        //             ["3 'm'", "-0.8 'm'", "2.2 'm'", (object)Quantity.Add],
        //             ["3 'm'", "0 'kg'", null, (object)Quantity.Add],
        //             ["25000 'g'", "500 'g'", "24500 'g'", (object)Quantity.Substract],
        //             ["25000 'g'", "25001 'g'", "-1 'g'", (object)Quantity.Substract],
        //             ["1 '[in_i]'", "2 'kg'", null, (object)Quantity.Substract],
        //             ["25 'm'", "20 'm'", "500 '(m).(m)'", (object)Quantity.Multiply],
        //             ["2.0 'cm'", "9 'kg'", "18 '(cm).(kg)'", (object)Quantity.Multiply],
        //             ["14.4 'km'", "2.0 'h'", "7.2 '(km)/(h)'", (object)Quantity.Divide],
        //             ["9 'm2'", "3 'm'", "3 '(m2)/(m)'", (object)Quantity.Divide],
        //             ["6 'm'", "3 'm'", "2 '(m)/(m)'", (object)Quantity.Divide],
        //             new[] { "3 'm'", "0 'cm'", null, (object)Quantity.Divide }
        //         };


        // [TestMethod]
        // [DynamicData(nameof(ArithmeticTestdata))]
        // public void ArithmeticOperationsTests(string left, string right, object result, Func<Quantity, Quantity, Result<Quantity>> operation)
        // {
        //     Quantity.TryParse(left, out var q1).Should().BeTrue();
        //     Quantity.TryParse(right, out var q2).Should().BeTrue();
        //
        //     var opResult = operation(q1!, q2!);
        //
        //     if (result is string r && Quantity.TryParse(r, out var q3))
        //     {
        //         opResult.ValueOrDefault().Should().Be(q3);
        //     }
        //     else
        //     {
        //         opResult.Should().BeAssignableTo<IFailed>();
        //     }
        // }

        [TestMethod]
        public void IsNullWhenInvalid()
        {
            Quantity.TryParse("hi", out var parsed).Should().BeFalse();
            parsed.Should().BeNull();
        }
    }
}