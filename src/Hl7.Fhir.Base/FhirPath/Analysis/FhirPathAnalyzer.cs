/*
 * Copyright (c) 2026, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using Hl7.Fhir.Introspection;
using Hl7.Fhir.Language;
using Hl7.Fhir.FhirPath;
using Hl7.Fhir.Model;
using Hl7.FhirPath.Expressions;
using System;
using System.Collections.Generic;
using System.Linq;
using FhirQuantity = Hl7.Fhir.Model.Quantity;
using P = Hl7.Fhir.ElementModel.Types;

namespace Hl7.FhirPath.Analysis;

/// <summary>
/// Statically checks a FHIRPath expression against the FHIR model, and reports the semantic errors defined by the
/// FHIRPath specification: paths to elements that do not exist, type-suffixed names of choice elements, type names
/// the focus can never be, functions used on (or with arguments of) types they never accept, and (optionally)
/// order-dependent functions used on unordered collections.
/// </summary>
/// <remarks>
/// <para>The analyzer computes, for each part of the expression, the set of types its items can have. An error is
/// reported only when that set is known and not empty, and none of its types allow the operation. Anything the
/// analyzer cannot determine (an unknown variable, an abstract type such as <c>Resource</c>, an unknown function) is
/// treated as "could be anything", which never leads to an error. An empty set means the code can never be reached
/// (e.g. after <c>ofType()</c> with a type the focus cannot have), and does not lead to errors either.</para>
/// <para>Type tests ('is' operator or <c>is()</c> function) on <c>$this</c> narrow the possible types of
/// <c>$this</c> in the operand that the logical operator guards: <c>A implies B</c>, <c>A and B</c> and
/// <c>iif(A, B, ...)</c> check B assuming A is true, <c>A or B</c> and <c>iif(A, ..., B)</c> assuming A is false.</para>
/// <para>What the functions and operators accept and return is taken from the signatures in the
/// <see cref="SymbolTable"/> the expressions will be compiled with, so the analyzer reports what that engine
/// cannot evaluate, including calls to functions it does not have.</para>
/// <para>Analysis is separate from compilation: <see cref="FhirPathCompiler.Compile(string)"/> does not run it.</para>
/// </remarks>
public sealed class FhirPathAnalyzer
{
    private readonly ModelInspector _inspector;
    private readonly SymbolTable _symbols;

    /// <summary>
    /// Creates an analyzer that checks expressions against the FHIR model described by the given inspector
    /// (e.g. <c>ModelInfo.ModelInspector</c> for a FHIR release), and against the functions in the given symbol
    /// table (by default, <see cref="FhirPathCompiler.DefaultSymbolTable"/> with the FHIR-specific functions).
    /// </summary>
    public FhirPathAnalyzer(ModelInspector inspector, SymbolTable? symbols = null)
    {
        _inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));

        // A private scope on top of the default table, so the shared table itself is left unchanged.
        _symbols = symbols ?? new SymbolTable(FhirPathCompiler.DefaultSymbolTable).AddFhirExtensions();
    }

    /// <summary>
    /// Parses and analyzes an expression.
    /// </summary>
    /// <exception cref="FormatException">The expression is not syntactically valid.</exception>
    /// <exception cref="ArgumentException">The context contains a type name that is not a known FHIR or System type.</exception>
    public FhirPathAnalysisResult Analyze(string expression, FhirPathAnalysisContext? context = null) =>
        Analyze(new FhirPathCompiler().Parse(expression), context);

    /// <summary>
    /// Analyzes a parsed expression.
    /// </summary>
    /// <exception cref="ArgumentException">The context contains a type name that is not a known FHIR or System type.</exception>
    public FhirPathAnalysisResult Analyze(Expression expression, FhirPathAnalysisContext? context = null)
    {
        if (expression is null) throw new ArgumentNullException(nameof(expression));
        context ??= new FhirPathAnalysisContext();

        var walker = new Walker(this, context);
        var result = walker.Run(expression);
        return new FhirPathAnalysisResult(walker.Diagnostics, result.Types?.Select(t => t.ToString()).ToList());
    }

    #region Types

    /// <summary>
    /// A type an item can have: a FHIR type (with its class mapping) or a FHIRPath System type.
    /// </summary>
    internal sealed record AType(string Name, ClassMapping? Mapping)
    {
        public bool IsSystem => Mapping is null;
        public override string ToString() => IsSystem ? "System." + Name : Name;
    }

    /// <summary>
    /// The set of types the items of a collection can have (<c>null</c> if unknown), and whether the collection
    /// has a defined order.
    /// </summary>
    internal sealed class TypeSet
    {
        public static readonly TypeSet Unknown = new(null);
        public static readonly TypeSet Empty = new([]);

        public TypeSet(IEnumerable<AType>? types, bool unordered = false)
        {
            Types = types is null ? null : new HashSet<AType>(types);
            Unordered = unordered;
        }

        public HashSet<AType>? Types { get; }
        public bool Unordered { get; }
        public bool IsKnown => Types is not null;

        /// <summary>The set is known and not empty: only then can an operation on it be an error.</summary>
        public bool IsCheckable => Types is { Count: > 0 };

        public TypeSet AsUnordered(bool unordered) => unordered == Unordered ? this : new(Types, unordered);

        public static TypeSet Union(TypeSet a, TypeSet b) =>
            a.Types is null || b.Types is null
                ? Unknown.AsUnordered(a.Unordered || b.Unordered)
                : new(a.Types.Concat(b.Types), a.Unordered || b.Unordered);

        public static TypeSet Intersect(TypeSet a, TypeSet b) =>
            a.Types is null ? b : b.Types is null ? a : new(a.Types.Where(b.Types.Contains));

        public override string ToString() =>
            Types is null ? "(unknown)" : Types.Count == 0 ? "(none)" : string.Join(" | ", Types.Select(t => t.ToString()).OrderBy(n => n));
    }

    private static AType systemType(TypeSpecifier type) => new(type.Name, null);

    /// <summary>
    /// The type of a class mapping. A code with a required binding (<c>Code&lt;T&gt;</c>) has a mapping named after
    /// its enum, but is of FHIR type <c>code</c>. The value of a FHIR primitive is mapped to a System type.
    /// </summary>
    private static AType fromMapping(ClassMapping mapping) =>
        systemTypeOf(mapping.NativeType) is { } system && system != TypeSpecifier.Any
            ? systemType(system)
            : new(mapping.IsCodeOfT ? "code" : mapping.Name, mapping);

    private static readonly AType SYSTEM_INTEGER = systemType(TypeSpecifier.Integer);

    /// <summary>
    /// The System type a .NET type represents in the engine (e.g. <c>string</c> or <c>P.String</c> for
    /// <c>System.String</c>, <c>object</c> or <c>P.Any</c> for <c>System.Any</c>), or <c>null</c> if it does not
    /// represent one (e.g. a FHIR type, or a collection).
    /// </summary>
    private static TypeSpecifier? systemTypeOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (typeof(P.Any).IsAssignableFrom(type))
            return type == typeof(P.Any) ? TypeSpecifier.Any : TypeSpecifier.AllTypes.FirstOrDefault(t => t.Name == type.Name);

        var result = TypeSpecifier.ForNativeType(type);
        return result.Namespace == TypeSpecifier.SYSTEM_NAMESPACE ? result : null;
    }

    /// <summary>
    /// The System type the engine converts items of a type to when a function needs a System value (e.g. the
    /// value of a FHIR primitive, or a System Quantity for a FHIR Quantity). Returns <c>null</c> if it cannot do so
    /// (e.g. for a HumanName), and <see cref="TypeSpecifier.Any"/> if this cannot be determined (abstract types).
    /// </summary>
    private static TypeSpecifier? systemEquivalent(AType type)
    {
        if (type.IsSystem) return TypeSpecifier.GetByName(type.Name);

        var mapping = type.Mapping!;
        if (!isConcrete(mapping)) return TypeSpecifier.Any;
        if (mapping.PrimitiveValueProperty is { } value) return value.FhirType.Select(systemTypeOf).FirstOrDefault();
        if (typeof(FhirQuantity).IsAssignableFrom(mapping.NativeType)) return TypeSpecifier.Quantity;   // as in Typecasts
        return null;
    }

    /// <summary>
    /// Resolves a (possibly qualified) type name: unqualified names are resolved as FHIR types first, then
    /// as System types. Returns <c>null</c> if the name is not a known type.
    /// </summary>
    internal AType? ResolveType(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;

        if (name.StartsWith("System.", StringComparison.Ordinal))
            return resolveSystem(name.Substring("System.".Length));
        if (name.StartsWith("FHIR.", StringComparison.Ordinal))
            return resolveFhir(name.Substring("FHIR.".Length));

        return resolveFhir(name) ?? resolveSystem(name);

        AType? resolveSystem(string n) => TypeSpecifier.AllTypes.FirstOrDefault(t => t.Name == n) is { } t ? systemType(t) : null;
        // Type names are case-sensitive (the inspector's lookup is not): 'String' is not the FHIR type 'string'.
        AType? resolveFhir(string n) => _inspector.FindClassMapping(n) is { } cm && cm.Name == n ? fromMapping(cm) : null;
    }

    internal TypeSet ResolveTypes(IReadOnlyCollection<string>? names, string argumentName)
    {
        if (names is null) return TypeSet.Unknown;

        var types = new List<AType>();
        foreach (var name in names)
            types.Add(ResolveType(name) ?? throw new ArgumentException($"'{name}' is not a known FHIR or System type", argumentName));

        return new TypeSet(types);
    }

    /// <summary>
    /// Whether a FHIR type has a statically known set of elements. Abstract types (Resource, Element, DataType, ...)
    /// stand for any of their subtypes, and dynamic (custom) types are not known statically.
    /// </summary>
    private static bool isConcrete(ClassMapping cm) => !cm.NativeType.IsAbstract && !cm.IsCustomMapping;

    /// <summary>
    /// Whether an item of type <paramref name="type"/> is (or may be) of type <paramref name="target"/>. Returns
    /// <c>null</c> when this cannot be determined.
    /// </summary>
    private static bool? isOfType(AType type, AType target)
    {
        if (type.IsSystem || target.IsSystem)
            return type.IsSystem && target.IsSystem ? type.Name == target.Name || target.Name == TypeSpecifier.Any.Name : null;

        var source = type.Mapping!;
        var targetMapping = target.Mapping!;

        if (type.Name == target.Name || targetMapping.NativeType.IsAssignableFrom(source.NativeType))
            return true;

        // An item of an abstract type can be any of its subtypes, and a concrete type can have subtypes as well
        // (e.g. a Quantity can be an Age).
        if (!isConcrete(source) || source.NativeType.IsAssignableFrom(targetMapping.NativeType)) return null;

        // Some FHIR primitives are specializations of others (e.g. a code is a string), which the .NET classes do not
        // reflect. Those with the same System type might be.
        if (source.IsFhirPrimitive && targetMapping.IsFhirPrimitive && systemEquivalent(type) == systemEquivalent(target))
            return null;

        return false;
    }

    /// <summary>
    /// Splits the types of a collection into those that are of the given type (<c>is</c> is true) and those that
    /// are not (<c>is</c> is false). Types for which this cannot be determined are in both.
    /// </summary>
    private static (TypeSet whenTrue, TypeSet whenFalse) splitOnType(TypeSet types, AType? target)
    {
        if (target is null) return (types, types);
        // Whatever an item of unknown type is, it is of the target type when the test is true.
        if (types.Types is null) return (new TypeSet([target], types.Unordered), types);

        var whenTrue = new List<AType>();
        var whenFalse = new List<AType>();
        foreach (var type in types.Types)
        {
            var isIt = isOfType(type, target);
            if (isIt == true) whenTrue.Add(type);
            if (isIt is null) whenTrue.Add(isSubtype(target, type) ? target : type);   // e.g. a Resource that is a Patient
            if (isIt != true) whenFalse.Add(type);
        }

        return (new TypeSet(whenTrue, types.Unordered), new TypeSet(whenFalse, types.Unordered));
    }

    private static bool isSubtype(AType sub, AType super) =>
        sub.Mapping is { } s && super.Mapping is { } t && t.NativeType.IsAssignableFrom(s.NativeType);

    /// <summary>
    /// Whether the engine can pass an item of type <paramref name="type"/> as a parameter of .NET type
    /// <paramref name="parameter"/>. Returns <c>null</c> if this cannot be determined.
    /// </summary>
    private static bool? accepts(Type parameter, AType type)
    {
        parameter = Nullable.GetUnderlyingType(parameter) ?? parameter;

        // The logical operators evaluate their operands as booleans using the singleton evaluation of collections,
        // where a single item of any type is true.
        if (parameter == typeof(Func<bool?>)) return true;

        // Other boolean parameters (e.g. the criterion of iif) need a Boolean: the specification makes any other
        // System value a semantic error there (the engine itself would treat it as true). FHIR elements are
        // evaluated as singletons, as the engine does.
        if (parameter == typeof(bool))
            return !type.IsSystem || type.Name == TypeSpecifier.Boolean.Name || type.Name == TypeSpecifier.Any.Name;

        // Other parameters that do not represent a System type take items of any type (e.g. object, PocoNode).
        if (systemTypeOf(parameter) is not { } target || target == TypeSpecifier.Any && parameter == typeof(object)) return true;

        var source = systemEquivalent(type);
        if (source is null) return typeof(P.IToSystemPrimitive).IsAssignableFrom(type.Mapping!.NativeType) && target == TypeSpecifier.Any;
        if (source == TypeSpecifier.Any) return null;

        return target == TypeSpecifier.Any || source == target || Typecasts.IsImplicitlyConvertible(source, target);
    }

    /// <summary>
    /// Whether some type in the set can be passed as a parameter of the given .NET type. An unknown or empty set can.
    /// </summary>
    private static bool accepts(Type parameter, TypeSet types) =>
        !types.IsCheckable || types.Types!.Any(t => accepts(parameter, t) != false);

    /// <summary>
    /// The types of the values of a .NET type returned by a function, or <c>null</c> if unknown.
    /// </summary>
    private IEnumerable<AType>? typesOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (systemTypeOf(type) is { } system)
            return system == TypeSpecifier.Any ? null : [systemType(system)];
        if (typeof(Base).IsAssignableFrom(type) && _inspector.FindClassMapping(type) is { } mapping && isConcrete(mapping))
            return [fromMapping(mapping)];
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>) && type.GetGenericArguments()[0] != typeof(PocoNode))
            return typesOf(type.GetGenericArguments()[0]);

        return null;
    }

    /// <summary>
    /// The signatures of the functions with the given name and number of arguments (including the focus).
    /// </summary>
    private List<CallSignature> signatures(string name, int argCount) =>
        _symbols.Signatures.Where(s => s.Matches(name, argCount)).ToList();

    #endregion

    /// <summary>
    /// Walks an expression, computing the possible types of each node and collecting diagnostics.
    /// </summary>
    private sealed class Walker(FhirPathAnalyzer analyzer, FhirPathAnalysisContext context) : ExpressionVisitor<TypeSet>
    {
        public List<FhirPathDiagnostic> Diagnostics { get; } = [];

        /// <summary>
        /// The possible types of <c>$this</c>, innermost scope on top. A new scope starts for the arguments of a
        /// function that iterates over its focus (e.g. <c>where()</c>), and when a type guard narrows <c>$this</c>.
        /// </summary>
        private readonly Stack<TypeSet> _this = new();

        public TypeSet Run(Expression expression)
        {
            _this.Push(analyzer.ResolveTypes(context.InputTypes, nameof(context.InputTypes)));
            // Resolve these up front, so an unknown type name is reported even if the expression does not use them.
            _resource = analyzer.ResolveTypes(context.ResourceTypes, nameof(context.ResourceTypes));
            _rootResource = analyzer.ResolveTypes(context.RootResourceTypes, nameof(context.RootResourceTypes));
            foreach (var variable in context.Variables)
                _variables[variable.Key] = analyzer.ResolveTypes(variable.Value, nameof(context.Variables));

            return expression.Accept(this);
        }

        private TypeSet This => _this.Peek();
        private TypeSet _resource = TypeSet.Unknown;
        private TypeSet _rootResource = TypeSet.Unknown;
        private readonly Dictionary<string, TypeSet> _variables = [];

        private TypeSet inScope(TypeSet @this, Func<TypeSet> action)
        {
            _this.Push(@this);
            try { return action(); }
            finally { _this.Pop(); }
        }

        private TypeSet visitInScope(Expression expression, TypeSet @this) => inScope(@this, () => expression.Accept(this));

        private void report(FhirPathDiagnosticCode code, string message, Expression expression) =>
            Diagnostics.Add(new FhirPathDiagnostic(code, message, expression));

        #region Visitor

        public override TypeSet VisitConstant(ConstantExpression expression)
        {
            if (expression is IdentifierExpression) return TypeSet.Unknown;

            return expression.ExpressionType is { Namespace: "System" } ts && ts.Name != "Any" && analyzer.ResolveType("System." + ts.Name) is { } type
                ? new TypeSet([type])
                : TypeSet.Unknown;
        }

        public override TypeSet VisitNewNodeListInit(NewNodeListInitExpression expression)
        {
            var result = TypeSet.Empty;
            foreach (var item in expression.Contents)
                result = TypeSet.Union(result, item.Accept(this));
            return result;
        }

        public override TypeSet VisitVariableRef(VariableRefExpression expression)
        {
            if (expression is AxisExpression axis)
            {
                return axis.AxisName switch
                {
                    "this" or "that" => This,
                    "index" => new TypeSet([SYSTEM_INTEGER]),
                    _ => TypeSet.Unknown
                };
            }

            var name = expression.Name.TrimStart('%');
            return name switch
            {
                "resource" => _resource,
                "rootResource" => _rootResource,
                "context" => _this.Last(),
                _ => _variables.TryGetValue(name, out var types) ? types : symbolType(name)
            };
        }

        /// <summary>
        /// The type of a constant (e.g. <c>%ucum</c>) in the symbol table.
        /// </summary>
        private TypeSet symbolType(string name)
        {
            var constants = analyzer.signatures(name, 0);
            return constants.Count == 0 ? TypeSet.Unknown : returnTypes(constants);
        }

        public override TypeSet VisitCustomExpression(CustomExpression expression) =>
            expression is BracketExpression be ? be.Operand.Accept(this) : base.VisitCustomExpression(expression);

        public override TypeSet VisitFunctionCall(FunctionCallExpression expression) => expression switch
        {
            ChildExpression ce => navigate(ce.Focus.Accept(this), ce.ChildName, ce),
            IndexerExpression ie => indexer(ie),
            BinaryExpression be => binary(be),
            UnaryExpression or SortDirectionExpression => unary(expression),
            _ => function(expression)
        };

        #endregion

        #region Paths

        private TypeSet navigate(TypeSet focus, string name, Expression expression)
        {
            if (string.IsNullOrEmpty(name)) return TypeSet.Unknown;

            // A path step can be a type name, which selects the focus if it is of that type (e.g. "Patient.name").
            // FHIR element names never start with an uppercase letter, so this is the only thing it can select.
            if (char.IsUpper(name[0]) && analyzer.ResolveType(name) is { IsSystem: false } typeName)
            {
                if (!focus.IsKnown) return new TypeSet([typeName], focus.Unordered);

                var (matching, _) = splitOnType(focus, typeName);
                if (focus.IsCheckable && matching.Types!.Count == 0)
                    report(FhirPathDiagnosticCode.WrongTypeName, $"The focus ({focus}) can never be of type '{name}'", expression);
                return matching;
            }

            if (!focus.IsKnown) return TypeSet.Unknown.AsUnordered(focus.Unordered);

            var result = new List<AType>();
            bool unknown = false, found = false;
            bool choiceName = false;

            foreach (var type in focus.Types!)
            {
                if (type.IsSystem)
                {
                    // System types have no elements in FHIRPath, but the engine does give e.g. a Quantity's value.
                    unknown = true;
                    continue;
                }

                var mapping = type.Mapping!;
                if (!isConcrete(mapping))
                {
                    unknown = true;
                    continue;
                }

                // The inspector's lookup is case-insensitive, but FHIRPath names are not.
                if (mapping.FindMappedElementByName(name) is { } element && element.Name == name)
                {
                    found = true;
                    try
                    {
                        result.AddRange(element.FhirTypeMappings.Select(fromMapping));
                    }
                    catch (Exception)
                    {
                        unknown = true;
                    }
                }
                else if (mapping.FindMappedElementByChoiceName(name) is { } choice && name.StartsWith(choice.Name, StringComparison.Ordinal) && name != choice.Name)
                {
                    choiceName = true;
                }
            }

            if (!found && !unknown && focus.IsCheckable)
            {
                if (choiceName)
                    report(FhirPathDiagnosticCode.ChoiceElementName, $"'{name}' is not a valid path: refer to a choice element by its name without a type suffix, and use ofType() to select a type", expression);
                else
                    report(FhirPathDiagnosticCode.UnknownElement, $"The element '{name}' does not exist on {focus}", expression);
            }

            return (unknown ? TypeSet.Unknown : new TypeSet(result)).AsUnordered(focus.Unordered);
        }

        private TypeSet indexer(IndexerExpression expression)
        {
            var focus = expression.Focus.Accept(this);
            if (analyzer._symbols.GetAnalysisInfo(expression.FunctionName)?.OrderDependent == true)
                checkOrdered(focus, "An indexer", expression);
            return call(expression, focus, [expression.Index.Accept(this)]);
        }

        private void checkOrdered(TypeSet focus, string what, Expression expression)
        {
            if (context.CheckOrderedFunctions && focus.Unordered)
                report(FhirPathDiagnosticCode.UnorderedCollection, $"{what} is used on a collection that has no defined order", expression);
        }

        #endregion

        #region Operators

        /// <summary>
        /// A unary operator. As for binary operators, the parser stores the operand as the argument (the focus is
        /// <c>$that</c> or <c>$this</c>), which the <c>Operand</c> properties do not return.
        /// </summary>
        private TypeSet unary(FunctionCallExpression expression) =>
            call(expression, This, [expression.Arguments.Single().Accept(this)]);

        private TypeSet binary(BinaryExpression expression)
        {
            var (left, right) = operands(expression);

            switch (expression.Op)
            {
                case "as":
                    return splitOnType(left.Accept(this), typeArgument(right)).whenTrue;
                case "|":
                    return TypeSet.Union(left.Accept(this), right.Accept(this));
                case "and" or "implies":
                    {
                        var l = left.Accept(this);
                        return call(expression, This, [l, visitInScope(right, guard(left).whenTrue)]);
                    }
                case "or":
                    {
                        var l = left.Accept(this);
                        return call(expression, This, [l, visitInScope(right, guard(left).whenFalse)]);
                    }
            }

            var leftTypes = left.Accept(this);
            var rightTypes = right is IdentifierExpression ? TypeSet.Unknown : right.Accept(this);
            return call(expression, This, [leftTypes, rightTypes]);
        }

        /// <summary>
        /// The operands of a binary operator. The parser stores them as the two arguments (the focus is <c>$that</c>),
        /// so <see cref="BinaryExpression.Left"/> and <see cref="BinaryExpression.Right"/> cannot be used.
        /// </summary>
        private static (Expression left, Expression right) operands(BinaryExpression expression)
        {
            var arguments = expression.Arguments.ToList();
            return arguments.Count == 2 ? (arguments[0], arguments[1]) : (expression.Focus, arguments[0]);
        }

        private AType? typeArgument(Expression expression) =>
            expression is IdentifierExpression { Value: { } name } ? analyzer.ResolveType(name) : null;

        #endregion

        #region Type guards

        /// <summary>
        /// The possible types of <c>$this</c> when the given condition is true, and when it is false.
        /// </summary>
        private (TypeSet whenTrue, TypeSet whenFalse) guard(Expression condition)
        {
            condition = unwrap(condition);

            switch (condition)
            {
                case BinaryExpression { Op: "is" } be when isThis(operands(be).left):
                    return splitOnType(This, typeArgument(operands(be).right));
                case BinaryExpression { Op: "and" } be:
                    {
                        var (lt, lf) = guard(operands(be).left);
                        var (rt, rf) = guard(operands(be).right);
                        return (TypeSet.Intersect(lt, rt), TypeSet.Union(lf, rf));
                    }
                case BinaryExpression { Op: "or" } be:
                    {
                        var (lt, lf) = guard(operands(be).left);
                        var (rt, rf) = guard(operands(be).right);
                        return (TypeSet.Union(lt, rt), TypeSet.Intersect(lf, rf));
                    }
                case BinaryExpression:
                    break;
                case FunctionCallExpression { FunctionName: "is" } fe when isThis(fe.Focus) && fe.Arguments.Count() == 1:
                    return splitOnType(This, typeArgument(fe.Arguments.Single()));
                case FunctionCallExpression { FunctionName: "not" } fe when !fe.Arguments.Any():
                    {
                        var (t, f) = guard(fe.Focus);
                        return (f, t);
                    }
            }

            return (This, This);
        }

        private static Expression unwrap(Expression expression)
        {
            while (expression is BracketExpression be) expression = be.Operand;
            return expression;
        }

        private static bool isThis(Expression expression) =>
            unwrap(expression) is AxisExpression { AxisName: "this" or "that" };

        #endregion

        #region Functions

        private TypeSet function(FunctionCallExpression expression)
        {
            var name = expression.FunctionName;
            var arguments = expression.Arguments.ToList();
            var focus = expression.Focus.Accept(this);

            if (name == "iif") return iif(focus, arguments, expression);

            var info = analyzer._symbols.GetAnalysisInfo(name);
            var candidates = analyzer.signatures(name, arguments.Count + 1);

            if (info?.Result == FunctionResultKind.RepeatedProjection && arguments.Count == 1 && candidates.Count > 0)
                return repeat(focus, arguments[0], expression);

            var argumentTypes = new List<TypeSet>();
            for (var i = 0; i < arguments.Count; i++)
            {
                var argument = arguments[i];
                argumentTypes.Add(
                    argument is IdentifierExpression ? TypeSet.Unknown                          // a type name
                    : isLambda(candidates, i + 1) ? visitInScope(argument, focus.AsUnordered(false))  // $this is each item of the focus
                    : visitInScope(argument, TypeSet.Unknown));   // what $this is here is not defined consistently
            }

            if (info?.OrderDependent == true)
                checkOrdered(focus, $"The function {name}()", expression);

            return call(expression, focus, argumentTypes, candidates);
        }

        /// <summary>
        /// Whether the argument at the given position (the focus is 0) is evaluated for each item of the focus.
        /// </summary>
        private static bool isLambda(List<CallSignature> candidates, int position) =>
            candidates.Any(s => s is UnknownArgCountCallSignature u
                ? u.ArgumentType == typeof(Invokee)
                : s.ArgumentTypes.Length > position && s.ArgumentTypes[position] == typeof(Invokee));

        /// <summary>
        /// Checks a call of a function (or operator) against its signatures in the symbol table, and returns the types
        /// of its result.
        /// </summary>
        private TypeSet call(FunctionCallExpression expression, TypeSet focus, List<TypeSet> argumentTypes, List<CallSignature>? candidates = null)
        {
            var name = expression.FunctionName;
            candidates ??= analyzer.signatures(name, argumentTypes.Count + 1);
            var isOperator = expression is BinaryExpression or UnaryExpression or SortDirectionExpression;

            if (candidates.Count == 0)
            {
                // The compiler would reject this, unless it is an operator the engine handles itself.
                if (!isOperator)
                {
                    if (analyzer._symbols.Signatures.Any(s => s.Name == name))
                        report(FhirPathDiagnosticCode.WrongArgumentCount, $"The function {name}() does not take {argumentTypes.Count} argument(s)", expression);
                    else
                        report(FhirPathDiagnosticCode.UnknownFunction, $"The function {name}() does not exist", expression);
                }

                return TypeSet.Unknown;
            }

            var info = analyzer._symbols.GetAnalysisInfo(name);
            bool acceptsFocus(CallSignature s) => s is UnknownArgCountCallSignature || accepts(info?.FocusType ?? s.ArgumentTypes[0], focus);
            bool acceptsArguments(CallSignature s) => s is UnknownArgCountCallSignature ||
                argumentTypes.Select((types, i) => accepts(s.ArgumentTypes[i + 1], types)).All(ok => ok);

            var applicable = candidates.Where(s => acceptsFocus(s) && acceptsArguments(s)).ToList();

            // Like the engine's dispatcher, prefer the overloads that the types match exactly (so that Integer + Integer
            // is an Integer, not also a Long or Decimal).
            var exact = applicable.Where(s => s is not UnknownArgCountCallSignature
                && matchesExactly(info?.FocusType ?? s.ArgumentTypes[0], focus)
                && argumentTypes.Select((types, i) => matchesExactly(s.ArgumentTypes[i + 1], types)).All(ok => ok)).ToList();
            if (exact.Count > 0) applicable = exact;

            if (applicable.Count == 0)
            {
                if (isOperator)
                    report(FhirPathDiagnosticCode.InvalidOperandType, $"The operator '{operatorName(expression)}' cannot be used on {string.Join(" and ", argumentTypes)}", expression);
                else if (!candidates.Any(acceptsFocus))
                    report(FhirPathDiagnosticCode.InvalidFocusType, $"The function {name}() cannot be used on {focus}", expression);
                else
                    report(FhirPathDiagnosticCode.InvalidArgumentType, $"The function {name}() cannot be used with arguments of type {string.Join(", ", argumentTypes)}", expression);

                applicable = candidates;
            }

            var result = info?.Result switch
            {
                FunctionResultKind.Focus => focus,
                FunctionResultKind.FocusAndArgument when argumentTypes.Count == 1 => TypeSet.Union(focus, argumentTypes[0]),
                FunctionResultKind.Projection when argumentTypes.Count == 1 => argumentTypes[0].AsUnordered(focus.Unordered || argumentTypes[0].Unordered),
                FunctionResultKind.OfType when expression.Arguments.Count() == 1 => splitOnType(focus, typeArgument(expression.Arguments.Single())).whenTrue,
                _ => returnTypes(applicable)
            };

            if (info?.OrderDependent == true || info?.OrderedResult == true) result = result.AsUnordered(false);
            if (info?.UnorderedResult == true) result = result.AsUnordered(true);
            return result;
        }

        /// <summary>
        /// Whether all items of the set are of the System type of the parameter, without conversion. Parameters that
        /// take any type match anything.
        /// </summary>
        private static bool matchesExactly(Type parameter, TypeSet types) =>
            systemTypeOf(parameter) is not { } target || target == TypeSpecifier.Any
            || types.IsCheckable && types.Types!.All(t => systemEquivalent(t) == target);

        private static string operatorName(FunctionCallExpression expression) => expression switch
        {
            BinaryExpression be => be.Op,
            UnaryExpression ue => ue.Op,
            SortDirectionExpression se => se.Op,
            _ => expression.FunctionName
        };

        /// <summary>
        /// The types of the result of a call that may bind to any of the given signatures.
        /// </summary>
        private TypeSet returnTypes(List<CallSignature> signatures)
        {
            var result = new List<AType>();
            foreach (var signature in signatures)
            {
                if (analyzer.typesOf(signature.ReturnType) is not { } types) return TypeSet.Unknown;
                result.AddRange(types);
            }

            return new TypeSet(result);
        }

        /// <summary>
        /// <c>repeat()</c> runs its projection on the focus, and then again on every item it returns, so <c>$this</c>
        /// in the projection can be of the focus' types and of the projection's own result types. The projection is
        /// analyzed with <c>$this</c> growing until it stops changing, reporting diagnostics only on the final pass.
        /// </summary>
        private TypeSet repeat(TypeSet focus, Expression projection, FunctionCallExpression expression)
        {
            const int MAX_ROUNDS = 20;
            var @this = focus.AsUnordered(false);

            var settled = false;

            // One more pass than MAX_ROUNDS, to see whether the types of the last round have settled.
            for (var round = 0; round <= MAX_ROUNDS && @this.IsKnown && !settled; round++)
            {
                var grown = TypeSet.Union(@this, inScopeQuietly(projection, @this)).AsUnordered(false);
                settled = grown.IsKnown && grown.Types!.SetEquals(@this.Types!);
                @this = grown;
            }

            // If the types did not settle, $this is left unknown, which never leads to errors.
            if (!settled) @this = TypeSet.Unknown;

            var projected = visitInScope(projection, @this);
            call(expression, focus, [projected]);
            return projected.AsUnordered(focus.Unordered || projected.Unordered);
        }

        private TypeSet inScopeQuietly(Expression expression, TypeSet @this)
        {
            var diagnosticCount = Diagnostics.Count;
            var result = visitInScope(expression, @this);
            Diagnostics.RemoveRange(diagnosticCount, Diagnostics.Count - diagnosticCount);
            return result;
        }

        private TypeSet iif(TypeSet focus, List<Expression> arguments, FunctionCallExpression expression)
        {
            if (arguments.Count is < 2 or > 3)
                return call(expression, focus, arguments.Select(a => visitInScope(a, focus)).ToList());

            return inScope(focus.AsUnordered(false), () =>
            {
                var criterion = arguments[0].Accept(this);
                var (whenTrue, whenFalse) = guard(arguments[0]);
                var argumentTypes = new List<TypeSet> { criterion, visitInScope(arguments[1], whenTrue) };
                if (arguments.Count == 3) argumentTypes.Add(visitInScope(arguments[2], whenFalse));

                call(expression, focus, argumentTypes);
                return argumentTypes.Skip(1).Aggregate(TypeSet.Union);
            });
        }

        #endregion
    }
}
