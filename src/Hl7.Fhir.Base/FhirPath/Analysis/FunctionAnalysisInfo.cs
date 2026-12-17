/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using Hl7.FhirPath.Expressions;
using System;

namespace Hl7.FhirPath.Analysis;

/// <summary>
/// How the static analyzer determines the types of the result of a function.
/// </summary>
internal enum FunctionResultKind
{
    /// <summary>From the return types of the function's signatures.</summary>
    Signature,

    /// <summary>The result holds (some of) the items of the focus, e.g. <c>where()</c> or <c>first()</c>.</summary>
    Focus,

    /// <summary>The result holds the items of the focus and of the (single) argument, e.g. <c>union()</c>.</summary>
    FocusAndArgument,

    /// <summary>The result is what the (single) argument returns for each item of the focus, e.g. <c>select()</c>.</summary>
    Projection,

    /// <summary>The result is what the (single) argument returns for each item of the focus, and again for each
    /// item that returns, and so on (<c>repeat()</c>).</summary>
    RepeatedProjection,

    /// <summary>The result holds the items of the focus that are of the type given as the (single) argument,
    /// e.g. <c>ofType()</c>.</summary>
    OfType,
}

/// <summary>
/// What the static analyzer (<see cref="FhirPathAnalyzer"/>) needs to know about a function that its signatures in
/// the <see cref="SymbolTable"/> do not tell. Arguments of type <see cref="Invokee"/> in a signature are taken to be
/// evaluated for each item of the focus.
/// </summary>
internal sealed record FunctionAnalysisInfo
{
    public FunctionResultKind Result { get; init; }

    /// <summary>The result depends on the order of the items of the focus (e.g. <c>first()</c>), so it is
    /// meaningless on a collection without a defined order. The result itself does have a defined order.</summary>
    public bool OrderDependent { get; init; }

    /// <summary>The result has a defined order, whatever the order of the focus (e.g. <c>sort()</c>).</summary>
    public bool OrderedResult { get; init; }

    /// <summary>The result has no defined order (e.g. <c>children()</c>).</summary>
    public bool UnorderedResult { get; init; }

    /// <summary>The type the items of the focus must have, when the signatures accept more than the function
    /// supports (e.g. <c>toString()</c>, which takes any node, but only converts primitive values).</summary>
    public Type? FocusType { get; init; }
}
