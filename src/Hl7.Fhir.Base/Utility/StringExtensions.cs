/* 
 * Copyright (c) 2014, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Hl7.Fhir.Utility
{
    public static class StringExtensions
    {
        public static string Shorten(this string me, int maxLength)
        {
            if (me.Length < maxLength) return me;
            return me.Substring(0, maxLength - 3) + "...";
        }

        public static string RemovePrefix(this string instance, string prefix)
        {
            if (instance == null) return null;
            if (prefix == null) return instance;

            if (instance.StartsWith(prefix))
                return instance.Remove(0, prefix.Length);
            else
                return instance;
        }

        public static string Prepend(this string me, string prefix)
        {
            if (me == null) return "";

            return prefix + me;
        }

        public static string FormatWith(this string format, params object[] args)
        {
            if (format == null)
                throw new ArgumentNullException("format");

            return string.Format(format, args);
        }

        public static string FormatWith(this string format, IFormatProvider provider, params object[] args)
        {
            if (format == null)
                throw new ArgumentNullException("format");

            return string.Format(provider, format, args);
        }


        public static string Capitalize(this string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;

            // Return char and concat substring.
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        public static string Uncapitalize(this string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;

            // Return char and concat substring.
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        internal static string[] SplitNotInQuotes(this string value, char separator)
        {
            var parts = Regex.Split(value, separator + "(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)")
                                .Select(s => s.Trim());

            return parts.ToArray<string>();
        }

        internal static string[] SplitNotEscaped(this string value, char separator)
        {
            String word = String.Empty;
            List<String> result = new List<string>();
            bool seenEscape = false;

            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '\\')
                {
                    seenEscape = true;
                    continue;
                }

                if (value[i] == separator && !seenEscape)
                {
                    result.Add(word);
                    word = String.Empty;
                    continue;
                }

                if (seenEscape)
                {
                    word += '\\';
                    seenEscape = false;
                }

                word += value[i];
            }

            result.Add(word);

            return result.ToArray<string>();
        }

        public static Tuple<string, string> SplitLeft(this string text, char separator)
        {
            var pos = text.IndexOf(separator);

            if (pos == -1)
                return Tuple.Create(text, (string)null);     // Nothing to split
            else
            {
                var key = text.Substring(0, pos);
                var value = text.Substring(pos + 1);

                return Tuple.Create(key, value);
            }
        }

        /// <summary>
        /// See if text matches prefix, where the prefix can be either a
        /// string, or string ending in '*'. In the latter case a prefix match
        /// is done, otherwise the full strings are compared.
        /// </summary>
        /// <param name="text"></param>
        /// <param name="prefix"></param>
        /// <returns></returns>
        /// <remarks>An empty <paramref name="prefix"/> only matches an empty <paramref name="text"/>.
        /// The "match everything" behaviour for a missing prefix lives on the <c>string</c> overload,
        /// which treats a <c>null</c> prefix as "no filter".</remarks>
        public static bool MatchesPrefix(this ReadOnlySpan<char> text, ReadOnlySpan<char> prefix)
        {
            ReadOnlySpan<char> asterix = "*".AsSpan();
            bool wildcard = prefix.EndsWith(asterix); //used for value[x] elements
            if (wildcard) prefix = prefix.TrimEnd(asterix);

            if (!text.StartsWith(prefix)) return false;

            // A wildcard prefix matches any longer text, otherwise the strings must be the same length.
            return text.Length == prefix.Length || wildcard;
        }

        /// <summary>
        /// See if text matches prefix, where the prefix can be either a
        /// string, or string ending in '*'. In the latter case a prefix match
        /// is done, otherwise the full strings are compared.
        /// </summary>
        /// <param name="text"></param>
        /// <param name="prefix">When <c>null</c>, acts as "no filter" and matches any <paramref name="text"/>.</param>
        /// <returns></returns>
        public static bool MatchesPrefix(this string text, string prefix)
        {
            // A null prefix means "no filter": callers like DomNode.Children(name = null) rely on this.
            return prefix is null || text.AsSpan().MatchesPrefix(prefix.AsSpan());
        }

        public static string EnsureEndsWith(this string original, string toEndWith)
        {
            original = original ?? string.Empty;
            return original + (original.EndsWith(toEndWith) ? string.Empty : toEndWith);
        }
    }
}
