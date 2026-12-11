using Fhir.Metrics;
using Hl7.Fhir.ElementModel;
using Hl7.Fhir.Model;
using System;
using System.Collections.Generic;

#nullable enable

namespace Hl7.FhirPath;

public class EvaluationContext
{
    [Obsolete("This method does not initialize any members and will be removed in a future version. Use the empty constructor instead.")]
    public static EvaluationContext CreateDefault() => new();

    private int ClosuresCreated { get; set; } = 0;
    internal int IncrementClosuresCreatedCount() => ClosuresCreated++;

    public EvaluationContext()
    {
        // no defaults yet
    }

    /// <summary>
    /// Create an EvaluationContext with the given value for <c>%resource</c>.
    /// </summary>
    /// <param name="resource">The data that will be represented by %resource</param>
    [Obsolete("%resource and %rootResource are inferred from scoped nodes by the evaluator. If you do not have access to a scoped node, or if you wish to explicitly override this behaviour, use the EvaluationContext.WithResourceOverrides() method.")]
    public EvaluationContext(PocoNode? resource) : this(resource, null) { }

    /// <summary>
    /// Create an EvaluationContext with the given value for <c>%resource</c> and <c>%rootResource</c>.
    /// </summary>
    /// <param name="resource">The data that will be represented by <c>%resource</c>.</param>
    /// <param name="rootResource">The data that will be represented by <c>%rootResource</c>.</param>
    [Obsolete("%resource and %rootResource are inferred from scoped nodes by the evaluator. If you do not have access to a scoped node, or if you wish to explicitly override this behaviour, use the EvaluationContext.WithResourceOverrides() method.")]
    public EvaluationContext(PocoNode? resource, PocoNode? rootResource)
    {
        Resource = resource;
        RootResource = rootResource ?? resource;
    }

    [Obsolete("%resource and %rootResource are inferred from scoped nodes by the evaluator. If you do not have access to a scoped node, or if you wish to explicitly override this behaviour, use the EvaluationContext.WithResourceOverrides() method. Environment can be set explicitly after construction of the base context")]
    public EvaluationContext(PocoNode? resource, PocoNode? rootResource, IDictionary<string, IEnumerable<PocoNode>> environment) : this(resource, rootResource)
    {
        Environment = environment;
    }

    /// <summary>
    /// The data represented by <c>%rootResource</c>.
    /// </summary>
    public PocoNode? RootResource { get; set; }

    /// <summary>
    /// The data represented by <c>%resource</c>.
    /// </summary>
    public PocoNode? Resource { get; set; }

    /// <summary>
    /// The environment variables that are available to the FHIRPath expressions.
    /// </summary>
    public IDictionary<string, IEnumerable<PocoNode>> Environment { get; set; } = new Dictionary<string, IEnumerable<PocoNode>>();

    /// <summary>
    /// A delegate that handles the output for the <c>trace()</c> function.
    /// </summary>
    public Action<string?, IEnumerable<PocoNode>>? Tracer { get; set; }

    /// <summary>
    /// Gets or sets the tracer used for capturing debug information during evaluation
    /// </summary>
    public IDebugTracer? DebugTracer { get; set; }

    /// <summary>
    /// The UCUM service that converts between units when quantities are compared, multiplied or divided. When this is
    /// <c>null</c> (the default), the <see cref="FhirMetricService"/> from Fhir.Metrics is used.
    /// </summary>
    /// <remarks>
    /// <para>The service must have exact value semantics: it must not round values to their significant figures. A
    /// service that does (and so treats 1 'kg' as equal to 999 'g') breaks the FHIRPath <c>=</c> operator.</para>
    /// <para>The results of <c>*</c> and <c>/</c> are in the canonical units of the service, so their spelling (like
    /// 'g.m-1' or 'm-1.g') depends on the service. When the service throws an exception for a unit or a calculation, the
    /// operation is treated as not possible: comparisons and arithmetic give an empty result.</para>
    /// <para>The service is only used while evaluating a FHIRPath expression with this context. Other code, like the
    /// operators of <see cref="Hl7.Fhir.ElementModel.Types.Quantity"/>, always uses the default service.</para>
    /// <para>The service may be called from several threads at the same time, for example when one context is shared
    /// by evaluations that run in parallel, so it must be thread-safe.</para>
    /// </remarks>
    [CLSCompliant(false)] // Fhir.Metrics is not marked as CLS-compliant
    public IMetricService? MetricService { get; set; }
}

public static class EvaluationContextExtensions
{
    public static T WithResourceOverrides<T>(this T context, PocoNode? resource, PocoNode? rootResource = null) where T : EvaluationContext
    {
        context.Resource = resource;
        context.RootResource = rootResource ?? resource;
        return context;
    }
}