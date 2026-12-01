/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using FluentAssertions;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Model;
using Hl7.Fhir.Specification;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Hl7.Fhir.Tests.Model
{
    // This file is shared by the STU3 test project, so it refers to resource types by name only.
    [TestClass]
    public class CanonicalResourceTests
    {
        private static ModelInspector Inspector => ModelInfo.ModelInspector;

        private static IEnumerable<Type> ResourceTypes =>
            ModelInfo.FhirCsTypeToString.Keys.Where(t => typeof(Resource).IsAssignableFrom(t) && !t.IsAbstract);

        [TestMethod]
        [DataRow("StructureDefinition")]
        [DataRow("ValueSet")]
        [DataRow("CodeSystem")]
        [DataRow("SearchParameter")]
        public void CoreConformanceResourcesHaveUrlAndVersion(string name)
        {
            Inspector.IsCanonicalResource(name).Should().BeTrue();
            Inspector.HasCanonicalUrl(name).Should().BeTrue();
            Inspector.HasVersion(name).Should().BeTrue();
        }

        [TestMethod]
        [DataRow("Patient")]
        [DataRow("Device")]             // has 'url' and 'version' elements, but is not a canonical resource
        [DataRow("DeviceDefinition")]
        [DataRow("Contract")]
        [DataRow("NoSuchResource")]
        [DataRow("string")]
        public void NonCanonicalTypesAreNotReported(string name)
        {
            Inspector.IsCanonicalResource(name).Should().BeFalse();
            Inspector.HasCanonicalUrl(name).Should().BeFalse();
            Inspector.HasVersion(name).Should().BeFalse();
        }

        [TestMethod]
        public void NamingSystemReflectsItsElements()
        {
            Inspector.IsCanonicalResource("NamingSystem").Should().BeTrue();

            // NamingSystem only got 'url' and 'version' in R5.
            var hasUrlAndVersion = Inspector.FhirRelease >= FhirRelease.R5;
            Inspector.HasCanonicalUrl("NamingSystem").Should().Be(hasUrlAndVersion);
            Inspector.HasVersion("NamingSystem").Should().Be(hasUrlAndVersion);
        }

        [TestMethod]
        public void R5CanonicalResourcesWithoutVersionAreReported()
        {
            if (Inspector.FhirRelease != FhirRelease.R5) return;

            // The R5 specification declares these as canonical resources although they lack (some of) the elements.
            Inspector.IsCanonicalResource("EvidenceReport").Should().BeTrue();
            Inspector.HasCanonicalUrl("EvidenceReport").Should().BeTrue();
            Inspector.HasVersion("EvidenceReport").Should().BeFalse();

            Inspector.IsCanonicalResource("MedicationKnowledge").Should().BeTrue();
            Inspector.HasCanonicalUrl("MedicationKnowledge").Should().BeFalse();
            Inspector.HasVersion("MedicationKnowledge").Should().BeFalse();
        }

        [TestMethod]
        public void NameAndTypeOverloadsAgree()
        {
            foreach (var type in ResourceTypes)
            {
                var name = ModelInfo.GetFhirTypeNameForType(type)!;
                Inspector.IsCanonicalResource(name).Should().Be(Inspector.IsCanonicalResource(type), name);
                Inspector.HasCanonicalUrl(name).Should().Be(Inspector.HasCanonicalUrl(type), name);
                Inspector.HasVersion(name).Should().Be(Inspector.HasVersion(type), name);
            }
        }

        [TestMethod]
        public void SettingReportedElementsThroughTheInterfacesDoesNotThrow()
        {
            foreach (var type in ResourceTypes)
            {
                if (Inspector.HasCanonicalUrl(type))
                    setThroughInterfaces(type, "Url", "http://example.org/fhir/Canonical/test");

                if (Inspector.HasVersion(type))
                    setThroughInterfaces(type, "Version", "1.2.3");
            }
        }

        private static void setThroughInterfaces(Type type, string propertyName, string value)
        {
            var interfaceProperties = type.GetInterfaces()
                .Select(i => i.GetProperty(propertyName))
                .Where(p => p is { CanWrite: true } && p.PropertyType == typeof(string))
                .ToList();

            foreach (var property in interfaceProperties)
            {
                var instance = Activator.CreateInstance(type)!;
                var set = () => property!.SetValue(instance, value);
                set.Should().NotThrow($"{type.Name} reports a '{propertyName}' element and implements {property!.DeclaringType!.Name}");
                property.GetValue(instance).Should().Be(value);
            }
        }
    }
}
