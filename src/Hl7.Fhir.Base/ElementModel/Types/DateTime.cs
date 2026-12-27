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

public class DateTime : Any, IComparable, ICqlEquatable, ICqlOrderable
{
    private DateTime(DateTimeOffset value, DateTimePrecision precision, bool includeOffset)
    {
        _value = RoundToPrecision(value, precision, includeOffset);
        Precision = precision;
        HasOffset = includeOffset;
    }

    public static DateTime Parse(string representation) =>
        TryParse(representation, out var result) ? result : throw new FormatException($"String '{representation}' was not recognized as a valid datetime.");

    public static bool TryParse(string representation, [NotNullWhen(true)] out DateTime? value) => tryParse(representation, out value);

    public static string FormatDateTimeOffset(DateTimeOffset dto) => dto.ToString(FMT_FULL, CultureInfo.InvariantCulture);

    /// <summary>
    /// The number of days in a standard calendar year, used to convert a day-based quantity to years when it is
    /// added to a date/time value that only has a year (FHIRPath 3.1.0, Date/Time Arithmetic).
    /// </summary>
    internal const int DAYS_PER_YEAR = 365;

    /// <summary>
    /// The number of days in a standard calendar month, used to convert a day-based quantity to months when it is
    /// added to a date/time value that only has a year and a month (FHIRPath 3.1.0, Date/Time Arithmetic).
    /// </summary>
    internal const int DAYS_PER_MONTH = 30;

    /// <summary>
    /// The number of days in a calendar week.
    /// </summary>
    internal const int DAYS_PER_WEEK = 7;

    private const int HOURS_PER_DAY = 24;
    private const int MINUTES_PER_DAY = HOURS_PER_DAY * 60;
    private const int SECONDS_PER_DAY = MINUTES_PER_DAY * 60;
    private const int MILLISECONDS_PER_DAY = SECONDS_PER_DAY * 1000;

    /// <summary>
    /// Adds a number of calendar weeks to a date/time value with the given precision, by converting them to days
    /// (see <see cref="AddCalendarDays"/>). The decimal part of <paramref name="weeks"/> is ignored before converting,
    /// as FHIRPath ignores the decimal portion of all quantities above seconds: <c>@2026-02 + 4.5 weeks</c> is 28 days
    /// and gives <c>@2026-02</c>, and <c>@2015 + 52 weeks</c> is 364 days and gives <c>@2015</c>.
    /// </summary>
    internal static DateTimeOffset AddCalendarWeeks(DateTimeOffset value, DateTimePrecision precision, decimal weeks) =>
        AddCalendarDays(value, precision, decimal.Truncate(weeks) * DAYS_PER_WEEK);

    /// <summary>
    /// Adds a number of calendar months to a date/time value with the given precision. The decimal part of
    /// <paramref name="months"/> is ignored. If the value only has a year, the months are converted directly
    /// to whole years (12 months per year), and the remainder is ignored: <c>@2014 + 23 months</c> gives <c>@2015</c>.
    /// </summary>
    internal static DateTimeOffset AddCalendarMonths(DateTimeOffset value, DateTimePrecision precision, decimal months) =>
        precision == DateTimePrecision.Year
            ? value.AddYears((int)(months / 12))
            : value.AddMonths((int)months);

    /// <summary>
    /// Adds a number of calendar days to a date/time value with the given precision. The decimal part of
    /// <paramref name="days"/> is ignored. If the value has no day, the days are converted to the highest
    /// precision it has, using a standard year of <see cref="DAYS_PER_YEAR"/> days and a standard month of
    /// <see cref="DAYS_PER_MONTH"/> days, and the remainder is ignored. For example, <c>@2016 + 365 days</c> gives
    /// <c>@2017</c>, and <c>@2026-02 + 4 weeks</c> (28 days) gives <c>@2026-02</c>.
    /// </summary>
    /// <remarks>This follows FHIRPath 3.1.0 (Date/Time Arithmetic): "convert the quantity to days, then to years
    /// (chaining as needed)". The Java reference engine instead adds real calendar days and keeps the input's precision,
    /// which gives <c>@2016</c> for <c>@2016 + 365 days</c>, contradicting the examples in the specification.</remarks>
    internal static DateTimeOffset AddCalendarDays(DateTimeOffset value, DateTimePrecision precision, decimal days)
    {
        var wholeDays = decimal.Truncate(days);

        return precision switch
        {
            DateTimePrecision.Year => value.AddYears((int)(wholeDays / DAYS_PER_YEAR)),
            DateTimePrecision.Month => value.AddMonths((int)(wholeDays / DAYS_PER_MONTH)),
            _ => value.AddDays((int)wholeDays)
        };
    }

    /// <summary>
    /// Adds a time-based quantity (hours, minutes, seconds or milliseconds) to a date/time value that is less precise than the quantity,
    /// by converting it to the highest precision of the value and ignoring the remainder. For example, <c>@2015-02-04T10:00 - 1 second</c>
    /// gives <c>@2015-02-04T10:00</c> (0 whole minutes) and <c>@2015-02-04T10 + 90 minutes</c> gives <c>@2015-02-04T11</c>.
    /// If the value has no time component, the quantity is converted to whole days (see <see cref="AddCalendarDays"/>):
    /// <c>@2015-02-04T + 25 hours</c> gives <c>@2015-02-05T</c>, and <c>@2015-02T + 1000 hours</c> (41 days) gives <c>@2015-03T</c>.
    /// </summary>
    /// <remarks>This follows FHIRPath 3.1.0 (Date/Time Arithmetic): the quantity is converted "to the highest precision in the
    /// partial (truncating any decimal fraction)" before it is added. The Java reference engine instead adds the time to the
    /// start of the partial value, so there <c>@2015-02-04T10:00 - 1 second</c> gives 09:59, and <c>@2015-02-04T - 1 hour</c> the previous day.</remarks>
    private static DateTimeOffset addConvertedTime(DateTimeOffset value, DateTimePrecision precision, decimal quantity, int unitsPerDay)
    {
        // Truncate before dividing: the division rounds, and could otherwise round a quantity just under a whole unit up.
        var wholeQuantity = decimal.Truncate(quantity);

        return precision switch
        {
            DateTimePrecision.Second => value.AddSeconds(convertTo(SECONDS_PER_DAY)),
            DateTimePrecision.Minute => value.AddMinutes(convertTo(MINUTES_PER_DAY)),
            DateTimePrecision.Hour => value.AddHours(convertTo(HOURS_PER_DAY)),
            _ => AddCalendarDays(value, precision, wholeQuantity / unitsPerDay)
        };

        double convertTo(int targetUnitsPerDay) => (double)decimal.Truncate(wholeQuantity / (unitsPerDay / targetUnitsPerDay));
    }

    /// <summary>
    /// Rounds the contents of a <see cref="DateTimeOffset"/> to the given precision, unused precision if filled out
    /// as midnight, the first of january, GMT.
    /// </summary>
    /// <param name="source">The <see cref="DateTimeOffset"/> to round.</param>
    /// <param name="precision">The precision to round down to.</param>
    /// <param name="withOffset">Whether to use the timezone specified, or round it to <see cref="TimeSpan.Zero"/>.</param>
    internal static DateTimeOffset RoundToPrecision(DateTimeOffset source, DateTimePrecision precision, bool withOffset) => precision switch
    {
        DateTimePrecision.Year => new DateTimeOffset(source.Year, 1, 1, 0, 0, 0, withOffset ? source.Offset : TimeSpan.Zero),
        DateTimePrecision.Month => new DateTimeOffset(source.Year, source.Month, 1, 0, 0, 0, withOffset ? source.Offset : TimeSpan.Zero),
        DateTimePrecision.Day => new DateTimeOffset(source.Year, source.Month, source.Day, 0, 0, 0, withOffset ? source.Offset : TimeSpan.Zero),
        DateTimePrecision.Hour => new DateTimeOffset(source.Year, source.Month, source.Day, source.Hour, 0, 0, withOffset ? source.Offset : TimeSpan.Zero),
        DateTimePrecision.Minute => new DateTimeOffset(source.Year, source.Month, source.Day, source.Hour, source.Minute, 0, withOffset ? source.Offset : TimeSpan.Zero),
        DateTimePrecision.Second => new DateTimeOffset(source.Year, source.Month, source.Day, source.Hour, source.Minute, source.Second, withOffset ? source.Offset : TimeSpan.Zero),
        _ => new DateTimeOffset(source.Ticks, withOffset ? source.Offset : TimeSpan.Zero),
    };

    public static DateTime FromDateTimeOffset(DateTimeOffset dto, DateTimePrecision prec = DateTimePrecision.Fraction, bool includeOffset = true) =>
        new(dto, prec, includeOffset);

    public static DateTime Now() => FromDateTimeOffset(DateTimeOffset.Now);

    public static DateTime Today(bool includeOffset = true) => new(DateTimeOffset.Now, DateTimePrecision.Day, includeOffset);

    /// <summary>
    /// Returns the year, month and day of this datetime as a <see cref="Date"/>. A date has no timezone,
    /// so the offset is dropped without converting the datetime to another timezone first.
    /// </summary>
    public Date TruncateToDate() => Date.FromDateTimeOffset(_value, Precision > DateTimePrecision.Day ? DateTimePrecision.Day : Precision);

    /// <summary>
    /// Whether this DateTime represents a precise instant in time, according to FHIR rules.
    /// </summary>
    public bool IsInstant => HasOffset && Precision >= DateTimePrecision.Second;

    public int? Years => Precision >= DateTimePrecision.Year ? _value.Year : null;
    public int? Months => Precision >= DateTimePrecision.Month ? _value.Month : null;
    public int? Days => Precision >= DateTimePrecision.Day ? _value.Day : null;
    public int? Hours => Precision >= DateTimePrecision.Hour ? _value.Hour : null;
    public int? Minutes => Precision >= DateTimePrecision.Minute ? _value.Minute : null;
    public int? Seconds => Precision >= DateTimePrecision.Second ? _value.Second : null;
    public int? Millis => Precision >= DateTimePrecision.Fraction ? _value.Millisecond : null;

    /// <summary>
    /// The span of time ahead/behind UTC
    /// </summary>
    public TimeSpan? Offset => HasOffset ? _value.Offset : null;

    /// <summary>
    /// The precision of the date and time available.
    /// </summary>
    public DateTimePrecision Precision { get; }

    /// <summary>
    /// Whether the time specifies an offset to UTC
    /// </summary>
    public bool HasOffset { get; }

    /// <summary>
    /// If this instance was constructed using Parse(), this is the original
    /// raw input to the parse. Used to guarantee roundtrippability.
    /// </summary>
    private string? OriginalParsedString { get; init; }

    private readonly DateTimeOffset _value;

    /// <summary>
    /// The number of fraction digits in the parsed value, which sets the width of a <see cref="DateTimePrecision.Fraction"/> range:
    /// <c>.000</c> spans 1 ms. It is set only by Parse(); a datetime built any other way (FromDateTimeOffset(), Now(),
    /// a cast, or arithmetic) gets 7, so the same instant obtained that way spans a single tick of 100 ns.
    /// </summary>
    private int FractionDigits { get; init; } = 7;

    /// <summary>
    /// Gets the range covered by this datetime at its precision. Fails when the datetime has no offset.
    /// </summary>
    public bool TryGetRange([NotNullWhen(true)] out DateTimeRange? range)
    {
        range = HasOffset ? DateTimeRange.Create(ToString(), Precision, FractionDigits, _value, null) : null;
        return range is not null;
    }

    /// <summary>
    /// Gets the range covered by this datetime at its precision. A datetime without an offset
    /// is read as a wall-clock time in <paramref name="assumedZone"/>.
    /// </summary>
    /// <remarks>
    /// A wall-clock time that a daylight saving change skips or repeats gives a widened range, never a narrowed one.
    /// The widening depends on the transition being present in the platform's time-zone data. Windows omits some
    /// historical transitions (the 2011 Samoa date-line shift among them), and for those dates the range is returned unwidened.
    /// </remarks>
    public DateTimeRange GetRange(TimeZoneInfo assumedZone) =>
        DateTimeRange.Create(ToString(), Precision, FractionDigits, _value, HasOffset ? null : assumedZone);

    /// <summary>
    /// Gets the range covered by this value at its precision. A value without an offset
    /// is read as a wall-clock time at the fixed <paramref name="assumedOffset"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="assumedOffset"/> is not a whole number of minutes.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="assumedOffset"/> exceeds 14 hours.</exception>
    public DateTimeRange GetRange(TimeSpan assumedOffset) =>
        HasOffset
            ? DateTimeRange.Create(ToString(), Precision, FractionDigits, _value, null)
            : DateTimeRange.Create(ToString(), Precision, FractionDigits, _value, assumedOffset);

    /// <summary>
    /// Converts the datetime to a full DateTimeOffset instance.
    /// </summary>
    /// <param name="defaultOffset">Offset used when the datetime does not specify one.</param>
    /// <returns></returns>
    public DateTimeOffset ToDateTimeOffset(TimeSpan defaultOffset) =>
        HasOffset ? _value : new DateTimeOffset(_value.Ticks, defaultOffset);

    public const string FMT_FULL = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK";

    private static readonly string DATETIMEFORMAT =
        $"(?<year>[0-9]{{4}}) ((?<month>-[0-9][0-9]) ((?<day>-[0-9][0-9]) (T{Time.TIMEFORMAT})?)?)? {Time.OFFSETFORMAT}?";
    private static readonly Regex DATETIMEREGEX =
        new("^" + DATETIMEFORMAT + @"\z",
            RegexOptions.IgnorePatternWhitespace | RegexOptions.Compiled | RegexOptions.ExplicitCapture);

    private static bool tryParse(string representation, out DateTime? value)
    {
        if (representation is null) throw new ArgumentNullException(nameof(representation));

        var matches = DATETIMEREGEX.Match(representation);
        if (!matches.Success)
        {
            value = null;
            return false;
        }

        var yrg = matches.Groups["year"];
        var mong = matches.Groups["month"];
        var dayg = matches.Groups["day"];
        var hrg = matches.Groups["hours"];
        var ming = matches.Groups["minutes"];
        var secg = matches.Groups["seconds"];
        var fracg = matches.Groups["frac"];
        var offset = matches.Groups["offset"];

        var prec =
            fracg.Success ? DateTimePrecision.Fraction :
            secg.Success ? DateTimePrecision.Second :
            ming.Success ? DateTimePrecision.Minute :
            hrg.Success ? DateTimePrecision.Hour :
            dayg.Success ? DateTimePrecision.Day :
            mong.Success ? DateTimePrecision.Month :
            DateTimePrecision.Year;

        var parseableDt = yrg.Value +
                          (mong.Success ? mong.Value : "-01") +
                          (dayg.Success ? dayg.Value : "-01") +
                          (hrg.Success ? "T" + hrg.Value : "T00") +
                          (ming.Success ? ming.Value : ":00") +
                          (secg.Success ? secg.Value : ":00") +
                          (fracg.Success ? fracg.Value : "") +
                          (offset.Success ? offset.Value : "Z");

        var success = DateTimeOffset.TryParse(parseableDt, out var parsedValue);
        value = new DateTime(parsedValue, prec, offset.Success)
        {
            OriginalParsedString = representation,
            FractionDigits = fracg.Success ? fracg.Value.Length - 1 : 0
        };

        return success;
    }

    public static DateTime operator -(DateTime dateTimeValue, Quantity subtractValue)
    {
        if (dateTimeValue is null) throw new ArgumentNullException(nameof(dateTimeValue));
        if (subtractValue is null) throw new ArgumentNullException(nameof(subtractValue));

        return add(dateTimeValue, -subtractValue.Value, subtractValue.Unit);
    }

    public static DateTime operator +(DateTime dateTimeValue, Quantity addValue)
    {
        if (dateTimeValue is null) throw new ArgumentNullException(nameof(dateTimeValue));
        if (addValue is null) throw new ArgumentNullException(nameof(addValue));

        return add(dateTimeValue, addValue.Value, addValue.Unit);
    }

    private static DateTime add(DateTime dateTimeValue, decimal value, string unit)
    {
        // Based on the discussion on equality/comparisons here:
        // https://chat.fhir.org/#narrow/stream/179266-fhirpath/topic/Date.2FTime.20comparison.20vs.20equality
        // We have also allowed addition to use the definitve UCUM units of 'wk', 'd', 'h', 'min'  as if they are a calendar unit of
        // 'week'/'day'/'hour'/'minute' respectively.
        var dto = unit switch
        {
            // we can ignore precision, as the precision will "trim" it anyway, and if we add 13 months, then the year can tick over nicely
            "years" or "year" => dateTimeValue._value.AddYears((int)value),
            "month" or "months" => AddCalendarMonths(dateTimeValue._value, dateTimeValue.Precision, value),
            "week" or "weeks" or "wk" => AddCalendarWeeks(dateTimeValue._value, dateTimeValue.Precision, value),
            "day" or "days" or "d" => AddCalendarDays(dateTimeValue._value, dateTimeValue.Precision, value),

            // If the value is less precise than a time-based quantity, the quantity is first converted to the value's precision.
            // Otherwise it is added to the time: calendar semantics apply above seconds, so the decimal part of an hour or minute quantity is ignored.
            // Seconds and milliseconds are definite durations, applied to the millisecond (e.g. + 0.1 's' adds 100 ms,
            // + 1.5 'ms' adds 1 ms), as the Java R5 engine does. Unlike Java, which computes the fraction in double
            // (+ 2.3 's' adds 2299 ms there), this is exact. A value with seconds precision only gets whole seconds, also from a ms quantity.
            "hour" or "hours" or "h" => dateTimeValue.Precision >= DateTimePrecision.Hour
                ? dateTimeValue._value.AddHours((double)decimal.Truncate(value))
                : addConvertedTime(dateTimeValue._value, dateTimeValue.Precision, value, HOURS_PER_DAY),
            "minute" or "minutes" or "min" => dateTimeValue.Precision >= DateTimePrecision.Minute
                ? dateTimeValue._value.AddMinutes((double)decimal.Truncate(value))
                : addConvertedTime(dateTimeValue._value, dateTimeValue.Precision, value, MINUTES_PER_DAY),
            "s" or "second" or "seconds" => dateTimeValue.Precision == DateTimePrecision.Fraction
                ? dateTimeValue._value.AddMilliseconds((double)decimal.Truncate(value * 1000))
                : addConvertedTime(dateTimeValue._value, dateTimeValue.Precision, value, SECONDS_PER_DAY),
            "ms" or "millisecond" or "milliseconds" => dateTimeValue.Precision == DateTimePrecision.Fraction
                ? dateTimeValue._value.AddMilliseconds((double)decimal.Truncate(value))
                : addConvertedTime(dateTimeValue._value, dateTimeValue.Precision, value, MILLISECONDS_PER_DAY),
            _ => throw new ArgumentException($"'{unit}' is not a valid time-valued unit", nameof(unit)),
        };

        if (dateTimeValue.Precision >= DateTimePrecision.Second)
            return Parse(formatWithSecondsOrFraction(dto, dateTimeValue));

        // Format at the input's precision (and offset, if any). Cutting the full representation
        // to the length of the input does not work when the input has an offset, since the
        // offset then sits where the full representation has the seconds.
        return Parse(ToStringWithPrecision(dto, dateTimeValue.Precision, dateTimeValue.HasOffset));
    }

    /// <summary>
    /// Formats the result of date/time arithmetic on a datetime with seconds or fraction precision, so that it keeps
    /// the precision and offset of the input: the fraction keeps as many digits as the input had, up to the 7 that
    /// the value can hold (<c>.000</c> + 1 second gives <c>.000</c>), and gets more only when needed to keep the value
    /// (<c>.1</c> + 13 ms gives <c>.113</c>).
    /// </summary>
    private static string formatWithSecondsOrFraction(DateTimeOffset dto, DateTime original)
    {
        const int MAX_FRACTION_DIGITS = 7;

        var fractionTicks = dto.Ticks % TimeSpan.TicksPerSecond;
        var significantDigits = MAX_FRACTION_DIGITS;
        for (var t = fractionTicks; significantDigits > 0 && t % 10 == 0; t /= 10)
            significantDigits--;

        // A Fraction value keeps at least one fraction digit, so the result keeps Fraction precision. FractionDigits is only
        // meaningful for a parsed value; other values are written without trailing zeros. The value holds at most 7 digits
        // (one tick), so the output stops there rather than inventing digits a longer input had.
        var minimumDigits = original.Precision != DateTimePrecision.Fraction ? 0
            : original.OriginalParsedString is not null ? Math.Min(Math.Max(original.FractionDigits, 1), MAX_FRACTION_DIGITS)
            : 1;
        var digits = Math.Max(minimumDigits, significantDigits);

        var format = "yyyy-MM-dd'T'HH:mm:ss" + (digits > 0 ? "." + new string('f', digits) : "");
        var result = dto.ToString(format, CultureInfo.InvariantCulture);

        return original.HasOffset ? result + dto.ToString("zzz", CultureInfo.InvariantCulture) : result;
    }

    /// <summary>
    /// Compare two datetimes based on CQL equality rules
    /// </summary>
    /// <returns>returns true if the values have the same precision, and each date component is exactly the same. Datetimes with timezones are normalized
    /// to zulu before comparison is done. Throws an <see cref="ArgumentException"/> if the arguments differ in precision.</returns>
    /// <remarks>See <see cref="TryCompareTo"/> for more details.</remarks>
    public override bool Equals(object? obj) => obj is Any other && TryEquals(other, out var result)
        ? result.Value
        : throw new ArgumentException("The operands are not equatable.");

    public override int GetHashCode() => _value.GetHashCode();

    public bool TryEquals(Any other, [NotNullWhen(true)] out bool? result)
    {
        result = other is DateTime
            ? TryCompareTo(other, out var comparison) ? comparison == 0 : null
            : false;

        return result is not null;
    }

    public static bool operator ==(DateTime a, DateTime b) => Equals(a, b);
    public static bool operator !=(DateTime a, DateTime b) => !Equals(a, b);


    /// <summary>
    /// Compare two datetimes based on CQL equality rules
    /// </summary>
    /// <remarks>See <see cref="TryCompareTo"/> for more details.</remarks>
    public int CompareTo(object? obj) =>
        obj is DateTime p && TryCompareTo(p, out var result)
            ? result.Value
            : throw new InvalidOperationException("The operands are not comparable.");

    /// <summary>
    /// Compares two datetimes according to CQL ordering rules.
    /// </summary>
    /// <param name="other"></param>
    /// <param name="result">0 if this and other are equal,
    /// -1 if this is smaller than other and +1 if this is bigger than other, or the other is null. Will be null if the values are
    /// incomparable.</param>
    /// <returns>true if the comparison could be performed, false otherwise.</returns>
    /// <remarks>The comparison is performed by considering each precision in order, beginning with years.
    /// If the values are the same, comparison proceeds to the next precision;
    /// if the values are different, the comparison stops and the result is false. If one input has a value
    /// for the precision and the other does not, the comparison stops and the values cannot be compared; if neither
    /// input has a value for the precision, or the last precision has been reached, the comparison stops
    /// and the result is true.</remarks>
    public bool TryCompareTo(Any other, [NotNullWhen(true)] out int? result)
    {
        result = other switch
        {
            null => 1,
            DateTime p => TryCompareDateTimeParts(_value, Precision, HasOffset, p._value, p.Precision, p.HasOffset),
            _ => null
        };

        return result is not null;
    }

    internal static int? TryCompareDateTimeParts(
        DateTimeOffset l, DateTimePrecision lPrec, bool lHasOffset,
        DateTimeOffset r, DateTimePrecision rPrec, bool rHasOffset)
    {
        l = l.ToUniversalTime();
        r = r.ToUniversalTime();
        //var error = new InvalidOperationException($"The operands {l} and {r} do not have the same precision and therefore cannot be compared.");

        if (l.Year != r.Year) return l.Year.CompareTo(r.Year);

        if (lPrec < DateTimePrecision.Month ^ rPrec < DateTimePrecision.Month) return null;
        if (l.Month != r.Month) return l.Month.CompareTo(r.Month);

        if (lPrec < DateTimePrecision.Day ^ rPrec < DateTimePrecision.Day) return null;
        if (l.Day != r.Day) return l.Day.CompareTo(r.Day);

        if (lPrec < DateTimePrecision.Hour ^ rPrec < DateTimePrecision.Hour) return null;

        // Before we compare the times, let's first check whether this is possible at all.
        // Actually, this could still influence the dates too, but I don't think people would expect that to
        // be significant.  You'd like now() > Patient.birthday to work, even if one has a timezone,
        // and the other is just a date in the past.
        if ((lHasOffset && !rHasOffset) || (!lHasOffset && rHasOffset))
            return null;
        //throw new InvalidOperationException($"One of the operands {l} and {r} has a timezone, but not the other.");

        if (l.Hour != r.Hour) return l.Hour.CompareTo(r.Hour);

        if (lPrec < DateTimePrecision.Minute ^ rPrec < DateTimePrecision.Minute) return null;
        if (l.Minute != r.Minute) return l.Minute.CompareTo(r.Minute);

        if (lPrec < DateTimePrecision.Second ^ rPrec < DateTimePrecision.Second) return null;

        // Note that DateTimeOffset rounds fractional
        // parts to millis (i.e. 12:00:00.12345 would be rounded to 12:00:00.123),
        // so I am not going to bother with the subtle decimal comparison semantics in ordering
        // as described by the spec ("Note that for the purposes of comparison, seconds and milliseconds
        // are combined as a single precision using a decimal, with *decimal comparison semantics*.")
        // as "decimal comparison semantics" aren't specified anyway. The spec describes
        // equals/equivalence for decimals, but not ordering as far as I can see. I will
        // consider second/millisecond precision to be a single precision, i.e.  12:00:01 == 12:00:01.1
        // is false, rather than null.
        //
        // These simplifications makes my life easier here, otherwise I'd have to create ordering
        // and equivalence as separate functions.
        if (l.Second != r.Second) return l.Second.CompareTo(r.Second);
        if (l.Millisecond != r.Millisecond) return l.Millisecond.CompareTo(r.Millisecond);

        return 0;
    }

    public static bool operator <(DateTime a, DateTime b) => a.CompareTo(b) < 0;
    public static bool operator <=(DateTime a, DateTime b) => a.CompareTo(b) <= 0;
    public static bool operator >(DateTime a, DateTime b) => a.CompareTo(b) > 0;
    public static bool operator >=(DateTime a, DateTime b) => a.CompareTo(b) >= 0;

    public static explicit operator DateTime(DateTimeOffset dto) => FromDateTimeOffset(dto);
    public static explicit operator Date(DateTime dt) => RunCast<Date>(dt);
    public static explicit operator String(DateTime dt) => RunCast<String>(dt);

    bool? ICqlEquatable.IsEqualTo(Any? other) => other is not null && TryEquals(other, out var result) ? result : null;

    // Note that, in contrast to equals, this will return false if operators cannot be compared (as described by the spec)
    bool ICqlEquatable.IsEquivalentTo(Any? other) => other is not null && TryEquals(other, out var result) && result.Value;

    int? ICqlOrderable.CompareTo(Any? other) => other is not null && TryCompareTo(other, out var result) ? result : null;

    public override bool TryConvertTo(Type to, [NotNullWhen(true)] out Any? result)
    {
        result = null;

        if(to == typeof(DateTime))
            result = this;
        else if (to == typeof(Date))
            result = TruncateToDate();
        else if (to == typeof(String))
            result = new String(ToString());

        return result is not null;
    }


    public override string ToString() => OriginalParsedString ?? ToStringWithPrecision(_value, Precision, HasOffset);
    internal static string ToStringWithPrecision(DateTimeOffset dto, DateTimePrecision prec, bool includeOffset)
    {
        // "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK";
        var length = prec switch
        {
            DateTimePrecision.Year => 4,
            DateTimePrecision.Month => 7,
            DateTimePrecision.Day => 10,
            DateTimePrecision.Hour => 15,
            DateTimePrecision.Minute => 18,
            DateTimePrecision.Second => 21,
            DateTimePrecision.Fraction => 29,
            _ => 29
        };

        var format = FMT_FULL.Substring(0, length);
        if (includeOffset) format += 'K';
        return dto.ToString(format, CultureInfo.InvariantCulture);
    }
}