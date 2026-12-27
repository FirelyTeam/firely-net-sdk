/*
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

// To introduce the DSTU2 FHIR specification
// extern alias dstu2;

using FluentAssertions;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Hl7.Fhir.Utility;
using Hl7.FhirPath;
using Hl7.FhirPath.Expressions;
using Hl7.FhirPath.Tests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Hl7.Fhir.FhirPath.R4.Tests
{
    public class PatientFixture : IDisposable
    {
        public Patient TestInput;
        public Patient PatientExample;
        public Questionnaire Questionnaire;
        public StructureDefinition UuidProfile;
        public int Counter = 0;
        public XDocument Xdoc;

        public PatientFixture()
        {
            var parser = FhirXmlDeserializer.OSTRICH; // There are tons of errors in de demo files
            var tpXml = TestData.ReadTextFile("fp-test-patient.xml");

            TestInput = parser.Deserialize<Patient>(tpXml);

            var epXml = TestData.ReadTextFile("patient-example.xml");
            PatientExample = parser.Deserialize<Patient>(epXml);

            tpXml = TestData.ReadTextFile("questionnaire-example.xml");
            Questionnaire = parser.Deserialize<Questionnaire>(tpXml);

            tpXml = TestData.ReadTextFile("uuid.profile.xml");
            UuidProfile = parser.Deserialize<StructureDefinition>(tpXml);

            Xdoc = new XDocument(new XElement("group", new XAttribute("name", "CSharpTests")));
        }

        public void Save(XDocument document, string filename)
        {
            using (var file = new FileStream(filename, FileMode.Create))
            using (var writer = new StreamWriter(file))
            {
                Xdoc.Save(writer);
            }
        }

        public void Dispose()
        {
            Directory.CreateDirectory(@"c:\temp");
            Save(Xdoc, @"c:\temp\csharp-tests.xml");
        }

        public void IsTrue(string expr) => IsBoolean(expr, true);

        public void IsFalse(string expr) => IsBoolean(expr, false);

        public void IsBoolean(string expr, bool result)
        {
            Counter += 1;
            var testName = "CSharpTest" + Counter.ToString("D4");
            var fileName = "fp-test-patient.xml";

            var testXml = new XElement("test",
                        new XAttribute("name", testName), new XAttribute("inputfile", fileName),
                        new XElement("expression", new XText(expr)),
                        new XElement("output", new XAttribute("type", "boolean"), new XText(result ? "true" : "false")));
            Xdoc.Elements().First().Add(testXml);

            Assert.IsTrue(IsBoolean(TestInput, expr, result));
        }

        public bool IsBoolean(Base baseInput, string expression, bool value, EvaluationContext ctx = null)
        {
            var input = baseInput.ToPocoNode();

            // Don't use the expression cache as we need to inject the debug tracer
            var compiler = new FhirPathCompiler();
            var evaluator = compiler.Compile(expression, true);

            System.Diagnostics.Trace.WriteLine("");
            System.Diagnostics.Trace.WriteLine("------------------------------------");
            System.Diagnostics.Trace.WriteLine(expression);
            System.Diagnostics.Trace.WriteLine("------------------------------------");

            return evaluator.IsBoolean(value, input, ctx ?? new EvaluationContext() { DebugTracer = new DiagnosticsDebugTracer() });
        }


        public void IsTrue(string expr, Base input)
        {
            Assert.IsTrue(IsBoolean(input, expr, true));
        }
    }

    [TestClass]
    public class FhirPathEvaluatorTest
    {
        static PatientFixture fixture;

        [ClassInitialize]
        public static void Initialize(TestContext ctx)
        {
            fixture = new PatientFixture();
        }

        [TestMethod]
        public void TestTreeVisualizerVisitor()
        {
            var compiler = new FhirPathCompiler();
            var expr = compiler.Parse("doSomething('ha!', 4, {}, $this, somethingElse(true))");
            var result = expr.Dump();
            Debug.WriteLine(result);
        }

        [TestMethod]
        public void TestExistence()
        {
            fixture.IsTrue(@"Patient.identifier.exists()");
            fixture.IsTrue(@"Patient.dientifeir.exists().not()");
            fixture.IsTrue(@"Patient.telecom.rank.exists()");
            Assert.AreEqual(3, fixture.TestInput.Scalar(@"identifier.count()"));
            Assert.AreEqual(3, fixture.TestInput.Scalar(@"Patient.identifier.count()"));
            Assert.AreEqual(3, fixture.TestInput.Scalar(@"Patient.identifier.value.count()"));
            Assert.AreEqual(1, fixture.TestInput.Scalar(@"Patient.telecom.rank"));
            fixture.IsTrue(@"Patient.telecom.rank = 1");
        }

        [TestMethod]
        public void TestSDF11Bug()
        {
            Assert.IsTrue(fixture.UuidProfile.IsBoolean("snapshot.element.first().path = type", true));
        }

        [TestMethod]
        public void TestSubsetting()
        {
            fixture.IsTrue(@"Patient.identifier[1] != Patient.identifier.first()");

            fixture.IsTrue(@"Patient.identifier[0] = Patient.identifier.first()");
            fixture.IsTrue(@"Patient.identifier[2] = Patient.identifier.last()");
            fixture.IsTrue(@"Patient.identifier[0] | Patient.identifier[1]  = Patient.identifier.take(2)");
            fixture.IsTrue(@"Patient.identifier.skip(1) = Patient.identifier.tail()");
            fixture.IsTrue(@"Patient.identifier.skip(2) = Patient.identifier.last()");
            fixture.IsTrue(@"Patient.identifier.first().single()");

            try
            {
                fixture.IsTrue(@"Patient.identifier.single()");
                // todo: mh
                // Assert.Fail();
                throw new Exception();
            }
            catch (InvalidOperationException io)
            {
                Assert.Contains("contains more than one element", io.Message);
            }
        }




        [TestMethod]
        public void TestIIfContext()
        {
            var res = fixture.TestInput.Scalar("Patient.contained[0].name[0].given[0].iif(true, single())");
            res.Should().BeOfType<string>().Subject.Should().Be("Eve");
            res = fixture.TestInput.Scalar("Patient.contained[0].name.iif(use = 'official', 'given', given.join(''))"); // comparison between collection and string
            res.Should().BeOfType<string>().Subject.Should().Be("EveEveline");
        }

        [TestMethod]
        public void TestExtension()
        {
            fixture.IsTrue(@"Patient.birthDate.extension('http://hl7.org/fhir/StructureDefinition/patient-birthTime').exists()");
            fixture.IsTrue(@"Patient.birthDate.extension(%""ext-patient-birthTime"").exists()");
            fixture.IsTrue(@"Patient.birthDate.extension('http://hl7.org/fhir/StructureDefinition/patient-birthTime1').empty()");
        }

        [TestMethod]
        public void TestEquality()
        {

            fixture.IsTrue(@"Patient.identifier = Patient.identifier");
            fixture.IsTrue(@"Patient.identifier.first() != Patient.identifier.skip(1)");
            fixture.IsTrue(@"4 = 4");
            fixture.IsTrue(@"4 = 4.0");
            fixture.IsTrue(@"true = true");
            fixture.IsTrue(@"true != false");

            fixture.IsTrue(@"(1|2|3) = (1|2|3)");
            fixture.IsTrue(@"(1|2|3) = (1.0|2.0|3)");
            fixture.IsTrue(@"(1|Patient.identifier|3) = (1|Patient.identifier|3)");
            fixture.IsTrue(@"(3|Patient.identifier|1) != (1|Patient.identifier|3)");

            fixture.IsTrue(@"Patient.gender = 'male'"); // gender has an extension
            fixture.IsTrue(@"Patient.communication = Patient.communication");       // different extensions, same values
            fixture.IsTrue(@"Patient.communication.first() = Patient.communication.skip(1)");       // different extensions, same values
        }


        [TestMethod]
        public void TestCollectionFunctions()
        {
            fixture.IsTrue(@"Patient.identifier.use.distinct() = ('usual' | 'official')");
            fixture.IsTrue(@"Patient.identifier.use.distinct().count() = 2");
            fixture.IsTrue(@"Patient.identifier.use.isDistinct() = false");
            fixture.IsTrue(@"Patient.identifier.system.isDistinct()");
            fixture.IsTrue(@"(3|4).isDistinct()");
            fixture.IsTrue(@"{}.isDistinct()");

            fixture.IsTrue(@"Patient.identifier.skip(1).subsetOf(%context.Patient.identifier)");
            fixture.IsTrue(@"Patient.identifier.supersetOf(%context.Patient.identifier)");
            fixture.IsTrue(@"Patient.identifier.supersetOf({})");
            fixture.IsTrue(@"{}.subsetOf(%context.Patient.identifier)");
        }

        [TestMethod]
        public void TestCollectionOperators()
        {
            fixture.IsTrue(@"Patient.identifier.last() in Patient.identifier");
            fixture.IsTrue(@"4 in (3|4.0|5)");
            fixture.IsTrue(@"(3|4.0|5|3).count() = 3");
            fixture.IsTrue(@"Patient.identifier contains Patient.identifier.last()");
            fixture.IsTrue(@"(3|4.0|5) contains 4");
            fixture.IsTrue(@"({} contains 4) = false");
            fixture.IsTrue(@"(4 in {}) = false");
            fixture.IsTrue(@"Patient.identifier.count() = (Patient.identifier | Patient.identifier).count()");
            fixture.IsTrue(@"(Patient.identifier | Patient.name).count() = Patient.identifier.count() + Patient.name.count()");
            fixture.IsTrue(@"Patient.select(identifier | name).count() = Patient.select(identifier.count() + name.count())");
        }


        [TestMethod]
        public void TestWhere()
        {
            fixture.IsTrue("Patient.identifier.where(use = ('offic' + 'ial')).count() = 2");

            fixture.IsTrue(@"(5 | 'hi' | 4).where($this = 'hi').count()=1");
            fixture.IsTrue(@"{}.where($this = 'hi').count()=0");
        }

        [TestMethod]
        public void TestAll()
        {
            fixture.IsTrue(@"Patient.identifier.skip(1).all(use = 'official')");
            fixture.IsTrue(@"Patient.identifier.skip(999).all(use = 'official')");   // {}.All() aways returns true
            fixture.IsTrue(@"Patient.identifier.skip(1).all({}).empty()");   // empty results still count as "empty"
        }

        [TestMethod]
        public void TestAny()
        {
            fixture.IsTrue(@"Patient.identifier.any(use = 'official')");
            fixture.IsTrue(@"Patient.identifier.skip(999).any(use = 'official') = false");   // {}.Any() always returns false
            fixture.IsTrue(@"Patient.contained.skip(1).item.any(code.code = 'COMORBIDITY')");       // really need to filter on Questionnare (as('Questionnaire'))
        }

        [TestMethod]
        public void TestRepeat()
        {
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item.where(type='group')).count() = 3");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item).count() = 10");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item | item.where(type='group')).count() = 10");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item ).count() = 10");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item).select(code.code) contains 'COMORBIDITY'");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item).any(code.code = 'COMORBIDITY')");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item.where(type='group')).any(code.code = 'CARDIAL') = false");       // really need to filter on Questionnare (as('Questionnaire'))
            fixture.IsTrue(@"Patient.contained.skip(1).repeat(item).any(code.code = 'CARDIAL')");       // really need to filter on Questionnare (as('Questionnaire'))

            fixture.IsTrue(@"Questionnaire.descendants().linkId.distinct()", fixture.Questionnaire);
            fixture.IsTrue(@"Questionnaire.repeat(item).code.count()", fixture.Questionnaire);
        }


        [TestMethod]
        public void TestExpression()
        {
            fixture.IsTrue(@"(Patient.identifier.where( use = ( 'offic' + 'ial')) = 
                       Patient.identifier.skip(8 div 2 - 3*2 + 3)) and (Patient.identifier.where(use='usual') = 
                        Patient.identifier.first())");
            
            fixture.IsTrue(@"(1|2|3|4|5).where($this > 2 and $this <= 4) = (3|4)");
            
            fixture.IsTrue(@"(1|2|2|3|Patient.identifier.first()|Patient.identifier).distinct().count() = 
                        3 + Patient.identifier.count()");
            
            fixture.IsTrue(@"(Patient.identifier.where(use='official').last() in Patient.identifier) and
                       (Patient.identifier.first() in Patient.identifier.tail()).not()");
            
            fixture.IsTrue(@"Patient.identifier.any(use='official') and identifier.where(use='usual').exists()");
            
            fixture.IsTrue(@"Patient.descendants().where($this.as(string).contains('222'))[1] = %context.contained.address.line");
            
            fixture.IsTrue(@"Patient.name.select(given|family).count() = 2");
            fixture.IsTrue(@"Patient.identifier.where(use = 'official').select(value + 'yep') = ('7654321yep' | '11223344yep')");
            fixture.IsTrue(@"Patient.descendants().where(($this is code) and ($this.contains('wne'))).trace('them') = contact.relationship.coding.code");
            fixture.IsTrue(@"Patient.descendants().as(code).where(matches('i.*/gif')) in Patient.photo.children()");

            fixture.IsTrue(
                @"'m' + gender.extension('http://example.org/StructureDefinition/real-gender').value.as(code)
                    .substring(1,4) + 
                    gender.extension('http://example.org/StructureDefinition/real-gender').value.as(code)
                    .substring(5) = 'metrosexual'");

            fixture.IsTrue(
                    @"gender.extension('http://example.org/StructureDefinition/real-gender').value.as(code)
                    .select('m' + $this.substring(1,4) + $this.substring(5)) = 'metrosexual'");

        }

        [TestMethod]
        public void TestStringOps()
        {
            fixture.IsTrue("Patient.name.family.startsWith('')");
            fixture.IsTrue("Patient.name.family.startsWith('Don')");
            fixture.IsTrue("Patient.name.family.startsWith('Dox')=false");

            fixture.IsTrue("Patient.name.family.endsWith('')");
            fixture.IsTrue("Patient.name.family.endsWith('ald')");
            fixture.IsTrue("Patient.name.family.endsWith('old')=false");

            fixture.IsTrue("Patient.identifier.where(system='urn:oid:0.1.2.3.4.5.6.7').value.matches('^[1-6]+$')");
            fixture.IsTrue("Patient.identifier.where(system='urn:oid:0.1.2.3.4.5.6.7').value.matches('^[1-3]+$') = false");

            fixture.IsTrue("Patient.contained.name[0].family.indexOf('ywo') = 4");
            fixture.IsTrue("Patient.contained.name[0].family.indexOf('') = 0");
            fixture.IsTrue("Patient.contained.name[0].family.indexOf('qq') = -1");

            fixture.IsTrue("Patient.contained.name[0].family.contains('ywo')");
            fixture.IsTrue("Patient.contained.name[0].family.contains('ywox')=false");
            fixture.IsTrue("Patient.contained.name[0].family.contains('')");

            fixture.IsTrue(@"'11/30/1972'.replaceMatches('\\b(?<month>\\d{1,2})/(?<day>\\d{1,2})/(?<year>\\d{2,4})\\b','${day}-${month}-${year}') = '30-11-1972'");

            fixture.IsTrue(@"'abc'.replace('a', 'q') = 'qbc'");
            fixture.IsTrue(@"'abc'.replace('a', 'qq') = 'qqbc'");
            fixture.IsTrue(@"'abc'.replace('q', 'x') = 'abc'");
            fixture.IsTrue(@"'abc'.replace('ab', '') = 'c'");
            fixture.IsTrue(@"'abc'.replace('', 'xh') = 'xhaxhbxhcxh'");

            fixture.IsTrue("Patient.contained.name[0].family.length() = " + "Everywoman".Length);
            fixture.IsTrue("''.length() = 0");
            fixture.IsTrue("{}.length().empty()");
        }


        //[TestMethod]
        //public void TestUnionNotDistinct()
        //{
        //    var patXml = @"<Patient xmlns='http://hl7.org/fhir'>
        //        <name>
        //            <given value='bobs' />
        //            <given value='bobs' />
        //            <given value='bob2' />
        //            <family value='f1' />
        //            <family value='f2' />
        //        </name>
        //        <birthDate value='1973' />
        //    </Patient>";

        //    var pat = (new FhirXmlParser()).Parse<Patient>(patXml);
        //    var patNav = new PocoNavigator(pat);

        //    var result = PathExpression.Select("name.given | name.family", new[] { patNav }
        //    Assert.Equal(5, result.Count());
        //}

        [TestMethod]
        public void CompilationIsCached()
        {
            // If the test failed, try again, we might have been
            // bugged by temporary slowness of the CI build.
            if (!test())
            {
                Assert.IsTrue(test());
            }

            static bool test()
            {
                var uncached = run(null, out var last);
                var cached = run(last, out var _);
                Console.WriteLine("Uncached: {0}, cached: {1}".FormatWith(uncached, cached));

                return cached < uncached / 2;
            }

            static long run(string fixd, out string lastExpression)
            {
                lastExpression = null;
                var sw = new Stopwatch();
                sw.Start();

                var random = new Random();

                // something that has not been compiled before
                for (int i = 0; i < 1000; i++)
                {
                    var next = random.Next(0, 10000);
                    lastExpression = fixd ?? $"Patient.name[{next}]";
                    fixture.TestInput.Select(lastExpression);
                }
                sw.Stop();

                return sw.ElapsedMilliseconds;
            }
        }

        // Verifies https://github.com/FirelyTeam/firely-net-sdk/issues/1140
        [TestMethod]
        public void TestELD13Bug()
        {
            var emptyPat = new Patient();

            // Test how the engine treats primitives with no values in operations that
            // do not propagate null values....
            Assert.AreEqual("", emptyPat.Scalar("name & gender"));
        }

        // Verifies https://github.com/FirelyTeam/firely-net-sdk/issues/3743
        [TestMethod]
        public void EmptyPropagationOnlyForASingleValuelessPrimitive()
        {
            var valueless = new FhirString();
            valueless.AddExtension("http://example.org/ext", new FhirString("test"));

            // A single primitive without a value is treated as empty
            var single = new Patient();
            single.Name.Add(new HumanName { GivenElement = [valueless] });
            Assert.IsNull(single.Scalar("Patient.name.given > 'a'"));
            Assert.IsNull(single.Scalar("'a' > Patient.name.given"));

            // A collection of more than one item is not, even when its first item has no value
            var two = new Patient();
            two.Name.Add(new HumanName { GivenElement = [valueless, new FhirString("a")] });
            Assert.AreEqual(false, two.Scalar("Patient.name.given = 'a'"));
            Assert.AreEqual(false, two.Scalar("'a' = Patient.name.given"));
            Assert.AreEqual(2, two.Scalar("Patient.name.given.count()"));
            Assert.AreEqual("a", two.Scalar("Patient.name.given.last()"));
            Assert.Throws<InvalidOperationException>(() => two.Scalar("Patient.name.given.upper()"));

            // A collection with a value-less primitive after the first item was already handled this way
            var reversed = new Patient();
            reversed.Name.Add(new HumanName { GivenElement = [new FhirString("a"), valueless] });
            Assert.AreEqual(false, reversed.Scalar("Patient.name.given = 'a'"));
        }

        private static Patient patientWithValuelessGivenName()
        {
            var valueless = new FhirString();
            valueless.AddExtension("http://example.org/ext", new FhirString("test"));

            var patient = new Patient();
            patient.Name.Add(new HumanName { GivenElement = [valueless] });
            return patient;
        }

        // Verifies https://github.com/FirelyTeam/firely-net-sdk/issues/3821
        [TestMethod]
        [DataRow("extension('http://example.org/ext')", 1)]
        [DataRow("extension('http://example.org/other')", 0)]
        [DataRow("children()", 1)]
        [DataRow("descendants()", 3)] // the extension, its url and its value
        [DataRow("first()", 1)]
        [DataRow("last()", 1)]
        [DataRow("single()", 1)]
        [DataRow("tail()", 0)]
        [DataRow("skip(0)", 1)]
        [DataRow("skip(1)", 0)]
        [DataRow("take(1)", 1)]
        [DataRow("take(0)", 0)]
        [DataRow("ofType(string)", 1)]
        [DataRow("ofType(boolean)", 0)]
        [DataRow("as(string)", 1)]
        [DataRow("as(boolean)", 0)]
        [DataRow("where($this is string)", 1)]
        [DataRow("select($this as string)", 1)]
        [DataRow("first().extension('http://example.org/ext')", 1)]
        // An argument is used as a value, so an empty or value-less one still gives empty
        [DataRow("skip({})", 0)]
        [DataRow("take({})", 0)]
        [DataRow("extension({})", 0)]
        [DataRow("extension(%context.name.given)", 0)]
        public void NodeFunctionsKeepASingleValuelessPrimitive(string function, int expected) =>
            Assert.AreEqual(expected, patientWithValuelessGivenName().Select($"Patient.name.given.{function}").Count());

        [TestMethod]
        [DataRow("Patient.name.given[0].exists()", true)]
        [DataRow("Patient.name.given[1].exists()", false)]
        [DataRow("(Patient.name.given as string).exists()", true)]
        [DataRow("(Patient.name.given as boolean).exists()", false)]
        [DataRow("Patient.name.given is string", true)]
        [DataRow("Patient.name.given is boolean", false)]
        [DataRow("Patient.name.given.is(string)", true)]
        [DataRow("Patient.name.given.is(boolean)", false)]
        [DataRow("Patient.name.given.select($this is string)", true)]
        [DataRow("Patient.name.given.select(1 is Integer)", true)]
        // Functions and operators that use the value still give empty
        [DataRow("Patient.name.given.upper()", null)]
        [DataRow("Patient.name.given.first().upper()", null)]
        [DataRow("Patient.name.given.toString()", null)]
        [DataRow("Patient.name.given > 'a'", null)]
        public void TypeOperatorsAndIndexerKeepASingleValuelessPrimitive(string expression, bool? expected) =>
            Assert.AreEqual(expected, patientWithValuelessGivenName().Scalar(expression));

        // Verifies https://github.com/FirelyTeam/firely-net-sdk/issues/3742
        [TestMethod]
        [DataRow("Patient.name.given", "'a'")]
        [DataRow("Patient.name.given", "1")]
        [DataRow("Patient.name.given", "1 'mg'")]
        [DataRow("Patient.name.given", "Patient.name.family")]
        [DataRow("Patient.name.given", "Patient.contact.name")] // a complex type
        [DataRow("Patient.name.given", "('a' | 'b')")]
        [DataRow("Patient.active", "true")]
        [DataRow("Patient.active", "false")]
        [DataRow("Patient.gender", "'male'")]
        [DataRow("Patient.birthDate", "@2020-01-01")]
        [DataRow("Patient.birthDate", "@2020")]
        [DataRow("Patient.deceased", "@2020-01-01T10:00:00Z")]
        [DataRow("Patient.multipleBirth", "1")]
        [DataRow("Patient.extension.value", "1.0")]
        public void ValuelessPrimitiveIsNotEqualToAValue(string valueless, string other)
        {
            static T withoutValue<T>(T primitive) where T : PrimitiveType
            {
                primitive.AddExtension("http://example.org/ext", new FhirString("test"));
                return primitive;
            }

            var patient = new Patient
            {
                Name = [new HumanName { FamilyElement = new FhirString("b"), GivenElement = [withoutValue(new FhirString())] }],
                // The same extension as the value-less elements, and nothing else
                Contact = [new Patient.ContactComponent { Name = new HumanName() }],
                ActiveElement = withoutValue(new FhirBoolean()),
                GenderElement = withoutValue(new Code<AdministrativeGender>()),
                BirthDateElement = withoutValue(new Date()),
                Deceased = withoutValue(new FhirDateTime()),
                MultipleBirth = withoutValue(new Integer()),
                Extension = [new Extension("http://example.org/decimal", withoutValue(new FhirDecimal()))]
            };
            patient.Contact[0].Name.AddExtension("http://example.org/ext", new FhirString("test"));

            Assert.AreEqual(false, patient.Scalar($"{valueless} = {other}"));
            Assert.AreEqual(false, patient.Scalar($"{other} = {valueless}"));
            Assert.AreEqual(true, patient.Scalar($"{valueless} != {other}"));
            Assert.AreEqual(true, patient.Scalar($"{other} != {valueless}"));

            // The same holds for an item in a collection
            Assert.AreEqual(false, patient.Scalar($"{valueless}.combine('x') = {other}.combine('x')"));
            Assert.AreEqual(false, patient.Scalar($"{other}.combine('x') = {valueless}.combine('x')"));
        }

        [TestMethod]
        // The value-less primitive is $this
        [DataRow("Patient.name.given.select($this = 'a')", false)]
        [DataRow("Patient.name.given.select($this != 'a')", true)]
        [DataRow("Patient.name.given.select(1 = 1)", true)]
        [DataRow("Patient.name.given.where($this != 'a').exists()", true)]
        [DataRow("Patient.name.given.all($this = 'a')", false)]
        // An operand without items still gives empty
        [DataRow("Patient.name.given = {}", null)]
        [DataRow("{} = Patient.name.given", null)]
        [DataRow("Patient.name.given != {}", null)]
        [DataRow("{} != Patient.name.given", null)]
        [DataRow("Patient.name.given = Patient.name.family", null)]
        // Comparison uses the value, as in the Java engine
        [DataRow("Patient.name.given > 'a'", null)]
        [DataRow("Patient.name.given <= 'a'", null)]
        public void EqualityOfAValuelessPrimitiveInExpressions(string expression, bool? expected) =>
            Assert.AreEqual(expected, patientWithValuelessGivenName().Scalar(expression));

        // Two primitives without a value are compared by their extensions. This differs from the Java engine, which
        // treats them as equal whatever their extensions are.
        [TestMethod]
        [DataRow("unknown", "unknown", true)]
        [DataRow("unknown", "masked", false)]
        [DataRow("unknown", null, false)]
        public void ValuelessPrimitivesAreComparedByTheirExtensions(string left, string right, bool expected)
        {
            static T withReason<T>(T primitive, string reason) where T : PrimitiveType
            {
                if (reason is not null)
                    primitive.AddExtension("http://hl7.org/fhir/StructureDefinition/data-absent-reason", new Code(reason));
                else
                    primitive.ElementId = "an-id";
                return primitive;
            }

            var patient = new Patient
            {
                Name = [new HumanName { FamilyElement = withReason(new FhirString(), left), GivenElement = [withReason(new FhirString(), right)] }],
                BirthDateElement = withReason(new Date(), left),
                Deceased = withReason(new FhirDateTime(), right)
            };

            foreach (var (a, b) in new[] { ("Patient.name.family", "Patient.name.given"), ("Patient.birthDate", "Patient.deceased"), ("Patient.birthDate", "Patient.name.given") })
            {
                Assert.AreEqual(expected, patient.Scalar($"{a} = {b}"));
                Assert.AreEqual(expected, patient.Scalar($"{b} = {a}"));
                Assert.AreEqual(!expected, patient.Scalar($"{a} != {b}"));
                Assert.AreEqual(expected, patient.Scalar($"{a}.combine('x') = {b}.combine('x')"));
                Assert.AreEqual(true, patient.Scalar($"{a} = {a}"));
                Assert.AreEqual(false, patient.Scalar($"{a} != {a}"));

                // in and distinct() already compared them this way
                Assert.AreEqual(expected, patient.Scalar($"{a} in {b}"));
                Assert.AreEqual(expected ? 1 : 2, patient.Scalar($"{a}.combine({b}).distinct().count()"));
            }
        }

        [TestMethod]
        public void ValuelessPrimitivesWithOnlyAnIdAreComparedByTheirId()
        {
            var patient = new Patient
            {
                Name = [new HumanName { FamilyElement = new FhirString { ElementId = "a" }, GivenElement = [new FhirString { ElementId = "a" }] }],
                BirthDateElement = new Date { ElementId = "b" }
            };

            Assert.AreEqual(true, patient.Scalar("Patient.name.family = Patient.name.given"));
            Assert.AreEqual(false, patient.Scalar("Patient.name.family = Patient.birthDate"));
        }

        [TestMethod]
        public void EqualityOnAValuelessOrEmptyInput()
        {
            var valueless = new FhirString();
            valueless.AddExtension("http://example.org/ext", new FhirString("test"));

            Assert.AreEqual(false, valueless.Scalar("$this = 'a'"));
            Assert.AreEqual(true, valueless.Scalar("$this != 'a'"));
            Assert.AreEqual(true, valueless.Scalar("$this = $this"));

            var compiler = new FhirPathCompiler();
            Assert.AreEqual(true, compiler.Compile("1 = 1").Scalar(null, new FhirEvaluationContext()));
            Assert.AreEqual(false, compiler.Compile("1 != 1").Scalar(null, new FhirEvaluationContext()));
            Assert.IsNull(compiler.Compile("{} = 1").Scalar(null, new FhirEvaluationContext()));
        }

        [TestMethod]
        public void PredicateAndIsTrueForAValuelessPrimitive()
        {
            var patient = patientWithValuelessGivenName();

            // Both returned the opposite when the comparison gave empty
            Assert.IsFalse(patient.Predicate("Patient.name.given = 'a'"));
            Assert.IsTrue(patient.IsTrue("Patient.name.given != 'a'"));
        }

        [TestMethod]
        [DataRow(".children()")]
        [DataRow(".descendants()")]
        [DataRow(".first()")]
        [DataRow(".last()")]
        [DataRow(".single()")]
        [DataRow(".tail()")]
        [DataRow(".skip(0)")]
        [DataRow(".take(1)")]
        [DataRow(".ofType(string)")]
        [DataRow(".as(string)")]
        [DataRow(".is(string)")]
        [DataRow(".extension('http://example.org/ext')")]
        [DataRow("[0]")]
        [DataRow(" is string")]
        [DataRow(" as string")]
        public void NodeFunctionsGiveEmptyWithoutItems(string function) =>
            Assert.AreEqual(0, patientWithValuelessGivenName().Select($"Patient.contact.name.given{function}").Count());

        [TestMethod]
        public void SingleAndIsStillNeedASingleItem()
        {
            var patient = patientWithValuelessGivenName();
            patient.Name[0].GivenElement.Add(new FhirString("a"));

            Assert.ThrowsExactly<InvalidOperationException>(() => patient.Scalar("Patient.name.given.single()"));
            Assert.ThrowsExactly<InvalidOperationException>(() => patient.Scalar("Patient.name.given is string"));
            Assert.ThrowsExactly<InvalidOperationException>(() => patient.Scalar("Patient.name.given.is(string)"));
            Assert.ThrowsExactly<InvalidOperationException>(() => patient.Scalar("Patient.name.given.select((1 | 2) is Integer)"));
        }
    }

    [TestClass]
    public class FhirPathDefineVariableTests
    {
        static PatientFixture fixture;

        [ClassInitialize]
        public static void Initialize(TestContext ctx)
        {
            fixture = new PatientFixture();
        }

        [TestMethod]
        public void SimplestVariable()
        {
            var expr = "defineVariable('v1', 'value1').select(%v1)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(1, r.Count());
            Assert.AreEqual("value1", r.First().ToString());
        }

        [TestMethod]
        public void SimpleUseOfAVariable()
        {
            var expr = "defineVariable('n1', name.first()).select(%n1.given)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.AreEqual("Peter", r.First().ToString());
            Assert.AreEqual("James", r.Skip(1).First().ToString());
            // .toStrictEqual(["Peter", "James"]);
        }

        [TestMethod]
        public void simple_use_of_a_variable_2_selects()
        {
            var expr = "defineVariable('n1', name.first()).select(%n1.given).first()";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(1, r.Count());
            Assert.AreEqual("Peter", r.First().ToString());
        }

        [TestMethod]
        public void use_of_a_variable_in_separate_contexts()
        {
            // this example defines the same variable name in 2 different contexts
            // this shouldn't report an issue where the variable is being redefined (as it's not in the same context)
            var expr = "defineVariable('n1', name.first()).select(%n1.given) | defineVariable('n1', name.skip(1).first()).select(%n1.given)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(3, r.Count());
            Assert.AreEqual("Peter", r.First().ToString());
            Assert.AreEqual("James", r.Skip(1).First().ToString());
            Assert.AreEqual("Jim", r.Skip(2).First().ToString());
            // .toStrictEqual(["Peter", "James", "Jim"]);
        }

        [TestMethod]
        public void use_of_a_variable_in_separate_contexts_defined_in_2_but_used_in_1()
        {
            // this example defines the same variable name in 2 different contexts,
            // but only uses it in the second. This ensures that the first context doesn't remain when using it in another context
            var expr = "defineVariable('n1', name.first()).where(active.not()) | defineVariable('n1', name.skip(1).first()).select(%n1.given)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(1, r.Count());
            Assert.AreEqual("Jim", r.First().ToString());
            // .toStrictEqual(["Jim"]);
        }

        [TestMethod]
        public void use_of_different_variables_in_different_contexts()
        {
            var expr = "defineVariable('n1', name.first()).select(id & '-' & %n1.given.join('|')) | defineVariable('n2', name.skip(1).first()).select(%n2.given)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.AreEqual("example-Peter|James", r.First().ToString());
            Assert.AreEqual("Jim", r.Skip(1).First().ToString());
            // .toStrictEqual(["example-Peter|James", "Jim"]);
        }

        [TestMethod]
        public void Two_vars_one_unused()
        {
            var expr = "defineVariable('n1', name.first()).active | defineVariable('n2', name.skip(1).first()).select(%n2.given)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.IsTrue(((FhirBoolean)r.First()).Value);
            Assert.AreEqual("Jim", r.Skip(1).First().ToString());
            // .toStrictEqual([true, "Jim"]);
        }

        [TestMethod]
        public void composite_variable_use()
        {
            var expr = "defineVariable('v1', 'value1').select(%v1).trace('data').defineVariable('v2', 'value2').select($this & ':' & %v1 & '-' & %v2) | defineVariable('v3', 'value3').select(%v3)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.AreEqual("value1:value1-value2", r.First().ToString());
            Assert.AreEqual("value3", r.Skip(1).First().ToString());
            //.toStrictEqual(["value1:value1-value2", "value3"]);
        }



        [TestMethod]
        public void use_of_a_variable_outside_context_throws_error()
        {
            // test with a variable that is not in the context that should throw an error
            var expr = "defineVariable('n1', name.first()).active | defineVariable('n2', name.skip(1).first()).select(%n1.given)";
            try
            {
                var r = fixture.PatientExample.Select(expr).ToList();
                Assert.Fail("Should have thrown an exception");
            }
            catch(InvalidOperationException ex)
            {
                ex.Message.Should().Contain("Unknown symbol 'n1'");
            }
        }

        [TestMethod]
        public void use_undefined_variable_throws_error()
        {
            // test with a variable that is not in the context that should throw an error
            var expr = "select(%fam.given)";
            try
            {
                var r = fixture.PatientExample.Select(expr).ToList();
                Assert.Fail("Should have thrown an exception");
            }
            catch(InvalidOperationException ex)
            {
                ex.Message.Should().Contain("Unknown symbol 'fam'");
            }
        }

        [TestMethod]
        public void redefining_variable_throws_error()
        {
            var expr = "defineVariable('v1').defineVariable('v1').select(%v1)";
            Assert.Throws<InvalidOperationException>(() => fixture.PatientExample.Select(expr).ToList());
        }


        [TestMethod]
        public void sequence_of_variable_definitions_tweak()
        {
            var expr = "Patient.name.defineVariable('n2', skip(1).first()).defineVariable('res', %n2.given+%n2.given).select(%res)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.AreEqual("JimJim", r.First().ToString());
            Assert.AreEqual("JimJim", r.Skip(1).First().ToString());
            // .toStrictEqual(["JimJim", "JimJim", "JimJim"]);
        }

        [TestMethod]
        public void sequence_of_variable_definitions_original()
        {
            // A variable defined based on another variable
            var expr = "Patient.name.defineVariable('n1', first()).exists(%n1) | Patient.name.defineVariable('n2', skip(1).first()).defineVariable('res', %n2.given+%n2.given).select(%res)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.IsTrue(((FhirBoolean)r.First()).Value);
            Assert.AreEqual("JimJim", r.Skip(1).First().ToString());
            // the duplicate JimJim values are removed due to the | operator
            // .toStrictEqual([true, "JimJim"]);
        }


        [TestMethod]
        public void multi_tree_vars_valid()
        {
            var expr = "defineVariable('root', 'r1-').select(defineVariable('v1', 'v1').defineVariable('v2', 'v2').select(%v1 | %v2)).select(%root & $this)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(2, r.Count());
            Assert.AreEqual("r1-v1", r.First().ToString());
            Assert.AreEqual("r1-v2", r.Skip(1).First().ToString());
            // .toStrictEqual(["r1-v1", "r1-v2"]);
        }

        [TestMethod]
        public void defineVariable_with_compile_success()
        {
            var expr = "defineVariable('root', 'r1-').select(defineVariable('v1', 'v1').defineVariable('v2', 'v2').select(%v1 | %v2)).select(%root & $this)";
            var compiler = new FhirPathCompiler();
            var exprCompiled = compiler.Compile(expr);
            var r = exprCompiled(fixture.PatientExample.ToPocoNode(), new FhirEvaluationContext());
            Assert.AreEqual(2, r.Count());
            Assert.AreEqual("r1-v1", r.First().GetValue());
            Assert.AreEqual("r1-v2", r.Skip(1).First().GetValue());
            // .toStrictEqual(["r1-v1", "r1-v2"]);
        }
        /*
        [TestMethod]
        public void defineVariable_with_compile_error()
        {
            var expr = "defineVariable('root', 'r1-').select(defineVariable('v1', 'v1').defineVariable('v2', 'v2').select(%v1 | %v2)).select(%root & $this & %v1)";
            var f = fhirpath.compile(expr, r4_model);
            expect(() => { f(input.patientExample); })
                      .toThrowError("Attempting to access an undefined environment variable: v1");
        }

        [TestMethod]
        public void defineVariable_cant_overwrite_an_environment_var()
        {
            var expr = "defineVariable('context', 'oops')";
            var f = fhirpath.compile(expr, r4_model);
            expect(() => { f(input.patientExample); })
              .toThrowError("Environment Variable %context already defined");
        }

        [TestMethod]
        public void realistic_example_with_conceptmap()
        {
            var expr = """
                group.select(
                  defineVariable('grp')
                  .element
                        .select(
                        defineVariable('ele')
                        .target
                    .select(% grp.source & '|' & % ele.code & ' ' & equivalence & ' ' & % grp.target & '|' & code)
                        )
                        )
                        .trace('all')
                 .isDistinct()
                """;
            expect(fhirpath.evaluate(input.conceptMapExample, expr, r4_model)
            ).toStrictEqual([
              false
            ]);
        }
        */

        [TestMethod]
        public void defineVariable_in_function_parameters1()
        {
            var expr = "defineVariable(defineVariable('param','ppp').select(%param), defineVariable('param','value').select(%param)).select(%ppp)";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(1, r.Count());
            Assert.AreEqual("value", r.First().ToString());
            // .toStrictEqual(["value"]);
        }

        [TestMethod]
        public void defineVariable_in_function_parameters2()
        {
            var expr = "'aaa'.replace(defineVariable('param', 'aaa').select(%param), defineVariable('param','bbb').select(%param))";
            var r = fixture.PatientExample.Select(expr).ToList();
            Assert.AreEqual(1, r.Count());
            Assert.AreEqual("bbb", r.First().ToString());
            // .toStrictEqual(["bbb"]);
        }
    }
}