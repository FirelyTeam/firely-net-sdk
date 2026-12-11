using System;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.FhirPath.FhirPath.Functions
{
    internal static class MathOperators
    {
        public static decimal? Sqrt(this decimal focus)
        {
            var result = Math.Sqrt((double)focus);
            return double.IsNaN(result) ? (decimal?)null : (decimal)result;
        }

        public static decimal? Power(this decimal focus, decimal exponent)
        {
            var result = Math.Pow((double)focus, (double)exponent);
            return double.IsNaN(result) ? (decimal?)null : (decimal)result;
        }

        // Quantity * and / use the UCUM service of the context (see EvaluationContext.MetricService);
        // without a context or a service, the default service is used. Null means the result cannot be calculated.
        public static P.Quantity Multiply(this P.Quantity a, P.Quantity b, EvaluationContext ctx)
            => P.Quantity.TryMultiply(a, b, ctx?.MetricService ?? P.Quantity.DefaultMetricService, out var result) ? result : null;

        public static P.Quantity Divide(this P.Quantity a, P.Quantity b, EvaluationContext ctx)
            => P.Quantity.TryDivide(a, b, ctx?.MetricService ?? P.Quantity.DefaultMetricService, out var result) ? result : null;
    }
}
