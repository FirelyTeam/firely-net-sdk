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
- Quantity comparison in FHIRPath (`=`, `!=`, `~`, `!~`, `<`, `<=`, `>`, `>=`) now converts between UCUM units, so
  `4 'g' = 4000 'mg'` and `1 'kg' < 2000 'g'` are true. Before, `=` and the ordering operators returned empty for
  different units and `~` returned false. Callers will see this: `Predicate()` treats an empty result as true, so
  a check such as `value < 2000 'g'` that passed for a value in `kg` can now fail. Only UCUM codes are converted:
  quantity literals, and FHIR Quantity elements with the system `http://unitsofmeasure.org`. UCUM annotations are
  dimensionless, so `1 '{tablet}' = 1 '{capsule}'` is now true. A FHIR Quantity without a code is only compared
  with a quantity that has the same unit text. `comparable()` no longer depends on the values, and is false for
  an empty argument, a FHIR Quantity without a code, codes from different systems and calendar `year`/`month`.
  All `Hl7.Fhir.ElementModel.Types.Quantity` values now have the same hash code, because quantities with different
  units can be equal. See issue [#3726](https://github.com/FirelyTeam/firely-net-sdk/issues/3726).
- FHIRPath `*` and `/` now work on quantities, and on a quantity with a number: `2.0 'cm' * 2.0 'm'` gives
  `0.04 'm2'`, `4.0 'g' / 2.0 'm' = 2 'g/m'` is true and `5 'mg' * 2` gives `10 'mg'`. Before, FHIRPath had no
  `*` and `/` for quantities. Results are in canonical UCUM units, and empty when the
  calculation cannot be done: division by zero, a unit that is not UCUM, a unit with an offset such as `Cel`,
  an arbitrary unit such as `[IU]`, or a result outside the decimal range. The new property
  `EvaluationContext.MetricService` replaces the UCUM service that quantity comparison, `*` and `/` use; the
  default is the `FhirMetricService` of Fhir.Metrics.
  See issue [#3727](https://github.com/FirelyTeam/firely-net-sdk/issues/3727).

