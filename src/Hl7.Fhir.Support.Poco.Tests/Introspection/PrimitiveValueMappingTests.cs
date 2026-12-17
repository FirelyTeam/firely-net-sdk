/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using FluentAssertions;
using Hl7.Fhir.Introspection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.Fhir.Support.Poco.Tests
{
    /// <summary>
    /// The value of a FHIR primitive is mapped to the System (CQL) type that represents it.
    /// </summary>
    [TestClass]
    public class PrimitiveValueMappingTests
    {
        [TestMethod]
        [DataRow("boolean", typeof(P.Boolean))]
        [DataRow("integer", typeof(P.Integer))]
        [DataRow("decimal", typeof(P.Decimal))]
        [DataRow("date", typeof(P.Date))]
        [DataRow("dateTime", typeof(P.DateTime))]
        [DataRow("instant", typeof(P.DateTime))]
        [DataRow("time", typeof(P.Time))]
        [DataRow("string", typeof(P.String))]
        [DataRow("code", typeof(P.String))]
        public void PrimitiveValueIsMappedToSystemType(string fhirType, Type expected)
        {
            var mapping = ModelInspector.Base.FindClassMapping(fhirType);
            mapping.Should().NotBeNull();
            mapping!.PrimitiveValueProperty!.FhirType.Should().Equal(expected);
        }
    }
}
