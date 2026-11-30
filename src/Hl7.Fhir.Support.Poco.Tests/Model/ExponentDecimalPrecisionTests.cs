/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using FluentAssertions;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.FhirPath;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Hl7.FhirPath;
using Hl7.FhirPath.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.Fhir.Support.Poco.Tests.Model;

/// <summary>
/// Decimals written with an exponent, like 9.5e2, are precise to the digits of their mantissa (two significant digits
/// here), which a .NET decimal (950) cannot express. The FHIRPath boundary functions need that precision.
/// </summary>
[TestClass]
public class ExponentDecimalPrecisionTests
{
    private static readonly FhirPathCompiler COMPILER = new(new SymbolTable().AddStandardFP().AddFhirExtensions());

    [TestMethod]
    [DataRow("9.5e2", 950, -1)]
    [DataRow("9.5E2", 950, -1)]
    [DataRow("-9.5e+2", -950, -1)]
    [DataRow("1e3", 1000, -3)]
    [DataRow("95e1", 950, -1)]
    [DataRow("0.95e3", 950, -1)]
    // zero has no precision to keep, whatever its exponent: its boundaries are those of 0, as in the reference implementation
    [DataRow("0e2", 0, 0)]
    [DataRow("-0.0e2147483647", 0, 0)]
    [DataRow("9.50e2", 950, 0)]
    [DataRow("9.500e2", 950, 1)]
    [DataRow("1.5e-3", 0.0015, 4)]
    [DataRow("950", 950, 0)]
    [DataRow("1.50", 1.5, 2)]
    public void ParsingKeepsThePrecisionOfTheMantissa(string literal, double value, int precisionScale)
    {
        var parsed = P.Decimal.Parse(literal);

        parsed.Value.Should().Be((decimal)value);
        parsed.PrecisionScale.Should().Be(precisionScale);
        parsed.Should().Be(new P.Decimal((decimal)value), "the precision does not change the value");
        parsed.ToString().Should().Be(new P.Decimal(parsed.Value).ToString(), "the precision does not change the string form");

        P.Decimal.TryParseExtended(literal, out var extended).Should().BeTrue();
        extended!.PrecisionScale.Should().Be(precisionScale);
    }

    [TestMethod]
    [DataRow("9.5e2", 0, "945", "955")]
    [DataRow("-9.5E+2", 0, "-955", "-945")]
    [DataRow("9.5e2", null, "945.00000000", "955.00000000")]
    [DataRow("0e2", 0, "0", "1")]
    [DataRow("950", 1, "949.5", "950.5")]
    public void PublicBoundariesUseThePrecision(string literal, int? precision, string low, string high)
    {
        var d = P.Decimal.Parse(literal);
        d.LowBoundary(precision)!.ToString().Should().Be(low);
        d.HighBoundary(precision)!.ToString().Should().Be(high);

        P.Quantity q = d;
        q.LowBoundary(precision)!.ToString().Should().Be($"{low} '1'");
        q.HighBoundary(precision)!.ToString().Should().Be($"{high} '1'");
    }

    [TestMethod]
    public void AnOutOfRangeDecimalHasNoBoundaries()
    {
        P.Decimal.TryParseExtended("1e999999999", out var huge).Should().BeTrue();
        huge!.LowBoundary().Should().BeNull();
        huge.HighBoundary(0).Should().BeNull();
        ((P.Quantity)huge).LowBoundary().Should().BeNull();
    }

    [TestMethod]
    public void XmlParserKeepsTheLiteral()
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));
        var value = ((Quantity)obs.Value!).ValueElement!;

        value.Value.Should().Be(950m);
        value.ExponentLiteral.Should().Be("9.5e2");
        value.ToSystemDecimal().PrecisionScale.Should().Be(-1);
        ((Quantity)obs.Value!).ToSystemQuantity().LowBoundary(0)!.Value.Should().Be(945m);
    }

    [TestMethod]
    public void JsonParserKeepsTheLiteral()
    {
        var obs = FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(observationJson("-9.5E+2"));
        var value = ((Quantity)obs.Value!).ValueElement!;

        value.Value.Should().Be(-950m);
        value.ExponentLiteral.Should().Be("-9.5E+2");
        value.ToSystemDecimal().PrecisionScale.Should().Be(-1);
    }

    [TestMethod]
    [DataRow("950")]
    [DataRow("1.5e-3")] // a .NET decimal keeps this precision (0.0015)
    [DataRow("9.50e2")] // as precise as 950
    [DataRow("0e1000000")] // zero
    public void ParsersOnlyKeepALiteralThatAddsPrecision(string literal)
    {
        var fromXml = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml(literal));
        var fromJson = FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(observationJson(literal));

        ((Quantity)fromXml.Value!).ValueElement!.ExponentLiteral.Should().BeNull();
        ((Quantity)fromJson.Value!).ValueElement!.ExponentLiteral.Should().BeNull();
    }

    [TestMethod]
    public void TheLiteralFollowsTheValue()
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));
        var value = ((Quantity)obs.Value!).ValueElement!;

        var copy = (FhirDecimal)value.DeepCopy();
        copy.ExponentLiteral.Should().Be("9.5e2");
        ((Quantity)((Observation)obs.DeepCopy()).Value!).ValueElement!.ExponentLiteral.Should().Be("9.5e2");

        value.Value = 950m;
        value.ExponentLiteral.Should().BeNull("a new value has the precision it shows");
        copy.ExponentLiteral.Should().Be("9.5e2");

        copy.JsonValue = 951m;
        copy.ExponentLiteral.Should().BeNull();
        copy.ToSystemDecimal().PrecisionScale.Should().Be(0);
    }

    [TestMethod]
    public void ALiteralThatDoesNotMatchTheValueIsNotKept()
    {
        var value = new FhirDecimal(950m);
        value.KeepParsedLiteral("9.6e2");
        value.ExponentLiteral.Should().BeNull();

        value = new FhirDecimal();
        value.KeepParsedLiteral("9.5e2");
        value.ExponentLiteral.Should().BeNull();
    }

    [TestMethod]
    [DataRow("value.lowBoundary()", "945.00000000 'kg'")]
    [DataRow("value.highBoundary(0)", "955 'kg'")]
    [DataRow("value.value.lowBoundary(0)", "945")]
    [DataRow("value.value.highBoundary()", "955.00000000")]
    [DataRow("value.value.highBoundary(1)", "955.0")]
    // other functions see the value, 950
    [DataRow("value.value + 1", "951")]
    [DataRow("value.value.toString()", "950")]
    [DataRow("value.value = 950", "true")]
    // functions that return the same node keep the precision
    [DataRow("value.value.first().lowBoundary(0)", "945")]
    [DataRow("iif(true, value.value).highBoundary(0)", "955")]
    public void BoundariesUseThePrecisionOfTheLiteral(string expression, string expected)
    {
        foreach (var obs in parseAllWays("9.5e2"))
        {
            var result = COMPILER.Compile(expression)(obs.ToPocoNode(), new FhirEvaluationContext()).ToList();

            result.Should().ContainSingle();
            show(result[0]).Should().Be(expected);
        }
    }

    [TestMethod]
    [DataRow("-9.5E+2", "-955", "-945")]
    [DataRow("1.5E2", "145", "155")]
    [DataRow("95e1", "945", "955")]
    [DataRow("0.95e3", "945", "955")]
    [DataRow("1e3", "500", "1500")]
    [DataRow("1.5e-3", "0", "0")]
    [DataRow("0e2", "0", "1")]
    [DataRow("0e2147483647", "0", "1")]
    [DataRow("-0.0e5", "0", "1")]
    public void BoundariesOfLiterals(string literal, string low, string high)
    {
        foreach (var obs in parseAllWays(literal))
        {
            show(COMPILER.Compile("value.value.lowBoundary(0)")(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be(low);
            show(COMPILER.Compile("value.value.highBoundary(0)")(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be(high);
        }
    }

    [TestMethod]
    public void BoundariesOfAValueSetInCodeUseItsDigits()
    {
        var obs = new Observation { Value = new Quantity(950m, "kg") };

        var result = COMPILER.Compile("value.value.lowBoundary(1)")(obs.ToPocoNode(), new FhirEvaluationContext()).Single();

        show(result).Should().Be("949.5");
    }

    [TestMethod]
    [DataRow("9.5e2")]
    [DataRow("-9.5E+2")]
    [DataRow("1e3")]
    public void SerializersWriteTheLiteralBackAsRead(string literal)
    {
        foreach (var obs in parseAllWays(literal))
        {
            new FhirXmlSerializer().SerializeToString(obs).Should().Contain($"<value value=\"{literal}\" />");
            new FhirJsonSerializer().SerializeToString(obs).Should().Contain($"\"value\":{literal},");

            var roundTripped = FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(new FhirJsonSerializer().SerializeToString(obs));
            ((Quantity)roundTripped.Value!).ValueElement!.ExponentLiteral.Should().Be(literal);
        }
    }

    [TestMethod]
    public void SerializersWriteANewValueAsUsual()
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));
        ((Quantity)obs.Value!).Value = 951m;

        new FhirXmlSerializer().SerializeToString(obs).Should().Contain("<value value=\"951\" />");
        new FhirJsonSerializer().SerializeToString(obs).Should().Contain("\"value\":951,");
    }

    [TestMethod]
    public void ALiteralThatIsNotValidFhirSyntaxIsNotKept()
    {
        // The XML parser accepts a leading zero, which FHIR (and JSON) do not, so this literal cannot be written back.
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("09.5e2"));
        var value = ((Quantity)obs.Value!).ValueElement!;

        value.ExponentLiteral.Should().BeNull();
        new FhirJsonSerializer().SerializeToString(obs).Should().Contain("\"value\":950,");
    }

    [TestMethod]
    [DataRow("9.5E+2")]
    [DataRow("9.5e+02")]
    public void XmlLiteralsAreWrittenAsJsonNumbers(string literal)
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml(literal));
        var json = new FhirJsonSerializer().SerializeToString(obs);

        json.Should().Contain($"\"value\":{literal},");
        ((Quantity)FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(json).Value!).Value.Should().Be(950m);
    }

    [TestMethod]
    [DataRow("9.5e2", "1", 950, "9.5e2")] // the second value is a duplicate, and is ignored
    [DataRow("1", "9.5e2", 1, null)]
    public void JsonDuplicateValuesKeepTheFirst(string first, string second, int expectedValue, string? expectedLiteral)
    {
        var json = "{\"resourceType\":\"Observation\",\"status\":\"final\",\"code\":{\"text\":\"test\"}," +
                   $"\"valueQuantity\":{{\"value\":{first},\"value\":{second}}}}}";

        var value = ((Quantity)FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(json).Value!).ValueElement!;

        value.Value.Should().Be(expectedValue);
        value.ExponentLiteral.Should().Be(expectedLiteral);
    }

    [TestMethod]
    public void ExtensionValueDecimalKeepsTheLiteral()
    {
        const string xml = """
            <Observation xmlns="http://hl7.org/fhir">
              <extension url="http://example.org/x"><valueDecimal value="9.5e2"/></extension>
              <status value="final"/>
              <code><text value="test"/></code>
            </Observation>
            """;
        const string json = """{"resourceType":"Observation","extension":[{"url":"http://example.org/x","valueDecimal":9.5e2}],"status":"final","code":{"text":"test"}}""";

        foreach (var obs in new[] { FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(xml), FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(json) })
        {
            ((FhirDecimal)obs.Extension[0].Value!).ExponentLiteral.Should().Be("9.5e2");
            show(COMPILER.Compile("extension.value.lowBoundary(0)")(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be("945");
        }
    }

    [TestMethod]
    public void CopyToReplacesTheLiteral()
    {
        var withLiteral = ((Quantity)FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2")).Value!).ValueElement!;
        var target = (FhirDecimal)withLiteral.DeepCopy();

        new FhirDecimal(12m).CopyTo(target);

        target.Value.Should().Be(12m);
        target.ExponentLiteral.Should().BeNull();
    }

    [TestMethod]
    [DataRow("value.toQuantity().lowBoundary(0)", "945 'kg'")] // a quantity keeps the precise decimal
    [DataRow("value.value.toQuantity().lowBoundary(0)", "945 '1'")] // so does a quantity made from the decimal
    [DataRow("value.value.toDecimal().lowBoundary(0)", "949")] // toDecimal() builds a new value from the .NET decimal
    public void ConversionFunctions(string expression, string expected)
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));

        show(COMPILER.Compile(expression)(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be(expected);
    }

    [TestMethod]
    [DataRow("1e28", "5000000000000000000000000000", "15000000000000000000000000000")]
    [DataRow("7.9e28", "78500000000000000000000000000", null)] // the high boundary does not fit a .NET decimal
    public void BoundariesNearTheTopOfTheDecimalRange(string literal, string low, string? high)
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml(literal));

        show(COMPILER.Compile("value.value.lowBoundary(0)")(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be(low);
        var highResult = COMPILER.Compile("value.value.highBoundary(0)")(obs.ToPocoNode(), new FhirEvaluationContext()).ToList();
        if (high is null) highResult.Should().BeEmpty();
        else show(highResult.Single()).Should().Be(high);
    }

    [TestMethod]
    public void AQuantityWithAComparatorHasNoBoundary()
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));
        ((Quantity)obs.Value!).Comparator = Quantity.QuantityComparator.LessThan;

        var act = () => COMPILER.Compile("value.lowBoundary()")(obs.ToPocoNode(), new FhirEvaluationContext()).ToList();

        act.Should().Throw<System.Exception>().WithMessage("*a Quantity needs a value and no comparator*");
    }

    [TestMethod]
    public void AComplexTypeWithoutASystemValueHasNoBoundary()
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));

        var act = () => COMPILER.Compile("lowBoundary()")(obs.ToPocoNode(), new FhirEvaluationContext()).ToList();

        act.Should().Throw<System.Exception>().WithMessage("*cannot be used on this Observation: it is not a decimal, date, time or quantity*");
    }

    [TestMethod]
    [DataRow("value.value.lowBoundary(16)", "945.0000000000000000")]
    [DataRow("value.value.highBoundary(16)", "955.0000000000000000")]
    [DataRow("value.lowBoundary(16)", "945.0000000000000000 'kg'")]
    [DataRow("value.value.lowBoundary(17)", null)]
    [DataRow("value.value.highBoundary(-1)", null)]
    [DataRow("value.lowBoundary(17)", null)]
    public void PrecisionLimitsOfAnExponentDecimal(string expression, string? expected)
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));

        var result = COMPILER.Compile(expression)(obs.ToPocoNode(), new FhirEvaluationContext()).ToList();
        if (expected is null) result.Should().BeEmpty();
        else show(result.Single()).Should().Be(expected);
    }

    [TestMethod]
    [DataRow("9.5e02", "945.00000000", "955.00000000", "9.5e02")]
    [DataRow("9.5E+2", "945.00000000", "955.00000000", "9.5E+2")]
    [DataRow("0.0095e5", "945.00000000", "955.00000000", "0.0095e5")]
    [DataRow("1e0", "0.50000000", "1.50000000", "1")] // no precision to add: written as the value
    [DataRow("1.0e1", "9.50000000", "10.50000000", "10")]
    [DataRow("10e-1", "0.95000000", "1.05000000", "1.0")]
    public void LiteralForms(string literal, string low, string high, string written)
    {
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml(literal));

        show(COMPILER.Compile("value.value.lowBoundary()")(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be(low);
        show(COMPILER.Compile("value.value.highBoundary()")(obs.ToPocoNode(), new FhirEvaluationContext()).Single()).Should().Be(high);
        new FhirJsonSerializer().SerializeToString(obs).Should().Contain($"\"value\":{written},");
        new FhirXmlSerializer().SerializeToString(obs).Should().Contain($"<value value=\"{written}\" />");
    }

    [TestMethod]
    public void SettingObjectValueClearsTheLiteral()
    {
        var value = ((Quantity)FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2")).Value!).ValueElement!;

#pragma warning disable CS0618 // ObjectValue is obsolete, but still public
        value.ObjectValue = 950m;
#pragma warning restore CS0618

        value.ExponentLiteral.Should().BeNull();
    }

    [TestMethod]
    public void SystemTextJsonConverterRoundTripsTheLiteral()
    {
        var options = new System.Text.Json.JsonSerializerOptions().ForFhir();
        var obs = FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml("9.5e2"));

        var json = System.Text.Json.JsonSerializer.Serialize(obs, options);
        json.Should().Contain("\"value\":9.5e2");

        var back = System.Text.Json.JsonSerializer.Deserialize<Observation>(json, options)!;
        ((Quantity)back.Value!).ValueElement!.ExponentLiteral.Should().Be("9.5e2");
    }

    /// <summary>
    /// The observation parsed by the XML and JSON parsers, and through the XML ISourceNode. (The JSON ISourceNode,
    /// FhirJsonNode, reads numbers as .NET decimals, so it loses the literal.)
    /// </summary>
    private static Observation[] parseAllWays(string value) =>
    [
        FhirXmlDeserializer.OSTRICH.Deserialize<Observation>(observationXml(value)),
        FhirJsonDeserializer.OSTRICH.Deserialize<Observation>(observationJson(value)),
        FhirXmlNode.Parse(observationXml(value)).ToPoco<Observation>(ModelInfo.ModelInspector)
    ];

    private static string? show(PocoNode node) => P.Any.Convert(((Hl7.Fhir.ElementModel.ITypedElement)node).Value)?.ToString();

    private static string observationXml(string value) => $"""
        <Observation xmlns="http://hl7.org/fhir">
          <status value="final"/>
          <code><text value="test"/></code>
          <valueQuantity><value value="{value}"/><unit value="kg"/><system value="http://unitsofmeasure.org"/><code value="kg"/></valueQuantity>
        </Observation>
        """;

    private static string observationJson(string value) =>
        $$$"""{"resourceType":"Observation","status":"final","code":{"text":"test"},"valueQuantity":{"value":{{{value}}},"unit":"kg","system":"http://unitsofmeasure.org","code":"kg"}}""";
}
