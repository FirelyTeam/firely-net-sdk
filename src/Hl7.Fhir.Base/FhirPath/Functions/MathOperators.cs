using System;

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

            // NaN (e.g. a negative focus with a fractional exponent) and results outside the
            // decimal range (Infinity, or a finite double that is too large for a decimal)
            // all result in empty, instead of throwing (FHIRPath §6.6, Math).
            // Note: the calculation is done in double, so a result just below decimal.MaxValue
            // (e.g. 79228162514264337593543950335.0.power(1)) rounds up past it and also gives empty.
            if (double.IsNaN(result) || double.IsInfinity(result)) return null;

            try
            {
                return (decimal)result;
            }
            catch (OverflowException)
            {
                return null;
            }
        }
    }
}
