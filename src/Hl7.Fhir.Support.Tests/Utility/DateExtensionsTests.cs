using FluentAssertions;
using Hl7.Fhir.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;

namespace Hl7.Fhir.Support.Tests
{
    [TestClass]
    public class DateExtensionsTests
    {
        [TestMethod]
        [DataRow("en-US")]
        [DataRow("th-TH")] // Buddhist calendar by default: 1990 is 2533
        [DataRow("ar-SA")] // Um al-Qura calendar by default: 1990-05-01 is 1410-10-06
        public void ToFhirDateAlwaysUsesTheGregorianCalendar(string culture)
        {
            var current = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);

                var date = new DateTime(1990, 5, 1);
                var dateWithOffset = new DateTimeOffset(date, TimeSpan.FromHours(3));

                date.ToFhirDate().Should().Be("1990-05-01");
                ((DateTime?)date).ToFhirDate().Should().Be("1990-05-01");
                dateWithOffset.ToFhirDate().Should().Be("1990-05-01");
                ((DateTimeOffset?)dateWithOffset).ToFhirDate().Should().Be("1990-05-01");
            }
            finally
            {
                CultureInfo.CurrentCulture = current;
            }
        }
    }
}
