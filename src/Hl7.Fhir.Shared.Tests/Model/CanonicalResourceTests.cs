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
using Hl7.Fhir.Specification.Source;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Hl7.Fhir.Tests.Model
{
    /// <summary>
    /// Checks that every canonical resource implements <see cref="IConformanceResource"/>, and that
    /// <see cref="IVersionableConformanceResource"/> is implemented exactly by the canonical resources that have
    /// a business version (see issues #3761 and #3792; the design was reviewed in PR #3772).
    /// </summary>
    /// <remarks>This file is shared with the STU3 test project, so it refers to resource types by name only.</remarks>
    [TestClass]
    public class CanonicalResourceTests
    {
        private static ModelInspector Inspector => ModelInfo.ModelInspector;

        // STU3 and R4: resources with structuredefinition-codegen-super = MetadataResource.
        private static readonly string[] STU3_CANONICAL =
        [
            "ActivityDefinition", "CapabilityStatement", "CodeSystem", "CompartmentDefinition", "ConceptMap",
            "DataElement", "ExpansionProfile", "GraphDefinition", "ImplementationGuide", "Library", "Measure",
            "MessageDefinition", "NamingSystem", "OperationDefinition", "PlanDefinition", "Questionnaire",
            "SearchParameter", "ServiceDefinition", "StructureDefinition", "StructureMap", "TestScript", "ValueSet",
        ];

        private static readonly string[] R4_CANONICAL =
        [
            "ActivityDefinition", "CapabilityStatement", "ChargeItemDefinition", "CodeSystem", "CompartmentDefinition",
            "ConceptMap", "EffectEvidenceSynthesis", "EventDefinition", "Evidence", "EvidenceVariable",
            "ExampleScenario", "GraphDefinition", "ImplementationGuide", "Library", "Measure", "MessageDefinition",
            "NamingSystem", "OperationDefinition", "PlanDefinition", "Questionnaire", "ResearchDefinition",
            "ResearchElementDefinition", "RiskEvidenceSynthesis", "SearchParameter", "StructureDefinition",
            "StructureMap", "TerminologyCapabilities", "TestScript", "ValueSet",
        ];

        // R4B has no machine-readable marker; derived from the url element definitions.
        private static readonly string[] R4B_CANONICAL =
        [
            "ActivityDefinition", "CapabilityStatement", "ChargeItemDefinition", "Citation", "CodeSystem",
            "CompartmentDefinition", "ConceptMap", "EventDefinition", "Evidence", "EvidenceReport", "EvidenceVariable",
            "ExampleScenario", "GraphDefinition", "ImplementationGuide", "Library", "Measure", "MessageDefinition",
            "NamingSystem", "OperationDefinition", "PlanDefinition", "Questionnaire", "ResearchDefinition",
            "ResearchElementDefinition", "SearchParameter", "StructureDefinition", "StructureMap", "SubscriptionTopic",
            "TerminologyCapabilities", "TestScript", "ValueSet",
        ];

        // R5: resources with structuredefinition-implements. This includes MedicationKnowledge, which has neither
        // url nor version.
        private static readonly string[] R5_CANONICAL =
        [
            "ActivityDefinition", "ActorDefinition", "CapabilityStatement", "ChargeItemDefinition", "Citation",
            "CodeSystem", "CompartmentDefinition", "ConceptMap", "ConditionDefinition", "EventDefinition", "Evidence",
            "EvidenceReport", "EvidenceVariable", "ExampleScenario", "GraphDefinition", "ImplementationGuide",
            "Library", "Measure", "MedicationKnowledge", "MessageDefinition", "NamingSystem", "ObservationDefinition",
            "OperationDefinition", "PlanDefinition", "Questionnaire", "Requirements", "SearchParameter",
            "SpecimenDefinition", "StructureDefinition", "StructureMap", "SubscriptionTopic", "TerminologyCapabilities",
            "TestPlan", "TestScript", "ValueSet",
        ];

        private static string[] ExpectedCanonical => Inspector.FhirRelease switch
        {
            FhirRelease.STU3 => STU3_CANONICAL,
            FhirRelease.R4 => R4_CANONICAL,
            FhirRelease.R4B => R4B_CANONICAL,
            FhirRelease.R5 => R5_CANONICAL,
            var other => throw new NotSupportedException($"No expectations for release {other}."),
        };

        // Canonical resources without a url element: setting IConformanceResource.Url throws for these.
        private static bool HasNoUrlElement(string name) =>
            (name == "NamingSystem" && Inspector.FhirRelease < FhirRelease.R5) ||
            (name == "MedicationKnowledge" && Inspector.FhirRelease >= FhirRelease.R5);

        private static IEnumerable<Type> ResourceTypes =>
            ModelInfo.FhirCsTypeToString.Keys.Where(t => typeof(Resource).IsAssignableFrom(t) && !t.IsAbstract);

        private static string NameOf(Type type) => ModelInfo.GetFhirTypeNameForType(type)!;

        private static bool HasSingleElement(Type type, string elementName, string fhirTypeName) =>
            Inspector.FindOrImportClassMapping(type)?.FindMappedElementByName(elementName) is { IsCollection: false } element &&
            element.PropertyTypeMapping.Name == fhirTypeName;

        [TestMethod]
        public void ExactlyTheCanonicalResourcesImplementIConformanceResource()
        {
            var actual = ResourceTypes.Where(t => typeof(IConformanceResource).IsAssignableFrom(t)).Select(NameOf);
            actual.Should().BeEquivalentTo(ExpectedCanonical);

            foreach (var name in ExpectedCanonical)
                ModelInfo.IsConformanceResource(name).Should().BeTrue(name);
        }

        [TestMethod]
        [DataRow("Patient")]
        [DataRow("Device")]             // has 'url' and 'version' elements, but is not a canonical resource
        [DataRow("DeviceDefinition")]
        [DataRow("Contract")]
        public void NonCanonicalResourcesDoNotImplementIConformanceResource(string name)
        {
            ModelInfo.IsConformanceResource(name).Should().BeFalse();
        }

        [TestMethod]
        public void VersionableResourcesHaveAVersionElement()
        {
            foreach (var type in ResourceTypes.Where(t => typeof(IVersionableConformanceResource).IsAssignableFrom(t)))
            {
                HasSingleElement(type, "version", "string").Should().BeTrue($"{NameOf(type)} implements IVersionableConformanceResource");

                var resource = (IVersionableConformanceResource)Activator.CreateInstance(type)!;
                resource.Version = "1.2.3";
                resource.Version.Should().Be("1.2.3", NameOf(type));
                resource.VersionElement.Value.Should().Be("1.2.3", NameOf(type));
            }
        }

        [TestMethod]
        public void CanonicalResourcesWithAVersionElementAreVersionable()
        {
            // The direction package tools depend on: if a canonical resource has a business version, it can be
            // set through IVersionableConformanceResource.
            foreach (var type in ResourceTypes.Where(t => typeof(IConformanceResource).IsAssignableFrom(t)))
            {
                if (HasSingleElement(type, "version", "string"))
                    typeof(IVersionableConformanceResource).IsAssignableFrom(type).Should().BeTrue(NameOf(type));
            }
        }

        [TestMethod]
        public void UrlCanBeSetOnCanonicalResources()
        {
            foreach (var type in ResourceTypes.Where(t => typeof(IConformanceResource).IsAssignableFrom(t)))
            {
                var name = NameOf(type);
                var resource = (IConformanceResource)Activator.CreateInstance(type)!;
                var set = () => resource.Url = "http://example.org/fhir/" + name;

                if (HasNoUrlElement(name))
                {
                    HasSingleElement(type, "url", "uri").Should().BeFalse(name);
                    set.Should().Throw<NotImplementedException>(name);
                }
                else
                {
                    HasSingleElement(type, "url", "uri").Should().BeTrue(name);
                    set.Should().NotThrow(name);
                    resource.Url.Should().Be("http://example.org/fhir/" + name);
                }
            }
        }

        [TestMethod]
        public void InterfaceMembersMatchTheElementsOfEachResource()
        {
            // A stub on a type that does have the element would silently hide the real property through the
            // interface; a missing stub would not compile. So check every member against the class mapping:
            // existing elements must round-trip through the interface, absent ones must read null and throw on set.
            var members = typeof(IConformanceResource).GetProperties()
                .Concat(typeof(IVersionableConformanceResource).GetProperties())
                // skip lists (Contact, UseContext), but keep nullables (Status, Experimental)
                .Where(p => !p.Name.EndsWith("Element") &&
                    (!p.PropertyType.IsGenericType || Nullable.GetUnderlyingType(p.PropertyType) != null))
                .ToList();

            foreach (var type in ResourceTypes.Where(t => typeof(IConformanceResource).IsAssignableFrom(t)))
            {
                var name = NameOf(type);
                var mapping = Inspector.FindOrImportClassMapping(type)!;

                foreach (var member in members.Where(m => m.DeclaringType!.IsAssignableFrom(type)))
                {
                    var elementName = char.ToLowerInvariant(member.Name[0]) + member.Name.Substring(1);
                    var element = member.DeclaringType!.GetProperty(member.Name + "Element")!;
                    var resource = Activator.CreateInstance(type)!;
                    var because = $"{name}.{elementName}";

                    // the element must exist with the type of the interface member; an element of another type
                    // (such as R5 MedicationKnowledge.name, which is a list) is incompatible and gets a stub as well
                    var classElement = type.GetProperty(element.Name, BindingFlags.Public | BindingFlags.Instance);

                    if (mapping.FindMappedElementByName(elementName) is not null && classElement?.PropertyType == element.PropertyType)
                    {
                        var value = sampleValue(member.Name);
                        member.SetValue(resource, value);
                        member.GetValue(resource).Should().Be(value, because);
                        element.GetValue(resource).Should().NotBeNull(because);
                    }
                    else if (name == "NamingSystem" && elementName == "url")
                    {
                        // Url is derived from the preferred uniqueId; it is null on an empty NamingSystem.
                        member.GetValue(resource).Should().BeNull(because);
                    }
                    else
                    {
                        member.GetValue(resource).Should().BeNull(because);
                        element.GetValue(resource).Should().BeNull(because);
                        var set = () => member.SetValue(resource, sampleValue(member.Name));
                        set.Should().Throw<System.Reflection.TargetInvocationException>(because)
                            .WithInnerException<NotImplementedException>();
                    }
                }
            }

            static object sampleValue(string member) => member switch
            {
                "Url" => "http://example.org/fhir/test",
                "Date" => "2026-01-01",
                "Status" => PublicationStatus.Active,
                "Experimental" => true,
                _ => "test-" + member,
            };
        }

        [TestMethod]
        public void KnowledgeResourcesResolveByCanonicalUrl()
        {
            // InMemoryResourceResolver only indexes resources that implement IConformanceResource.
            var measure = new Measure { Id = "m1", Url = "http://example.org/fhir/Measure/m1", Version = "1.0.0" };
            var resolver = new InMemoryResourceResolver(measure);

            resolver.ResolveByCanonicalUri(measure.Url).Should().BeSameAs(measure);
            resolver.ResolveByCanonicalUri(measure.Url + "|1.0.0").Should().BeSameAs(measure);
            resolver.ResolveByCanonicalUri(measure.Url + "|2.0.0").Should().BeNull();
        }
    }
}
