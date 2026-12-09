## Intro:

**FHIRPath**
- Integer and Long `+`, `-`, `*` and unary `-` now return empty when the result overflows, as the FHIRPath spec
  requires. Before, the result wrapped around (e.g. `2147483647 + 1` gave `-2147483648`).
  See issue [#3785](https://github.com/FirelyTeam/firely-net-sdk/issues/3785).
