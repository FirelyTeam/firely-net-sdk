using BenchmarkDotNet.Attributes;
using Hl7.Fhir.Model;
using Hl7.FhirPath.Functions;
using System.Collections.Generic;
using System.Linq;

namespace Firely.Sdk.Benchmarks
{
    /// <summary>
    /// distinct() over FHIR Quantities, as in <c>Observation.value.distinct()</c> on a large bundle
    /// (https://github.com/FirelyTeam/firely-net-sdk/issues/3760).
    /// </summary>
    [MemoryDiagnoser]
    public class FhirPathQuantityDistinctBenchmarks
    {
        [Params(1_000, 10_000)]
        public int N;

        private List<PocoNode> _quantities;

        [GlobalSetup]
        public void BenchmarkSetup()
        {
            var units = new[] { "mg", "g", "mmol/L", "kg" };
            _quantities = Enumerable.Range(0, N)
                .Select(i => new Quantity(i, units[i % units.Length]).ToPocoNode())
                .ToList();
        }

        [Benchmark]
        public int Distinct() => _quantities.Distinct(EqualityOperators.TypedElementEqualityComparer).Count();
    }
}
