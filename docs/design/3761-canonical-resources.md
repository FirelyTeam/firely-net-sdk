# Identifying canonical resources and their `url`/`version` across FHIR releases

- Issue: [#3761](https://github.com/FirelyTeam/firely-net-sdk/issues/3761)
- Status: proposal, with a prototype of part 1 in this branch

## Problem

There is no single, reliable way in the SDK to ask "is this a canonical resource?" and then
get or set its `url` and business `version`, independent of the FHIR release. Tools that
build packages need this, for example to fill the package version into unversioned
canonical resources or to pin canonical references. Today they keep their own lists.

The SDK has three partial answers:

| Mechanism | Releases | Source | Problem |
|---|---|---|---|
| `IConformanceResource` / `IVersionableConformanceResource` | all | hand-written `Model/IConformanceResource.cs` per release, plus `Hl7.Fhir.Conformance` for 4 shared types | incomplete; patched type by type (#1391, #1902, #2576, #3515) |
| `ICanonicalResource` / `IMetadataResource` | R5, R6 | generated from `structuredefinition-implements` | does not exist before R5; misses the 4 types in `Hl7.Fhir.Conformance` |
| `ModelInspector.IsConformanceResource` | all | "implements `IConformanceResource`" | returns the hand list, not the canonical resources |

Interface members for elements a type does not have are hand-written `[Obsolete]` stubs whose
setter throws `NotImplementedException`. A caller cannot see in advance which members are safe.

## Findings

The spec marks canonical resources in a machine-readable way for STU3, R4 and R5.
The sets below are taken from the `profiles-resources.xml` bundled in
`Hl7.Fhir.Specification.Data.{STU3,R4,R5}`.

### STU3 and R4: `structuredefinition-codegen-super = MetadataResource`

The extension is on `StructureDefinition.baseDefinition`. fhir-codegen does not read it today.

| | STU3 | R4 |
|---|---|---|
| Types with the marker | 22 | 29 |
| Current hand list (incl. `Hl7.Fhir.Conformance`) | 18 | 17 |
| Marker but not hand list | ActivityDefinition, Measure, PlanDefinition, ServiceDefinition | ActivityDefinition, ChargeItemDefinition, EffectEvidenceSynthesis, EventDefinition, Evidence, EvidenceVariable, ExampleScenario, Measure, PlanDefinition, ResearchDefinition, ResearchElementDefinition, RiskEvidenceSynthesis |
| Hand list but not marker | none | none |

So the marker is a complete, correct source for the *set of types*. Two observations matter
for code generation:

1. **The marker does not guarantee the elements.** Marked types that lack `IConformanceResource` members:

   | Release | Type | Missing elements |
   |---|---|---|
   | STU3 | CompartmentDefinition | version |
   | STU3 | DataElement | description, purpose |
   | STU3 | ExpansionProfile, ImplementationGuide | purpose |
   | STU3, R4 | NamingSystem | url, version, purpose, experimental |
   | R4 | ChargeItemDefinition | name, purpose |
   | R4 | EffectEvidenceSynthesis, Evidence, EvidenceVariable, RiskEvidenceSynthesis | purpose, experimental |
   | R4 | ExampleScenario | description |
   | R4 | ImplementationGuide | purpose |

2. **Having a `url` element is not a substitute for the marker.** Contract, Device and
   DeviceDefinition (R4) and Device (STU3) have `url` and `version` elements but are not
   canonical resources (`Device.url` is a network address, `DeviceDefinition.version` is a
   list of available versions).

Also: STU3 DataElement has a `version` element but only implements `IConformanceResource`.

### R4B

**Out of scope.** No machine-readable marker was found, so R4B cannot be generated from the
spec, and R4B support is planned to be dropped when the SDK adds support for the release
version of R6, so a generator-side list would not be worth maintaining. R4B keeps its current hand-written `IConformanceResource.cs` unchanged, including the 13
canonical resources the issue reports as missing from it. The `ModelInspector` methods from
step 1 still work on R4B; they only report what its hand list declares.

If R4B is picked up later, finding 2 applies: the issue derived its set from `url` element
definitions plus MessageDefinition, and such a derivation must exclude Contract, Device and
DeviceDefinition.

### R5 and R6: `structuredefinition-implements`

Already used by fhir-codegen. All 35 R5 canonical resources are covered, but split over two
interfaces. The spec itself declares EvidenceReport (no `version`) and MedicationKnowledge
(no `url`, no `version`) as implementing MetadataResource. R5 is published, so this will
not change; the SDK has to live with it, and `HasCanonicalUrl`/`HasVersion` report both
correctly.

In R6 the inconsistency is going away. The SDK's R6 model (`6.0.0-ballot3`) no longer has
EvidenceReport, but MedicationKnowledge is still declared canonical with stubbed `url` and
`version`. The current R6 build on build.fhir.org (checked 2026-12-01) has neither resource
in its resource list, so regenerating R6 from a newer build removes MedicationKnowledge and
its stubs.

R6 NamingSystem lacks the `IVersionableConformanceResource` declaration that #3515 added to
the other releases.

## Proposal

### 1. Non-throwing introspection in `ModelInspector`

```csharp
public bool IsCanonicalResource(Type type);   // + string overload
public bool HasCanonicalUrl(Type type);       // + string overload
public bool HasVersion(Type type);            // + string overload
```

- `IsCanonicalResource`: the type is a resource implementing `IConformanceResource` or the
  release's `ICanonicalResource`.
- `HasCanonicalUrl` / `HasVersion`: the type is a canonical resource and its class mapping
  has a single `url` (`uri`) / `version` (`string`) element. The `[Obsolete]` stubs are not
  part of the class mapping, so they are never reported.

These are additive members on a public class; `IModelInfo` is deliberately not changed,
because adding members to it would break implementers.

Results on the current code (from the tests in this branch):

| Release | `IsCanonicalResource` | Reported without `url` / `version` |
|---|---|---|
| STU3 | 18 | NamingSystem (neither), CompartmentDefinition (no version) |
| R4 | 17 | NamingSystem (neither) |
| R4B | 17 | NamingSystem (neither) |
| R5 | 35 | EvidenceReport (no version), MedicationKnowledge (neither) |

`HasCanonicalUrl`/`HasVersion` are already correct. `IsCanonicalResource` inherits the gaps in
the hand lists until step 2 is done.

Open points:
- `ICanonicalResource` is defined per release, so Base matches it by full name. Step 3 removes
  this: once every canonical resource implements `IConformanceResource`, `IsCanonicalResource`
  returns the same as `IsConformanceResource` and can be dropped in favour of the existing
  method, with corrected documentation. `HasCanonicalUrl` and `HasVersion` stay.
- Temporary, STU3 DataElement only: it has a `version` element but is declared as
  `IConformanceResource`, so `HasVersion` is true while no implemented interface exposes
  `Version`. Until step 2 lands, callers can set the element through the class mapping. After
  step 2 every canonical resource with a `version` element implements
  `IVersionableConformanceResource`, so a `true` from `HasVersion` always means `Version` can be
  set through that interface. No other type in STU3, R4, R4B or R5 has this gap.

### 2. Generate the interface declarations in fhir-codegen

Generated files may not be edited by hand (see `claude.md`), so this is a change in
`CSharpFirely2` in [FHIR/fhir-codegen](https://github.com/FHIR/fhir-codegen):

- STU3, R4: read `structuredefinition-codegen-super = MetadataResource`.
- R5, R6: keep using `structuredefinition-implements`.
- R4B: out of scope; it keeps its hand-written list (see Findings).
- Every canonical resource implements at least `IConformanceResource` (step 3). It implements
  `IVersionableConformanceResource` when it has a `version` element; members it lacks,
  including `url` (STU3/R4 NamingSystem), become stubs.
- **Decision: keep the interface shape and generate throwing stubs** for the other members a
  type does not have (name, purpose, experimental, description). This replaces the hand lists
  completely. It adds throwing members for 6 of the new R4 types (ChargeItemDefinition,
  EffectEvidenceSynthesis, Evidence, EvidenceVariable, ExampleScenario,
  RiskEvidenceSynthesis); step 1 is what lets callers avoid them.

The generator already does this for R5/R6: `WriteInterfaceElementGettersAndSetters` in
`CSharpFirely2.cs` calls `writeEmptyGetterAndSetter` when a resource lacks an interface
element, which emits an explicit interface implementation whose getter returns `null` (or `[]`)
and whose setter throws `NotImplementedException("Resource X does not implement I.element")`.
Two things differ from today's hand-written STU3/R4 stubs:

- **Explicit instead of public.** The hand-written stubs are public properties marked
  `[Obsolete(..., true)]`, such as `ImplementationGuide.Purpose`. Generated stubs would be
  explicit interface implementations, so these public properties disappear. Code cannot
  compile against them today (the `Obsolete` is an error), but removing them is a binary
  change that the API compatibility check will report and that needs a suppression entry.
- **Interface source.** For R5/R6 the generator reads the members from the CanonicalResource
  and MetadataResource interface definitions in the spec. For STU3/R4 the `codegen-super`
  extension only decides *which* types are canonical resources.

  **Decision: STU3/R4 map onto the Base interfaces only.** The members come from
  `IConformanceResource` / `IVersionableConformanceResource` themselves: url, version, name,
  status, experimental, date, publisher, contact, useContext, description and purpose. For
  each marked type the generator checks these members and emits a stub for each one that is
  missing; the stubs needed are those in finding 1. Because Base defines these interfaces
  outside the spec, the generator holds this fixed member list itself. `title` and
  `jurisdiction` remain ordinary properties on the classes but are not exposed through an
  interface in STU3/R4.

  The member sets compare as follows:

  | Member | Base `IConformanceResource` (+ Version) | STU3/R4 `MetadataResource` | R5/R6 `ICanonicalResource` |
  |---|---|---|---|
  | url, version, name, status, experimental, date, publisher, contact, useContext, description | ✓ | ✓ | ✓ |
  | purpose | ✓ | – | ✓ |
  | title, jurisdiction | – | ✓ | ✓ |
  | identifier, versionAlgorithm, copyright, copyrightLabel | – | – | ✓ |

  R5/R6 `ICanonicalResource` contains every Base member, so it can extend
  `IVersionableConformanceResource` (step 3) without conflicts.

  **Rejected alternative: generate a STU3/R4 interface from the `MetadataResource` definition**
  (`kind = logical` in `profiles-resources.xml`), extending `IVersionableConformanceResource`.
  It would expose `title` and `jurisdiction` through an interface, but:
  - The names shifted between releases. STU3/R4 `MetadataResource` has the members of R5/R6
    `CanonicalResource`, while R5/R6 `MetadataResource` is a different set (approval date,
    topic, authors, related artifacts, ...). The generator's default name, `IMetadataResource`,
    would therefore mean something else in STU3/R4 than in R5/R6; it would have to be renamed
    to `ICanonicalResource`.
  - The generator would have to accept a logical model as an interface definition.
  - It needs more stubs. Measured against `MetadataResource`, `title` is missing on 11 types
    (STU3 ExpansionProfile, GraphDefinition, ImplementationGuide, OperationDefinition,
    SearchParameter, NamingSystem; R4 CompartmentDefinition, ExampleScenario, GraphDefinition,
    SearchParameter, NamingSystem) and `jurisdiction` on R4 CompartmentDefinition.
  - It is new public API in STU3 and R4 that does not serve the goal of this issue, because
    release-agnostic code uses the Base interfaces. It can be added later without breaking
    changes if there is demand.

The type lists in the hand-written `IConformanceResource.cs` files then move into generated
code for STU3, R4, R5 and R6. R4B keeps its hand-written file.

### 3. One interface across releases: `IConformanceResource`

**Decision:** the existing `IConformanceResource` / `IVersionableConformanceResource` in Base
become the single interface for canonical resources in every release. No new interface is added.

- With step 2, every canonical resource in STU3, R4, R5 and R6 implements one of them. In R5
  this adds them to the 18 types that today only implement `ICanonicalResource`. The four
  types in `Hl7.Fhir.Conformance` already implement `IVersionableConformanceResource`.
- The generated R5/R6 `ICanonicalResource` extends `IVersionableConformanceResource`, so the
  two families line up. R5 EvidenceReport and MedicationKnowledge then get a throwing `Version`
  stub through that interface, because the spec declares them as canonical resources;
  `HasVersion` reports them correctly.
- `IsConformanceResource` becomes a plain, compile-time checked type test that answers "is this
  a canonical resource?". Its documentation is corrected to say so.
- Callers get one interface to read and write `Url`/`Version` in every release, guarded by
  `HasCanonicalUrl`/`HasVersion`.
- R4B is not generated (see Findings), so there `IConformanceResource` keeps following the
  hand-written list until R4B support is removed.

**Rejected alternatives:**
- *A new marker interface in Base* (for example `ICanonicalResourceMarker`): adds a type with
  no members that callers cannot use to get or set anything.
- *Class metadata* (for example an `IsCanonical` flag on the `FhirType` attribute, exposed as
  `ClassMapping.IsCanonicalResource`): cheap and fits how `ModelInspector` answers `IsBindable`,
  but it only answers "is it canonical?". Callers would still need an interface to set the
  version.

### 4. Smaller fixes

- R6 NamingSystem: declare `IVersionableConformanceResource`, as #3515 did for the other releases.
- STU3 DataElement: `IVersionableConformanceResource` (comes with step 2).
- Update the `IsConformanceResource` documentation to say what it returns (comes with step 3).

## Compatibility

- Step 1 is additive.
- Step 2 removes the public `[Obsolete(error: true)]` stub properties in favour of explicit
  interface implementations (binary change, needs an API compatibility suppression).
- Step 2 adds interfaces to existing types: source compatible, but `IsConformanceResource`
  returns more types, which changes behaviour for callers such as the artifact summary
  harvesters. This needs a release note.
- Step 3 adds `IConformanceResource` to more types (source compatible, covered by the release
  note for step 2). Making R5/R6 `ICanonicalResource` extend `IVersionableConformanceResource`
  breaks code outside the SDK that implements `ICanonicalResource` itself; that is unlikely
  but must be mentioned in the release notes.

## Testing

`src/Hl7.Fhir.Shared.Tests/Model/CanonicalResourceTests.cs` (also linked into the STU3 test
project) checks known canonical and non-canonical types, the R5 gaps, and that setting
`Url`/`Version` through every implemented interface does not throw whenever
`HasCanonicalUrl`/`HasVersion` is true.
