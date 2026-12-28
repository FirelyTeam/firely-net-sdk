/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using FluentAssertions;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.FhirPath;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Hl7.FhirPath;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace Hl7.FhirPath.R4.Tests
{
    /// <summary>
    /// An instant must keep the precision it was written with, on every route by which it reaches FHIRPath (#3747).
    /// </summary>
    [TestClass]
    public class InstantPrecisionTests
    {
        [ClassInitialize]
        public static void Initialize(TestContext _) => FhirPathCompiler.DefaultSymbolTable.AddFhirExtensions();

        private static IEnumerable<ITypedElement> allRoutes(string literal)
        {
            var observation = new Observation { IssuedElement = new Instant { JsonValue = literal } };

            yield return observation.ToPocoNode();
            yield return observation.ToTypedElementLegacy(ModelInfo.ModelInspector);
            yield return FhirJsonNode.Parse($$"""{"resourceType":"Observation","issued":"{{literal}}"}""")
                .ToTypedElement(ModelInfo.ModelInspector);
            yield return FhirXmlNode.Parse($"""<Observation xmlns="http://hl7.org/fhir"><issued value="{literal}"/></Observation>""")
                .ToTypedElement(ModelInfo.ModelInspector);
        }

        [TestMethod]
        [DataRow("2015-02-07T13:28:17Z", 14)]
        [DataRow("2015-02-07T13:28:17+02:00", 14)]
        [DataRow("2015-02-07T13:28:17.0Z", 15)]
        [DataRow("2015-02-07T13:28:17.000-05:00", 17)]
        [DataRow("2015-02-07T13:28:17.12345Z", 19)]
        public void InstantKeepsItsWrittenPrecision(string literal, int expected)
        {
            foreach (var root in allRoutes(literal))
            {
                root.Scalar("Observation.issued.precision()").Should().Be(expected);
                root.Scalar("Observation.issued.toString()").Should().Be(literal);
            }
        }

        [TestMethod]
        public void InstantSetFromDateTimeOffsetHasThePrecisionOfItsSerializedForm()
        {
            // The same as for a FhirDateTime built from a DateTimeOffset, and as after a serialization roundtrip.
            var whole = new DateTimeOffset(2015, 2, 7, 13, 28, 17, TimeSpan.Zero);

            new Instant(whole).Scalar("$this.precision()").Should().Be(14);
            new FhirDateTime(whole).Scalar("$this.precision()").Should().Be(14);
            new Instant(whole.AddMilliseconds(123)).Scalar("$this.precision()").Should().Be(17);
        }

        [TestMethod]
        [DataRow("issued = @2015-02-07T13:28:17Z")]
        [DataRow("issued = @2015-02-07T13:28:17.000Z")]
        [DataRow("issued = @2015-02-07T14:28:17+01:00")]
        [DataRow("issued ~ @2015-02-07T13:28:17Z")]
        [DataRow("issued != @2015-02-07T13:28:17.001Z")]
        [DataRow("issued <= @2015-02-07T13:28:17Z and issued >= @2015-02-07T13:28:17Z")]
        [DataRow("issued < @2015-02-07T13:28:17.001Z")]
        [DataRow("issued > @2015-02-07T13:28:16.999Z")]
        [DataRow("issued = effective")]
        [DataRow("(issued | effective).count() = 1")]
        [DataRow("(issued + 1 second) = @2015-02-07T13:28:18Z")]
        [DataRow("issued is instant")]
        public void InstantComparesByValue(string expression)
        {
            var observation = new Observation
            {
                IssuedElement = new Instant { JsonValue = "2015-02-07T13:28:17Z" },
                Effective = new FhirDateTime("2015-02-07T13:28:17Z")
            };

            observation.IsTrue(expression).Should().BeTrue();
        }

        [TestMethod]
        public void LastUpdatedKeepsItsWrittenPrecision()
        {
            var patient = new Patient
            {
                Meta = new Meta { LastUpdatedElement = new Instant { JsonValue = "2015-02-07T13:28:17.12345Z" } }
            };

            patient.Scalar("meta.lastUpdated.precision()").Should().Be(19);
        }

        [TestMethod]
        public void BoundariesOfAnInstantInWholeSecondsSpanThatSecond()
        {
            var instant = new Instant { JsonValue = "2015-02-07T13:28:17Z" };

            instant.IsTrue("$this.lowBoundary() = @2015-02-07T13:28:17.000Z").Should().BeTrue();
            instant.IsTrue("$this.highBoundary() = @2015-02-07T13:28:17.999Z").Should().BeTrue();
        }

        [TestMethod]
        [DataRow("2015-02-07T13:28:17")] // no offset
        [DataRow("2015-02-07")]
        [DataRow("nonsense")]
        public void InvalidInstantHasItsTextAsValue(string literal)
        {
            var instant = new Instant { JsonValue = literal };

            ((ITypedElement)instant.ToPocoNode()).Value.Should().Be(literal);
            instant.ToTypedElementLegacy(ModelInfo.ModelInspector).Value.Should().Be(literal);
        }
    }
}
