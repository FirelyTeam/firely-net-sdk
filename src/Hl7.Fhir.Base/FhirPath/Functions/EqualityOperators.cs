/* 
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Model;
using Hl7.Fhir.Utility;
using Hl7.FhirPath;
using Hl7.FhirPath.Expressions;
using System;
using System.Collections.Generic;
using System.Linq;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.FhirPath.Functions
{
    public static class EqualityOperators
    {
        public static bool? IsEqualTo(this IEnumerable<ITypedElement> left, IEnumerable<ITypedElement> right, bool compareNames = false)
        {
            // If one or both of the arguments is an empty collection, a comparison operator will return an empty collection.
            // (though we might handle this more generally with the null-propagating functionality of the compiler
            // framework already.
            if (left is null || right is null) return null;

            var r = right.GetEnumerator();

            foreach (var l in left)
            {
                if (!r.MoveNext()) return false;        // number of children not the same
                var comparisonResult = l.IsEqualTo(r.Current, compareNames);
                if (comparisonResult == false) return false;
                if (comparisonResult == null) return null;
            }

            if (r.MoveNext())
                return false;   // number of children not the same
            else
                return true;
        }

        // Note that the Equals as defined by FhirPath/CQL only returns empty when one or both of the arguments
        // are empty. Otherwise, it will return either false or true. Uncomparable values (i.e. datetimes
        // with incompatible precisions) are mapped to false, as are arguments of different types.
        // This function is different from the one in the TypedElementExtensions, as that one does a structural
        // comparison of the elements, while this one does a comparison on equivalence rules from the FhirPath spec,
        // which differ considerably (e.g. names are not compared, FHIR Quantity is compared to System.Quantity,
        // there are specified coercions, etc.)
        public static bool? IsEqualTo(this ITypedElement left, ITypedElement right, bool compareNames = false)
        {
            // If one or both of the arguments is an empty collection, a comparison operator will return an empty collection.
            // (though we might handle this more generally with the null-propagating functionality of the compiler
            // framework already.
            if (left is null || right is null) return null;

            // TODO: Merge with ElementNodeComparator.IsEqualTo

            if (compareNames && (left.Name != right.Name)) return false;

            var l = left.Value;
            var r = right.Value;

            // TODO: this is actually a cast with knowledge of FHIR->System mappings, we don't want that here anymore
            // Convert quantities
            if (left.InstanceType == "Quantity" && l == null)
                l = quantityForComparison(left, equivalence: false);
            if (right.InstanceType == "Quantity" && r == null)
                r = quantityForComparison(right, equivalence: false);

            // Compare primitives (or extended primitives)
            if (l != null && r != null && P.Any.TryConvert(l, out var lAny) && P.Any.TryConvert(r, out var rAny))
            {
                return IsEqualTo(lAny, rAny);
            }
            else if (l == null && r == null)
            {
                // Compare complex types (extensions on primitives are not compared, but handled (=ignored) above
                var childrenL = left!.Children();
                var childrenR = right!.Children();

                return childrenL.IsEqualTo(childrenR, compareNames: true);    // NOTE: Assumes null will never be returned when any() children exist
            }
            else
            {
                // Else, we're comparing a complex (without a value) to a primitive which (probably) should return false
                return false;
            }
        }

        public static bool? IsEqualTo(P.Any? left, P.Any? right)
        {
            // If one or both of the arguments is an empty collection, a comparison operator will return an empty collection.
            // (though we might handle this more generally with the null-propagating functionality of the compiler
            // framework already.
            if (left == null || right == null) return null;

            // Try to convert both operands to a common type if they differ.
            // When that fails, the CompareTo function on each type will itself
            // report an error if they cannot handle that.
            // TODO: in the end the engine/compiler will handle this and report an overload resolution fail
            tryCoerce(ref left, ref right);

            return left is P.ICqlEquatable cqle ? cqle.IsEqualTo(right) : null;
        }

        // Converts a FHIR Quantity to a System.Quantity for = and ~, following the reference (Java) engine:
        // a quantity that has unit text but no code is only comparable to another such quantity with the
        // same unit text. Its unit is given a prefix that no UCUM code or FHIRPath unit can have, so it never
        // matches a coded quantity, a quantity literal or a unitless quantity, and those comparisons give
        // empty (=) / false (~). The prefixed unit is internal to this comparison and never surfaces.
        private static P.Quantity? quantityForComparison(ITypedElement element, bool equivalence)
        {
            var quantity = element is PocoNode { Poco: Quantity q }
                ? q
#pragma warning disable CS0618 // Type or member is obsolete
                : element.ToPoco<Quantity>(ModelInspector.ForAssembly(typeof(Quantity).Assembly));
#pragma warning restore CS0618 // Type or member is obsolete

            if (quantity is null) return null;

            // ToSystemQuantity() also validates the quantity (value present, no comparator).
            var systemQuantity = quantity.ToSystemQuantity();

            if (!string.IsNullOrEmpty(quantity.Code) || string.IsNullOrEmpty(quantity.Unit))
                return systemQuantity;

            // As in the Java engine: for =, code-less unit text is compared exactly, and only the singular
            // year/month matches the calendar duration literal (1 year); for ~, the text year(s)/month(s) is
            // the calendar duration, which is equivalent to the UCUM 'a' / 'mo' (calendarDurationAsUcum).
            if (quantity.System is null or P.Quantity.UCUM)
            {
                var calendarUnit = quantity.Unit switch
                {
                    "year" => "year",
                    "month" => "month",
                    "years" when equivalence => "year",
                    "months" when equivalence => "month",
                    _ => null
                };

                if (calendarUnit is not null)
                    return P.Quantity.ForCalendarDuration(systemQuantity.Value, calendarUnit);
            }

            return new P.Quantity(systemQuantity.Value, UNIT_TEXT_ONLY_PREFIX + quantity.Unit);
        }

        private const string UNIT_TEXT_ONLY_PREFIX = "\u0000unit-text:";

        private static bool tryCoerce(ref P.Any left, ref P.Any right)
        {
            left = upcastOne(left, right);
            right = upcastOne(right, left);

            return left.GetType() == right.GetType();

            static P.Any upcastOne(P.Any value, P.Any other) =>
                value switch
                {
                    P.Integer integer when other is P.Long => (P.Long)integer,
                    P.Integer integer when other is P.Decimal => (P.Decimal)integer,
                    P.Integer integer when other is P.Quantity => (P.Quantity)integer,
                    P.Long @long when other is P.Decimal => (P.Decimal)@long,
                    P.Long @long when other is P.Quantity => (P.Quantity)@long,
                    P.Decimal @decimal when other is P.Quantity => (P.Quantity)@decimal,
                    P.Date date when other is P.DateTime => (P.DateTime)date,
                    _ => value
                };
        }

        public static bool IsEquivalentTo(this IEnumerable<ITypedElement> left, IEnumerable<ITypedElement> right, bool compareNames = false)
        {
            var r = right.ToList();
            int count = 0;

            foreach (var l in left)
            {
                count += 1;
                if (!r.Any(ri => l.IsEquivalentTo(ri, compareNames))) return false;
            }

            return count == r.Count;
        }


        public static bool IsEquivalentTo(this ITypedElement left, ITypedElement right, bool compareNames = false)
        {
            // Note that because of this behaviour, we should switch off null-propagating behaviour of IsEquivalent to
            if (left is null && right is null) return true;
            if (left is null || right is null) return false;

            if (compareNames && !namesAreEquivalent(left, right)) return false;

            var l = left.Value;
            var r = right.Value;

            // TODO: this is actually a cast with knowledge of FHIR->System mappings, we don't want that here anymore
            // Convert quantities
            if (left.InstanceType == "Quantity" && l == null)
                l = quantityForComparison(left, equivalence: true);
            if (right.InstanceType == "Quantity" && r == null)
                r = quantityForComparison(right, equivalence: true);

            // Compare primitives (or extended primitives)
            if (l != null && r != null && P.Any.TryConvert(l, out var lAny) && P.Any.TryConvert(r, out var rAny))
            {
                return IsEquivalentTo(lAny, rAny);
            }
            else if (l == null && r == null)
            {
                // Compare complex types (extensions on primitives are not compared, but handled (=ignored) above
                var childrenL = left.Children();
                var childrenR = right.Children();

                return childrenL.IsEquivalentTo(childrenR, compareNames: true);    // NOTE: Assumes null will never be returned when any() children exist
            }
            else
            {
                // Else, we're comparing a complex (without a value) to a primitive which (probably) should return false
                return false;
            }

            static bool namesAreEquivalent(ITypedElement le, ITypedElement ri)
            {
                if (le.Name == "id" && ri.Name == "id") return true;      // IN FHIR: don't compare 'id' elements for equivalence
                if (le.Name != ri.Name) return false;

                return true;
            }
        }

        public static bool IsEquivalentTo(P.Any? left, P.Any? right)
        {
            if (left == null && right == null) return true;
            if (left == null || right == null) return false;

            // Try to convert both operands to a common type if they differ.
            // When that fails, the CompareTo function on each type will itself
            // report an error if they cannot handle that.
            // TODO: in the end the engine/compiler will handle this and report an overload resolution fail
            tryCoerce(ref left, ref right);

            return left is P.ICqlEquatable cqle && cqle.IsEquivalentTo(right);
        }




        public static bool? Compare(P.Any? left, P.Any? right, string op)
        {
            // If one or both of the arguments is an empty collection, a comparison operator will return an empty collection.
            // (though we might handle this more generally with the null-propagating functionality of the compiler
            // framework already.
            if (left == null || right == null) return null;

            // Try to convert both operands to a common type if they differ.
            // When that fails, the CompareTo function on each type will itself
            // report an error if they cannot handle that.
            // TODO: in the end the engine/compiler will handle this and report an overload resolution fail
            tryCoerce(ref left, ref right);

            if (left is P.ICqlOrderable orderable) return interpret(orderable.CompareTo(right));

            // Now, only the non-comparables are left (coding, concept, boolean).
            // TODO: We should be able to retrieve the cql name of the type, not the
            // dotnet type somehow.
            throw new InvalidOperationException($"Values of type {left.GetType().Name} is not an ordered type and cannot be compared.");

            bool? interpret(int? compareResult)
            {
                if (compareResult is null) return null;

                return op switch
                {
                    "<" => compareResult < 0,
                    "<=" => compareResult <= 0,
                    "=" => compareResult == 0,
                    ">" => compareResult > 0,
                    ">=" => compareResult >= 0,
                    _ => throw new ArgumentException($"Unknown comparison op '{op}'", nameof(op))
                };
            }
        }

        public static int? CompareTo(P.Any left, P.Any right)
        {
            // If one or both of the arguments is an empty collection, a comparison operator will return an empty collection.
            // (though we might handle this more generally with the null-propagating functionality of the compiler
            // framework already.
            if (left == null || right == null) return null;

            // Try to convert both operands to a common type if they differ.
            // When that fails, the CompareTo function on each type will itself
            // report an error if they cannot handle that.
            // TODO: in the end the engine/compiler will handle this and report an overload resolution fail
            tryCoerce(ref left, ref right);

            if (left is P.ICqlOrderable orderable) return orderable.CompareTo(right);

            // Now, only the non-comparables are left (coding, concept, boolean).
            // TODO: We should be able to retrieve the cql name of the type, not the
            // dotnet type somehow.
            throw new InvalidOperationException($"Values of type {left.GetType().Name} is not an ordered type and cannot be compared.");
        }

        public static readonly IEqualityComparer<ITypedElement> TypedElementEqualityComparer = new ValueProviderEqualityComparer();
        public static readonly IComparer<ITypedElement?> TypedElementComparer = new ValueProviderComparer();

        /// <summary>
        /// The comparer used by the FHIRPath sort() function. Unlike <see cref="TypedElementComparer"/>, it follows
        /// the sort() rules of the FHIRPath specification: empty keys are lower than all values (but go last for a
        /// <c>desc</c> key), and values that have no ordering are an error.
        /// </summary>
        internal static readonly IComparer<ITypedElement?> SortKeyComparer = new SortComparer();

        private class ValueProviderEqualityComparer : IEqualityComparer<ITypedElement>
        {
            public bool Equals(ITypedElement? x, ITypedElement? y)
            {
                if (x is null && y is null) return true;
                if (x is null || y is null) return false;

                // TODO: this is not completely correct behaviour
                // The functions Union /Contains/Distinct etc that use
                // this equality should probably also be changed to use
                // 3-valued equality.
                return x.IsEqualTo(y) == true;
            }

            public int GetHashCode(ITypedElement element)
            {
                // Quantities that are equal under FHIRPath rules can differ structurally (e.g. unit text
                // vs. code, or a different system), so they cannot be hashed on their children. Hash
                // them all alike and let Equals() decide. Quantities that cannot be converted (no value, or a
                // comparator) keep the structural hash, so they are not compared to every other quantity.
                // Quantity literals (System.Quantity) share the bucket, since they can equal a FHIR Quantity.
                if (element.Value is P.Quantity ||
                    (element.InstanceType == "Quantity" && element.Value is null && isComparableQuantity(element)))
                    return QUANTITY_HASH;

                var result = element.Value != null ? element.Value.GetHashCode() : 0;

                if (element is ITypedElement element1)
                {
                    var childnames = string.Concat(element1.Children().Select(c => c.Name));
                    if (!string.IsNullOrEmpty(childnames))
                        result ^= childnames.GetHashCode();
                }

                return result;
            }

            private static readonly int QUANTITY_HASH = "Quantity".GetHashCode();

            // A value element can be present with only extensions (e.g. data-absent-reason), so check its value.
            private static bool isComparableQuantity(ITypedElement element) =>
                element.Children("value").FirstOrDefault()?.Value is not null &&
                !element.Children("comparator").Any();
        }

        private class ValueProviderComparer : IComparer<ITypedElement?>
        {
            public int Compare(ITypedElement? x, ITypedElement? y)
            {
                if (x is null && y is null) return 0;
                if (x is null) return -1;
                if (y is null) return 1;
                if (P.Any.TryConvert(x.Value, out var orderableX) && P.Any.TryConvert(y.Value, out var orderableY))
                {
                    if (x is OrderedNode opn && opn.Descending)
                        return -EqualityOperators.CompareTo(orderableX, orderableY) ?? 0;
                    return EqualityOperators.CompareTo(orderableX, orderableY) ?? 0;
                }
                return 0;
            }
        }

        private class SortComparer : IComparer<ITypedElement?>
        {
            public int Compare(ITypedElement? x, ITypedElement? y)
            {
                // A primitive or Quantity without a value (e.g. one with only an extension) counts as empty.
                if (hasNoValue(x)) x = null;
                if (hasNoValue(y)) y = null;

                if (x is null && y is null) return 0;
                // An empty key is lower than all values, so it sorts first, except for a desc key, which puts it last.
                // Only the non-empty side carries the direction.
                if (x is null) return ensureOrderable(y!) is OrderedNode { EmptyLast: true } ? 1 : -1;
                if (y is null) return ensureOrderable(x!) is OrderedNode { EmptyLast: true } ? -1 : 1;

                var orderableX = toOrderable(x!);
                var orderableY = toOrderable(y!);
                // Values that cannot be compared exactly (e.g. dates with different precision, quantities with
                // incompatible units) are treated as equal.
                var result = EqualityOperators.CompareTo(orderableX, orderableY) ?? 0;
                return x is OrderedNode { Descending: true } ? -result : result;
            }

            private static bool hasNoValue(ITypedElement? value) =>
                value is PrimitiveNode { Value: null } or PocoNode { Poco: Quantity { Value: null } };

            private static ITypedElement ensureOrderable(ITypedElement value)
            {
                toOrderable(value);
                return value;
            }

            // Values that have no ordering (e.g. a CodeableConcept) cannot be sorted, which the spec defines as an error.
            private static P.Any toOrderable(ITypedElement value) => value switch
            {
                _ when P.Any.TryConvert(value.Value, out var orderable) && orderable is P.ICqlOrderable => orderable,
                PocoNode { Poco: Quantity { Comparator: { } comparator } } => throw new InvalidOperationException(
                    $"A Quantity with a comparator ('{comparator.GetLiteral()}') cannot be sorted, as it has no exact value."),
                _ => throw new InvalidOperationException($"Values of type '{value.InstanceType}' cannot be sorted, as they are not an ordered type.")
            };
        }
    }
}