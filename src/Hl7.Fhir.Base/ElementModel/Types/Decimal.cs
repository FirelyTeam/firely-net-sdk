/* 
 * Copyright (c) 2020, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Xml;

namespace Hl7.Fhir.ElementModel.Types;

public class Decimal(decimal value = 0) : Any, IComparable, ICqlEquatable, ICqlOrderable
{
    public decimal Value { get; } = value;

    // private static readonly string[] FORBIDDEN_DECIMAL_PREFIXES = new[] { "+", ".", "00" };
    // [20190819] EK Consolidated this syntax with CQL and FhirPath, which will allow leading zeroes
    private static readonly string[] FORBIDDEN_DECIMAL_PREFIXES = ["+", "."];

    public static Decimal Parse(string value) =>
        TryParse(value, out var result) ? result : throw new FormatException($"String '{value}' was not recognized as a valid decimal.");

    public static bool TryParse(string representation, [NotNullWhen(true)] out Decimal? value)
    {
        if (representation == null) throw new ArgumentNullException(nameof(representation));

        value = null;

        if (FORBIDDEN_DECIMAL_PREFIXES.Any(representation.StartsWith) || representation.EndsWith("."))
            return false;

        var (succ, val) = Any.DoConvert(() =>
            decimal.Parse(representation,
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture));

        value = new Decimal(val);
        return succ;
    }


    /// <summary>
    /// Determines if two decimals are equal according to CQL equality rules.
    /// </summary>
    /// <remarks>The same as <see cref="Equals(Any, DecimalComparison)" />
    /// with comparison type <see cref="CQL_EQUALS_COMPARISON"/>. For decimals, CQL and .NET equality
    /// rules are aligned.
    /// </remarks>
    public override bool Equals(object? obj) => obj is Decimal d && Equals(d, CQL_EQUALS_COMPARISON);
    public static bool operator ==(Decimal a, Decimal b) => Equals(a, b);
    public static bool operator !=(Decimal a, Decimal b) => !Equals(a, b);


    /// <summary>
    /// Determines equality of two decimals using the specified type of decimal comparsion.
    /// </summary>
    public bool Equals(Any other, DecimalComparison comparisonType)
    {
        if (!(other is Decimal otherD)) return false;

        return comparisonType switch
        {
            DecimalComparison.Strict =>
                (Scale(this.Value, ignoreTrailingZeroes: false) == Scale(otherD.Value, ignoreTrailingZeroes: false)) &&
                eq(Value, otherD.Value),
            DecimalComparison.IgnoreTrailingZeroes =>
                eq(Value, otherD.Value),      // default .NET decimal behaviour
            DecimalComparison.RoundToSmallestScale => scaleEq(Value, otherD.Value),
            _ => throw new NotImplementedException(),  // cannot happen, just to keep the compiler happy
        };

        // The CQL and FhirPath spec talk about 'precision' (number of digits), but might mean 'scale'
        // (number of decimals). Since the first has no native support on .NET, I'll be sloppy and
        // assume scale is meant.
        static bool scaleEq(decimal a, decimal b)
        {
            var roundPrec = Math.Min(Scale(a, true), Scale(b, true));
            var lr = Math.Round(a, roundPrec);
            var rr = Math.Round(b, roundPrec);
            return eq(lr, rr);
        }

        // From the spec: The Decimal type represents real values in the range (-10^28+1)/108 to (10^28-1)/10^8 with a step size of 10^-8.
        // This range is defined based on a survey of decimal-value implementations and is based on the most useful lowest common denominator.
        // This means we should round comparison to the 8th position after the decimal, everything beyond this is beyond the "step size".
        static bool eq(decimal a, decimal b) =>
            Math.Round(a, 8) == Math.Round(b, 8);
    }

    public const DecimalComparison CQL_EQUALS_COMPARISON = DecimalComparison.IgnoreTrailingZeroes;
    public const DecimalComparison CQL_EQUIVALENCE_COMPARISON = DecimalComparison.RoundToSmallestScale;


    /// <summary>
    /// The maximum precision (number of decimal places) supported by <c>round()</c>, which is the maximum scale of
    /// <see cref="decimal"/>.
    /// </summary>
    internal const int MAX_ROUND_PRECISION = 28;

    /// <summary>
    /// Whether the given precision can be used for <c>round()</c>: from 0 up to <see cref="MAX_ROUND_PRECISION"/>.
    /// A negative precision is an error (FHIRPath specification, <c>round()</c>); a precision beyond
    /// <see cref="MAX_ROUND_PRECISION"/> gives an empty result, as the FHIRPath conformance tests expect. (The Java
    /// reference engine's upper limit is 999, as it is not bound by the scale of <see cref="decimal"/>.)
    /// </summary>
    internal static bool IsSupportedRoundPrecision(long precision) => precision is >= 0 and <= MAX_ROUND_PRECISION;

    /// <summary>
    /// Calculates the scale of a decimal, which is the number of digits after the decimal separator.
    /// </summary>
    /// <param name="d"></param>
    /// <param name="ignoreTrailingZeroes">If true, trailing zeroes are ignored when counting
    /// the number of digits after the separator.</param>
    /// <returns></returns>
    public static int Scale(decimal d, bool ignoreTrailingZeroes)
    {
        var sr = d.ToString(CultureInfo.InvariantCulture);
        var pointPos = sr.IndexOf('.');
        if (pointPos == -1) return 0;

        if (ignoreTrailingZeroes) sr = sr.TrimEnd('0');

        return sr.Length - pointPos - 1;   // -1 for the decimal separator
    }

    /// <summary>
    /// Compares two decimals according to CQL equality rules
    /// </summary>
    /// <param name="obj"></param>
    /// <returns></returns>
    /// <remarks>For decimals, CQL and .NET comparison rules are aligned.</remarks>
    public int CompareTo(object? obj)
    {
        return obj switch
        {
            // as defined by the .NET framework guidelines
            null => 1,

            // The comparison rules for decimals are underdocumented - assume normal dotnet
            // comparison, which disregards trailing zeroes (= equality comparison according
            // to CQL).
            Decimal d => decimal.Compare(Math.Round(Value, 8), Math.Round(d.Value, 8)),

            _ => throw NotSameTypeComparison(this, obj)
        };
    }

    public static bool operator <(Decimal a, Decimal b) => a.CompareTo(b) < 0;
    public static bool operator <=(Decimal a, Decimal b) => a.CompareTo(b) <= 0;
    public static bool operator >(Decimal a, Decimal b) => a.CompareTo(b) > 0;
    public static bool operator >=(Decimal a, Decimal b) => a.CompareTo(b) >= 0;


    public override int GetHashCode() => Value.GetHashCode();
    /// <summary>
    /// The default precision (number of decimal places) of <see cref="LowBoundary"/> and <see cref="HighBoundary"/>.
    /// </summary>
    public const int DEFAULT_BOUNDARY_PRECISION = 8;

    /// <summary>
    /// The maximum precision supported by <c>lowBoundary()</c> and <c>highBoundary()</c> on decimals and quantities
    /// (the FHIRPath functions convert integers to decimals; date/time boundaries have their own precisions). This matches the limit of the Java reference
    /// engine (org.hl7.fhir.core), so both engines agree on which precisions give an empty result.
    /// </summary>
    internal const int MAX_BOUNDARY_PRECISION = 16;

    /// <summary>
    /// Whether the given precision can be used for <c>lowBoundary()</c> and <c>highBoundary()</c> on decimals and
    /// quantities. A negative precision, or one beyond <see cref="MAX_BOUNDARY_PRECISION"/>, gives an
    /// empty result, as the FHIRPath specification ("greater than the maximum possible precision of the
    /// implementation") and the Java reference engine do.
    /// </summary>
    internal static bool IsSupportedBoundaryPrecision(long precision) => precision is >= 0 and <= MAX_BOUNDARY_PRECISION;

    /// <summary>
    /// The least possible value of this decimal, written with <paramref name="precision"/> decimal places. This is the
    /// FHIRPath <c>lowBoundary()</c> of a decimal (and of an integer, converted to a decimal).
    /// </summary>
    /// <remarks>
    /// <para>The precision of a decimal is given by its digits: 1.587 stands for any value from 1.5865 up to 1.5875, so
    /// its low boundary is half a unit of its last digit less: 1.5865. An integer like 120 has the boundaries 119.5 and
    /// 120.5. For a negative number the boundaries mirror those of its magnitude: the low boundary of -1.587 is -1.5875.
    /// Zero is half a unit of its last digit away from both its boundaries, so 0.0 gives -0.05 and 0.05.</para>
    /// <para>The result has exactly <paramref name="precision"/> decimal places. Where that drops digits, the magnitude of
    /// the boundary that lies further from zero is rounded half up, and the one closer to zero (and the low boundary of
    /// zero) is truncated. This follows the FHIRPath conformance tests and the Java reference engine:
    /// 1.587.lowBoundary(2) is 1.58, (-1.587).lowBoundary(2) is -1.59 and 0.lowBoundary(0) is 0.</para>
    /// <para>The Java reference engine uses 0.5 for every zero, ignoring its digits; here the digits of a zero count too.</para>
    /// </remarks>
    /// <param name="precision">The number of decimal places of the result, from 0 to 16,
    /// or <c>null</c> for <see cref="DEFAULT_BOUNDARY_PRECISION"/>.</param>
    /// <returns>The boundary, or <c>null</c> (an empty result) when the precision is not supported, or when the result
    /// does not fit in a <see cref="decimal"/> at that precision, such as a value above about 7.9e20 at the default
    /// precision.</returns>
    public Decimal? LowBoundary(int? precision = null) => boundary(precision, high: false);

    /// <summary>
    /// The greatest possible value of this decimal, written with <paramref name="precision"/> decimal places. This is the
    /// FHIRPath <c>highBoundary()</c> of a decimal (and of an integer, converted to a decimal).
    /// </summary>
    /// <remarks>
    /// <para>The precision of a decimal is given by its digits: 1.587 stands for any value from 1.5865 up to 1.5875, so
    /// its high boundary is half a unit of its last digit more: 1.5875. An integer like 120 has the boundaries 119.5 and
    /// 120.5. For a negative number the boundaries mirror those of its magnitude: the high boundary of -1.587 is
    /// -1.5865. Zero is half a unit of its last digit away from both its boundaries, so 0.0 gives -0.05 and 0.05.</para>
    /// <para>The result has exactly <paramref name="precision"/> decimal places. Where that drops digits, the magnitude of
    /// the boundary that lies further from zero (and the high boundary of zero) is rounded half up, and the one closer
    /// to zero is truncated. This follows the FHIRPath conformance tests and the Java reference engine:
    /// 1.587.highBoundary(2) is 1.59, 9.95.highBoundary(1) is 10.0, (-1.587).highBoundary(2) is -1.58 and
    /// 0.0034.highBoundary(1) is 0.0.</para>
    /// <para>The Java reference engine uses 0.5 for every zero, ignoring its digits; here the digits of a zero count too.</para>
    /// </remarks>
    /// <param name="precision">The number of decimal places of the result, from 0 to 16,
    /// or <c>null</c> for <see cref="DEFAULT_BOUNDARY_PRECISION"/>.</param>
    /// <returns>The boundary, or <c>null</c> (an empty result) when the precision is not supported, or when the result
    /// does not fit in a <see cref="decimal"/> at that precision, such as a value above about 7.9e20 at the default
    /// precision.</returns>
    public Decimal? HighBoundary(int? precision = null) => boundary(precision, high: true);

    private Decimal? boundary(int? precision, bool high)
    {
        var resultScale = precision ?? DEFAULT_BOUNDARY_PRECISION;
        if (!IsSupportedBoundaryPrecision(resultScale)) return null;

        // Split the value into its digits (as an integer) and its scale, so 1.587 becomes 1587 and 3, and 120 becomes
        // 120 and 0. Trailing zeroes count: 12.500 is 12500 and 3.
        var bits = decimal.GetBits(Value);
        var scale = (bits[3] >> 16) & 0xFF;
        var isNegative = Value < 0;
        var digits = new BigInteger(new decimal(bits[0], bits[1], bits[2], isNegative: false, scale: 0));

        // Work with one more decimal place, where half a unit of the last digit of the value is 5.
        var magnitude = digits * 10;
        var workScale = scale + 1;

        // The boundary that lies further from zero is the high boundary of a positive number and the low boundary of a
        // negative one. Zero has no "closer to zero" side: both its boundaries lie half a unit away from it.
        var furtherFromZero = digits.IsZero || high != isNegative;
        var boundary = furtherFromZero ? magnitude + 5 : magnitude - 5;
        var negativeResult = digits.IsZero ? !high : isNegative;

        // As in the Java reference engine, the low boundary of zero is truncated: 0.lowBoundary(0) is 0, not -1.
        var roundHalfUp = digits.IsZero ? high : furtherFromZero;
        var result = rescale(boundary, workScale, resultScale, roundHalfUp);
        return toDecimal(result, (byte)resultScale, negativeResult) is { } value ? new Decimal(value) : null;

        static BigInteger rescale(BigInteger value, int fromScale, int toScale, bool roundHalfUp)
        {
            if (toScale >= fromScale) return value * BigInteger.Pow(10, toScale - fromScale);

            var divisor = BigInteger.Pow(10, fromScale - toScale);
            var quotient = BigInteger.DivRem(value, divisor, out var remainder);
            return roundHalfUp && remainder * 2 >= divisor ? quotient + 1 : quotient;
        }

        static decimal? toDecimal(BigInteger value, byte scale, bool isNegative)
        {
            // A decimal holds 96 bits of digits.
            if (value.GetByteCount(isUnsigned: true) > 12) return null;

            var bits = decimal.GetBits((decimal)value);

            // Never produce a negative zero: (-0.0034).lowBoundary(1) is 0.0.
            return new decimal(bits[0], bits[1], bits[2], isNegative && !value.IsZero, scale);
        }
    }

    public override string ToString() => XmlConvert.ToString(Value);

    public static implicit operator decimal(Decimal d) => d.Value;
    public static explicit operator Decimal(decimal d) => new(d);
    public static implicit operator Quantity(Decimal d) => RunCast<Quantity>(d);
    public static explicit operator Boolean(Decimal d) => RunCast<Boolean>(d);
    public static implicit operator String(Decimal d) => RunCast<String>(d);

    public override bool TryConvertTo(Type to, [NotNullWhen(true)] out Any? result)
    {
        result = null;

        if (to == typeof(Decimal))
            result = this;
        else if (to == typeof(Quantity))
            result = new Quantity(Value, Quantity.UCUM_UNIT);
        else if (to == typeof(Boolean))
            result = Value switch
            {
                1 => Boolean.True,
                0 => Boolean.False,
                _ => null
            };
        else if (to == typeof(String))
            result = new String(ToString());

        return result is not null;
    }

    bool? ICqlEquatable.IsEqualTo(Any? other) => other is not null ? Equals(other, CQL_EQUALS_COMPARISON) : null;
    bool ICqlEquatable.IsEquivalentTo(Any? other) => other is not null && Equals(other, CQL_EQUIVALENCE_COMPARISON);
    int? ICqlOrderable.CompareTo(Any? other) => other is not null ? CompareTo(other) : null;
}