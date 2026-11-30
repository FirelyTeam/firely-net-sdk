/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using FluentAssertions;
using Hl7.Fhir.FhirPath;
using Hl7.Fhir.Model;
using Hl7.FhirPath.Analysis;
using Hl7.FhirPath.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Hl7.FhirPath.R4.Tests
{
    [TestClass]
    public class FhirPathAnalyzerTests
    {
        private static readonly FhirPathAnalyzer _analyzer = new(ModelInfo.ModelInspector);

        private static FhirPathAnalysisResult analyze(string expression, string inputTypes = null, bool checkOrdered = false)
        {
            var types = inputTypes?.Split('|');
            return _analyzer.Analyze(expression, new FhirPathAnalysisContext
            {
                InputTypes = types,
                ResourceTypes = types,
                CheckOrderedFunctions = checkOrdered,
            });
        }

        private static void valid(string expression, string inputTypes = null, bool checkOrdered = false)
        {
            var result = analyze(expression, inputTypes, checkOrdered);
            result.Diagnostics.Should().BeEmpty($"'{expression}' on {inputTypes ?? "(unknown)"} is valid");
        }

        private static void invalid(string expression, string inputTypes, FhirPathDiagnosticCode code, bool checkOrdered = false)
        {
            var result = analyze(expression, inputTypes, checkOrdered);
            result.Diagnostics.Select(d => d.Code).Should().Contain(code, $"'{expression}' on {inputTypes ?? "(unknown)"} is invalid");
        }

        [TestMethod]
        public void ChecksPaths()
        {
            valid("Patient.name.given", "Patient");
            valid("name.given", "Patient");
            valid("Patient.contact.name.family", "Patient");    // backbone elements
            valid("Patient.name.given.extension.url", "Patient");
            valid("Patient.active.value", "Patient");

            invalid("name.given1", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.name.given1", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.contact.nam", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Encounter.name", "Patient", FhirPathDiagnosticCode.WrongTypeName);
            invalid("Patient.Name.family", "Patient", FhirPathDiagnosticCode.UnknownElement);   // names are case-sensitive
            invalid("Patient.name.Given", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.name.bogus", null, FhirPathDiagnosticCode.UnknownElement);         // leading type name gives the type
            valid("Age.value", "Quantity");                                                       // Quantity has subtypes
            valid("(1 'mg').value");
            invalid("Patient.gender.ofType(string).whatever", "Patient", FhirPathDiagnosticCode.UnknownElement);   // a code is a string
        }

        [TestMethod]
        public void ChecksChoiceElements()
        {
            valid("Observation.value.unit", "Observation");     // Quantity has a unit
            valid("Observation.value.ofType(Quantity).unit", "Observation");
            valid("(Observation.value as Quantity).unit", "Observation");
            valid("Observation.value.as(Quantity).unit", "Observation");

            invalid("Observation.valueQuantity.unit", "Observation", FhirPathDiagnosticCode.ChoiceElementName);
            invalid("(Observation.value as Period).unit", "Observation", FhirPathDiagnosticCode.UnknownElement);
            invalid("Observation.value.ofType(Period).unit", "Observation", FhirPathDiagnosticCode.UnknownElement);
        }

        [TestMethod]
        public void UnknownTypesNeverCauseErrors()
        {
            valid("name.given1");                                       // unknown input
            valid("%unknownVariable.whatever");
            valid("Bundle.entry.resource.whatever", "Bundle");         // Resource is abstract
            valid("Patient.contained.whatever", "Patient");
            valid("Patient.extension.value.unit", "Patient");          // open type: any data type
            valid("Patient.descendants().whatever", "Patient");
            valid("Patient.resolve().whatever", "Patient");             // returns any node
            valid("Bundle.entry.resource.ofType(Patient).name.given", "Bundle");
            invalid("Bundle.entry.resource.ofType(Patient).name.given1", "Bundle", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.children().ofType(HumanName).given1", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("(%unknown as HumanName).given1", "Patient", FhirPathDiagnosticCode.UnknownElement);
        }

        [TestMethod]
        public void ChecksInsideIteratingFunctions()
        {
            valid("Patient.name.where(given = 'x')", "Patient");
            valid("Patient.name.select(given)", "Patient");
            valid("Patient.name.all($this.given.exists())", "Patient");
            invalid("Patient.name.where(given1 = 'x')", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.name.exists(given1)", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.name.select(given).nam", "Patient", FhirPathDiagnosticCode.UnknownElement);

            // repeat() also runs its projection on the items it returns
            valid("QuestionnaireResponse.repeat(item | answer)", "QuestionnaireResponse");
            valid("QuestionnaireResponse.repeat(item | answer).value", "QuestionnaireResponse");
            valid("Questionnaire.repeat(item).linkId", "Questionnaire");
            valid("Patient.repeat(children())", "Patient");
            invalid("Questionnaire.repeat(item).linkid", "Questionnaire", FhirPathDiagnosticCode.UnknownElement);
            invalid("QuestionnaireResponse.repeat(item | answer | bogus)", "QuestionnaireResponse", FhirPathDiagnosticCode.UnknownElement);
        }

        [TestMethod]
        public void UnreachableCodeIsNotAnError()
        {
            valid("Observation.value.ofType(Period).ofType(Quantity).unit", "Observation");
            valid("$this.ofType(dateTime).toString()", "Period");
            valid("{}.whatever");
        }

        [TestMethod]
        public void ChecksToString()
        {
            valid("$this.toString()", "dateTime");
            valid("$this.toString()", "Quantity");
            valid("$this.toString()", "dateTime|Period");   // only an error if none of the types allow it
            valid("'a'.toString()");
            invalid("$this.toString()", "Period", FhirPathDiagnosticCode.InvalidFocusType);
            invalid("$this.toString()", "Period|Timing", FhirPathDiagnosticCode.InvalidFocusType);
        }

        [TestMethod]
        public void ChecksFunctionsAndOperatorsAgainstTheSymbolTable()
        {
            valid("Patient.name.given.startsWith('a')", "Patient");
            valid("Patient.birthDate + 1 year", "Patient");
            valid("Observation.effective.ofType(dateTime) - 1 'd'", "Observation");
            valid("1 + 2.5");                                            // Integer converts to Decimal
            valid("Patient.name.skip(1)", "Patient");                    // Integer converts to Long
            valid("%ucum.startsWith('http')");
            valid("Patient.active and Patient.gender", "Patient");       // singleton evaluation
            valid("true and 'foo'");
            valid("Observation.value > 5 'mg'", "Observation");
            valid("Patient.name.trace('names', given).family", "Patient");

            valid("Patient.name.aggregate($total | $this.given, Patient.name.family)", "Patient");  // init is evaluated once

            invalid("Patient.name.aggregate($total | $this.birthDate)", "Patient", FhirPathDiagnosticCode.UnknownElement);
            invalid("Patient.unknownFunction()", "Patient", FhirPathDiagnosticCode.UnknownFunction);
            invalid("Patient.name.first(1)", "Patient", FhirPathDiagnosticCode.WrongArgumentCount);
            invalid("Patient.name.startsWith('a')", "Patient", FhirPathDiagnosticCode.InvalidFocusType);
            invalid("'abc'.substring('a')", null, FhirPathDiagnosticCode.InvalidArgumentType);
            invalid("'a' + 1", null, FhirPathDiagnosticCode.InvalidOperandType);
            invalid("-'a'", null, FhirPathDiagnosticCode.InvalidOperandType);
            invalid("Patient.name < Patient.name", "Patient", FhirPathDiagnosticCode.InvalidOperandType);
        }

        [TestMethod]
        public void UsesTheGivenSymbolTable()
        {
            var symbols = new SymbolTable().AddStandardFP();
            symbols.Add("shout", (string f) => f.ToUpper() + "!");
            var analyzer = new FhirPathAnalyzer(ModelInfo.ModelInspector, symbols);

            analyzer.Analyze("'a'.shout().length()").Diagnostics.Should().BeEmpty();
            analyzer.Analyze("'a'.shout().length()").ResultTypes.Should().BeEquivalentTo("System.Integer");
            analyzer.Analyze("1.shout()").Diagnostics.Single().Code.Should().Be(FhirPathDiagnosticCode.InvalidFocusType);
            _analyzer.Analyze("'a'.shout()").Diagnostics.Single().Code.Should().Be(FhirPathDiagnosticCode.UnknownFunction);
        }

        [TestMethod]
        public void DoesNotChangeTheDefaultSymbolTable()
        {
            var count = FhirPathCompiler.DefaultSymbolTable.Count();
            _ = new FhirPathAnalyzer(ModelInfo.ModelInspector);
            FhirPathCompiler.DefaultSymbolTable.Count().Should().Be(count);
        }

        [TestMethod]
        public void ChecksIifCriterion()
        {
            valid("iif(true, 1, 2)");
            valid("iif(Patient.active, 1, 2)", "Patient");
            valid("iif({}, 1, 2)");
            valid("iif(%unknown, 1, 2)");
            invalid("iif('not a boolean', 1, 2)", null, FhirPathDiagnosticCode.InvalidArgumentType);
            invalid("iif(1 | 2, 1, 2)", null, FhirPathDiagnosticCode.InvalidArgumentType);
            valid("iif(Patient.gender, 1, 2)", "Patient");      // FHIR elements are evaluated as singletons by the engine
        }

        [TestMethod]
        public void ChecksOrderedFunctionsWhenAsked()
        {
            valid("Patient.children().skip(1)", "Patient");     // not checked by default
            valid("Patient.name.skip(1)", "Patient", checkOrdered: true);
            valid("Patient.children().where(true).count()", "Patient", checkOrdered: true);
            invalid("Patient.children().name.first()", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("(Patient.children() | Patient.name).first()", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("Patient.children().skip(1)", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("Patient.descendants().first()", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("Patient.children()[0]", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("Patient.repeat(children()).first()", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("Patient.children().Quantity.first()", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
            invalid("Patient.descendants().HumanName[0]", "Patient", FhirPathDiagnosticCode.UnorderedCollection, checkOrdered: true);
        }

        [TestMethod]
        // guards that make the guarded operand unreachable, or leave a type that allows toString()
        [DataRow("$this is dateTime implies $this.toString().length() > 1", "Period|Timing")]
        [DataRow("$this.is(dateTime) implies $this.toString().length() > 1", "Period")]
        [DataRow("($this is dateTime or $this is instant) implies $this.toString().length() > 1", "Period")]
        [DataRow("($this is dateTime and %resource.exists()) implies $this.toString().length() > 1", "Period")]
        [DataRow("$this is Period or $this.toString().length() > 1", "Period")]
        [DataRow("$this is Period or $this is Timing or $this.toString().length() > 1", "Period|Timing")]
        [DataRow("($this is Period).not() implies $this.toString().length() > 1", "Period")]
        [DataRow("iif($this is dateTime, $this.toString().length() > 1, true)", "Period")]
        [DataRow("iif($this is Period, true, $this.toString().length() > 1)", "Period")]
        [DataRow("$this is Period implies ($this is dateTime implies $this.toString().length() > 1)", "Period|Timing")]
        [DataRow("($this as dateTime).toString().length() > 1", "Period")]
        [DataRow("$this is Quantity or $this.whatever.exists()", "Age")]  // Age is a Quantity
        [DataRow("Patient.gender.all($this is code or $this.whatever.exists())", "Patient")]  // code with a required binding
        public void TypeGuardsNarrowThis(string expression, string inputTypes) => valid(expression, inputTypes);

        [TestMethod]
        [DataRow("$this is Period implies $this.toString().length() > 1", "Period|Timing")]
        [DataRow("$this is Period and $this.toString().length() > 1", "Period|Timing")]
        [DataRow("$this is Period or $this.toString().length() > 1", "Period|Timing")]
        [DataRow("$this is dateTime xor $this.toString().length() > 1", "Period")]        // xor does not guard
        [DataRow("($this is dateTime or %resource.exists()) implies $this.toString().length() > 1", "Period")]
        [DataRow("($this is Period).not() implies $this.toString().length() > 1", "Period|Timing")]
        [DataRow("iif($this is Period, $this.toString().length() > 1, true)", "Period")]
        [DataRow("$this is Element implies $this.toString().length() > 1", "Period")]    // supertype
        [DataRow("$this.start is dateTime implies $this.toString().length() > 1", "Period")]  // not a test on $this
        [DataRow("$this is dateTime implies %resource.name.where($this.toString() = 'x').exists()", "Patient")]  // new $this
        public void TypeGuardsDoNotOverNarrow(string expression, string inputTypes) =>
            invalid(expression, inputTypes, FhirPathDiagnosticCode.InvalidFocusType);

        [TestMethod]
        public void ReportsResultTypesAndLocation()
        {
            analyze("Observation.effective", "Observation").ResultTypes.Should().BeEquivalentTo("dateTime", "Period", "Timing", "instant");
            analyze("Patient.name.given.count()", "Patient").ResultTypes.Should().BeEquivalentTo("System.Integer");
            analyze("Patient.contained", "Patient").ResultTypes.Should().BeEquivalentTo("Resource");
            analyze("Patient.gender", "Patient").ResultTypes.Should().BeEquivalentTo("code");
            analyze("%unknown", "Patient").ResultTypes.Should().BeNull();
            analyze("Patient.birthDate.value", "Patient").ResultTypes.Should().BeEquivalentTo("System.Date");
            analyze("Patient.deceased.ofType(dateTime).value", "Patient").ResultTypes.Should().BeEquivalentTo("System.DateTime");
            analyze("Patient.name.given.substring(1).upper()", "Patient").ResultTypes.Should().BeEquivalentTo("System.String");
            analyze("Patient.name.first()", "Patient").ResultTypes.Should().BeEquivalentTo("HumanName");
            analyze("Patient.name.select(given)", "Patient").ResultTypes.Should().BeEquivalentTo("string");
            analyze("Patient.name.count() + 1", "Patient").ResultTypes.Should().BeEquivalentTo("System.Integer");
            analyze("%ucum").ResultTypes.Should().BeEquivalentTo("System.String");

            var diagnostic = analyze("Patient.name.given1", "Patient").Diagnostics.Single();
            diagnostic.Location.Should().NotBeNull();
            diagnostic.Location.LinePosition.Should().Be(14);
            diagnostic.Message.Should().Contain("given1");
        }

        [TestMethod]
        public void ContextIsValidated()
        {
            var act = () => _analyzer.Analyze("name", new FhirPathAnalysisContext { InputTypes = ["Patient", "Bogus"] });
            act.Should().Throw<System.ArgumentException>().WithMessage("*Bogus*");

            // %rootResource is unknown unless given, so a contained resource's invariant does not fail on it.
            _analyzer.Analyze("%rootResource.subject", new FhirPathAnalysisContext { ResourceTypes = ["Medication"] })
                .Diagnostics.Should().BeEmpty();
            _analyzer.Analyze("Patient.``", new FhirPathAnalysisContext { InputTypes = ["Patient"] })
                .Diagnostics.Should().BeEmpty();
        }

        [TestMethod]
        public void CompilingDoesNotAnalyze()
        {
            // Analysis is opt-in: compiling and evaluating an invalid path keeps working as before.
            var patient = new Patient();
            patient.Select("Patient.name.given1").Should().BeEmpty();
        }
    }
}
