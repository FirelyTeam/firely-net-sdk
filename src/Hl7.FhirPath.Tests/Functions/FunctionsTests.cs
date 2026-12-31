using FluentAssertions;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Model;
using Hl7.FhirPath;
using Hl7.FhirPath.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace HL7.FhirPath.Tests
{
    [TestClass]
    [SuppressMessage("Performance", "CA1861:Avoid constant arrays as arguments")]
    public class FunctionsTests
    {
        public static IEnumerable<object[]> ExistenceFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function empty() : Boolean
                    ("{}.empty()", true, false),
                    ("(1).empty()", false, false),
                    ("(1 | 2 | 3).empty()", false, false),

                    // function exists([criteria : expression]) : Boolean
                    ("{}.exists()", false, false),
                    ("(1).exists()", true, false),
                    ("(1 | 2 | 3).exists()", true, false),
                    ("(1 | 2 | 3).exists($this > 0)", true, false),
                    ("(1 | 2 | 3).exists($this < 0)", false, false),


                    // function all(criteria : expression) : Boolean
                    ("{}.all(true)", true, false),
                    ("{}.all(false)", true, false),
                    ("(1 | 2 | 3).all($this > 0 )", true, false),

                    // function  allTrue() : Boolean
                    ("{}.allTrue()", true, false),
                    ("true.allTrue()", true, false),
                    ("false.allTrue()", false, false),
                    ("(true | true).allTrue()", true, false),
                    ("(true | false).allTrue()", false, false),
                    ("(false | true).allTrue()", false, false),
                    ("(false | false).allTrue()", false, false),

                    // function anyTrue() : Boolean
                    ("{}.anyTrue()", false, false),
                    ("true.anyTrue()", true, false),
                    ("false.anyTrue()", false, false),
                    ("(true | true).anyTrue()", true, false),
                    ("(true | false).anyTrue()", true, false),
                    ("(false | true).anyTrue()", true, false),
                    ("(false | false).anyTrue()", false, false),

                    // function allFalse() : Boolean
                    ("{}.allFalse()", true, false),
                    ("true.allFalse()", false, false),
                    ("false.allFalse()", true, false),
                    ("(true | true).allFalse()", false, false),
                    ("(true | false).allFalse()", false, false),
                    ("(false | true).allFalse()", false, false),
                    ("(false | false).allFalse()", true, false),

                    // function anyFalse() : Boolean
                    ("{}.anyFalse()", false, false),
                    ("true.anyFalse()", false, false),
                    ("false.anyFalse()", true, false),
                    ("(true | true).anyFalse()", false, false),
                    ("(true | false).anyFalse()", true, false),
                    ("(false | true).anyFalse()", true, false),
                    ("(false | false).anyFalse()", true, false),

                    // function subsetOf(other : collection) : Boolean
                    ("(1 | 2).subsetOf((1 | 2 | 3))", true, false),
                    ("(1 | 3).subsetOf((1 | 2 | 3))", true, false),
                    ("(4 | 5).subsetOf((1 | 2 | 3))", false, false),
                    ("{}.subsetOf(1)", true, false),
                    ("{}.subsetOf({})", true, false),
                    ("(1 | 2).subsetOf({})", false, false),

                    // function supersetOf(other : collection) : Boolean
                    ("(1 | 2 | 3).supersetOf((1 | 2))", true, false),
                    ("(1 | 2 | 3).supersetOf((1 | 3))", true, false),
                    ("(1 | 2 | 3).supersetOf(4 | 5)", false, false),
                    ("1.supersetOf({})", true, false),
                    ("{}.supersetOf(1)", false, false),
                    ("{}.supersetOf({})", true, false),

                    // function count() : Integer
                    ("{}.count() = 0", true, false),
                    ("34.count() = 1", true, false),
                    ("(1 | 2 | 3).count() = 3", true, false),
                    ("(1 | 1 | 1).count() = 1", true, false),
                    ("(1.combine(1.combine(1))).count() = 3", true, false),

                    // function distinct() : collection
                    ("{}.distinct().empty()", true, false),
                    ("(2).distinct() = 2", true, false),
                    ("(1 | 2).distinct() = (1 | 2)", true, false),
                    ("(1 | 2).distinct() = (2 | 1)", false, false),
                    ("(1 | 1).distinct() = 1", true, false),
                    ("(1.combine(1.combine(1))).distinct() = 1", true, false),
                    // #3739: equal numbers of different types are one item
                    ("(1 | 1.0).count() = 1", true, false),
                    ("(1 | 1L).count() = 1", true, false),
                    ("(1L | 1.00).count() = 1", true, false),
                    ("(1.combine(1.0)).distinct().count() = 1", true, false),
                    ("(1 | 1.0 | 2).count() = 2", true, false),
                    ("(-1 | -1.0).count() = 1", true, false),
                    ("(-5000000000L | -5000000000.0).count() = 1", true, false),
                    ("((-1).combine(-1.0)).distinct().count() = 1", true, false),
                    ("(1.0 = 1.000000001) or (1.0 | 1.000000001).count() = 1", false, false),
                    ("(1.0 | 1.01).count() = 2", true, false),
                    // #3760: quantities are deduplicated as = says
                    ("(4 'g' | 4 'g' | 4.0 'g').count() = 1", true, false),
                    ("(4 'g' | 5 'g').count() = 2", true, false),
                    ("(1 'kg' | 1 'm').count() = 2", true, false),
                    ("(1 'g' | 1.000000001 'g').count() = 2", true, false),
                    ("(1 week | 1 'wk').count() = 1", true, false),
                    ("(2 days | 2 'd' | 2 day).count() = 1", true, false),
                    ("(1 year | 1 'a').count() = 2", true, false),
                    ("(1 'g' | 1).count() = 2", true, false),
                    ("((1 'g').combine(1 'g')).isDistinct()", false, false),
                    ("((1 'g').combine(2 'g')).isDistinct()", true, false),
                    ("(1 'g' | 2 'g').intersect(2 'g' | 3 'g') = 2 'g'", true, false),

                    // function isDistinct() : Boolean
                    ("{}.isDistinct()", true, false),
                    ("(2).isDistinct()", true, false),
                    ("(1 | 2).isDistinct()", true, false),
                    ("(1.combine(1)).isDistinct()", false, false),
                    ("(1.combine(1.0)).isDistinct()", false, false),
                    ("(1.combine(1L)).isDistinct()", false, false),
                    ("((-1).combine(-1.0)).isDistinct()", false, false),
                    ("(-1 | -2).intersect(-1.0).count() = 1", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });



        public static IEnumerable<object[]> FilteringAndProjectionFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function where(criteria : expression) : collection
                    ("{}.where(true).empty()", true, false),
                    ("{}.where(false).empty()", true, false),
                    ("(1).where(false).empty()", true, false),
                    ("(1 | 2 | 3).where($this > 1) = (2 | 3)", true, false),
                    ("(1 | 2 | 3).where(true) = (1 | 2 | 3)", true, false),

                    // function select(projection: expression) : collection
                    ("{}.select(true).empty()", true, false),
                    ("(1 | 2).select($this + 1) = (2 | 3)", true, false),
                    ("('a' | 'b').select($this + 'x') = ('ax' | 'bx')", true, false),

                    // function repeat(projection: expression) : collection

                    // function Aggregate(aggregator : expression [, init : value]) : value
                    ("(1|2|3|4|5|6|7|8|9).aggregate($this+$total, 0) = 45", true, false),
                    ("(1|2|3|4|5|6|7|8|9).aggregate($this+$total, 2) = 47", true, false),
                    ("(1|2|3|4|5|6|7|8|9).aggregate(iif($total.empty(), $this, iif($this < $total, $this, $total))) = 1", true, false),
                    ("(1|2|3|4|5|6|7|8|9).aggregate(iif($total.empty(), $this, iif($this > $total, $this, $total))) = 9", true, false),

                    // function ofType(type : type specifier) : collection 
                    ("{}.ofType(String).empty()", true, false),
                    ("('a').ofType(String).count() = 1", true, false),
                    ("('a').ofType('String').count() = 1", false, true), // should throw an exception
                    ("(1 | 2).ofType(`Integer`).count() = 2", true, false),
                    ("(1 | 2).ofType(System.`Integer`).count() = 2", true, false),
                    ("(1 | 2).ofType(System.Integer).count() = 2", true, false),
                    ("(1 | 2).ofType(Integer).count() = 2", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> SubsettingFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function  [ index : Integer ] : collection
                    ("{}[0].empty()", true, false),
                    ("(1 | 2)[0] = 1", true, false),
                    ("(1 | 2)[1] = 2", true, false),
                    ("(1 | 2)[2].empty()", true, false),
                    ("(1 | 2 | 3)[2] = 3", true, false),

                    // function single() : collection
                    ("{}.single().empty()", true, false),
                    ("(1).single() = 1", true, false),
                    ("(1 | 2).single()", true, true), // should throw an error

                    // function first() : collection
                    ("{}.first().empty()", true, false),
                    ("1.first() = 1", true, false),
                    ("(1).first() = 1", true, false),
                    ("(1 | 2).first() = 1", true, false),

                    // function last() : collection
                    ("{}.last().empty()", true, false),
                    ("1.last() = 1", true, false),
                    ("(1).last() = 1", true, false),
                    ("(1 | 2).last() = 2", true, false),

                    // function tail() : collection
                    ("{}.tail().empty()", true, false),
                    ("1.tail().empty()", true, false),
                    ("(1).tail().empty()", true, false),
                    ("(1 | 2).tail() = 2", true, false),
                    ("(1 | 2 | 3).tail() = (2 | 3)", true, false),

                    // function skip(num : Integer) : collection
                    ("{}.skip(1).empty()", true, false),
                    ("{}.skip(0).empty()", true, false),
                    ("{}.skip(-1).empty()", true, false),
                    ("1.skip(1).empty()", true, false),
                    ("(1).skip(1).empty()", true, false),
                    ("(1 | 2).skip(1) = 2", true, false),
                    ("(1 | 2 | 3).skip(2) = 3", true, false),
                    ("(1 | 2 | 3).skip(3).empty()", true, false),
                    ("(1 | 2 | 3).skip(0) = (1 | 2 | 3)", true, false),
                    ("(1 | 2 | 3).skip(-1) = (1 | 2 | 3)", true, false),

                    // function take(num : Integer) : collection
                    ("{}.take(1).empty()", true, false),
                    ("{}.take(0).empty()", true, false),
                    ("{}.take(-1).empty()", true, false),
                    ("1.take(0).empty()", true, false),
                    ("(1).take(1) = 1", true, false),
                    ("(1 | 2).take(1) = 1", true, false),
                    ("(1 | 2).take(2) = (1 | 2)", true, false),
                    ("(1 | 2).take(3) = (1 | 2)", true, false),
                    ("(1 | 2).take(2) = (1 | 2)", true, false),
                    ("(1 | 2 | 3).take(2) = (1 | 2)", true, false),

                    // function intersect(other: collection) : collection
                    ("{}.intersect(1 | 2).empty()", true, false),
                    ("{}.intersect({}).empty()", true, false),
                    ("(1 | 2).intersect({}).empty()", true, false),
                    ("(1).intersect(1 | 2) = 1", true, false),
                    ("(1 | 2).intersect(1 | 2) = (1 | 2)", true, false),
                    ("(1 | 2 | 3).intersect(1 | 2) = (1 | 2)", true, false),
                    ("(1 | 2).intersect(1 | 2 | 3) = (1 | 2)", true, false),
                    ("(1 | 2 | 3).intersect(4 | 5).empty()", true, false),
                    ("(1 | 2 | 2 | 3).intersect(1 | 1 | 5) = 1", true, false),

                    // function exclude(other: collection) : collection
                    ("{}.exclude({}).empty()", true, false),
                    ("{}.exclude(1).empty()", true, false),
                    ("(1).exclude({}) = 1", true, false),
                    ("(1).exclude(1).empty()", true, false),
                    ("(1).exclude(2) = 1", true, false),
                    ("(1 | 2 | 3).exclude(2) = (1 | 3)", true, false),
                    ("(1 | 2 | 3).exclude(2 | 4) = 1 | 3", true, false),
                    ("(1.combine(2.combine(2.combine(3)))).exclude(2) = (1 | 3)", true, false), //  Duplicate items will not be eliminated by this function
                    ("(1 | 2 | 3).exclude(2 | 3) = 1", true, false),
                    ("(1 | 2 | 3).exclude(3 | 2) = 1", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> CombiningFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function union(other : collection)
                    ("{}.union({}).empty()", true, false),
                    ("{}.union(1) = 1", true, false),
                    ("{}.union(1 | 2) = (1 | 2)", true, false),
                    ("1.union({}) = 1", true, false),
                    ("(1 | 2).union({}) = (1 | 2)", true, false),
                    ("1.union(2) = (1 | 2)", true, false),
                    ("(1 | 2).union(3 | 4) = (1 | 2 | 3 | 4)", true, false),
                    ("(1.combine(1.combine(2.combine(3)))).union(2 | 3) = (1 | 2 | 3)", true, false),

                    // function combine(other : collection) : collection
                    ("{}.combine({}).empty()", true, false),
                    ("{}.combine(1) = 1", true, false),
                    ("{}.combine(1 | 2) = (1 | 2)", true, false),
                    ("1.combine({}) = 1", true, false),
                    ("(1 | 2).combine({}) = (1 | 2)", true, false),
                    ("1.combine(2) = (1 | 2)", true, false),
                    ("(1 | 2).combine(3 | 4) = (1 | 2 | 3 | 4)", true, false),
                    ("(1.combine(1.combine(2.combine(3)))).combine(2 | 3) = (1.combine(1.combine(2.combine(3.combine(2.combine(3))))))", true, false),
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> ConversionFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function iif(criterion: expression, true-result: collection [, otherwise-result: collection]) : collection
                    ("iif({}, true, false)", false, false),
                    ("iif({}, true).empty()", true, false),
                    ("iif(1 | 2 | 3, true, false)", false, true),
                    ("iif(false, true).empty()", true, false),
                    ("iif({ }, true, false)", false, false),
                    ("iif(true, true, false)", true, false),
                    ("iif({ } | true, true, false)", true, false),
                    ("iif(true, 1) = 1", true, false),
                    ("iif(false, 1).empty()", true, false),
                    ("iif(true, true, 1/0)", true, false),
                    ("iif(1=1, true, 1/0)", true, false),
                    ("iif(false, 1/0, true)", true, false),
                    ("iif(1=2, 1/0, 'a' = 'a')", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> StringManipulationFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function indexOf(substring : String) : Integer
                    ("{}.indexOf('a').empty()", true, false),
                    ("{}.indexOf('').empty()", true, false),
                    ("'abcdefg'.indexOf('bc') = 1", true, false),
                    ("'abcdefg'.indexOf('x') = -1", true, false),
                    ("'abcdefg'.indexOf('abcdefg') = 0", true, false),
                    ("('a' | 'b').indexOf('a') = 0", true, false), // used to throw an exception, but indexOf is now implemented for collections

                    // function substring(start : Integer [, length : Integer]) : String
                    ("{}.substring(0).empty()", true, false),
                    ("{}.substring(0, 1).empty()", true, false),
                    ("'abc'.substring({}).empty()", true, false),
                    ("'abc'.substring(1) = 'bc'", true, false),
                    ("'abc'.substring(1, {}) = 'bc'", true, false ), // this should be the same as the previous testcase
                    ("'abcdefg'.substring(3) = 'defg'", true, false),
                    ("'abcdefg'.substring(1, 2) = 'bc'", true, false),
                    ("'abcdefg'.substring(6, 2) = 'g'", true, false),
                    ("'abcdefg'.substring(7, 1).empty()", true, false),

                    // function startsWith(prefix : String) : Boolean
                    ("{}.startsWith('a').empty()", true, false),
                    ("'abc'.startsWith('')", true, false),
                    ("'abc'.startsWith('a')", true, false),
                    ("'abc'.startsWith('ab')", true, false),
                    ("'abc'.startsWith('abc')", true, false),
                    ("'abc'.startsWith('x')", false, false),

                    // function endsWith(suffix : String) : Boolean
                    ("{}.endsWith('a').empty()", true, false),
                    ("'abc'.endsWith('')", true, false),
                    ("'abc'.endsWith('c')", true, false),
                    ("'abc'.endsWith('bc')", true, false),
                    ("'abc'.endsWith('abc')", true, false),
                    ("'abc'.endsWith('x')", false, false),

                    // function contains(substring : String) : Boolean
                    ("{}.contains('a').empty()", true, false),
                    ("'abc'.contains('')", true, false),
                    ("'abc'.contains('b')", true, false),
                    ("'abc'.contains('bc')", true, false),
                    ("'abc'.contains('d')", false, false),

                    // function upper() : String
                    ("{}.upper().empty()", true, false),
                    ("'a'.upper() = 'A'", true, false),
                    ("'abcdefg'.upper() = 'ABCDEFG'", true, false),
                    ("'AbCdefg'.upper() = 'ABCDEFG'", true, false),
                    ("'AbC2e;~fg'.upper() = 'ABC2E;~FG'", true, false),

                    // function lower() : String
                    ("{}.lower().empty()", true, false),
                    ("'A'.lower() = 'a'", true, false),
                    ("'a'.lower() = 'a'", true, false),
                    ("'ABCDEFG'.lower() = 'abcdefg'", true, false),
                    ("'AbCdefg'.lower() = 'abcdefg'", true, false),
                    ("'AbC2e;~fg'.lower() = 'abc2e;~fg'", true, false),

                    // function replace(pattern : String, substitution : String) : String
                    ("{}.replace({}, {}).empty()", true, false),
                    ("''.replace({}, {}).empty()", true, false),
                    ("'abc'.replace('b', '') = 'ac'", true, false),
                    ("'abcbdbebf'.replace('b', '') = 'acdef'", true, false),
                    ("'abc'.replace('', 'x') = 'xaxbxcx'", true, false),
                    ("'abc'.replace('', 'x').replace('x', '') = 'abc'", true, false),
                    ("'abcdefg'.replace('cde', '123') = 'ab123fg'", true, false),
                    ("'abcdefg'.replace('cde', '') = 'abfg'", true, false),

                    // function matches(regex : String) : Boolean
                    ("{}.matches('').empty()", true, false),
                    ("{}.matches({}).empty()", true, false),
                    ("'abc'.matches({}).empty()", true, false),
                    ("'123'.matches('^[1-3]+$')", true, false),
                    ("'1234'.matches('^[1-3]+$')", false, false),
                    ("''.matches('^[1-3]+$')", false, false),
                    ("'1055 RW'.matches('^[1-9][0-9]{3} ?(?!SA|SD|SS)[A-Z]{2}$')", true, false),
                    ("'1055 SS'.matches('^[1-9][0-9]{3} ?(?!SA|SD|SS)[A-Z]{2}$')", false, false),
                    ("'1055RW'.matches('^[1-9][0-9]{3} ?(?!SA|SD|SS)[A-Z]{2}$')", true, false),
                    // PCRE-style escape \_ (as used by the R5 core constraint exp-2), which .NET does not accept as-is
                    (@"'my_total'.matches('[A-Za-z][A-Za-z0-9\\_]{0,63}')", true, false),
                    (@"'total'.matches('^[A-Za-z][A-Za-z0-9\\_]{0,63}$')", true, false),
                    (@"'my-total'.matches('^[A-Za-z][A-Za-z0-9\\_]{0,63}$')", false, false),
                    (@"'1bad'.matches('^[A-Za-z][A-Za-z0-9\\_]{0,63}$')", false, false),
                    // matches() finds the pattern anywhere in the string, so the unanchored exp-2 pattern accepts '1bad'
                    (@"'1bad'.matches('[A-Za-z][A-Za-z0-9\\_]{0,63}')", true, false),
                    // an escaped backslash followed by an underscore stays a literal backslash and underscore
                    (@"'a\\_'.matches('^a\\\\_$')", true, false),
                    (@"'a_'.matches('^a\\\\_$')", false, false),
                    (@"'a1_'.matches('^\\w\\d\\_$')", true, false),

                    // function replaceMatches(regex : String, substitution: String) : String
                    ("{}.replaceMatches({}, {}).empty()", true, false),
                    (@"'11/30/1972'.replaceMatches('\\b(?<month>\\d{1,2})/(?<day>\\d{1,2})/(?<year>\\d{2,4})\\b','${day}-${month}-${year}') = '30-11-1972'", true, false),
                    (@"'a_b_c'.replaceMatches('\\_', '-') = 'a-b-c'", true, false),

                    // function length() : Integer
                    ("{}.length().empty()", true, false),
                    ("'a'.length() = 1", true, false),
                    ("'abcd'.length() = 4", true, false),

                    // function toChars() : collection
                    ("{}.toChars().empty()", true, false),
                    ("'a'.toChars() = ('a')", true, false),
                    ("'abc'.toChars() = ('a' | 'b' | 'c')", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });


        public static IEnumerable<object[]> MathFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function abs() : Integer | Long | Decimal | Quantity
                    ("{}.abs().empty()", true, false),
                    ("(-5).abs() = 5", true, false),
                    ("(-5).abs() is Integer", true, false),
                    ("(-2147483647).abs() = 2147483647", true, false),
                    ("(-5L).abs() = 5L", true, false),
                    ("(-5L).abs() is Long", true, false),
                    ("(-2147483647 - 1).abs().empty()", true, false),
                    ("(-9223372036854775807L - 1L).abs().empty()", true, false),
                    ("(-5.5).abs() = 5.5", true, false),
                    ("(-5.5).abs() is Decimal", true, false),
                    ("(5.5 'mg').abs() = (5.5 'mg')", true, false),
                    ("(-5.5 'mg').abs() = (5.5 'mg')", true, false),

                    // function ceiling() : Integer
                    ("{}.ceiling().empty()", true, false),
                    ("1.ceiling() = 1", true, false),
                    ("1.1.ceiling() = 2", true, false),
                    ("(-1.1).ceiling() = -1", true, false),
                    ("(1 | 2).ceiling()", true, true), // should throw an error
                    ("'a'.ceiling()", true, true), // should throw an error

                    // function exp() : Decimal
                    ("{}.exp().empty()", true, false),
                    ("0.exp() = 1.0", true, false),
                    ("(-0.0).exp() = 1.0", true, false),
                    ("(1 | 2).exp()", true, true), // should throw an error
                    ("'a'.exp()", true, true), // should throw an error

                    // function floor() : Integer
                    ("{}.floor().empty()", true, false),
                    ("1.floor() = 1", true, false),
                    ("1.1.floor() = 1", true, false),
                    ("2.9.floor() = 2", true, false),
                    ("(-2.1).floor() = -3", true, false),
                    ("(1 | 2).floor()", true, true), // should throw an error
                    ("'a'.floor()", true, true), // should throw an error

                    // function ln() : Decimal
                    ("{}.ln().empty()", true, false),
                    ("1.ln() = 0.0", true, false),
                    ("1.0.ln() = 0.0", true, false),
                    ("(1 | 2).ln()", true, true), // should throw an error
                    ("'a'.ln()", true, true ),  // should throw an error

                    // function log(base : Decimal) : Decimal
                    ("{}.log(1).empty()", true, false),
                    ("{}.log({}).empty()", true, false),
                    ("1.log({}).empty()", true, false),
                    ("16.log(2) = 4.0", true, false),
                    ("100.0.log(10.0) = 2.0", true, false),
                    ("(1 | 2).log(2)", true, true), // should throw an error
                    ("'a'.log(2)", true, true), // should throw an error

                    // function power(exponent : Integer | Decimal) : Integer | Decimal
                    ("{}.power(1).empty()", true, false),
                    ("{}.power({}).empty()", true, false),
                    ("1.power({}).empty()", true, false),
                    ("2.power(3) = 8", true, false),
                    ("2.5.power(2) = 6.25", true, false),
                    ("(-1).power(0.5).empty()", true, false),
                    ("2.power(1024).empty()", true, false), // result is infinite
                    ("0.power(-1).empty()", true, false), // result is infinite
                    ("79228162514264337593543950335.0.power(2).empty()", true, false), // result too large for a decimal
                    ("(1 | 2).power(2)", true, true), // should throw an eror
                    ("'a'.power(2)", true, true), // should throw an error

                    // function round([precision : Integer]) : Decimal
                    ("{}.round().empty()", true, false),
                    ("1.round() = 1", true, false),
                    ("1.5.round(0) = 2", true, false),
                    ("1.5.round() = 2", true, false),
                    ("3.14159.round(3) = 3.142", true, false),
                    ("1.0.round(-1)", true, true), // should throw an error
                    ("(1 | 2).round(2)", true, true), // should throw an error
                    ("'a'.round(2)", true, true), // should throw an error

                    // function sqrt() : Decimal
                    ("{}.sqrt().empty()", true, false),
                    ("(-1).sqrt().empty()", true, false),
                    ("81.sqrt() = 9.0", true, false),
                    ("9.0.sqrt() = 3.0", true, false),
                    ("(1 | 2).sqrt()", true, true), // should throw an error
                    ("'a'.sqrt()", true, true), // should throw an error

                    // function truncate() : Integer
                    ("{}.truncate().empty()", true, false),
                    ("101.truncate() = 101", true, false),
                    ("1.00000001.truncate() = 1", true, false),
                    ("(-1.56).truncate() = -1", true, false),
                    ("(1 | 2).truncate()", true, true), // should throw an error
                    ("'a'.truncate()", true, true) // should throw an error
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> UtilityFunctionTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function trace(name : String [, projection: Expression]) : collection
                    ("{}.trace('test').empty()", true, false),
                    ("(1 | 2).trace('test') = (1 | 2)", true, false),

                    // Current date and time functions
                    ("now().empty() = false", true, false),
                    ("timeOfDay().empty() = false", true, false),
                    ("today().empty() = false", true, false)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> BooleanOperatorTestcases() =>
            new (string expression, bool expected, bool invalid)[]
                {
                    // function not(): Boolean
                    ("{}.not().empty() = true", true, false),
                    ("false.not() = true", true, false),
                    ("true.not() = false", true, false),
                    ("(0).toBoolean().not() = true", true, false),
                    ("(1).toBoolean().not() = false", true, false),
                    ("('true').toBoolean().not() = false", true, false),
                    ("('false').toBoolean().not() = true", true, false),
                    ("(1|2).not() = false", true, true)
                }.Select(t => new object[] { t.expression, t.expected, t.invalid });

        public static IEnumerable<object[]> AllFunctionTestcases()
        {
            return
                Enumerable.Empty<object[]>()
                .Union(ExistenceFunctionTestcases())
                .Union(FilteringAndProjectionFunctionTestcases())
                .Union(SubsettingFunctionTestcases())
                .Union(CombiningFunctionTestcases())
                .Union(ConversionFunctionTestcases())
                .Union(StringManipulationFunctionTestcases())
                .Union(MathFunctionTestcases())
                .Union(UtilityFunctionTestcases())
                .Union(BooleanOperatorTestcases())
                ;
        }

        [TestMethod]
        [DynamicData(nameof(AllFunctionTestcases))]
        public void AssertTestcases(string expression, bool expected, bool invalid = false)
        {
            PocoNode dummy = PocoNode.ForPrimitive<FhirBoolean>(true);

            if (invalid)
            {
                Action act = () => dummy.IsBoolean(expression, expected);
                act.Should().Throw<Exception>();
            }
            else
            {
                dummy.IsBoolean(expression, expected).Should().BeTrue();
            }
        }

        [TestMethod]
        public void TraceTest()
        {
            ITypedElement dummy = ElementNode.ForPrimitive(true);
            var ctx = new EvaluationContext { Tracer = tracer };
            dummy.IsBoolean("(1 | 2).trace('test').empty()", true, ctx);

            static void tracer(string name, IEnumerable<ITypedElement> list)
            {
                name.Should().Be("test");
                list.Should().HaveCount(2);
            }
        }


        /// <summary>
        /// Check that scalar expressions are evaluated only once.
        /// </summary>
        [TestMethod]
        public void SingleScalarTest()
        {
            var iterations = 0;
            var symbols = new SymbolTable();

            symbols.Add("once", (object _) =>
            {
                iterations++;

                return PocoNode.ForPrimitive<Integer>(iterations);
            });

            var expression = new FhirPathCompiler(symbols).Compile("once()");
            var result = expression.Scalar(null!, new EvaluationContext());

            Assert.AreEqual(1, result);
        }

        /// <summary>
        /// Tests issue 1652 https://github.com/FirelyTeam/firely-net-sdk/issues/1652
        /// </summary>
        [TestMethod]
        public void ContextNestingLevelTest()
        {
            Coding c = new("http://nu.nl", "nl");
            var te = c.ToTypedElement(ModelInspector.Base);
            Assert.IsTrue(te.IsBoolean("system.endsWith(code)", true));
            Assert.IsTrue(te.IsBoolean("system.endsWith(%context.code)", true));
            Assert.IsTrue(te.IsBoolean("system.endsWith('nl')", true));
            Assert.IsTrue(te.IsBoolean("system.endsWith(code.toString())", true));
            Assert.IsTrue(te.IsBoolean("system.endsWith('banana')", false));
        }

        // #3760: quantities that are not equal should not all share one hash, or hash-based set functions
        // compare every quantity with every other one.
        [TestMethod]
        public void QuantityHashSplitsQuantitiesThatAreNotEqual()
        {
            var comparer = Hl7.FhirPath.Functions.EqualityOperators.TypedElementEqualityComparer;
            int hash(Hl7.Fhir.ElementModel.Types.Quantity q) => comparer.GetHashCode(ElementNode.ForPrimitive(q));
            int fhirHash(Quantity q) => comparer.GetHashCode(q.ToPocoNode());

            var hashes = Enumerable.Range(0, 100).Select(i => hash(new(i, "mg"))).Distinct().Count();
            hashes.Should().Be(100);
            hash(new(1, "kg")).Should().NotBe(hash(new(1, "m")));

            // Equal quantities still hash alike, also between a FHIR Quantity and a quantity literal
            hash(new(4m, "g")).Should().Be(hash(new(4.000m, "g")));
            hash(new(1m, "g")).Should().NotBe(hash(new(1.000000001m, "g")));
            fhirHash(new Quantity(4m, "g")).Should().Be(hash(new(4m, "g")));

            // .NET's own hash for the System type follows the same rule
            new Hl7.Fhir.ElementModel.Types.Quantity(1m, "g").GetHashCode()
                .Should().Be(new Hl7.Fhir.ElementModel.Types.Quantity(1.000m, "g").GetHashCode());
            Hl7.Fhir.ElementModel.Types.Quantity.ForCalendarDuration(1, "week").GetHashCode()
                .Should().Be(new Hl7.Fhir.ElementModel.Types.Quantity(1, "wk").GetHashCode());

            // FHIR Quantities with unit text only, or no unit, take other paths in the conversion
            fhirHash(new Quantity { Value = 1m, Unit = "year" }).Should().Be(hash(Hl7.Fhir.ElementModel.Types.Quantity.ForCalendarDuration(1, "year")));
            fhirHash(new Quantity { Value = 2m, Unit = "mg" }).Should().Be(fhirHash(new Quantity { Value = 2.0m, Unit = "mg" }));
            fhirHash(new Quantity { Value = 3m }).Should().Be(hash(new(3m)));
        }

        // #3760: a single malformed quantity (a value that is not a decimal, e.g. leniently parsed from "12.5")
        // must not make the hash throw; only comparing it with another comparable quantity may.
        [TestMethod]
        public void QuantityHashOfMalformedValueDoesNotThrow()
        {
            var provider = ModelInspector.Base;
            var malformed = ElementNode.Root(provider, "Quantity");
            malformed.Add(provider, "value", "12.5", "decimal");

            var comparer = Hl7.FhirPath.Functions.EqualityOperators.TypedElementEqualityComparer;
            Action act = () => comparer.GetHashCode(malformed);
            act.Should().NotThrow();
            new ITypedElement[] { malformed }.Distinct(comparer).Should().HaveCount(1);
        }

        // #3760: the same holds when code, unit or system is malformed (e.g. a number after a lenient parse)
        [TestMethod]
        [DataRow("code")]
        [DataRow("unit")]
        [DataRow("system")]
        [DataRow("poco code")]
        public void QuantityHashOfMalformedCodeUnitOrSystemDoesNotThrow(string malformedField)
        {
            var provider = ModelInspector.Base;
            ITypedElement quantity(params (string name, object value, string type)[] children)
            {
                var node = ElementNode.Root(provider, "Quantity");
                node.Add(provider, "value", 1m, "decimal");
                foreach (var (name, value, type) in children)
                    node.Add(provider, name, value, type);
                return node;
            }

            var comparer = Hl7.FhirPath.Functions.EqualityOperators.TypedElementEqualityComparer;
            ITypedElement valid = new Quantity(1m, "mg").ToPocoNode();
            var malformed = malformedField switch
            {
                "code" => quantity(("code", 5, "code")),
                "unit" => quantity(("unit", 5, "string")),
                "system" => quantity(("unit", "mg", "string"), ("system", 5, "uri")),
                _ => new Quantity { Value = 1m, CodeElement = new Code { JsonValue = 5 } }.ToPocoNode(),
            };

            Action act = () => comparer.GetHashCode(malformed);
            act.Should().NotThrow();
            new[] { malformed }.Distinct(comparer).Should().HaveCount(1);
            new[] { malformed, valid }.Distinct(comparer).Should().HaveCount(2);
        }

        // #3757: = and the ordering operators compare all digits; only ~ rounds, to the least precise operand.
        [TestMethod]
        [DataRow("0.000000001 = 0.000000004", false)]
        [DataRow("0.000000001 != 0.000000004", true)]
        [DataRow("0.000000001 < 0.000000002", true)]
        [DataRow("0.000000002 <= 0.000000001", false)]
        [DataRow("0.000000002 > 0.000000001", true)]
        [DataRow("0.000000001 >= 0.000000002", false)]
        [DataRow("0.000000001 = 0.00000000100", true)]
        [DataRow("1 = 1.000000001", false)]
        [DataRow("1 < 1.000000001", true)]
        [DataRow("1.0 / 3 * 3 = 1", false)]
        [DataRow("1.0 / 3 * 3 ~ 1", true)]
        [DataRow("0.000000001 ~ 0.000000004", false)]
        [DataRow("0.000000001 ~ 0.0000000012", true)]
        [DataRow("1 ~ 1.000000001", true)]
        [DataRow("0.000000001 'g' = 0.000000004 'g'", false)]
        [DataRow("0.000000001 'g' < 0.000000002 'g'", true)]
        [DataRow("0.000000002 'g' <= 0.000000001 'g'", false)]
        [DataRow("0.000000002 'g' > 0.000000001 'g'", true)]
        [DataRow("0.000000001 'g' >= 0.000000002 'g'", false)]
        [DataRow("0.000000001 'g' = 0.00000000100 'g'", true)]
        [DataRow("0.000000001 seconds = 0.000000004 's'", false)]
        [DataRow("0.000000001 seconds < 0.000000004 's'", true)]
        [DataRow("0.000000001 'g' ~ 0.000000004 'g'", false)]
        [DataRow("1 'g' ~ 1.000000001 'g'", true)]
        [DataRow("1 'g' ~ 1.01 'g'", true)]
        [DataRow("1.0 'g' ~ 1.1 'g'", true)]
        [DataRow("1.1 'g' ~ 1.2 'g'", false)]
        [DataRow("1 'g' !~ 1.01 'g'", false)]
        [DataRow("1 year ~ 1.01 'a'", true)]
        [DataRow("1 'g' ~ 1 'm'", false)]
        [DataRow("(0.000000001 | 0.000000004).count() = 2", true)]
        [DataRow("(0.000000001 | 0.00000000100).count() = 1", true)]
        [DataRow("(0.000000001 'g' | 0.000000004 'g').count() = 2", true)]
        [DataRow("(0.000000001 'g' | 0.00000000100 'g').count() = 1", true)]
        public void ComparesDecimalsAndQuantitiesAtFullPrecision(string expression, bool expected) =>
            ElementNode.ForPrimitive(true).Scalar(expression).Should().Be(expected);

        [TestMethod]
        [DataRow("$this = 1.400000001 'g'", false)]
        [DataRow("$this < 1.400000001 'g'", true)]
        [DataRow("$this ~ 1.400000001 'g'", true)]
        [DataRow("($this | 1.400000001 'g').count() = 2", true)]
        [DataRow("($this | 1.40 'g').count() = 1", true)]
        public void ComparesFhirQuantitiesAtFullPrecision(string expression, bool expected) =>
            new Quantity(1.4m, "g").ToPocoNode().Scalar(expression).Should().Be(expected);

        /// <summary>
        /// Tests issue https://github.com/FirelyTeam/firely-net-sdk/issues/2018
        /// </summary>
        [TestMethod]
        public void TestFhirPathRepeatsStringLiteral()
        {
            var nav = ElementNode.ForPrimitive("a");

            var result = nav.Select("repeat('teststring')");
            result.Should().ContainSingle(ite => ((string)ite.Value) == "teststring");
        }

        public static IEnumerable<object[]> EmptyStringValueTestcases() =>
            new[]{
                "startsWith('a')",
                "replace('a','b')",
                "toBoolean()",
                "toChars()",
            }.Select(e => new object[] { e, typeof(FhirString) });

        public static IEnumerable<object[]> EmptyDecimalValueTestcases() =>
            new[]{
                "round()",
                "toBoolean()"
            }.Select(e => new object[] { e, typeof(FhirDecimal) });

        public static IEnumerable<object[]> EmptyValueTestcases() => EmptyStringValueTestcases().Union(EmptyDecimalValueTestcases());

        [TestMethod]
        [DynamicData(nameof(EmptyValueTestcases))]
        public void AssertEmptyValueTestcases(string expression, Type data)
        {
            // Create a primitive with no value, just an extension
            var emptyPrimitive = (PrimitiveType)Activator.CreateInstance(data)!;
            emptyPrimitive.SetBoolExtension("http://nu.nl", true);
            var dummy = emptyPrimitive.ToTypedElement(ModelInspector.Base);

            // Run the expression. With the correct null prop, this should return empty.
            dummy.Select(expression).Should().BeEmpty();
        }
    }
}