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
    /// but units of 'cm2' and 'cm' cannot. Calendar durations are converted using the FHIRPath calendar conversion factors
    /// (1 year = 12 months = 365 days, 1 month = 30 days); calendar years and months can only be compared with UCUM durations
    /// when <paramref name="comparisonType"/> is <see cref="QuantityComparison.CompareCalendarUnits"/>.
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
        // For = and ~, EqualityOperators already turns such FHIR Quantities into calendar durations (singular text only).
        if (forOrdering && (!HasCode || !other.HasCode))
        {
            var (l, r) = (codelessYearOrMonthAsCalendar(this), codelessYearOrMonthAsCalendar(other));
            if (!ReferenceEquals(l, this) || !ReferenceEquals(r, other))
                return l.tryCompare(r, comparisonType, forOrdering, out result);
        }

        if (involvesCalendarDuration(other))
        {
            result = compareCalendarDurations(other, comparisonType);
            return result is not null;
        }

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
    /// <param name="comparisonType">Not used: calendar durations are compared by <see cref="compareCalendarDurations"/>.</param>
    /// <param name="forOrdering">True when ordering (rather than testing equality), where plural calendar words in the
    /// unit text of a quantity without a code match the singular ones.</param>
    /// <param name="left">The value of this quantity.</param>
    /// <param name="right">The value of the other quantity, in the same unit as <paramref name="left"/>.</param>
    /// <remarks>This follows the reference (Java) engine: quantities with the same unit are compared as-is, where a
    /// FHIR Quantity without a code is matched on its unit text. Otherwise, UCUM quantities with the same canonical unit
    /// (e.g. 'g' and 'mg') are converted to the smaller of the two units. Calendar durations are not handled here,
    /// see <see cref="compareCalendarDurations"/>.</remarks>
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

        if (l.System == r.System && l.Unit == r.Unit) return true;

        // Calendar durations follow their own rules, see compareCalendarDurations() and isEquivalentCalendarDuration().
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
        // FHIRPath 3.1: comparable() is true when equality and the comparison operators give a result. For calendar
        // durations, those follow the calendar conversion rules (so 1 year.comparable(1 day) is true, but
        // 1 year.comparable(1 'a') is false).
        var (l, r) = (codelessYearOrMonthAsCalendar(this), codelessYearOrMonthAsCalendar(other));
        if (l.involvesCalendarDuration(r))
            return l.compareCalendarDurations(r, CQL_EQUALS_COMPARISON) is not null;

        var (ls, lu) = unitCode(this);
        var (rs, ru) = unitCode(other);

        if (ls is null || rs is null || ls != rs) return false;
        if (lu == ru) return true;

        return ls == UCUM && tryGetLargerUcumUnit(lu, ru, out _);

        static (string? system, string unit) unitCode(Quantity q)
        {
            if (!q.HasCode) return (null, q.Unit);

            return (q.UnitSystem, q.Unit);
        }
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

        if (involvesCalendarDuration(other))
            return isEquivalentCalendarDuration(other);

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
        return areEquivalentInDifferentUnits(coarse, fine, ratio);
    }

    /// <summary>
    /// Determines whether a value in a coarse unit is equivalent to a value in a fine unit, where <paramref name="ratio"/>
    /// is the number of fine units in one coarse unit. The values are compared in the unit of the least precise value,
    /// rounded to its precision.
    /// </summary>
    private static bool areEquivalentInDifferentUnits(decimal coarse, decimal fine, decimal ratio)
    {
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

    // Calendar durations follow FHIRPath 3.1 (sections "Time-valued Quantities" and "Unit Conversions"):
    // - week and below are equal to the matching UCUM unit ('wk', 'd', 'h', 'min', 's', 'ms'), so those are compared
    //   by converting the calendar duration to its UCUM counterpart, and the UCUM library does the conversion.
    // - year and month are only equivalent to 'a' and 'mo'. Calendar durations convert using the calendar factors
    //   (1 year = 12 months = 365 days, 1 month = 30 days), always directly rather than through other units (these
    //   conversions are not transitive: 12 months = 360 days). Mixing them with UCUM durations is only possible for
    //   equivalence: 1 year = 1 'a' and 1 year = 400 'd' are empty, while 1 year ~ 1 'a' is true.

    /// <summary>
    /// The time-valued units, from the least to the most granular: the calendar duration keywords, and the UCUM
    /// definite duration unit that each is equal (week and below) or equivalent (year and month) to.
    /// </summary>
    private static readonly string[] CALENDAR_UNITS = ["year", "month", "week", "day", "hour", "minute", "second", "millisecond"];
    private static readonly string[] UCUM_COUNTERPARTS = ["a", "mo", "wk", "d", "h", "min", "s", "ms"];
    private const int YEAR_LEVEL = 0;
    private const int MONTH_LEVEL = 1;

    // Comparisons with a calendar duration go their own way. A FHIR Quantity without a code is compared on its unit
    // text instead, see tryGetComparableValues().
    private bool involvesCalendarDuration(Quantity other) =>
        (IsCalendarDuration || other.IsCalendarDuration) && HasCode && other.HasCode;

    /// <summary>
    /// A FHIR Quantity without a code, with the unit text year(s) or month(s), is the calendar duration, as for
    /// = and ~ (see EqualityOperators), so that ordering and comparable() agree with equality.
    /// </summary>
    private static Quantity codelessYearOrMonthAsCalendar(Quantity q) =>
        !q.HasCode && q.UnitSystem is null or UCUM && q.UnitText switch
        {
            "year" or "years" => "year",
            "month" or "months" => "month",
            _ => null
        } is { } calendarUnit
            ? ForCalendarDuration(q.Value, calendarUnit)
            : q;

    /// <summary>
    /// The position of a calendar duration's unit in <see cref="CALENDAR_UNITS"/>, or -1 if it is not one.
    /// </summary>
    private static int calendarLevel(Quantity q) =>
        TryParseTimeUnit(q.Unit, out var keyword, out var isCalendarUnit) && isCalendarUnit
            ? Array.IndexOf(CALENDAR_UNITS, keyword)
            : -1;

    // A calendar duration, or a quantity with a UCUM time unit (any unit with the dimension of 's', like 'wk' or 'ks').
    private static bool isTimeValued(Quantity q) =>
        q.IsCalendarDuration ? calendarLevel(q) >= 0 : isUcumCoded(q) && tryGetLargerUcumUnit(q.Unit, "s", out _);

    // The UCUM quantity a calendar duration is equal (week and below) or equivalent (year, month) to.
    private static Quantity asUcumCounterpart(Quantity q) =>
        q.IsCalendarDuration ? new Quantity(q.Value, UCUM_COUNTERPARTS[calendarLevel(q)]) : q;

    // Whether a UCUM time unit is at the level of years or months: longer than a week ('a', 'mo', but also 'mo_g', '10.d').
    private static bool isYearOrMonthLevel(Quantity ucum) =>
        ucum.Unit is "a" or "mo" || tryConvertUcum(1m, ucum.Unit, "wk", out var weeks) && weeks > 1;

    /// <summary>
    /// Compares two time-valued quantities of which at least one is a calendar duration.
    /// </summary>
    /// <returns>The comparison, or null when the quantities cannot be compared.</returns>
    private int? compareCalendarDurations(Quantity other, QuantityComparison comparisonType)
    {
        if (!isTimeValued(this) || !isTimeValued(other)) return null;

        if (IsCalendarDuration && other.IsCalendarDuration)
        {
            var (leftLevel, rightLevel) = (calendarLevel(this), calendarLevel(other));

            if (leftLevel == rightLevel)
                return decimal.Compare(Math.Round(Value, 8), Math.Round(other.Value, 8)); // aligns with Decimal

            try
            {
                // 1 year = 12 months
                if (leftLevel <= MONTH_LEVEL && rightLevel <= MONTH_LEVEL)
                    return leftLevel == YEAR_LEVEL
                        ? decimal.Compare(Math.Round(Value * 12, 8), Math.Round(other.Value, 8))
                        : decimal.Compare(Math.Round(Value, 8), Math.Round(other.Value * 12, 8));

                // A year (365 days) or month (30 days) and a shorter duration: compare in days, or in the shorter unit.
                return compareUcum(inDaysIfYearOrMonth(this), inDaysIfYearOrMonth(other), comparisonType);
            }
            catch (OverflowException)
            {
                // Too large to express in the more granular unit: express the more granular value in the coarser unit instead.
                var (coarse, fine) = leftLevel < rightLevel ? (this, other) : (other, this);
                if (!tryGetCalendarRatio(calendarLevel(coarse), calendarLevel(fine), out var ratio)) return null;

                var comparison = decimal.Compare(Math.Round(coarse.Value, 8), Math.Round(fine.Value / ratio, 8));
                return ReferenceEquals(coarse, this) ? comparison : -comparison;
            }
        }

        // A calendar duration and a UCUM duration. Years and months are not equal to their UCUM counterparts, so they
        // can only be compared for equivalence.
        var (calendar, ucum) = IsCalendarDuration ? (this, other) : (other, this);
        if (comparisonType != QuantityComparison.CompareCalendarUnits &&
            (calendarLevel(calendar) <= MONTH_LEVEL || isYearOrMonthLevel(ucum)))
            return null;

        return compareUcum(asUcumCounterpart(this), asUcumCounterpart(other), comparisonType);

        static Quantity inDaysIfYearOrMonth(Quantity q) => calendarLevel(q) switch
        {
            YEAR_LEVEL => new Quantity(q.Value * 365, "d"),
            MONTH_LEVEL => new Quantity(q.Value * 30, "d"),
            _ => asUcumCounterpart(q)
        };

        static int? compareUcum(Quantity l, Quantity r, QuantityComparison comparisonType) =>
            l.tryCompare(r, comparisonType, forOrdering: false, out var result) ? result : null;
    }

    /// <summary>
    /// Determines whether two time-valued quantities, of which at least one is a calendar duration, are equivalent.
    /// </summary>
    /// <remarks>As for other quantities, the values are compared in the least granular unit, rounded to the precision of
    /// the least precise value, where the more granular value is converted within its own unit system (calendar or
    /// UCUM): 1 year ~ 11 months is true (11 months is 0.92 year, which rounds to 1), and 365 days ~ 1 'a' is true
    /// (365 days is 1 year).</remarks>
    private bool isEquivalentCalendarDuration(Quantity other)
    {
        if (!isTimeValued(this) || !isTimeValued(other)) return false;

        if (IsCalendarDuration && other.IsCalendarDuration)
        {
            var (leftLevel, rightLevel) = (calendarLevel(this), calendarLevel(other));

            if (leftLevel == rightLevel)
                return new Decimal(Value).Equals(new Decimal(other.Value), Decimal.CQL_EQUIVALENCE_COMPARISON);

            // Week and below convert like their UCUM counterparts.
            if (leftLevel > MONTH_LEVEL && rightLevel > MONTH_LEVEL)
                return asUcumCounterpart(this).isEquivalentTo(asUcumCounterpart(other));

            var (coarse, fine) = leftLevel < rightLevel ? (this, other) : (other, this);
            return tryGetCalendarRatio(calendarLevel(coarse), calendarLevel(fine), out var ratio)
                   && areEquivalentInDifferentUnits(coarse.Value, fine.Value, ratio);
        }

        // A UCUM 'a' or 'mo' and a more granular calendar duration: the calendar duration is converted to years or
        // months using the calendar factors (365 days → 1 year), and those are equivalent to 'a' and 'mo'.
        var (calendar, ucum) = IsCalendarDuration ? (this, other) : (other, this);
        var ucumLevel = Array.IndexOf(UCUM_COUNTERPARTS, ucum.Unit);
        if (ucumLevel is YEAR_LEVEL or MONTH_LEVEL && calendarLevel(calendar) > ucumLevel)
            return tryGetCalendarRatio(ucumLevel, calendarLevel(calendar), out var ratio)
                   && areEquivalentInDifferentUnits(ucum.Value, calendar.Value, ratio);

        // Otherwise, the UCUM quantity is converted within UCUM, to the counterpart of the calendar duration.
        return asUcumCounterpart(this).isEquivalentTo(asUcumCounterpart(other));
    }

    /// <summary>
    /// The number of <paramref name="fineLevel"/> calendar units in one <paramref name="coarseLevel"/> calendar unit,
    /// using the calendar conversion factors directly: 1 year = 12 months = 365 days, 1 month = 30 days.
    /// </summary>
    private static bool tryGetCalendarRatio(int coarseLevel, int fineLevel, out decimal ratio)
    {
        if (coarseLevel == YEAR_LEVEL && fineLevel == MONTH_LEVEL)
        {
            ratio = 12;
            return true;
        }

        return coarseLevel switch
        {
            YEAR_LEVEL => tryConvertUcum(365, "d", UCUM_COUNTERPARTS[fineLevel], out ratio),
            MONTH_LEVEL => tryConvertUcum(30, "d", UCUM_COUNTERPARTS[fineLevel], out ratio),
            _ => tryConvertUcum(1, UCUM_COUNTERPARTS[coarseLevel], UCUM_COUNTERPARTS[fineLevel], out ratio)
        };
    }

    // The UCUM library probably has a more generic method for doing this.
    public bool IsDefiniteDuration => Unit is "a" or "mo" or "wk" or "d" or "h" or "min" or "s" or "ms";

    public bool IsCalendarDuration => System == QuantityUnitSystem.CalendarDuration;

    public bool IsDuration => IsDefiniteDuration || IsCalendarDuration;

    /// <summary>
    /// Compares two quantities according to CQL ordering rules.
    /// </summary>
    /// <remarks>This uses the equivalence rules, where calendar years and months can also be compared with the UCUM 'a' and 'mo'
    /// (so 1 year compares equal to 1 'a'). The FHIRPath ordering operators use the equality rules instead, where calendar
    /// years and months cannot be compared with UCUM durations. Note that mixing the calendar factors (1 year = 365 days)
    /// with the UCUM ones (1 'a' = 365.25 'd') makes this ordering non-transitive: 1 year = 1 'a' and 1 year = 365 days,
    /// but 1 'a' > 365 days. Use the <see cref="TryCompareTo(Hl7.Fhir.ElementModel.Types.Any?,Hl7.Fhir.ElementModel.Types.QuantityComparison,out int?)"/> overload
    /// to specify comparison behaviour for date comparisons.</remarks>
    public bool TryCompareTo(Any other, [NotNullWhen(true)] out int? result) =>
        TryCompareTo(other, CQL_EQUIVALENCE_COMPARISON, out result);

    /// <remarks>Quantities with different units can be equal (e.g. 4 'g' and 4000 'mg', or a FHIR Quantity with only
    /// unit text and one with a code), and equality rounds the values, so all quantities have the same hash code.</remarks>
    public override int GetHashCode() => nameof(Quantity).GetHashCode();

    /// <summary>
    /// Returns the FHIRPath string representation of the quantity: UCUM units are quoted (<c>53 'km'</c>),
    /// calendar duration keywords are not (<c>1 week</c>, <c>4 days</c>).
    /// </summary>
    public override string ToString()
    {
        var value = Value.ToString(CultureInfo.InvariantCulture);
        return IsCalendarDuration && TryParseTimeUnit(Unit, out var keyword, out var isCalendarUnit) && isCalendarUnit && keyword == Unit
            ? $"{value} {(Value == 1m ? Unit : Unit + "s")}"
            : $"{value} '{Unit}'";
    }

    bool? ICqlEquatable.IsEqualTo(Any? other) =>
        other is not null && TryEquals(other, CQL_EQUALS_COMPARISON, out var result) ? result: null;

    // Note that, in contrast to equals, this will return false if operators cannot be compared (as described by the spec)
    bool ICqlEquatable.IsEquivalentTo(Any? other) =>
        other is Quantity q && isEquivalentTo(q);

    // Ordering uses the same rules as equality: calendar years and months cannot be compared to the UCUM 'a' and 'mo'.
    int? ICqlOrderable.CompareTo(Any? other) =>
        other is not null && TryCompareTo(other, CQL_EQUALS_COMPARISON, out var result)
            ? result
            : null;

    /// <summary>
    /// Adds two quantities with the same unit. Returns <c>null</c> if the units or unit systems differ.
    /// </summary>
    // shortcut: quantities with different units (3 'm' + 3 'cm', but also 1 day + 1 'd' or 1 hour - 30 minutes)
    // are not converted, so the result is null. Upgrade once FHIRPath quantities can convert between UCUM units.
    internal static Quantity? Add(Quantity a, Quantity b) =>
        a.System == b.System && a.Unit == b.Unit ? new Quantity(a.Value + b.Value, a.Unit, a.System) : null;

    /// <summary>
    /// Subtracts two quantities with the same unit. Returns <c>null</c> if the units or unit systems differ.
    /// </summary>
    internal static Quantity? Subtract(Quantity a, Quantity b) =>
        a.System == b.System && a.Unit == b.Unit ? new Quantity(a.Value - b.Value, a.Unit, a.System) : null;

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