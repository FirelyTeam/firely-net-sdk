## Intro:

**Canonical resources**
- All canonical resources now implement `IConformanceResource`, and those with a business `version` implement
  `IVersionableConformanceResource`. Added: STU3 ActivityDefinition, Measure, PlanDefinition and ServiceDefinition;
  12 R4 and 13 R4B resources such as Measure, PlanDefinition and EventDefinition; and every R5 and R6 resource
  that only implemented `ICanonicalResource`, including MedicationKnowledge, which has neither `url` nor `version`.
  STU3 DataElement and R6 NamingSystem are now `IVersionableConformanceResource`. As a result,
  `ModelInfo.IsConformanceResource` returns true for more types, and resolvers that index canonical resources
  through these interfaces, such as `InMemoryResourceResolver`, now find them by canonical url. Summary-based
  sources such as `DirectorySource` now index them too, so an unversioned canonical lookup that matches several
  versions of such a resource now throws `ResolvingConflictException`, as it already did for Library. Members for
  elements a resource does not have throw `NotImplementedException` when set; check
  `is IVersionableConformanceResource` before setting `Version`.
  See issue [#3761](https://github.com/FirelyTeam/firely-net-sdk/issues/3761).
- For STU3, R4, R5 and R6 these declarations are now generated from the specification instead of maintained by
  hand. R4B keeps its hand-written list. The members a resource does not have are now explicit interface
  implementations, so the public placeholder properties for them are removed. This is a breaking change for STU3
  `NamingSystem.Purpose`, which was a plain property that always returned `null`: code that uses it no longer
  compiles, and should use `((IConformanceResource)namingSystem).Purpose` instead, which still returns `null`. The
  other placeholders, such as STU3/R4 `ImplementationGuide.Purpose` and `NamingSystem.Experimental`, were marked
  `[Obsolete]` as an error, so no compiling code can use them.
- The R5 and R6 `ICanonicalResource` interface now derives from `IConformanceResource`. Code that implements
  `ICanonicalResource` itself must now also implement the `IConformanceResource` members.

**FHIRPath**
- FHIRPath now parses long literals such as `1L`. A `ConstantExpression` with a `long` value, such as
  `new ConstantExpression(5L)`, now prints as `5L` instead of `5` in `EchoVisitor` and `CanonicalVisitor`.
  See issue [#3748](https://github.com/FirelyTeam/firely-net-sdk/issues/3748).
- `abs()` on an Integer or Long now returns an Integer or Long instead of a Decimal. `abs()` of the minimum
  Integer or Long value returns empty. See issue [#3786](https://github.com/FirelyTeam/firely-net-sdk/issues/3786).
- The `in` and `contains` operators now return empty instead of `false` when the item to look for is empty,
  such as `{} in (1 | 2)` and `(1 | 2) contains {}`, as the FHIRPath specification requires.
  Callers will see this: `Predicate()` treats an empty result as true, so on a Patient without a gender,
  `patient.Predicate("gender in ('male' | 'female')")` now returns true where it returned false.
  `IsBoolean(expr, false)` now returns false where it returned true; `IsTrue` is unchanged.
  See issue [#3741](https://github.com/FirelyTeam/firely-net-sdk/issues/3741).

