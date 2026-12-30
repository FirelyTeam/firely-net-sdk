/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using System;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.FhirPath.FhirPath.Functions
{
    /// <summary>
    /// The date/time component functions of FHIRPath 3.0 ("Extract Date/DateTime/Time components").
    /// A value of another type, or a component below the precision of the value, gives null (empty).
    /// </summary>
    internal static class DateTimeOperators
    {
        public static int? YearOf(this P.Any? value) => value switch
        {
            P.Date d => d.Years,
            P.DateTime dt => dt.Years,
            _ => null
        };

        public static int? MonthOf(this P.Any? value) => value switch
        {
            P.Date d => d.Months,
            P.DateTime dt => dt.Months,
            _ => null
        };

        public static int? DayOf(this P.Any? value) => value switch
        {
            P.Date d => d.Days,
            P.DateTime dt => dt.Days,
            _ => null
        };

        public static int? HourOf(this P.Any? value) => value switch
        {
            P.DateTime dt => dt.Hours,
            P.Time t => t.Hours,
            _ => null
        };

        public static int? MinuteOf(this P.Any? value) => value switch
        {
            P.DateTime dt => dt.Minutes,
            P.Time t => t.Minutes,
            _ => null
        };

        public static int? SecondOf(this P.Any? value) => value switch
        {
            P.DateTime dt => dt.Seconds,
            P.Time t => t.Seconds,
            _ => null
        };

        public static int? MillisecondOf(this P.Any? value) => value switch
        {
            P.DateTime dt => dt.Millis,
            P.Time t => t.Millis,
            _ => null
        };

        /// <summary>
        /// The offset in hours, with fractional hours as decimals (e.g. -7.5 for UTC-07:30).
        /// </summary>
        public static decimal? TimezoneOffsetOf(this P.Any? value) =>
            value is P.DateTime { Offset: { } offset } ? (decimal)offset.TotalMinutes / 60 : null;

        /// <summary>
        /// The date part, up to the precision of the input. A Date is returned as it is.
        /// </summary>
        public static P.Date? DateOf(this P.Any? value) => value switch
        {
            P.Date d => d,
            P.DateTime dt => dt.TruncateToDate(),
            _ => null
        };

        /// <summary>
        /// The time part of a DateTime, at its precision and without its offset. Empty when there is no time part.
        /// </summary>
        public static P.Time? TimeOf(this P.Any? value) =>
            value is P.DateTime { Precision: >= P.DateTimePrecision.Hour } dt
                ? P.Time.FromDateTimeOffset(dt.ToDateTimeOffset(TimeSpan.Zero), dt.Precision, includeOffset: false)
                : null;
    }
}
