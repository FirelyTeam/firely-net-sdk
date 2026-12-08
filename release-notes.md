## Intro:

This release adds a start and end precision to `DateTimeRange`, and makes the first read of a cached primitive value safe
for concurrent readers. It also fixes several FHIRPath issues: the indexer, the `\_` escape in regular expressions, and a
comma accepted as the fraction separator of seconds. There are no breaking API changes.

**Date and time ranges**
- `DateTimeRange` has a `StartPrecision` and an `EndPrecision`, so a range built from two values of different
  precision, such as a `Period` from `2024-01-01` to `2024-12-31T23:59:59.999Z`, keeps the precision of each bound.
  A side precision is `null` when no value was given for that side. `Precision` of a range created by `Between` or
  `TryBetween` is now the coarser of these two, where it was the coarser `Precision` of both arguments. This only
  changes the result when an argument is itself a range created by `Between` or `TryBetween`:
  for `a = Between(year, fraction)`, `Between(null, a).Precision` was `Year` and is now `Fraction`. Ranges of a
  single value and `Period.TryGetRange` are not affected. See issue
  [#3639](https://github.com/FirelyTeam/firely-net-sdk/issues/3639).

**FHIRPath**
- The indexer returns an empty collection for a negative or out-of-range index. `Patient.name[-1]` used to return the first
  name, and a `long` index outside the `int` range wrapped around. See issue
  [#3697](https://github.com/FirelyTeam/firely-net-sdk/issues/3697).
- `matches()` and `replaceMatches()` accept the PCRE escape `\_` as a literal underscore, as .NET threw
  "Unrecognized escape sequence". This made the R5 constraint `exp-2` impossible to evaluate, so validation reported a warning
  for every named `Expression`. See issue [#3776](https://github.com/FirelyTeam/firely-net-sdk/issues/3776).
- The R4 FHIRPath conformance suite is synced with [fhir-test-cases](https://github.com/FHIR/fhir-test-cases) and grows from
  712 to 1225 tests. Known failures are listed as ignored test cases.

**Fixes**
- Reading a `Code<T>`, `FhirDateTime`, `Date`, `Time`, `Instant`, `Integer64` or `Base64Binary` on several threads at once,
  while its `JsonValue` has not been parsed yet (as after deserializing without validation), no longer returns `null` or `false`,
  or throws, for a valid value. See issue [#3688](https://github.com/FirelyTeam/firely-net-sdk/issues/3688).
- `Time` parsing only accepts a dot as the fraction separator of seconds. A comma was accepted before. See issue
  [#3685](https://github.com/FirelyTeam/firely-net-sdk/issues/3685).
