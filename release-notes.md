## Intro:

**FHIRPath**
- FHIRPath now parses long literals such as `1L`. A `ConstantExpression` with a `long` value, such as
  `new ConstantExpression(5L)`, now prints as `5L` instead of `5` in `EchoVisitor` and `CanonicalVisitor`.
  See issue [#3748](https://github.com/FirelyTeam/firely-net-sdk/issues/3748).
- Integer and Long `+`, `-`, `*`, `div` and unary `-` now return empty when the result overflows, as the FHIRPath spec
  requires. Before, the result wrapped around (e.g. `2147483647 + 1` gave `-2147483648`), and `div` threw.
  `mod` with `-1` now returns `0` instead of throwing for the minimum value.
  See issue [#3785](https://github.com/FirelyTeam/firely-net-sdk/issues/3785).

