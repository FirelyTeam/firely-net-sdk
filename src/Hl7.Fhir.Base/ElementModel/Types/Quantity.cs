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
using System.Text.RegularExpressions;

namespace Hl7.Fhir.ElementModel.Types;

public class Quantity(decimal value, string? unit, QuantityUnitSystem system)
    : Any, IComparable, ICqlEquatable, ICqlOrderable
{
    public const string UCUM = "http://unitsofmeasure.org";
    public const string UCUM_UNIT = "1";

    public decimal Value { get; } = value;
    public string Unit { get; } = unit ?? UCUM_UNIT;

    public QuantityUnitSystem System { get; } = system;

    /// <summary>
    /// The human-readable unit text of a FHIR Quantity this quantity was converted from (null for literals).
    /// </summary>
    /// <remarks>Like the reference (Java) engine, a FHIR Quantity without a code is ordered by its unit text.</remarks>
    internal string? UnitText { get; init; }

    /// <summary>
    /// False when this quantity was converted from a FHIR Quantity that has unit text, but no code.
    /// </summary>
    internal bool HasCode { get; init; } = true;

    /// <summary>
    /// The system of the unit code: UCUM for quantity literals, or the system of the FHIR Quantity this quantity was
    /// converted from (null when that has no code). As in the reference (Java) engine, only UCUM codes are converted.
    /// </summary>
    internal string? UnitSystem { get; init; } = UCUM;

    /// <summary>
    /// Creates a copy of this quantity with another value.
    /// </summary>
    internal Quantity WithValue(decimal value) =>
        new(value, Unit, System) { UnitText = UnitText, HasCode = HasCode, UnitSystem = UnitSystem };

    public Quantity(decimal value, string? unit = UCUM_UNIT)
        : this(value, unit, QuantityUnitSystem.UCUM)
    {
        // nothing
    }

    /// <summary>
    /// Construct a non-UCUM calendar duration (currently only 'year' and 'month').
    /// </summary>
    /// <param name="value"></param>
    /// <param name="calendarUnit"></param>
    /// <returns></returns>
    public static Quantity ForCalendarDuration(decimal value, string calendarUnit)
    {
        return calendarUnit is not null
            ? new Quantity(value, calendarUnit, QuantityUnitSystem.CalendarDuration)
            {
                // As in the reference engine: the unit text is the calendar word, and year and month have no UCUM code.
                UnitText = calendarUnit,
                UnitSystem = calendarUnit is "year" or "month" ? null : UCUM
            }
            : throw new ArgumentNullException(nameof(calendarUnit));
    }

    private static readonly string QUANTITY_BASE_REGEX =
        @"(?'value'(\+|-)?\d+(\.\d+)?)\s*(('(?'unit'[^\']+)')|(?'time'[a-zA-Z]+))";

    public static readonly Regex QUANTITYREGEX =
        new(QUANTITY_BASE_REGEX, RegexOptions.ExplicitCapture | RegexOptions.Compiled);

    internal static readonly Regex QUANTITYREGEX_FOR_PARSE =
        // The lookbehind rejects a line break that is only followed by whitespace at the end: without a unit,
        // the \s* in the base regex would otherwise swallow it (e.g. "40.0\n").
        new($@"^{QUANTITY_BASE_REGEX}?(?<![\r\n]\s*)\z", RegexOptions.ExplicitCapture | RegexOptions.Compiled);

    public static Quantity Parse(string representation) =>
        TryParse(representation, out var result) ? result : throw new FormatException($"String '{representation}' was not recognized as a valid quantity.");

    public static bool TryParse(string representation, [NotNullWhen(true)] out Quantity? quantity)
    {
        if (representation is null) throw new ArgumentNullException(nameof(representation));

        quantity = null;

        var result = QUANTITYREGEX_FOR_PARSE.Match(representation);
        if (!result.Success) return false;

        if (!Decimal.TryParse(result.Groups["value"].Value, out var value))
            return false;

        if (result.Groups["unit"].Success)
        {
            quantity = new Quantity(value, result.Groups["unit"].Value);
            return true;
        }
        else if (result.Groups["time"].Success)
        {
            if (TryParseTimeUnit(result.Groups["time"].Value, out var tv, out var isCalendarUnit))
            {
                quantity = isCalendarUnit
                    ? ForCalendarDuration(value, tv)
                    : new Quantity(value, tv);
                return true;
            }
            else
                return false;
        }
        else
        {
            quantity = new Quantity(value, unit: UCUM_UNIT);
            return true;
        }
    }

    /// <summary>
    /// Parses the literal time units either to UCUM or to a non-UCUM calendar unit.
    /// </summary>
    /// <param name="unitLiteral">The time unit as found in a quantity literal</param>
    /// <param name="unit">The parsed unit, either as a UCUM code or a non-UCUM calender unit.</param>
    /// <param name="isCalendarUnit">True is this is a non-UCUM calendar unit.</param>
    /// <returns>True if this is a recognized time unit literal, false otherwise.</returns>
    public static bool TryParseTimeUnit(string unitLiteral, [NotNullWhen(true)] out string? unit, out bool isCalendarUnit)
    {
        if (unitLiteral is null) throw new ArgumentNullException(nameof(unitLiteral));

        unit = parse(out isCalendarUnit);
        return unit != null;

        string? parse(out bool isCalendarUnit)
        {
            isCalendarUnit = false;

            switch (unitLiteral)
            {
                case "year":
                case "years":
                    isCalendarUnit = true;
                    return "year";
                case "month":
                case "months":
                    isCalendarUnit = true;
                    return "month";
                case "week":
                case "weeks":
                    isCalendarUnit = true;
                    return "week";
                case "day":
                case "days":
                    isCalendarUnit = true;
                    return "day";
                case "hour":
                case "hours":
                    isCalendarUnit = true;
                    return "hour";
                case "minute":
                case "minutes":
                    isCalendarUnit = true;
                    return "minute";
                case "second":
                case "seconds":
                    isCalendarUnit = true;
                    return "second";
                case "millisecond":
                case "milliseconds":
                    isCalendarUnit = true;
                    return "millisecond";
                default:
                    return null;
            }
        }
    }

    public const QuantityComparison CQL_EQUALS_COMPARISON = QuantityComparison.None;
    public const QuantityComparison CQL_EQUIVALENCE_COMPARISON = QuantityComparison.CompareCalendarUnits;

    /// <summary>
    /// Compare two quantities based on CQL equality rules.
    /// </summary>
    /// <param name="obj"></param>
    /// <returns>true if the values have comparable units, and the converted values are the same according to decimal equality rules.
    /// </returns>
    /// <remarks>See <see cref="TryCompareTo(Hl7.Fhir.ElementModel.Types.Any?,Hl7.Fhir.ElementModel.Types.QuantityComparison,out int?)"/> for more details.
    /// According to the .NET documentation Equals(object obj) cannot throw
    /// an exception. That is why we make sure that a bool is always returned. See
    /// <see href="https://docs.microsoft.com/en-us/dotnet/api/system.object.equals"/></remarks>
    public override bool Equals(object? obj) => obj is Any other && Equals(other, CQL_EQUALS_COMPARISON);

    public bool Equals(Any other, QuantityComparison comparisonType) =>
        other is Quantity q && TryEquals(q, comparisonType, out var result) && result.Value;

    /// <summary>
    /// Compares two quantities according to CQL equivalence rules.
    /// </summary>
    /// <remarks>For time-valued quantities, the comparison of
    /// calendar durations and definite quantity durations above seconds is determined by the <paramref name="comparisonType"/></remarks>
    public bool TryEquals(Any other, QuantityComparison comparisonType, [NotNullWhen(true)] out bool? result)
    {
        result = other switch
        {
            // As in the reference engine, a FHIR Quantity without a code only equals another one without a code
            // (with the same unit text); only ordering also matches it to a coded quantity with that unit text.
            Quantity q when HasCode != q.HasCode => null,
            Quantity q => tryCompare(q, comparisonType, forOrdering: false, out var comparison) ? comparison == 0 : null,
            _ => false
        };

        return result is not null;
    }

    public static bool operator ==(Quantity a, Quantity b) => a.CompareTo(b) == 0;
    public static bool operator !=(Quantity a, Quantity b) => a.CompareTo(b) != 0;

    /// <summary>
    /// Compare two datetimes based on CQL equivalence rules
    /// </summary>
    /// <remarks>See <see cref="TryCompareTo(Hl7.Fhir.ElementModel.Types.Any?,Hl7.Fhir.ElementModel.Types.QuantityComparison,out int?)"/> for more details.</remarks>
    public int CompareTo(object? obj) =>
        obj is Quantity q && TryCompareTo(q, CQL_EQUIVALENCE_COMPARISON, out var result)
        ? result.Value
        : throw new InvalidOperationException("The operands are not comparable.");

    public static bool operator <(Quantity a, Quantity b) => a.CompareTo(b) < 0;
    public static bool operator <=(Quantity a, Quantity b) => a.CompareTo(b) <= 0;
    public static bool operator >(Quantity a, Quantity b) => a.CompareTo(b) > 0;
    public static bool operator >=(Quantity a, Quantity b) => a.CompareTo(b) >= 0;

    /// <summary>
    /// Compares two quantities according to CQL ordering rules.
    /// </summary>
    /// <param name="comparisonType"></param>
    /// <param name="result">The result of the comparison: 0 if this and other are equal,
    /// -1 if this is smaller than other and +1 if this is bigger than other.</param>
    /// <param name="other"></param>
    /// <remarks>the dimensions of each quantity must be the same, but not necessarily the unit. For example, units of 'cm' and 'm' can be compared,
    /// but units of 'cm2' and 'cm' cannot. The comparison will be made using the most granular unit of either input.
    /// Quantities with invalid units cannot be compared.
    /// NOTE: in the current normative specification, there is a difference between comparing incompatible duration units (result: {})
    /// and performing the equals operator on incompatible units (result: false). This is going to be corrected
    /// (see https://jira.hl7.org/browse/FHIR-28144), and this code already reflects this decision.</remarks>
    public bool TryCompareTo(Any? other, QuantityComparison comparisonType, [NotNullWhen(true)] out int? result)
    {
        if (other is null)
        {
            result = 1; // as defined by the .NET framework guidelines
            return true;
        }

        if (other is not Quantity otherQ) throw NotSameTypeComparison(this, other);

        return tryCompare(otherQ, comparisonType, forOrdering: true, out result);
    }

    private bool tryCompare(Quantity other, QuantityComparison comparisonType, bool forOrdering, [NotNullWhen(true)] out int? result)
    {
        if (!tryGetComparableValues(other, comparisonType, forOrdering, out var left, out var right, out _))
        {
            result = null;
            return false;
        }

        result = decimal.Compare(Math.Round(left, 8), Math.Round(right, 8)); // aligns with Decimal
        return true;
    }

    /// <summary>
    /// Gets the values of this and the other quantity, expressed in the same unit, so they can be compared.
    /// </summary>
    /// <param name="other">The quantity to compare with.</param>
    /// <param name="comparisonType">How calendar durations are normalized to UCUM.</param>
    /// <param name="forOrdering">True when ordering (rather than testing equality), where plural calendar words in the
    /// unit text of a quantity without a code match the singular ones.</param>
    /// <param name="left">The value of this quantity.</param>
    /// <param name="right">The value of the other quantity, in the same unit as <paramref name="left"/>.</param>
    /// <remarks>This follows the reference (Java) engine: quantities with the same unit are compared as-is, where a
    /// FHIR Quantity without a code is matched on its unit text. Otherwise, UCUM quantities with the same canonical unit
    /// (e.g. 'g' and 'mg') are converted to the smaller of the two units. Durations are first normalized to UCUM
    /// (taking <paramref name="comparisonType"/> into account), and calendar durations are only comparable to
    /// durations with the same unit after normalization.</remarks>
    /// <param name="leftIsLarger">When the values had different units and one of them was converted: whether this quantity had the larger unit; otherwise null.</param>
    private bool tryGetComparableValues(Quantity other, QuantityComparison comparisonType, bool forOrdering,
        out decimal left, out decimal right, out bool? leftIsLarger)
    {
        left = Value;
        right = other.Value;
        leftIsLarger = null;

        // A FHIR quantity with only unit text can only be compared with a quantity with the same unit text.
        if (!HasCode || !other.HasCode)
            // As in the reference engine, plural calendar words only match the singular ones when ordering.
            return forOrdering
                ? calendarWordToSingular(UnitText) == calendarWordToSingular(other.UnitText)
                : UnitText == other.UnitText;

        var l = this;
        var r = other;

        if (l.IsDuration && r.IsDuration)
        {
            l = normalizeDurationToUcum(l, comparisonType);
            r = normalizeDurationToUcum(r, comparisonType);
        }

        if (l.System == r.System && l.Unit == r.Unit) return true;

        // Comparing calendar durations with UCUM durations follows its own rules, see normalizeDurationToUcum().
        if (IsCalendarDuration || other.IsCalendarDuration) return false;

        if (!isUcumCoded(l) || !isUcumCoded(r) || !tryGetLargerUcumUnit(l.Unit, r.Unit, out var lIsLarger))
            return false;

        // Express the operand with the larger unit in the smaller unit, so no precision is lost. If that
        // does not fit in a decimal, express the other operand in the larger unit instead.
        leftIsLarger = lIsLarger;
        var (large, small) = lIsLarger ? (l, r) : (r, l);

        if (tryConvertUcum(large.Value, large.Unit, small.Unit, out var largeInSmallUnit))
        {
            if (lIsLarger) left = largeInSmallUnit;
            else right = largeInSmallUnit;
            return true;
        }

        if (tryConvertUcum(small.Value, small.Unit, large.Unit, out var smallInLargeUnit))
        {
            if (lIsLarger) right = smallInLargeUnit;
            else left = smallInLargeUnit;
            return true;
        }

        return false;
    }

    // Like the reference engine, the plural calendar words are the same unit text as the singular ones.
    private static string? calendarWordToSingular(string? unitText) =>
        unitText is "years" or "months" or "weeks" or "days" or "hours" or "minutes" or "seconds" or "milliseconds"
            ? unitText.Substring(0, unitText.Length - 1)
            : unitText;

    /// <summary>
    /// Determines whether the units of two quantities are comparable, following the reference (Java) engine's comparable():
    /// both need a unit code from the same system, and the codes must be the same, or UCUM codes of the same dimension.
    /// </summary>
    internal bool IsComparableTo(Quantity other)
    {
        var (ls, lu) = unitCode(this);
        var (rs, ru) = unitCode(other);

        if (ls is null || rs is null || ls != rs) return false;
        if (lu == ru) return true;

        return ls == UCUM && tryGetLargerUcumUnit(lu, ru, out _);

        static (string? system, string unit) unitCode(Quantity q)
        {
            if (!q.HasCode) return (null, q.Unit);

            if (q.IsCalendarDuration)
            {
                try
                {
                    var normalized = normalizeDurationToUcum(q, QuantityComparison.None);
                    return (normalized.IsDefiniteDuration ? UCUM : null, normalized.Unit);
                }
                catch (InvalidOperationException)
                {
                    return (null, q.Unit);
                }
            }

            return (q.UnitSystem, q.Unit);
        }
    }

    private static Quantity normalizeDurationToUcum(Quantity orig, QuantityComparison comparisonType)
    {
        // UCUM definite durations are already in their comparable form
        if (orig.IsDefiniteDuration) return orig;

        var ucumUnit = orig.Unit switch
        {
            "year" when comparisonType == QuantityComparison.CompareCalendarUnits => "a",
            "year" => "year",
            "month" when comparisonType == QuantityComparison.CompareCalendarUnits => "mo",
            "month" => "month",
            "week" => "wk",
            "day" => "d",
            "hour" => "h",
            "minute" => "min",
            "second" => "s",
            "millisecond" => "ms",
            _ => throw new InvalidOperationException($"Unit '{orig.Unit}' is not a known calendar duration.")
        };

        return new Quantity(orig.Value, ucumUnit, QuantityUnitSystem.UCUM);
    }

    // Only quantities with a UCUM code are converted between units.
    private static bool isUcumCoded(Quantity q) =>
        q.System == QuantityUnitSystem.UCUM && q.UnitSystem == UCUM && q.HasCode;

    /// <summary>
    /// Determines which of two UCUM units is the larger one, by converting 1 of the one unit into the other.
    /// Fails when the units cannot be converted into each other.
    /// </summary>
    private static bool tryGetLargerUcumUnit(string leftUnit, string rightUnit, out bool leftIsLarger)
    {
        leftIsLarger = false;

        // The UCUM library's TryConvertTo() does not check that the units have the same dimension: it happily converts
        // 'm' to 'm2', or 's' to 'Hz'. So first check that both units have the same canonical unit.
        if (!tryGetCanonicalUcumUnit(leftUnit, out var leftCanonical) || !tryGetCanonicalUcumUnit(rightUnit, out var rightCanonical)
            || leftCanonical != rightCanonical)
            return false;

        // When 1 of the larger unit does not fit in a decimal when expressed in the smaller one (e.g. 'Ym' in 'ym'),
        // the conversion the other way round still works.
        if (tryConvertUcum(1m, leftUnit, rightUnit, out var leftInRightUnit))
        {
            leftIsLarger = leftInRightUnit >= 1;
            return true;
        }

        if (tryConvertUcum(1m, rightUnit, leftUnit, out var rightInLeftUnit))
        {
            leftIsLarger = rightInLeftUnit < 1;
            return true;
        }

        return false;
    }

    private static bool tryGetCanonicalUcumUnit(string unit, [NotNullWhen(true)] out string? canonicalUnit)
    {
        canonicalUnit = null;

        try
        {
            if (global::Fhir.Metrics.MetricServiceExtensions.TryCanonicalize(global::Fhir.Metrics.FhirMetricService.Instance.Value,
                    (1m, forUcumLibrary(unit), UCUM), out var canonical) && canonical is { } c)
            {
                // The library represents a dimensionless canonical unit both as '1' and as no unit.
                canonicalUnit = string.IsNullOrEmpty(c.Item2) ? UCUM_UNIT : c.Item2;
                return true;
            }
        }
        catch (Exception)
        {
            // The UCUM library throws a variety of exceptions for units it cannot parse. Such units cannot be converted.
        }

        return false;
    }

    /// <summary>
    /// Converts a value from one UCUM unit to another, using the UCUM library.
    /// </summary>
    private static bool tryConvertUcum(decimal value, string fromUnit, string toUnit, out decimal result)
    {
        result = default;

        try
        {
            if (global::Fhir.Metrics.MetricServiceExtensions.TryConvertTo(global::Fhir.Metrics.FhirMetricService.Instance.Value,
                    (value, forUcumLibrary(fromUnit), UCUM), forUcumLibrary(toUnit), out var converted)
                && converted is { } c)
            {
                result = c.Item1;
                return true;
            }
        }
        catch (Exception)
        {
            // The UCUM library throws a variety of exceptions, e.g. for units it cannot parse, or results that
            // do not fit in a decimal. Such conversions are treated as not possible.
        }

        return false;

    }

    // Annotations (like '{tablet}') and unity factors (like the '1' in '1/min') do not change a unit, but the UCUM
    // library keeps them as a '1' in the canonical unit: '1/min' gives '1.s-1', '/min' gives 's-1', and '%' gives no unit.
    // It then cannot convert between such units. So each term of the unit that is just '1' or an annotation is passed
    // as '10*0' (the same unit, without a canonical unit of its own), and annotations attached to a unit are removed.
    private static readonly Regex UCUM_ANNOTATION = new(@"\{[^{}]*\}", RegexOptions.Compiled);
    private static readonly Regex UCUM_TERM_SEPARATOR = new(@"([./])", RegexOptions.Compiled);

    private static string forUcumLibrary(string unit)
    {
        // Annotations can contain the separators, so they are replaced by a marker before splitting.
        const string annotationMarker = "\u0001";
        var marked = unit.IndexOf('{') >= 0 ? UCUM_ANNOTATION.Replace(unit, annotationMarker) : unit;

        // Splitting on the separators keeps them, at the odd positions.
        var parts = UCUM_TERM_SEPARATOR.Split(marked);
        for (var i = 0; i < parts.Length; i += 2)
        {
            var term = parts[i];
            if (term.Length > 0 && term.Replace(annotationMarker, "") is var withoutAnnotations
                && (withoutAnnotations.Length == 0 || withoutAnnotations == UCUM_UNIT))
                parts[i] = "10*0";
            else
                parts[i] = term.Replace(annotationMarker, "");
        }

        return string.Concat(parts);
    }

    /// <summary>
    /// Determines whether two quantities are equivalent: their values must be equal after rounding to the precision of
    /// the least precise of the two (as for Decimal equivalence), where the precision is that of the values as written.
    /// </summary>
    /// <remarks>Quantities with the same unit are compared directly. Otherwise, UCUM quantities with the same dimension
    /// are compared in the unit of the least precise value, rounded to its precision: 4 'g' is precise to the gram, so
    /// 4 'g' ~ 4040 'mg' is true (4.04 g rounds to 4 g), while 4 'g' ~ 4600 'mg' is false.</remarks>
    private bool isEquivalentTo(Quantity other)
    {
        if (HasCode != other.HasCode) return false;

        if (!tryGetComparableValues(other, CQL_EQUIVALENCE_COMPARISON, forOrdering: false, out var left, out var right, out var leftIsCoarse))
            return false;

        // The same unit (possibly after normalizing durations): plain Decimal equivalence.
        if (leftIsCoarse is null)
            return new Decimal(left).Equals(new Decimal(right), Decimal.CQL_EQUIVALENCE_COMPARISON);

        // Different UCUM units: one value was expressed in the smaller unit of the two.
        // The ratio is the number of fine units in one coarse unit.
        var (coarseUnit, fineUnit) = leftIsCoarse.Value ? (Unit, other.Unit) : (other.Unit, Unit);
        if (!tryConvertUcum(1m, coarseUnit, fineUnit, out var ratio)) return false;

        var (coarse, fine) = leftIsCoarse.Value ? (Value, other.Value) : (other.Value, Value);
        var coarseScale = Decimal.Scale(coarse, ignoreTrailingZeroes: true);
        var fineScale = Decimal.Scale(fine, ignoreTrailingZeroes: true);

        try
        {
            // Round in the unit of the least precise value, to the precision of that value. The step of the
            // coarse value (expressed in the fine unit) is ratio / 10^coarseScale, that of the fine value 1 / 10^fineScale.
            var coarseIsLessPrecise = ratio * pow10(fineScale) >= pow10(coarseScale);

            return coarseIsLessPrecise
                ? Math.Round(coarse, coarseScale) == Math.Round(fine / ratio, coarseScale)
                : Math.Round(coarse * ratio, fineScale) == Math.Round(fine, fineScale);
        }
        catch (OverflowException)
        {
            return false;
        }

        static decimal pow10(int exponent)
        {
            var result = 1m;
            for (var i = 0; i < exponent; i++) result *= 10;
            return result;
        }
    }

    // The UCUM library probably has a more generic method for doing this.
    public bool IsDefiniteDuration => Unit is "a" or "mo" or "wk" or "d" or "h" or "min" or "s" or "ms";

    public bool IsCalendarDuration => System == QuantityUnitSystem.CalendarDuration;

    public bool IsDuration => IsDefiniteDuration || IsCalendarDuration;

    /// <summary>
    /// Compares two quantities according to CQL ordering rules.
    /// </summary>
    /// <remarks>By default, calendar units (except year and month) are considered comparable to
    /// definite time units (execpt y and mo). Use the <see cref="TryCompareTo(Hl7.Fhir.ElementModel.Types.Any?,Hl7.Fhir.ElementModel.Types.QuantityComparison,out int?)"/> overload
    /// to specify comparison behaviour for date comparisons.</remarks>
    public bool TryCompareTo(Any other, [NotNullWhen(true)] out int? result) =>
        TryCompareTo(other, CQL_EQUIVALENCE_COMPARISON, out result);

    /// <remarks>Quantities with different units can be equal (e.g. 4 'g' and 4000 'mg', or a FHIR Quantity with only
    /// unit text and one with a code), and equality rounds the values, so all quantities have the same hash code.</remarks>
    public override int GetHashCode() => nameof(Quantity).GetHashCode();

    public override string ToString() => $"{Value.ToString(CultureInfo.InvariantCulture)} '{Unit}'";

    bool? ICqlEquatable.IsEqualTo(Any? other) =>
        other is not null && TryEquals(other, CQL_EQUALS_COMPARISON, out var result) ? result: null;

    // Note that, in contrast to equals, this will return false if operators cannot be compared (as described by the spec)
    bool ICqlEquatable.IsEquivalentTo(Any? other) =>
        other is Quantity q && isEquivalentTo(q);

    int? ICqlOrderable.CompareTo(Any? other) =>
        other is not null && TryCompareTo(other, out var result)
            ? result
            : null;

    /// <summary>
    /// Adds two quantities with the same unit. Returns <c>null</c> if the units or unit systems differ.
    /// </summary>
    // shortcut: quantities with different units (3 'm' + 3 'cm', but also 1 day + 1 'd' or 1 hour - 30 minutes)
    // are not converted, so the result is null. Upgrade once FHIRPath quantities can convert between UCUM units.
    internal static Quantity? Add(Quantity a, Quantity b) =>
        haveSameUnit(a, b) ? unitOperand(a, b).WithValue(a.Value + b.Value) : null;

    /// <summary>
    /// Subtracts two quantities with the same unit. Returns <c>null</c> if the units or unit systems differ.
    /// </summary>
    internal static Quantity? Subtract(Quantity a, Quantity b) =>
        haveSameUnit(a, b) ? unitOperand(a, b).WithValue(a.Value - b.Value) : null;

    // The same rule as for comparing without conversion: a FHIR Quantity with only unit text has the same unit as
    // another one with the same unit text, and quantities with a code have the same unit when the codes are the
    // same, whatever their system.
    private static bool haveSameUnit(Quantity a, Quantity b) =>
        a.System == b.System && a.Unit == b.Unit && a.HasCode == b.HasCode &&
        (a.HasCode || a.UnitText == b.UnitText);

    // The result of Add and Subtract keeps what the left operand knows about its unit. When only one of the codes
    // is a UCUM code, the result keeps the other one, so a sum does not become a UCUM quantity by its operand order.
    private static Quantity unitOperand(Quantity a, Quantity b) =>
        a.UnitSystem == UCUM && b.UnitSystem != UCUM ? b : a;

    public static explicit operator String(Quantity q) => RunCast<String>(q);

    public override bool TryConvertTo(Type to, [NotNullWhen(true)] out Any? result)
    {
        result = null;

        if(to == typeof(Quantity))
            result = this;
        else if (to == typeof(String))
            result = new String(ToString());

        return result is not null;
    }
}