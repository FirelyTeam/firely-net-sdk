# Identifying canonical resources and their `url`/`version` across FHIR releases

- Issue: [#3761](https://github.com/FirelyTeam/firely-net-sdk/issues/3761)
- Status: proposal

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

The gaps are not only a problem for package tools. The SDK's own canonical resolution depends on
the interfaces: `InMemoryResourceResolver` only indexes `Url` for resources that implement
`IConformanceResource` and only matches a requested version on `IVersionableConformanceResource`;
`CommonDirectorySource` builds its canonical index from the summaries for which
`IsConformanceResource` is true. Verified for R4: a Measure added to `InMemoryResourceResolver`
cannot be resolved by its canonical url, with or without a version, while a Library can.

### Interfaces today

```text
Base (all releases)                       R5/R6 only (generated per release)
IConformanceResource                      ICanonicalResource
  └─ IVersionableConformanceResource        └─ IMetadataResource
```

The two families are unrelated. `IVersionableConformanceResource` derives from
`IConformanceResource` and only adds `Version`. `ICanonicalResource` holds every Base member
plus Identifier, VersionAlgorithm, Title, Jurisdiction, Copyright and CopyrightLabel;
`IMetadataResource` adds approval and review metadata.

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

No machine-readable marker was found, so R4B cannot be generated from the spec. R4B support
is planned to be dropped when the SDK adds support for the release version of R6, so a
generator-side list is not worth maintaining. R4B is therefore **out of scope for the generator
change**, but **in scope for the interim hand-list change** (see Rollout), because package
tools need R4B coverage until R4B is dropped.

The 13 types the issue reports as missing, checked against the `IConformanceResource` members:

| Type | Missing elements |
|---|---|
| ActivityDefinition, Citation, EventDefinition, Measure, PlanDefinition, ResearchDefinition, ResearchElementDefinition | none |
| ChargeItemDefinition | name, purpose |
| Evidence | name, purpose, experimental |
| EvidenceVariable | purpose, experimental |
| ExampleScenario | description |
| SubscriptionTopic | name |
| EvidenceReport | version, name, description, purpose, experimental, date |

Finding 2 applies: the issue derived this set from `url` element definitions plus
MessageDefinition, and such a derivation must exclude Contract, Device and DeviceDefinition.

### R5 and R6: `structuredefinition-implements`

Already used by fhir-codegen. All 35 R5 canonical resources are covered, but split over two
interfaces. The spec itself declares EvidenceReport (no `version`) and MedicationKnowledge
(no `url`, no `version`) as implementing MetadataResource. R5 is published, so this will
not change; the SDK has to live with it.

In R6 the inconsistency is going away. The SDK's R6 model (`6.0.0-ballot3`) no longer has
EvidenceReport, but MedicationKnowledge is still declared canonical with stubbed `url` and
`version`. The current R6 build on build.fhir.org (checked 2026-12-01) has neither resource
in its resource list, so regenerating R6 from a newer build removes MedicationKnowledge and
its stubs.

NamingSystem has a `version` element from R5 on. #3515 declared R5 NamingSystem as
`IVersionableConformanceResource`, but R6 NamingSystem still only implements
`IConformanceResource`. In STU3, R4 and R4B NamingSystem has no `version`, so
`IConformanceResource` is correct there.

## Proposal

### 1. Callers ask through the interfaces

The questions are answered by type checks, not by new `ModelInspector` functions:

| Question | Check |
|---|---|
| Is this a canonical resource? | `resource is IConformanceResource` (or `ModelInspector.IsConformanceResource`) |
| Does it have a business version? | `resource is IVersionableConformanceResource` |
| Does it have a canonical url? | `resource is IConformanceResource`, except the types without `url` listed below |

For this to hold, the generator (step 2) applies `IVersionableConformanceResource` only to types
that really have a `version` element, and step 3 keeps R5/R6 `ICanonicalResource` from implying
a version. `IsConformanceResource` keeps its signature; its documentation is corrected to say
that it answers "is this a canonical resource?".

**Types without `url`.** Two canonical resources have no `url` element: NamingSystem in STU3,
R4 and R4B, and MedicationKnowledge in R5 (and the SDK's R6 ballot model; it is gone from the
current R6 build). The options were:

- (a) they keep `IConformanceResource` with a throwing `Url` stub, and the exceptions are
  documented; or
- (b) they lose `IConformanceResource`, so that the interface always means "has a url". For
  NamingSystem in STU3/R4/R4B this is a breaking change. For R5 MedicationKnowledge the generator
  would have to override the spec's `implements` declaration.

**Decision for NamingSystem: (a), keep it as is.** NamingSystem in STU3, R4 and R4B stays
`IConformanceResource`, with a `Url` getter that returns the preferred `uniqueId` and a setter
that throws. No breaking change. NamingSystem has no `version` in these releases, so it does not
affect version filling.

**MedicationKnowledge (R5) is left out of the interim change**: it implements only
`ICanonicalResource`, as today. It has neither `url` nor `version`, and it is gone from the
current R6 build, so whether it should get `IConformanceResource` is decided with the generator
change.

**Rejected alternative: introspection functions on `ModelInspector`** (`IsCanonicalResource`,
`HasCanonicalUrl`, `HasVersion`, checking the class mapping for real elements). They work without
any model change, but they duplicate what the interfaces can express once the declarations are
complete, and every caller would have to know to use them instead of the interfaces.

### 2. Generate the interface declarations in fhir-codegen

Generated files may not be edited by hand (see `claude.md`), so this is a change in
`CSharpFirely2` in [FHIR/fhir-codegen](https://github.com/FHIR/fhir-codegen):

- STU3, R4: read `structuredefinition-codegen-super = MetadataResource`.
- R5, R6: keep using `structuredefinition-implements`.
- R4B: out of scope; it keeps its hand-written list (see Findings).
- Every canonical resource implements at least `IConformanceResource` (step 3). It implements
  `IVersionableConformanceResource` when it has a `version` element; members it lacks,
  become stubs (for `url`, see "Types without `url`" in step 1).
- **Decision: keep the interface shape and generate throwing stubs** for the other members a
  type does not have (name, purpose, experimental, description). This replaces the hand lists
  completely. It adds throwing members for 6 of the new R4 types (ChargeItemDefinition,
  EffectEvidenceSynthesis, Evidence, EvidenceVariable, ExampleScenario,
  RiskEvidenceSynthesis). Callers avoid them through the interface checks of step 1:
  `Version` is only reachable through `IVersionableConformanceResource` on types that have it.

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

  R5/R6 `ICanonicalResource` contains every Base member, so it can derive from
  `IConformanceResource` (step 3) without conflicts.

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
- The generated R5/R6 `ICanonicalResource` derives from `IConformanceResource`, not from
  `IVersionableConformanceResource`. Types that have a `version` element additionally implement
  `IVersionableConformanceResource`. R5 EvidenceReport and MedicationKnowledge therefore do
  not become versionable; their `Version` stub stays reachable only through `ICanonicalResource`,
  as the spec requires.
- The resulting hierarchy:

  ```text
  IConformanceResource                    (Base: every canonical resource, every release)
    ├─ IVersionableConformanceResource    (Base: has a business version)
    └─ ICanonicalResource                 (R5/R6, generated; richer member set)
         └─ IMetadataResource             (R5/R6, generated)
  ```

- `IsConformanceResource` becomes a plain, compile-time checked type test that answers "is this
  a canonical resource?". Its documentation is corrected to say so.
- Callers get one interface to read and write `Url`/`Version` in every release (step 1).
- R4B is not generated (see Findings), so there `IConformanceResource` keeps following the
  hand-written list until R4B support is removed.

**Why the existing interface, not a new one.** The goal is to clean up the current situation
rather than add a layer to it:

- *It already means "canonical resource".* The hand lists already contain Library,
  Questionnaire and TestScript, which are not conformance resources in the resourcelist.html
  sense. This makes that official and complete. The name is historical; it is fixed in the
  documentation rather than through a breaking rename.
- *The SDK already depends on it.* Completing it fixes canonical resolution in
  `InMemoryResourceResolver` and `CommonDirectorySource` everywhere at once, without touching
  those callers. A second interface would have to be checked in every such place, which is the
  split R5 has today.
- *A new Base `ICanonicalResource` would clash* with the `Hl7.Fhir.Model.ICanonicalResource`
  that R5/R6 already generate: the type would become ambiguous for every R5/R6 user, and
  renaming either one is a breaking change.
- *A cross-release interface has to be the common subset anyway*, and that is what
  `IConformanceResource` already is. R5/R6 keep their richer `ICanonicalResource` for
  release-specific code, with the Base interface as common root.
- *No more hand maintenance.* Which types implement it comes from the spec through fhir-codegen,
  which ends the one-type-at-a-time patches (#1391, #1902, #2576, #3515).

**Rejected alternatives:**
- *A new marker interface in Base* (for example `ICanonicalResourceMarker`): adds a type with
  no members that callers cannot use to get or set anything.
- *Class metadata* (for example an `IsCanonical` flag on the `FhirType` attribute, exposed as
  `ClassMapping.IsCanonicalResource`): cheap and fits how `ModelInspector` answers `IsBindable`,
  but it only answers "is it canonical?". Callers would still need an interface to set the
  version.

### 4. Smaller fixes

- R6 NamingSystem: declare `IVersionableConformanceResource`, as #3515 did for R5.
- STU3 DataElement: declare `IVersionableConformanceResource`; it has a `version` element.
- Update the `IsConformanceResource` documentation to say what it returns.

## Rollout

1. **Interim: complete the hand-written lists** (SDK only, no generator change). Package
   creation needs STU3/R4/R4B coverage now. One PR adds the missing types to the hand-written
   `IConformanceResource.cs` files, with stubs for the missing elements listed in the findings:
   the 4 STU3 types, the 12 R4 types and the 13 R4B types, plus the step 4 fixes. Each type gets
   `IVersionableConformanceResource` if it has a `version` element (R4B EvidenceReport does not).
   In R5, the 18 types that only implement `ICanonicalResource` get the Base interfaces in the R5
   hand-written file: `IVersionableConformanceResource` where a `version` element exists,
   `IConformanceResource` otherwise (EvidenceReport), with stubs for missing Base members.
   MedicationKnowledge is left out (see step 1).
2. **Generator change in fhir-codegen** (steps 2 and 3), then regenerate STU3, R4, R5 and R6.
   This replaces the hand-written lists for those releases. R4B keeps its hand-written list until
   it is dropped.

## Compatibility

- Step 1 adds no API; it changes the documented meaning of `IsConformanceResource`.
- The interim PR adds interfaces to existing types: source compatible, but
  `IsConformanceResource` returns more types and canonical resolution finds more resources.
  This needs a release note. NamingSystem is kept as is, so there is no breaking change.
- Step 2 removes the public `[Obsolete(error: true)]` stub properties in favour of explicit
  interface implementations (binary change, needs an API compatibility suppression).
- Step 2 adds interfaces to existing types: source compatible, but `IsConformanceResource`
  returns more types, which changes behaviour for callers such as the artifact summary
  harvesters. This needs a release note.
- Step 3 adds `IConformanceResource` to more types (source compatible, covered by the release
  note for step 2). Making R5/R6 `ICanonicalResource` derive from `IConformanceResource`
  breaks code outside the SDK that implements `ICanonicalResource` itself; that is unlikely
  but must be mentioned in the release notes.

## Testing

Tests in the shared test project (and the STU3 test project) should check, per release:

- every canonical resource from the findings implements `IConformanceResource`, and known
  non-canonical types (Patient, Device, DeviceDefinition, Contract) do not;
- every type that implements `IVersionableConformanceResource` has a real `version` element, and
  setting `Version` through the interface does not throw;
- the reverse: every canonical resource with a single `version` element of type `string`
  implements `IVersionableConformanceResource`. This is the direction package tools depend on,
  and it catches gaps such as STU3 DataElement;
- setting `Url` through `IConformanceResource` does not throw, except for NamingSystem in
  STU3, R4 and R4B (see "Types without `url`" in step 1);
- canonical resolution: a knowledge resource such as Measure added to `InMemoryResourceResolver`
  resolves by canonical url, with and without a version.

The package-creation team offered their probe of all five releases; it can be turned into these
tests.
