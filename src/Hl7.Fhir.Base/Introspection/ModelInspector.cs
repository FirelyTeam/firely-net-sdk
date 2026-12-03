/* 
 * Copyright (c) 2014, Firely (info@fire.ly) and contributors
 * See the file CONTRIBUTORS for details.
 * 
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-net-sdk/master/LICENSE
 */

#nullable enable

using Hl7.Fhir.Model;
using Hl7.Fhir.Specification;
using Hl7.Fhir.Utility;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Hl7.Fhir.Introspection;

/// <summary>
/// A cache of FHIR type mappings found on .NET classes.
/// </summary>
/// <remarks>POCO's in the "base" assembly
/// can reflect the definition of multiple releases of FHIR using <see cref="FhirModelAttribute"/>
/// attributes. A <see cref="ModelInspector"/> will always capture the metadata for one such
/// <see cref="Specification.FhirRelease" /> which is passed to it in the constructor.
/// </remarks>
public class ModelInspector : IStructureDefinitionSummaryProvider, IModelInfo
{
    private static readonly ConcurrentDictionary<string, ModelInspector> _inspectedAssemblies = new();
    
    // Cache for assembly-level FhirModelAssemblyAttribute to avoid repeated reflection calls
    private static readonly ConcurrentDictionary<Assembly, FhirModelAssemblyAttribute?> _assemblyAttributeCache = new();

    /// <summary>
    /// Removes all known mappings from the inspector.
    /// </summary>
    public static void Clear()
    {
        _inspectedAssemblies.Clear();
        _assemblyAttributeCache.Clear();
    }

    /// <summary>
    /// Returns a fully configured <see cref="ModelInspector"/> with the
    /// FHIR metadata contents of the given assembly, plus all the assemblies it depends upon.
    /// Calling this function repeatedly for the same assembly will return the same inspector.
    /// </summary>
    /// <remarks>If the assembly given is FHIR Release specific, the returned inspector will contain
    /// metadata for that release only. If the assembly is the base assembly, it will contain
    /// metadata for the most recent release for those base classes.</remarks>
    [Obsolete("ModelInspectors should be retrieved from the ModelInfo, or while using Base only, from ModelInspector.Base.")]
    public static ModelInspector ForAssembly(Assembly a)
    {
        return _inspectedAssemblies.GetOrAdd(a.FullName ?? throw Error.ArgumentNull(nameof(a.FullName)),
            _ => configureInspector());

        // NB: The concurrent dictionary will make sure only one of these initializers will run at the same time,
        // so there is no additional locking done in these nested functions.
        ModelInspector configureInspector()
        {
            if (a.GetCustomAttribute<FhirModelAssemblyAttribute>() is not { } modelAssemblyAttr)
                throw new InvalidOperationException($"Assembly {a.FullName} cannot be used to supply FHIR metadata," +
                                                    $" as it is not marked with a {nameof(FhirModelAssemblyAttribute)} attribute.");

            var newInspector = new ModelInspector(modelAssemblyAttr.Since);
            var imported = new List<Assembly>();
            importRecursively(a);

            // Finally, add the System/CQL primitive types
            foreach (var cqlType in getCqlTypes())
                newInspector.ImportType(cqlType);

            return newInspector;

            static IEnumerable<Type> getCqlTypes()
            {
                return typeof(ElementModel.Types.Any).GetTypeInfo().Assembly.GetExportedTypes().
                    Where(typ => typeof(ElementModel.Types.Any).IsAssignableFrom(typ));
            }

            void importRecursively(Assembly assembly)
            {
                if (imported.Contains(assembly)) return;

                newInspector.Import(assembly);
                imported.Add(assembly);

                var referencedFhirAssemblies = assembly.GetReferencedAssemblies()
                    .Select(Assembly.Load)
                    .Where(isFhirModelAssembly);

                foreach (var ra in referencedFhirAssemblies)
                    importRecursively(ra);

                static bool isFhirModelAssembly(Assembly a) =>
                    a.GetCustomAttribute<FhirModelAssemblyAttribute>() is not null;
            }
        }
    }

    /// <summary>
    /// Returns a fully configured <see cref="ModelInspector"/> with the
    /// FHIR metadata contents of the assembly where <paramref name="type"/> resides. Calling this function
    /// repeatedly for the same type will return the same inspector.
    /// </summary>
    /// <param name="type"></param>
    [Obsolete("ModelInspectors should be retrieved from the ModelInfo, or while using Base only, from ModelInspector.Base.")]
    public static ModelInspector ForType(Type type) => ForAssembly(type.Assembly);

    /// <summary>
    /// Returns a fully configured <see cref="ModelInspector"/> with the
    /// FHIR metadata contents of the assembly where <typeparamref name="T"/> resides. Calling this function
    /// repeatedly for the same type will return the same inspector.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    [Obsolete("ModelInspectors should be retrieved from the ModelInfo, or while using Base only, from ModelInspector.Base.")]
    public static ModelInspector ForType<T>() where T : Resource => ForType(typeof(T));

    /// <summary>
    /// Returns a fully configured <see cref="ModelInspector"/> with the
    /// FHIR metadata contents of the base assembly
    /// </summary>
#pragma warning disable CS0618 // Type or member is obsolete
    public static ModelInspector Base => ForAssembly(typeof(ModelInspector).Assembly);
#pragma warning restore CS0618 // Type or member is obsolete

    /// <summary>
    /// Constructs an empty <see cref="ModelInspector"/> with the given FHIR release.
    /// </summary>
    public ModelInspector(FhirRelease fhirRelease)
    {
        FhirRelease = fhirRelease;
    }

    /// <summary>
    /// Constructs a <see cref="ModelInspector"/> with the given predefined mappings.
    /// </summary>
    public ModelInspector(FhirRelease fhirRelease, IEnumerable<ClassMapping> classMappings,
        IEnumerable<EnumMapping> enumMappings) : this(fhirRelease)
    {
        _classMappings = new ClassMappingCollection(classMappings);
        _enumMappings = new EnumMappingCollection(enumMappings);
    }

    /// <summary>
    /// The release of FHIR (i.e. STU3, R4) that this metadata is constructor for.
    /// </summary>
    /// <remarks>This is taken in consideration when encountering versioned FHIR attributes, to be able to
    /// use a single POCO class to reflect the members for different FHIR releases.</remarks>
    public FhirRelease FhirRelease { get; }

    /// <summary>
    /// The detected version of FHIR (i.e. 4.0.2) on the loaded assembly.
    /// </summary>
    /// <remarks>This is taken from the ModelInfo.Version string when the ModelInspector
    /// reflects on a satellite assembly.</remarks>
    public string? FhirVersion { get; private set; }
    
    public Type[] OpenTypes { get; private set; } = [];

    private readonly EnumMappingCollection _enumMappings = new();

    private const string MODELINFO_CLASSNAME = "ModelInfo";
    private const string MODELINFO_VERSION_MEMBER = "Version";
    private const string MODELINFO_OPENTYPES_MEMBER = "OpenTypes";

    /// <summary>
    /// Locates all types and enums in the assembly representing FHIR metadata and extracts
    /// the data into <see cref="ClassMapping"/> and <see cref="EnumMapping"/>
    /// </summary>
    public IReadOnlyList<ClassMapping> Import(Assembly assembly)
    {
        if (assembly == null) throw Error.ArgumentNull(nameof(assembly));

        var exportedTypes = assembly.ExportedTypes.ToList();

        // Try to derive the literal FHIR version (e.g. 4.0.3) from the ModelInfo. This will only work
        // if the added assembly is the satellite for a FHIR release.
        if (exportedTypes.SingleOrDefault(et => et.Name == MODELINFO_CLASSNAME) is { } mi)
        {
            if (mi.GetProperty(MODELINFO_VERSION_MEMBER, BindingFlags.Static | BindingFlags.Public) is { } verPi)
                FhirVersion = verPi.GetValue(null) as string; // null, since this is a static property
            if (mi.GetField(MODELINFO_OPENTYPES_MEMBER, BindingFlags.Static | BindingFlags.Public) is { } openTypesPi)
                OpenTypes = openTypesPi.GetValue(null) as Type[] ?? [];
        }
        
        if (OpenTypes.Length == 0)
            OpenTypes = [typeof(DataType)];

        // Find and extract all EnumMappings
        var exportedEnums = exportedTypes.Where(et => et.IsEnum);
        extractEnums(exportedEnums);

        // Find and extract all ClassMappings
        var exportedClasses = exportedTypes.Where(et => et is { IsClass: true, IsEnum: false });
        return exportedClasses.Select(ImportType)
            .Where(cm => cm is not null)
            .Distinct()
            .ToList()!;
    }

    /// <summary>
    /// Extracts the FHIR metadata from a <see cref="Type"/> into a <see cref="ClassMapping"/> and
    /// possibly multiple <see cref="EnumMappings"/>.
    /// </summary>
    /// <returns>The created ClassMapping.</returns>
    public ClassMapping? ImportType(Type type)
    {
        if (FindClassMapping(type) is { } existingMapping) return existingMapping;

        // Check for cross-version type import before proceeding
        ValidateSatelliteAssemblyCompatibility(type);

        if(!ClassMapping.TryCreate(this, type, out var newMapping))
        {
            // If TryCreate fails, check whether this is a derived FHIR type (a subclass of Base)
            // that doesn't have its own [FhirTypeAttribute] – e.g. ValidateCodeParameters which
            // derives from Parameters. In that case, fall back to the nearest ancestor that does
            // have a mapping so that the serializer can use the base type's metadata.
            // Open generic type definitions (like Code<>) are intentionally excluded: they are not
            // concrete types and must not be imported.
            if (typeof(Base).IsAssignableFrom(type) && !type.IsGenericTypeDefinition && type.BaseType is { } baseType)
            {
                var baseMapping = ImportType(baseType);
                // Cache the result against the derived type so the hierarchy walk only happens once.
                if (baseMapping is not null)
                    _classMappings.RegisterTypeAlias(type, baseMapping);
                return baseMapping;
            }
            return null;
        }

        _classMappings.Add(newMapping);

        var nestedTypes = type.GetNestedTypes(BindingFlags.Public);
        var nestedEnums = nestedTypes.Where(t => t.IsEnum);
        extractEnums(nestedEnums);

        var nestedClasses = nestedTypes.Where(t => t is { IsClass: true, IsEnum: false });
        extractBackbonesFromClasses(nestedClasses);

        return newMapping;
    }

    /// <summary>
    /// Validates that a type being imported is compatible with this ModelInspector's FHIR release.
    /// </summary>
    /// <param name="type">The type being imported</param>
    /// <exception cref="InvalidOperationException">Thrown when attempting to import a type from
    /// a different FHIR version assembly</exception>
    private void ValidateSatelliteAssemblyCompatibility(Type type)
    {
        var typeAssembly = type.Assembly;
        
        // Get the FhirModelAssemblyAttribute from the type's assembly (cached to avoid repeated reflection)
        var typeAssemblyAttr = _assemblyAttributeCache.GetOrAdd(
            typeAssembly,
            assembly => assembly.GetCustomAttribute<FhirModelAssemblyAttribute>());
        
        // If the type is not from a FHIR model assembly, it's safe to import
        // (e.g., system types, CQL types)
        if (typeAssemblyAttr is null) return;
        
        // Check if the type is from the Base assembly. The Base assembly is marked with
        // FhirRelease.STU3 but is compatible with all FHIR releases, so we should not
        // reject types from it.
        var baseAssembly = typeof(ModelInspector).Assembly;
        if (typeAssembly == baseAssembly) return;
        
        // Check if the type is from the Conformance assembly. The Conformance assembly is marked
        // with FhirRelease.R4 but contains conformance resources (like StructureDefinition) that are
        // compatible with R4, R4B, R5, and R6, so we should not reject types from it when the
        // inspector is for R4 or later.
        var assemblyName = typeAssembly.GetName().Name;
        if (assemblyName == "Hl7.Fhir.Conformance" && FhirRelease >= FhirRelease.R4)
            return;
        
        // For any other assembly with FhirModelAssemblyAttribute, validate version compatibility
        // This applies to all assemblies containing POCO definitions, not just satellite assemblies
        if (typeAssemblyAttr.Since != FhirRelease)
        {
            var message = $"Type '{type.FullName}' from assembly '{assemblyName}' " +
                         $"(FHIR {typeAssemblyAttr.Since}) is being imported into a ModelInspector " +
                         $"configured for FHIR {FhirRelease}. This can lead to unexpected behavior " +
                         $"when types from different FHIR versions are mixed. " +
                         $"Ensure you are using the correct ModelInspector for your FHIR version.";
            
            throw new InvalidOperationException(message);
        }
    }

    private void extractEnums(IEnumerable<Type> enumTypes)
    {
        foreach (var enumType in enumTypes)
        {
            var success = EnumMapping.TryGetMappingForEnum(enumType, FhirRelease, out var mapping);
            if (success) _enumMappings.Add(mapping!);
        }
    }

    private void extractBackbonesFromClasses(IEnumerable<Type> classTypes)
    {
        foreach (var classType in classTypes)
        {
            _ = ImportType(classType);
        }
    }

    /// <summary>
    /// Tries to retrieve an already imported <see cref="ClassMapping"/> and will import
    /// it when not found.
    /// </summary>
    /// <returns>May return <c>null</c> if the type cannot be imported.</returns>
    public ClassMapping? FindOrImportClassMapping(Type nativeType) => ImportType(nativeType);

    /// <summary>
    /// Tries to retrieve an already imported <see cref="ClassMapping"/> for the type of the
    /// given instance and will import its type when no mapping is found.
    /// </summary>
    /// <remarks>For dynamic types, the instance's <see cref="IDynamicType.DynamicTypeName"/> is used
    /// to locate a (custom) mapping registered under that name, before falling back to the
    /// runtime type of the instance.</remarks>
    /// <returns>May return <c>null</c> if no mapping is found and the type cannot be imported.</returns>
    public ClassMapping? FindOrImportClassMapping(Base instance) =>
        FindClassMapping(instance) ?? ImportType(instance.GetType());

    /// <summary>
    /// Retrieves an already imported <see cref="ClassMapping" /> given a FHIR type name.
    /// </summary>
    /// <remarks>The search for the mapping by namem is case-insensitive.</remarks>
    public ClassMapping? FindClassMapping(string fhirTypeName) =>
        _classMappings.ByName.GetValueOrDefault(fhirTypeName);

    /// <summary>
    /// Allocation-free lookup (on .NET 10+) overload of <see cref="FindClassMapping(string)"/>.
    /// </summary>
    public ClassMapping? FindClassMapping(ReadOnlySpan<char> fhirTypeName) =>
        _classMappings.FindByName(fhirTypeName);

    /// <summary>
    /// Retrieves an already imported <see cref="ClassMapping" /> for the type of the given instance.
    /// </summary>
    /// <remarks>For dynamic types, the instance's <see cref="IDynamicType.DynamicTypeName"/> is used
    /// to locate a (custom) mapping registered under that name, before falling back to the
    /// runtime type of the instance.</remarks>
    public ClassMapping? FindClassMapping(Base instance) =>
        instance is IDynamicType { DynamicTypeName: { } typeName } && !string.IsNullOrWhiteSpace(typeName)
            && FindClassMapping(typeName) is { } customMapping
            ? customMapping
            : FindClassMapping(instance.GetType());

    /// <summary>
    /// Retrieves an already imported <see cref="ClassMapping" /> given a Type.
    /// </summary>
    public ClassMapping? FindClassMapping(Type t) =>
        _classMappings.ByType.GetValueOrDefault(t);

    /// <summary>
    /// Retrieves an already imported <see cref="ClassMapping" /> given a canonical.
    /// </summary>
    public ClassMapping? FindClassMappingByCanonical(string canonical) =>
        _classMappings.ByCanonical.GetValueOrDefault(canonical);

    /// <summary>
    /// Retrieves an already imported <see cref="EnumMapping"/>, given the name of the valueset.
    /// </summary>
    public EnumMapping? FindEnumMapping(string valuesetName) =>
        _enumMappings.ByName.GetValueOrDefault(valuesetName);

    /// <summary>
    /// Retrieves an already imported <see cref="EnumMapping" /> given the enum Type.
    /// </summary>
    public EnumMapping? FindEnumMapping(Type t) =>
        _enumMappings.ByType.GetValueOrDefault(t);

    /// <summary>
    /// Retrieves an already imported <see cref="EnumMapping" /> given the valueset canonical.
    /// </summary>
    public EnumMapping? FindEnumMappingByCanonical(string canonical) =>
        _enumMappings.ByCanonical.GetValueOrDefault(canonical);

    /// <summary>
    /// The class mapping representing the Cql Patient type for the inspected model.
    /// </summary>
    public ClassMapping? PatientMapping => ClassMappings.FirstOrDefault(cm => cm.IsPatientClass);

    /// <summary>
    /// List of ClassMappings registered with the inspector.
    /// </summary>
    public ICollection<ClassMapping> ClassMappings => _classMappings;

    private readonly ClassMappingCollection _classMappings = [];

    /// <summary>
    /// List of EnumMappings registered with the inspector.
    /// </summary>
    public IEnumerable<EnumMapping> EnumMappings => _enumMappings.ByName.Values;

    /// <inheritdoc cref="IStructureDefinitionSummaryProvider.Provide(string)"/>
    public IStructureDefinitionSummary? Provide(string canonical) =>
        canonical.Contains('/') ?
            FindClassMappingByCanonical(canonical)
            : FindClassMapping(canonical);

    #region IModelInfo

    public Canonical CanonicalUriForFhirCoreType(string typeName) => Canonical.ForCoreType(typeName);

    public Canonical? CanonicalUriForFhirCoreType(Type type) => GetFhirTypeNameForType(type) is { } name ? CanonicalUriForFhirCoreType(name) : null;

    public Type? GetTypeForFhirType(string name) => FindClassMapping(name) is { } mapping ? mapping.NativeType : null;

    public bool IsBindable(string type) => FindClassMapping(type) is { IsBindable: true };

    public bool IsConformanceResource(string name) => GetTypeForFhirType(name) is { } type && IsConformanceResource(type);

    public bool IsConformanceResource(Type type) => type.CanBeTreatedAsType(typeof(IConformanceResource));

    /// <summary>
    /// The full name of the per-release interface generated for canonical resources
    /// (from the <c>structuredefinition-implements</c> extension in R5 and later).
    /// It lives in the release-specific assemblies, so it is matched by name.
    /// </summary>
    private const string CANONICAL_RESOURCE_INTERFACE = "Hl7.Fhir.Model.ICanonicalResource";

    /// <summary>
    /// Determines whether the FHIR type with the given name is a canonical resource.
    /// </summary>
    /// <inheritdoc cref="IsCanonicalResource(Type)" path="/remarks"/>
    public bool IsCanonicalResource(string name) => GetTypeForFhirType(name) is { } type && IsCanonicalResource(type);

    /// <summary>
    /// Determines whether the given type is a canonical resource: a resource that is declared as
    /// implementing <see cref="IConformanceResource"/> or the release-specific <c>ICanonicalResource</c> interface.
    /// </summary>
    /// <remarks>
    /// The result follows the interfaces declared on the POCOs. A canonical resource is not guaranteed to
    /// have a <c>url</c> or <c>version</c> element; use <see cref="HasCanonicalUrl(Type)"/> and
    /// <see cref="HasVersion(Type)"/> to check this before using those members, since the interface
    /// implementations for missing elements throw <see cref="NotImplementedException"/>.
    /// </remarks>
    public bool IsCanonicalResource(Type type) =>
        typeof(Resource).IsAssignableFrom(type) &&
        (type.CanBeTreatedAsType(typeof(IConformanceResource)) ||
         type.GetInterfaces().Any(i => i.FullName == CANONICAL_RESOURCE_INTERFACE));

    /// <summary>
    /// Determines whether the FHIR type with the given name is a canonical resource with a <c>url</c> element.
    /// </summary>
    public bool HasCanonicalUrl(string name) => GetTypeForFhirType(name) is { } type && HasCanonicalUrl(type);

    /// <summary>
    /// Determines whether the given type is a canonical resource (see <see cref="IsCanonicalResource(Type)"/>)
    /// that has a single <c>url</c> element of type <c>uri</c>, so that setting its canonical url will not throw.
    /// </summary>
    public bool HasCanonicalUrl(Type type) => IsCanonicalResource(type) && hasSinglePrimitiveElement(type, "url", "uri");

    /// <summary>
    /// Determines whether the FHIR type with the given name is a canonical resource with a business <c>version</c> element.
    /// </summary>
    public bool HasVersion(string name) => GetTypeForFhirType(name) is { } type && HasVersion(type);

    /// <summary>
    /// Determines whether the given type is a canonical resource (see <see cref="IsCanonicalResource(Type)"/>)
    /// that has a single <c>version</c> element of type <c>string</c>, so that setting its business version will not throw.
    /// </summary>
    public bool HasVersion(Type type) => IsCanonicalResource(type) && hasSinglePrimitiveElement(type, "version", "string");

    private bool hasSinglePrimitiveElement(Type type, string elementName, string fhirTypeName) =>
        FindOrImportClassMapping(type)?.FindMappedElementByName(elementName) is { IsCollection: false } element &&
        element.PropertyTypeMapping.Name == fhirTypeName;

    public bool IsCoreModelType(string name) => FindClassMapping(name) is not null;

    public bool IsCoreModelType(Type type) => FindClassMapping(type) is not null;

    public bool IsCoreModelTypeUri(Uri uri) =>
        uri.IsAbsoluteUri && Canonical.FHIR_CORE_PROFILE_BASE_URI.IsBaseOf(uri)
                          && IsCoreModelType(Canonical.FHIR_CORE_PROFILE_BASE_URI.MakeRelativeUri(uri).ToString());

    public bool IsCoreSuperType(string name) => GetTypeForFhirType(name) is { } type && IsCoreSuperType(type);

    public bool IsCoreSuperType(Type type) =>
        type == typeof(Base) ||
        type == typeof(Resource) ||
        type == typeof(DomainResource) ||
        type == typeof(Element) ||
        type == typeof(BackboneElement) ||
        type == typeof(DataType) ||
        type == typeof(PrimitiveType) ||
        type == typeof(BackboneType);

    public bool IsDataType(string name) => FindClassMapping(name) is { IsFhirPrimitive: false, IsResource: false };

    public bool IsDataType(Type type) => FindClassMapping(type) is { IsFhirPrimitive: false, IsResource: false };

    public bool IsInstanceTypeFor(string superclass, string subclass)
    {
        var superType = GetTypeForFhirType(superclass);
        var subType = GetTypeForFhirType(subclass);

        return subType is not null && superType is not null && IsInstanceTypeFor(superType, subType);
    }

    public bool IsInstanceTypeFor(Type superclass, Type subclass) => superclass == subclass || superclass.IsAssignableFrom(subclass);

    public bool IsKnownResource(string name) => FindClassMapping(name) is { IsResource: true };

    public bool IsKnownResource(Type type) => FindClassMapping(type) is { IsResource: true };

    public bool IsPrimitive(string name) => FindClassMapping(name)?.IsFhirPrimitive ?? false;

    public bool IsPrimitive(Type type) => FindClassMapping(type)?.IsFhirPrimitive ?? false;

    public bool IsReference(string name) => GetTypeForFhirType(name) is { } type && IsReference(type);

    public bool IsReference(Type type) => type.CanBeTreatedAsType(typeof(ResourceReference));

    public string? GetFhirTypeNameForType(Type type) => FindClassMapping(type) is { } mapping ? mapping.Name : null;

    #endregion
}