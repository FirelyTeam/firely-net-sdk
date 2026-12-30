/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using FluentAssertions;
using Hl7.Fhir.ElementModel.Types;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Hl7.Fhir.ElementModel.Tests
{
    [TestClass]
    public class DecimalBoundaryTests
    {
        [TestMethod]
        [DataRow("1.587", null, "1.58650000", "1.58750000")]
        [DataRow("1.587", 2, "1.58", "1.59")]
        [DataRow("-1.587", 2, "-1.59", "-1.58")]
        [DataRow("120", 2, "119.50", "120.50")]
        [DataRow("9.95", 1, "9.9", "10.0")]
        [DataRow("0", 0, "0", "1")]
        [DataRow("0.0", null, "-0.05000000", "0.05000000")]
        [DataRow("-0.0034", 1, "0.0", "0.0")]
        [DataRow("1.587", 16, "1.5865000000000000", "1.5875000000000000")]
        public void DecimalBoundaries(string value, int? precision, string low, string high)
        {
            var d = Decimal.Parse(value);

            d.LowBoundary(precision)!.ToString().Should().Be(low);
            d.HighBoundary(precision)!.ToString().Should().Be(high);
        }

        [TestMethod]
        [DataRow("1.587", -1)]
        [DataRow("1.587", 17)]
        [DataRow("100000000000000000000000.0", null)]
        public void UnsupportedDecimalBoundaryIsNull(string value, int? precision)
        {
            var d = Decimal.Parse(value);

            d.LowBoundary(precision).Should().BeNull();
            d.HighBoundary(precision).Should().BeNull();
        }

        [TestMethod]
        public void QuantityBoundariesKeepTheUnit()
        {
            var q = new Quantity(2.1m, "cm");

            q.LowBoundary(2).Should().Be(new Quantity(2.05m, "cm"));
            q.HighBoundary(2)!.ToString().Should().Be("2.15 'cm'");
            q.LowBoundary(17).Should().BeNull();
            q.HighBoundary(-1).Should().BeNull();
        }

        [TestMethod]
        public void QuantityBoundariesKeepTheUnitSystem()
        {
            var q = Quantity.ForCalendarDuration(3m, "year");

            q.LowBoundary(1).Should().Be(Quantity.ForCalendarDuration(2.5m, "year"));
            q.HighBoundary(1)!.System.Should().Be(QuantityUnitSystem.CalendarDuration);
        }
    }
}
