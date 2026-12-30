using System;
using System.Globalization;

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

            // The calculation is done in double, so a result just below decimal.MaxValue
            // (e.g. 79228162514264337593543950335.0.power(1)) rounds up past it and also gives empty.
            // The exact result is only 0 when the base is 0.
            return toDecimal(result, exactlyZero: focus == 0);
        }

        public static decimal? Exp(this decimal focus) =>
            toDecimal(Math.Exp((double)focus), exactlyZero: false);

        public static decimal? Ln(this decimal focus)
        {
            if (focus <= 0) throw new InvalidOperationException($"The input of ln() must be greater than 0, but was {format(focus)}.");

            return toDecimal(Math.Log((double)focus), exactlyZero: true);
        }

        public static decimal? Log(this decimal focus, decimal @base)
        {
            if (focus <= 0) throw new InvalidOperationException($"The input of log() must be greater than 0, but was {format(focus)}.");
            if (@base <= 0) throw new InvalidOperationException($"The base of log() must be greater than 0, but was {format(@base)}.");
            if (@base == 1) throw new InvalidOperationException("The base of log() must not be 1.");

            // A base that is so close to 1 that it is 1 as a double gives NaN, and so empty.
            return toDecimal(Math.Log((double)focus, (double)@base), exactlyZero: true);
        }

        private static string format(decimal value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Converts a result that was calculated as a double. Returns null (empty) if a decimal cannot represent it (FHIRPath §6.6, Math):
        /// NaN (e.g. a negative number to a fractional power), Infinity, or a value that is too large or too small.
        /// </summary>
        /// <param name="result">The calculated result.</param>
        /// <param name="exactlyZero">Whether a result of 0 is correct, instead of a value that is too small.</param>
        private static decimal? toDecimal(double result, bool exactlyZero)
        {
            if (double.IsNaN(result) || double.IsInfinity(result)) return null;

            try
            {
                return NullOnUnderflow((decimal)result, exactlyZero);
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        /// <summary>
        /// Returns null (empty) when <paramref name="result"/> is 0 but the exact result is not. A .NET decimal
        /// does not signal underflow: a result that is too small is silently rounded to 0.
        /// </summary>
        /// <param name="result">The calculated result.</param>
        /// <param name="exactlyZero">Whether the operands make the exact, unrounded result 0.</param>
        public static decimal? NullOnUnderflow(this decimal? result, bool exactlyZero) =>
            result == 0 && !exactlyZero ? null : result;
    }
}
