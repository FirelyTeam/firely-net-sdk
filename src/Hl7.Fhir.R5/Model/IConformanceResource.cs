/*
  Copyright (c) 2011-2012, HL7, Inc
  All rights reserved.
  
  Redistribution and use in source and binary forms, with or without modification, 
  are permitted provided that the following conditions are met:
  
   * Redistributions of source code must retain the above copyright notice, this 
     list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above copyright notice, 
     this list of conditions and the following disclaimer in the documentation 
     and/or other materials provided with the distribution.
   * Neither the name of HL7 nor the names of its contributors may be used to 
     endorse or promote products derived from this software without specific 
     prior written permission.
  
  THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND 
  ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED 
  WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. 
  IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, 
  INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT 
  NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR 
  PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, 
  WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) 
  ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE 
  POSSIBILITY OF SUCH DAMAGE.
  
*/

using System;

#nullable enable

namespace Hl7.Fhir.Model;

public partial class SearchParameter : IVersionableConformanceResource;

public partial class OperationDefinition : IVersionableConformanceResource;

public partial class MessageDefinition : IVersionableConformanceResource;

public partial class ImplementationGuide : IVersionableConformanceResource;

public partial class CompartmentDefinition : IVersionableConformanceResource;

public partial class ConceptMap : IVersionableConformanceResource;

public partial class NamingSystem : IVersionableConformanceResource;
public partial class StructureMap : IVersionableConformanceResource;
public partial class GraphDefinition : IVersionableConformanceResource;

public partial class TestScript : IVersionableConformanceResource;

public partial class Library : IVersionableConformanceResource;

public partial class Questionnaire : IVersionableConformanceResource;

public partial class TerminologyCapabilities : IVersionableConformanceResource;

// Canonical resources (structuredefinition-implements) that only implemented ICanonicalResource,
// see #3761. MedicationKnowledge is left out: it has neither url nor version.
// Members for elements the resource does not have are explicit interface implementations that throw on set.

public partial class ActivityDefinition : IVersionableConformanceResource;

public partial class ActorDefinition : IVersionableConformanceResource;

public partial class ChargeItemDefinition : IVersionableConformanceResource;

public partial class Citation : IVersionableConformanceResource;

public partial class EventDefinition : IVersionableConformanceResource;

public partial class Evidence : IVersionableConformanceResource;

public partial class EvidenceVariable : IVersionableConformanceResource;

public partial class ExampleScenario : IVersionableConformanceResource;

public partial class Measure : IVersionableConformanceResource;

public partial class ObservationDefinition : IVersionableConformanceResource;

public partial class PlanDefinition : IVersionableConformanceResource;

public partial class Requirements : IVersionableConformanceResource;

public partial class SpecimenDefinition : IVersionableConformanceResource;

public partial class SubscriptionTopic : IVersionableConformanceResource;

public partial class TestPlan : IVersionableConformanceResource;

public partial class ConditionDefinition : IVersionableConformanceResource
{
    string? IConformanceResource.Purpose
    {
        get => null;
        set => throw new NotImplementedException("Resource ConditionDefinition does not implement IConformanceResource.purpose");
    }

    Markdown? IConformanceResource.PurposeElement
    {
        get => null;
        set => throw new NotImplementedException("Resource ConditionDefinition does not implement IConformanceResource.purpose");
    }
}

public partial class EvidenceReport : IConformanceResource
{
    string? IConformanceResource.Name
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.name");
    }

    FhirString? IConformanceResource.NameElement
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.name");
    }

    string? IConformanceResource.Description
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.description");
    }

    Markdown? IConformanceResource.DescriptionElement
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.description");
    }

    string? IConformanceResource.Purpose
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.purpose");
    }

    Markdown? IConformanceResource.PurposeElement
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.purpose");
    }

    bool? IConformanceResource.Experimental
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.experimental");
    }

    FhirBoolean? IConformanceResource.ExperimentalElement
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.experimental");
    }

    string? IConformanceResource.Date
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.date");
    }

    FhirDateTime? IConformanceResource.DateElement
    {
        get => null;
        set => throw new NotImplementedException("Resource EvidenceReport does not implement IConformanceResource.date");
    }
}
