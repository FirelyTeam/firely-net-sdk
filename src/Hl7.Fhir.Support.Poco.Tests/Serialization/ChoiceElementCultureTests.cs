using FluentAssertions;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Hl7.Fhir.Specification;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;

namespace Hl7.Fhir.Support.Poco.Tests
{
    [TestClass]
    public class ChoiceElementCultureTests
    {
        [TestMethod]
        [DataRow("en-US")]
        [DataRow("tr-TR")] // upper case of "i" is "İ"
        public void RoundTripKeepsTheNameOfAChoiceElement(string culture)
        {
            const string json = """{"resourceType":"Patient","multipleBirthInteger":2}""";
            const string xml = """<Patient xmlns="http://hl7.org/fhir"><multipleBirthInteger value="2" /></Patient>""";
            var current = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);

                var patient = FhirJsonNode.Parse(json).ToTypedElement(ModelInfo.ModelInspector);

                patient.ToJson().Should().Be(json);
                patient.ToXml().Should().Be(xml);
            }
            finally
            {
                CultureInfo.CurrentCulture = current;
            }
        }
    }
}
