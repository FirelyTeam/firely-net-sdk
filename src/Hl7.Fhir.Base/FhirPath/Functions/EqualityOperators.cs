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
using Hl7.FhirPath;
using Hl7.FhirPath.Expressions;
using System;
using System.Collections.Generic;
using System.Linq;
using IMetricService = Fhir.Metrics.IMetricService;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.FhirPath.Functions
{
    public static class EqualityOperators
    {
        public static bool? IsEqualTo(this IEnumerable<ITypedElement> left, IEnumerable<ITypedElement> right, bool compareNames = false) =>
            left.IsEqualTo(right, compareNames, metricService: null);

        // The overloads with a metricService use that UCUM service to compare quantities (see EvaluationContext.MetricService),
        // where null is the default service.
        internal static bool? IsEqualTo(this IEnumerable<ITypedElement> left, IEnumerable<ITypedElement> right, bool compareNames,
            IMetricService? metricService)
        {
            // If one or both of the arguments is an empty collection, a comparison operator will return an empty collection.
            // (though we might handle this more generally with the null-propagating functionality of the compiler
            // framework already.
            if (left is null || right is null) return null;

            var r = right.GetEnumerator();

            foreach (var l in left)
            {
                if (!r.MoveNext()) return false;        // number of children not the same
                var comparisonResult = l.IsEqualTo(r.Current, compareNames, metricService);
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
        public static bool? IsEqualTo(this ITypedElement left, ITypedElement right, bool compareNames = false) =>
            left.IsEqualTo(right, compareNames, metricService: null);

        internal static bool? IsEqualTo(this ITypedElement left, ITypedElement right, bool compareNames, IMetricService? metricService)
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
                return IsEqualTo(lAny, rAny, metricService);
            }
            else if (l == null && r == null)
            {
                // Compare complex types (extensions on primitives are not compared, but handled (=ignored) above
                var childrenL = left!.Children();
                var childrenR = right!.Children();

                return childrenL.IsEqualTo(childrenR, compareNames: true, metricService);    // NOTE: Assumes null will never be returned when any() children exist
            }
            else
            {
                // Else, we're comparing a complex (without a value) to a primitive which (probably) should return false
                return false;
            }
        }

        public static bool? IsEqualTo(P.Any? left, P.Any? right) => IsEqualTo(left, right, metricService: null);

        internal static bool? IsEqualTo(P.Any? left, P.Any? right, IMetricService? metricService)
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

            return left switch
            {
                P.Quantity quantity => quantity.IsEqualTo(right, metricService ?? P.Quantity.DefaultMetricService),
                P.ICqlEquatable cqle => cqle.IsEqualTo(right),
                _ => null
            };
        }

        // Converts a FHIR Quantity to a System.Quantity for = and ~, following the reference (Java) engine:
        // a quantity that has unit text but no code is only comparable to another such quantity with the
        // same unit text, so comparing it with a coded quantity, a quantity literal or a unitless quantity
        // gives empty (=) / false (~).
        private static P.Quantity? quantityForComparison(ITypedElement element, bool equivalence)
        {
            var quantity = element is PocoNode { Poco: Quantity q }
                ? q
#pragma warning disable CS0618 // Type or member is obsolete
                : element.ToPoco<Quantity>(ModelInspector.ForAssembly(typeof(Quantity).Assembly));
#pragma warning restore CS0618 // Type or member is obsolete

            if (quantity is null) return null;

            // ToFhirPathQuantity() also validates the quantity (value present, no comparator). The result remembers
            // whether it has unit text but no code, in which case it only equals another such quantity with the
            // same unit text (see P.Quantity.TryEquals).
            var fhirPathQuantity = quantity.ToFhirPathQuantity();

            // As in the Java engine: for =, code-less unit text is compared exactly, and only the singular
            // year/month matches the calendar duration literal (1 year); for ~, the text year(s)/month(s) is
            // the calendar duration, which is equivalent to the UCUM 'a' / 'mo' (calendarDurationAsUcum).
            if (!fhirPathQuantity.HasCode && quantity.System is null or P.Quantity.UCUM)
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
                    return P.Quantity.ForCalendarDuration(fhirPathQuantity.Value, calendarUnit);
            }

            return fhirPathQuantity;
        }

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

        public static bool IsEquivalentTo(this IEnumerable<ITypedElement> left, IEnumerable<ITypedElement> right, bool compareNames = false) =>
            left.IsEquivalentTo(right, compareNames, metricService: null);

        internal static bool IsEquivalentTo(this IEnumerable<ITypedElement> left, IEnumerable<ITypedElement> right, bool compareNames,
            IMetricService? metricService)
        {
            var r = right.ToList();
            int count = 0;

            foreach (var l in left)
            {
                count += 1;
                if (!r.Any(ri => l.IsEquivalentTo(ri, compareNames, metricService))) return false;
            }

            return count == r.Count;
        }


        public static bool IsEquivalentTo(this ITypedElement left, ITypedElement right, bool compareNames = false) =>
            left.IsEquivalentTo(right, compareNames, metricService: null);

        internal static bool IsEquivalentTo(this ITypedElement left, ITypedElement right, bool compareNames, IMetricService? metricService)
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
                return IsEquivalentTo(lAny, rAny, metricService);
            }
            else if (l == null && r == null)
            {
                // Compare complex types (extensions on primitives are not compared, but handled (=ignored) above
                var childrenL = left.Children();
                var childrenR = right.Children();

                return childrenL.IsEquivalentTo(childrenR, compareNames: true, metricService);    // NOTE: Assumes null will never be returned when any() children exist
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

        public static bool IsEquivalentTo(P.Any? left, P.Any? right) => IsEquivalentTo(left, right, metricService: null);

        internal static bool IsEquivalentTo(P.Any? left, P.Any? right, IMetricService? metricService)
        {
            if (left == null && right == null) return true;
            if (left == null || right == null) return false;

            // Try to convert both operands to a common type if they differ.
            // When that fails, the CompareTo function on each type will itself
            // report an error if they cannot handle that.
            // TODO: in the end the engine/compiler will handle this and report an overload resolution fail
            tryCoerce(ref left, ref right);

            return left switch
            {
                P.Quantity quantity => quantity.IsEquivalentTo(right, metricService ?? P.Quantity.DefaultMetricService),
                P.ICqlEquatable cqle => cqle.IsEquivalentTo(right),
                _ => false
            };
        }




        public static bool? Compare(P.Any? left, P.Any? right, string op) => Compare(left, right, op, metricService: null);

        internal static bool? Compare(P.Any? left, P.Any? right, string op, IMetricService? metricService)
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

            if (left is P.Quantity quantity)
                return interpret(quantity.CompareTo(right, metricService ?? P.Quantity.DefaultMetricService));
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

        public static int? CompareTo(P.Any left, P.Any right) => CompareTo(left, right, metricService: null);

        internal static int? CompareTo(P.Any left, P.Any right, IMetricService? metricService)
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

            if (left is P.Quantity quantity)
                return quantity.CompareTo(right, metricService ?? P.Quantity.DefaultMetricService);
            if (left is P.ICqlOrderable orderable) return orderable.CompareTo(right);

            // Now, only the non-comparables are left (coding, concept, boolean).
            // TODO: We should be able to retrieve the cql name of the type, not the
            // dotnet type somehow.
            throw new InvalidOperationException($"Values of type {left.GetType().Name} is not an ordered type and cannot be compared.");
        }

        public static readonly IEqualityComparer<ITypedElement> TypedElementEqualityComparer = new ValueProviderEqualityComparer();
        public static readonly IComparer<ITypedElement?> TypedElementComparer = new ValueProviderComparer();

        /// <summary>
        /// Gets the comparer that uses the given UCUM service to compare quantities, where null is the default service.
        /// </summary>
        /// <remarks>A comparer for another service is created per call, so the shared comparers do not carry state.</remarks>
        internal static IEqualityComparer<ITypedElement> GetTypedElementEqualityComparer(IMetricService? metricService) =>
            metricService is null ? TypedElementEqualityComparer : new ValueProviderEqualityComparer(metricService);

        /// <inheritdoc cref="GetTypedElementEqualityComparer"/>
        internal static IComparer<ITypedElement?> GetTypedElementComparer(IMetricService? metricService) =>
            metricService is null ? TypedElementComparer : new ValueProviderComparer(metricService);

        private class ValueProviderEqualityComparer(IMetricService? metricService = null) : IEqualityComparer<ITypedElement>
        {
            public bool Equals(ITypedElement? x, ITypedElement? y)
            {
                if (x is null && y is null) return true;
                if (x is null || y is null) return false;

                // TODO: this is not completely correct behaviour
                // The functions Union /Contains/Distinct etc that use
                // this equality should probably also be changed to use
                // 3-valued equality.
                return x.IsEqualTo(y, compareNames: false, metricService) == true;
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

        private class ValueProviderComparer(IMetricService? metricService = null) : IComparer<ITypedElement?>
        {
            public int Compare(ITypedElement? x, ITypedElement? y)
            {
                if (x is null && y is null) return 0;
                if (x is null) return -1;
                if (y is null) return 1;
                if (P.Any.TryConvert(x.Value, out var orderableX) && P.Any.TryConvert(y.Value, out var orderableY))
                {
                    if (x is OrderedNode opn && opn.Descending)
                        return -EqualityOperators.CompareTo(orderableX, orderableY, metricService) ?? 0;
                    return EqualityOperators.CompareTo(orderableX, orderableY, metricService) ?? 0;
                }
                return 0;
            }
        }
    }
}