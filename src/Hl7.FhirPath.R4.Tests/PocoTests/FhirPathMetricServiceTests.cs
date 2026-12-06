/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using FluentAssertions;
using Hl7.Fhir.Model;
using Hl7.FhirPath;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using FhirMetricService = Fhir.Metrics.FhirMetricService;
using IMetricService = Fhir.Metrics.IMetricService;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.Fhir.FhirPath.R4.Tests
{
    /// <summary>
    /// FHIRPath uses the UCUM service of the <see cref="EvaluationContext"/> (<see cref="EvaluationContext.MetricService"/>)
    /// and the Fhir.Metrics service when the context has none.
    /// </summary>
    [TestClass]
    public class FhirPathMetricServiceTests
    {
        private const string UCUM = "http://unitsofmeasure.org";

        /// <summary>
        /// A UCUM service that reads the unit 'mg' as another unit (by default 'kg', so 1 'mg' is 1 'kg'), counts its
        /// calls and leaves the rest to the service of Fhir.Metrics.
        /// </summary>
        private sealed class MilligramIsOtherUnitMetricService(string otherUnit = "kg") : IMetricService
        {
            private readonly IMetricService _inner = FhirMetricService.Instance.Value;
            private int _calls;

            public int Calls => _calls;

            private (string, string, string?) swap((string value, string unit, string? system) quantity)
            {
                Interlocked.Increment(ref _calls);
                return (quantity.value, swap(quantity.unit), quantity.system);
            }

            private string swap(string unit) => unit.Replace("mg", otherUnit);

            public bool TryCanonicalize((string, string, string?) quantity, [NotNullWhen(true)] out (string, string, string?)? canonicalized) =>
                _inner.TryCanonicalize(swap(quantity), out canonicalized);

            public bool TryDivide((string, string, string?) quantity, (string, string, string?) divisor, [NotNullWhen(true)] out (string, string, string?)? result) =>
                _inner.TryDivide(swap(quantity), swap(divisor), out result);

            public bool TryMultiply((string, string, string?) quantity, (string, string, string?) multiplier, [NotNullWhen(true)] out (string, string, string?)? result) =>
                _inner.TryMultiply(swap(quantity), swap(multiplier), out result);

            public bool TryCompare((string, string, string?) quantity, (string, string, string?) other, [NotNullWhen(true)] out int? result) =>
                _inner.TryCompare(swap(quantity), swap(other), out result);

            public bool TryConvertTo((string, string, string?) quantity, string targetUnit, [NotNullWhen(true)] out (string, string, string?)? converted) =>
                _inner.TryConvertTo(swap(quantity), swap(targetUnit), out converted);

            public bool TrySubtract((string, string, string?) quantity, (string, string, string?) subtrahend, [NotNullWhen(true)] out (string, string, string?)? result) =>
                _inner.TrySubtract(swap(quantity), swap(subtrahend), out result);

            public bool TryAdd((string, string, string?) quantity, (string, string, string?) addend, [NotNullWhen(true)] out (string, string, string?)? result) =>
                _inner.TryAdd(swap(quantity), swap(addend), out result);
        }

        private static Parameters input() => new()
        {
            Parameter =
            [
                new() { Name = "mg", Value = new Quantity { Value = 1, Code = "mg", System = UCUM } },
                new() { Name = "g", Value = new Quantity { Value = 2, Code = "g", System = UCUM } },
                new() { Name = "kg", Value = new Quantity { Value = 1, Code = "kg", System = UCUM } },
            ]
        };

        private static string p(string name) => $"Parameters.parameter.where(name = '{name}').value";

        private static object? eval(string expression, IMetricService? service) =>
            input().Scalar(expression, new FhirEvaluationContext { MetricService = service });

        private static void assertQuantity(string expression, IMetricService? service, string expected)
        {
            var result = eval(expression, service).Should().BeOfType<P.Quantity>().Subject;
            var expectedQuantity = P.Quantity.Parse(expected);

            (result.Value, result.Unit).Should().Be((expectedQuantity.Value, expectedQuantity.Unit));
        }

        /// <summary>
        /// A UCUM service that throws for every call.
        /// </summary>
        private sealed class ThrowingMetricService : IMetricService
        {
            private static System.InvalidOperationException failure() => new("UCUM service failure");

            public bool TryCanonicalize((string, string, string?) quantity, [NotNullWhen(true)] out (string, string, string?)? canonicalized) => throw failure();
            public bool TryDivide((string, string, string?) quantity, (string, string, string?) divisor, [NotNullWhen(true)] out (string, string, string?)? result) => throw failure();
            public bool TryMultiply((string, string, string?) quantity, (string, string, string?) multiplier, [NotNullWhen(true)] out (string, string, string?)? result) => throw failure();
            public bool TryCompare((string, string, string?) quantity, (string, string, string?) other, [NotNullWhen(true)] out int? result) => throw failure();
            public bool TryConvertTo((string, string, string?) quantity, string targetUnit, [NotNullWhen(true)] out (string, string, string?)? converted) => throw failure();
            public bool TrySubtract((string, string, string?) quantity, (string, string, string?) subtrahend, [NotNullWhen(true)] out (string, string, string?)? result) => throw failure();
            public bool TryAdd((string, string, string?) quantity, (string, string, string?) addend, [NotNullWhen(true)] out (string, string, string?)? result) => throw failure();
        }

        [TestMethod]
        public void ExceptionsOfTheServiceMakeTheOperationImpossible()
        {
            // As documented on EvaluationContext.MetricService: an exception means the units cannot be converted.
            var service = new ThrowingMetricService();
            eval("1 'mg' = 1 'g'", service).Should().BeNull();
            eval("2 'mg' * 3 'm'", service).Should().BeNull();

            // Quantities in the same unit are compared without the service.
            eval("1 'mg' = 1 'mg'", service).Should().Be(true);
        }

        [TestMethod]
        public void ConcurrentEvaluationsKeepTheirOwnService()
        {
            var service = new MilligramIsOtherUnitMetricService();
            var mismatches = 0;

            System.Threading.Tasks.Parallel.For(0, 2000, i =>
            {
                var withService = i % 2 == 0;
                var result = eval("1 'mg' = 1 'kg'", withService ? service : null);
                if (!Equals(result, withService)) Interlocked.Increment(ref mismatches);
            });

            mismatches.Should().Be(0);
        }

        [TestMethod]
        public void MetricServiceIsNullByDefault()
        {
            new EvaluationContext().MetricService.Should().BeNull();
            new FhirEvaluationContext().MetricService.Should().BeNull();
        }

        // The expressions give a different result when 1 'mg' is 1 'kg'.
        [TestMethod]
        // equality and equivalence
        [DataRow("1 'mg' = 1 'kg'", false, true)]
        [DataRow("1 'mg' != 1 'kg'", true, false)]
        [DataRow("1 'mg' ~ 1 'kg'", false, true)]
        [DataRow("1 'mg' !~ 1 'kg'", true, false)]
        [DataRow("1 'mg' = 0.001 'g'", true, false)]
        // ordering
        [DataRow("1 'mg' < 2 'g'", true, false)]
        [DataRow("1 'mg' <= 2 'g'", true, false)]
        [DataRow("1 'mg' > 2 'g'", false, true)]
        [DataRow("1 'mg' >= 2 'g'", false, true)]
        // membership
        [DataRow("1 'mg' in (2 'g' | 1 'kg')", false, true)]
        [DataRow("(2 'g' | 1 'kg') contains 1 'mg'", false, true)]
        // collections
        [DataRow("(1 'mg' | 1 'kg').count() = 1", false, true)]
        [DataRow("(1 'mg').union(1 'kg').count() = 1", false, true)]
        [DataRow("(1 'mg').combine(1 'kg').distinct().count() = 1", false, true)]
        [DataRow("(1 'mg').combine(1 'kg').isDistinct()", true, false)]
        [DataRow("(1 'mg').intersect(1 'kg').exists()", false, true)]
        [DataRow("(1 'mg').exclude(1 'kg').empty()", false, true)]
        [DataRow("(1 'mg').subsetOf(1 'kg')", false, true)]
        [DataRow("(1 'mg').supersetOf(1 'kg')", false, true)]
        [DataRow("(2 'g').combine(1 'kg').indexOf(1 'mg') = 1", false, true)]
        [DataRow("(2 'g').combine(1 'kg').lastIndexOf(1 'mg') = 1", false, true)]
        [DataRow("(5 'g').repeat((1 'mg').combine(1 'kg')).count() = 1", false, true)]
        // sorting
        [DataRow("(2 'g').combine(1 'mg').sort().first() = 2 'g'", false, true)]
        [DataRow("(2 'g').combine(1 'mg').sort($this).first() = 2 'g'", false, true)]
        [DataRow("(2 'g').combine(1 'mg').sort($this desc).last() = 2 'g'", false, true)]
        // nested expressions get the same context
        [DataRow("iif(1 'mg' = 1 'kg', true, false)", false, true)]
        [DataRow("(1 'mg').where($this = 1 'kg').exists()", false, true)]
        [DataRow("(1 'mg').all($this = 1 'kg')", false, true)]
        [DataRow("(1 'mg').select($this = 1 'kg')", false, true)]
        [DataRow("(1 'kg').aggregate($total and ($this = 1 'mg'), true)", false, true)]
        [DataRow("defineVariable('x', 1 'mg').select(%x = 1 'kg')", false, true)]
        public void UsesMetricServiceOfContext(string expression, bool expectedByDefault, bool expectedWithService)
        {
            var service = new MilligramIsOtherUnitMetricService();

            eval(expression, service: null).Should().Be(expectedByDefault, "that is the default behaviour");
            service.Calls.Should().Be(0, "a context without a service does not use another service");

            eval(expression, service).Should().Be(expectedWithService, "the service reads 'mg' as 'kg'");
            service.Calls.Should().BeGreaterThan(0);

            // The compiled expression is cached, but the service of an earlier evaluation is not.
            eval(expression, service: null).Should().Be(expectedByDefault);
        }

        [TestMethod]
        [DataRow("2 'mg' * 3 'm'", "0.006 'g.m'", "6000 'g.m'")]
        [DataRow("6 'mg' / 3 'm'", "0.002 'g.m-1'", "2000 'g.m-1'")]
        [DataRow("2 'mg' * 3 'mg'", "0.000006 'g2'", "6000000 'g2'")]
        [DataRow("6 'mg' / 3 'g'", "0.002 '1'", "2000 '1'")]
        // A number and a unity quantity just scale the value, without the service.
        [DataRow("2 'mg' * 3", "6 'mg'", "6 'mg'")]
        [DataRow("6 'mg' / 3", "2 'mg'", "2 'mg'")]
        public void MultiplicationAndDivisionUseMetricServiceOfContext(string expression, string expectedByDefault, string expectedWithService)
        {
            var service = new MilligramIsOtherUnitMetricService();

            assertQuantity(expression, service: null, expectedByDefault);
            service.Calls.Should().Be(0);

            assertQuantity(expression, service, expectedWithService);

            assertQuantity(expression, service: null, expectedByDefault);
        }

        [TestMethod]
        public void FhirQuantitiesUseMetricServiceOfContext()
        {
            var service = new MilligramIsOtherUnitMetricService();

            foreach (var (expression, expectedByDefault, expectedWithService) in new[]
                     {
                         ($"{p("mg")} = {p("kg")}", false, true),
                         ($"{p("mg")} ~ {p("kg")}", false, true),
                         ($"{p("mg")} < {p("g")}", true, false),
                         ($"{p("mg")} in ({p("g")} | {p("kg")})", false, true),
                         ($"Parameters.parameter.value.distinct().count() = 2", false, true),
                         ($"({p("mg")} * {p("g")}) = 2000 'g2'", false, true),
                         ($"({p("mg")} / {p("g")}) = 500 '1'", false, true),
                     })
            {
                eval(expression, service: null).Should().Be(expectedByDefault, $"that is the default for {expression}");
                eval(expression, service).Should().Be(expectedWithService, $"the service reads 'mg' as 'kg' in {expression}");
            }
        }

        [TestMethod]
        public void ComparableUsesMetricServiceOfContext()
        {
            // With this service 'mg' has the dimension of 's', so it is no longer comparable to 'g'.
            var service = new MilligramIsOtherUnitMetricService("s");

            eval("1 'mg'.comparable(1 'g')", service: null).Should().Be(true);
            eval("1 'mg'.comparable(1 'g')", service).Should().Be(false);
            eval("1 'mg'.comparable(1 's')", service: null).Should().Be(false);
            eval("1 'mg'.comparable(1 's')", service).Should().Be(true);
        }

        [TestMethod]
        public void WorksWithoutContextAndWithPlainEvaluationContext()
        {
            var service = new MilligramIsOtherUnitMetricService();
            var node = input().ToPocoNode();
            var expression = new FhirPathCompiler().Compile("1 'mg' = 1 'kg'");

            input().Scalar("1 'mg' = 1 'kg'").Should().Be(false);
            expression.Scalar(node, new EvaluationContext()).Should().Be(false);
            expression.Scalar(node, new EvaluationContext { MetricService = service }).Should().Be(true);
            service.Calls.Should().BeGreaterThan(0);
        }

        [TestMethod]
        public void QuantityOperatorsOutsideFhirPathUseDefaultService()
        {
            // Evaluating with another service does not change the behaviour of the System types themselves.
            eval("1 'mg' = 1 'kg'", new MilligramIsOtherUnitMetricService()).Should().Be(true);

            (new P.Quantity(1, "mg") == new P.Quantity(1, "kg")).Should().BeFalse();
            (new P.Quantity(1, "mg") < new P.Quantity(2, "g")).Should().BeTrue();
            new P.Quantity(1, "mg").Equals(new P.Quantity(0.001m, "g")).Should().BeTrue();
        }
    }
}
