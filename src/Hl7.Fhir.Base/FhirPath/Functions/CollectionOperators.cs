/* 
 * Copyright (c) 2015, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Model;
using Hl7.Fhir.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Hl7.FhirPath.Functions
{
    internal static class CollectionOperators
    {
        public static bool? BooleanEval(this IEnumerable<PocoNode> focus)
        {
            PocoNode[] enumerable = focus.ToArray();
            if (!enumerable.Any()) return null;

            if (enumerable.Length == 1 && enumerable.Single() is PrimitiveNode {Value: bool boolean})
            {
                return boolean;
            }

            // Otherwise, we have "some" content, which we'll consider "true"
            return true;
        }


        public static bool Not(this IEnumerable<PocoNode> focus)
            => focus.Count() > 1
            ? throw Error.InvalidOperation($"Operator {nameof(Not)} is not applicable for collections with more than one item.")
            : !focus.BooleanEval().Value;
        
        public static IEnumerable<PocoNode> DistinctUnion(this IEnumerable<PocoNode> a, IEnumerable<PocoNode> b)
            => a.Union<PocoNode>(b, EqualityOperators.TypedElementEqualityComparer);

        /// <summary>
        /// Returns the item at the given (0-based) index, or an empty collection when the index
        /// is out of range (including negative indices).
        /// </summary>
        public static IEnumerable<PocoNode> Item(this IEnumerable<PocoNode> focus, int index)
            => index < 0 ? [] : focus.Skip(index).Take(1);

        public static PocoNode Last(this IEnumerable<PocoNode> focus)
            => focus.Reverse().First();

        public static IEnumerable<PocoNode> Tail(this IEnumerable<PocoNode> focus)
            => focus.Skip(1);

        public static bool Contains(this IEnumerable<PocoNode> focus, PocoNode value)
            => focus.Contains(value, EqualityOperators.TypedElementEqualityComparer);
        
        public static IEnumerable<PocoNode> Distinct(this IEnumerable<PocoNode> focus)
            => focus.Distinct<PocoNode>(EqualityOperators.TypedElementEqualityComparer);

        public static bool IsDistinct(this IEnumerable<PocoNode> focus)
            => focus.Distinct(EqualityOperators.TypedElementEqualityComparer).Count() == focus.Count();

        public static bool SubsetOf(this IEnumerable<PocoNode> focus, IEnumerable<PocoNode> other)
            => focus.All(fitem => other.Contains(fitem));
        
        public static IEnumerable<PocoNode> Intersect(this IEnumerable<PocoNode> focus, IEnumerable<PocoNode> other)
            => focus.Intersect<PocoNode>(other, EqualityOperators.TypedElementEqualityComparer);

        public static IEnumerable<PocoNode> Exclude(this IEnumerable<PocoNode> focus, IEnumerable<PocoNode> other)
            => focus.Where(f => !other.Contains(f));

        public static int IndexOf(this IEnumerable<PocoNode> focus, PocoNode item, int start = 0)
        {
            var typedElements = focus as PocoNode[] ?? focus.ToArray();
            for (int i = start; i < typedElements.Length; i++)
            {
                if (EqualityOperators.TypedElementEqualityComparer.Equals(typedElements[i], item))
                {
                    return i;
                }
            }
            return -1;
        }

        public static int LastIndexOf(this IEnumerable<PocoNode> focus, PocoNode item, int to = -1)
        {
            var typedElements = focus as PocoNode[] ?? focus.ToArray();
            to = to < 0 ? typedElements.Count() - 1 : to;
            for (int i = to; i >= 0; i--)
            {
                if (EqualityOperators.TypedElementEqualityComparer.Equals(typedElements[i], item))
                {
                    return i;
                }
            }
            return -1;
        }
        

        public static IEnumerable<PocoNode> Navigate(this IEnumerable<PocoNode> elements, string name)
            => elements.SelectMany(e => e.Navigate(name));

        public static IEnumerable<PocoNode> Navigate(this PocoNode element, string name)
        {
            if (char.IsUpper(name[0]))
            {
                // If we are at a resource, we should match a path that is possibly not rooted in the resource
                // (e.g. doing "name.family" on a Patient is equivalent to "Patient.name.family")   
                if(element.Is(name))
                {
                    return new List<PocoNode>() { element };
                }
            }

            // Handle .value property on FHIR primitives to access the actual primitive value
            if (name == "value" && element is PrimitiveNode primitiveNode)
            {
                // Return the primitive value as a FhirPath system type
                if (primitiveNode.Value is not null)
                {
                    return new[] { PocoNode.ForAnyPrimitive(primitiveNode.Value) };
                }
                return Enumerable.Empty<PocoNode>();
            }

            return element.Child(name) ?? Enumerable.Empty<PocoNode>();
        }

        public static string FpJoin(this IEnumerable<PocoNode> collection, string separator = null)
        {
            // Skip primitives without a value (e.g. one with only extensions), as the Java reference engine does.
            var values = collection.Where(n => n is not PrimitiveNode { Value: null }).Select(n => n.GetValue()).ToList();

            // If no item has a value, the result is empty
            if (values.Count == 0)
                return null;

            // Only join string values. A complex item has no value either, but it is not a string.
            if (!values.All(v => v is string))
                throw Error.InvalidOperation("Join function can only be performed on string collections.");

            return string.Join(separator, values);
        }
    }
}
