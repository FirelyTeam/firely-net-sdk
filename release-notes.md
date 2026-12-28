## Intro:

**Canonical resources**
- All canonical resources now implement `IConformanceResource`, and those with a business `version` implement
  `IVersionableConformanceResource`. Added: STU3 ActivityDefinition, Measure, PlanDefinition and ServiceDefinition;
  12 R4 and 13 R4B resources such as Measure, PlanDefinition and EventDefinition; and the 17 R5 resources that
  only implemented `ICanonicalResource` (MedicationKnowledge excepted, as it has neither `url` nor `version`).
  STU3 DataElement and R6 NamingSystem are now `IVersionableConformanceResource`. As a result,
  `ModelInfo.IsConformanceResource` returns true for more types, and resolvers that index canonical resources
  through these interfaces, such as `InMemoryResourceResolver`, now find them by canonical url. Summary-based
  sources such as `DirectorySource` now index them too, so an unversioned canonical lookup that matches several
  versions of such a resource now throws `ResolvingConflictException`, as it already did for Library. Members for
  elements a resource does not have throw `NotImplementedException` when set; check
  `is IVersionableConformanceResource` before setting `Version`.
  See issue [#3761](https://github.com/FirelyTeam/firely-net-sdk/issues/3761).

**FHIRPath**
- FHIRPath now parses long literals such as `1L`. A `ConstantExpression` with a `long` value, such as
  `new ConstantExpression(5L)`, now prints as `5L` instead of `5` in `EchoVisitor` and `CanonicalVisitor`.
  See issue [#3748](https://github.com/FirelyTeam/firely-net-sdk/issues/3748).
- FHIRPath `+` and `-` now work on two quantities with the same unit (System quantities and FHIR Quantity
  elements), and add a duration to a Time or subtract one from it. `DateTime.TruncateToDate()` (and so `toDate()`) no longer keeps the timezone offset.
  A Date or Time plus or minus a FHIR Quantity element no longer throws a cast error, and `abs()` and unary minus
  on a quantity keep its unit system (so `(1 year).abs() = 1 year`).
  See issues [#3791](https://github.com/FirelyTeam/firely-net-sdk/issues/3791) and [#3755](https://github.com/FirelyTeam/firely-net-sdk/issues/3755).
- Integer and Long `+`, `-`, `*`, `div` and unary `-` now return empty when the result overflows, as the FHIRPath spec
  requires. Before, the result wrapped around (e.g. `2147483647 + 1` gave `-2147483648`), and the minimum value `div -1` threw.
  `mod` with `-1` now returns `0` instead of throwing for the minimum value.
  See issue [#3785](https://github.com/FirelyTeam/firely-net-sdk/issues/3785).
- Decimal `+`, `-`, `*`, `/` and `power()` now return empty when the result is outside the range of a .NET decimal, as the
  FHIRPath spec requires. Before, they threw an `InvalidOperationException`. Note that `Predicate()` treats an empty result
  as true. See issue [#3803](https://github.com/FirelyTeam/firely-net-sdk/issues/3803).
- `abs()` on an Integer or Long now returns an Integer or Long instead of a Decimal. `abs()` of the minimum
  Integer or Long value returns empty. See issue [#3786](https://github.com/FirelyTeam/firely-net-sdk/issues/3786).
- The `in` and `contains` operators now return empty instead of `false` when the item to look for is empty,
  such as `{} in (1 | 2)` and `(1 | 2) contains {}`, as the FHIRPath specification requires.
  Callers will see this: `Predicate()` treats an empty result as true, so on a Patient without a gender,
  `patient.Predicate("gender in ('male' | 'female')")` now returns true where it returned false.
  `IsBoolean(expr, false)` now returns false where it returned true; `IsTrue` is unchanged.
  See issue [#3741](https://github.com/FirelyTeam/firely-net-sdk/issues/3741).
- Operators and functions that return empty for an empty operand now only treat a primitive without a value
  (e.g. one with only extensions) as empty when it is the single item. A collection of more items is no longer
  treated as empty because its first item has no value. This affects every function and operator that
  propagates empty, not only `=`. With a value-less given name followed by `'a'`, these returned empty before:
  - `Patient.name.given = 'a'` now returns `false`. `Predicate()` treats an empty result as true, so
    `patient.Predicate("Patient.name.given = 'a'")` now returns false where it returned true.
  - Expressions that need a single item now throw, such as `given > 'a'`, `given.upper()`, `given.length()`,
    `given.toString()`, `given.startsWith('a')`, `given is string`, `given.single()` and `given.not()`.
    `given.join(',')` now throws "Join function can only be performed on string collections".
  - `first()`, `last()`, `tail()`, `skip()`, `take()`, `[i]`, `ofType()`, `extension()` and `children()` now
    return items.
  See issue [#3743](https://github.com/FirelyTeam/firely-net-sdk/issues/3743).
- `div` now returns a Decimal instead of a Long when either operand is a Decimal, as the FHIRPath specification
  requires, such as `5.5 div 0.7` giving `7` as a Decimal. The result can no longer be used where an Integer is
  required (indexer, `skip`, `take`, `round` precision), so `(1|2|3)[3.0 div 2]`, `take(5.0 div 2)`,
  `skip(5.0 div 2)` and `round(5.0 div 2)` now throw, and `toInteger()`/`toLong()` on it return empty.
  It returns empty instead of throwing when the quotient is outside the decimal range.
  See issue [#3796](https://github.com/FirelyTeam/firely-net-sdk/issues/3796).

**Terminology**
- `ValueSetExpander` no longer changes the value sets it resolves through `ValueSetExpanderSettings.ValueSetSource`. Before,
  it stored an expansion in an imported value set that had none, and a `compose.exclude` could remove nested codes from the
  expansion of an imported value set. `ExpandAsync` still expands the value set you pass to it in place.
  Callers will see this:
  - An imported value set without an expansion is expanded again on each `ExpandAsync` call, instead of being reused from the
    resolver's instance. To avoid that, let the resolver return value sets that are already expanded. An import with a
    `compose` is still expanded again when the request asks for other designations than the settings.
  - `ExpandAsync` sets `Expansion` once, when the expansion succeeds. When it fails, `Expansion` keeps the value it had,
    where it was set to `null` before.
  - Value sets that import each other by `url|version` now fail with a `TerminologyServiceException`. Before, this gave an
    incomplete expansion, or a stack overflow when the request asked for other designations than the settings.

  If you use `ValueSetExpander` directly, the resolver no longer has to copy value sets to protect them from the expander.
  `LocalTerminologyService` still stores the expansion in the value set that a request asks for.
  See issue [#3596](https://github.com/FirelyTeam/firely-net-sdk/issues/3596).

