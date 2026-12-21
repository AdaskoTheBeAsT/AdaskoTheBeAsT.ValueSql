using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AdaskoTheBeAsT.ValueSql.SourceGenerator.Abstractions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

public abstract class ValueSqlSourceGeneratorBase
{
    private const string ValueSqlMapperAttributeMetadataName = "AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMapperAttribute";
    private const string ValueSqlColumnAttributeMetadataName = "AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlColumnAttribute";
    private const string ValueSqlIgnoreAttributeMetadataName = "AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlIgnoreAttribute";

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private readonly ISourceGeneratorHelper _sourceGeneratorHelper;

    protected ValueSqlSourceGeneratorBase(
        ISourceGeneratorHelper sourceGeneratorHelper)
    {
        _sourceGeneratorHelper = sourceGeneratorHelper;
    }

    public virtual void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var optionsProvider = context.AnalyzerConfigOptionsProvider.Select(SelectOptions);

        // ForAttributeWithMetadataName + an equatable model keeps the pipeline cacheable:
        // unrelated edits no longer re-run semantic extraction or regeneration.
        var mapperTypes = context.SyntaxProvider.ForAttributeWithMetadataName(
                ValueSqlMapperAttributeMetadataName,
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, token) => ExtractMapperType(ctx, token))
            .Where(static m => m is not null);

        context.RegisterSourceOutput(
            mapperTypes,
            (spc, mapperType) =>
            {
                if (mapperType is not null)
                {
                    _sourceGeneratorHelper.GenerateMapper(spc, mapperType);
                }
            });

        context.RegisterSourceOutput(
            optionsProvider,
            (spc, options) => _sourceGeneratorHelper.GenerateAdditionalFiles(spc, options));
    }

    protected static PropertyColumnInfo[] ExtractPropertiesForType(
        INamedTypeSymbol typeSymbol,
        Compilation compilation,
        bool includeConstructorParameters)
    {
        var columnAttributeSymbol = compilation.GetTypeByMetadataName(ValueSqlColumnAttributeMetadataName);
        var ignoreAttributeSymbol = compilation.GetTypeByMetadataName(ValueSqlIgnoreAttributeMetadataName);
        return ExtractProperties(typeSymbol, columnAttributeSymbol, ignoreAttributeSymbol, includeConstructorParameters);
    }

    protected static string GetFullyQualifiedTypeReference(INamedTypeSymbol typeSymbol)
    {
        return typeSymbol.ToDisplayString(TypeFormat);
    }

    protected static string BuildNestedSafePrefix(INamedTypeSymbol typeSymbol)
    {
        if (typeSymbol.ContainingType is null)
        {
            return typeSymbol.Name;
        }

        var parts = new List<string> { typeSymbol.Name };
        for (var current = typeSymbol.ContainingType; current is not null; current = current.ContainingType)
        {
            parts.Add(current.Name);
        }

        parts.Reverse();
        return string.Join("_", parts);
    }

    protected static bool IsEffectivelyPublic(INamedTypeSymbol typeSymbol)
    {
        for (var current = typeSymbol; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    private static ValueSqlGeneratorOptions SelectOptions(
        AnalyzerConfigOptionsProvider provider,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var schema = string.Empty;
        if (provider.GlobalOptions.TryGetValue(
                "build_property.AdaskoTheBeAsT_ValueSql_DbSchema",
                out var schemaProperty))
        {
            schema = schemaProperty;
        }

        var useOrdinal = false;
        if (provider.GlobalOptions.TryGetValue(
                "build_property.AdaskoTheBeAsT_ValueSql_UseOrdinal",
                out var useOrdinalValue) && bool.TryParse(useOrdinalValue, out var result))
        {
            useOrdinal = result;
        }

        return new ValueSqlGeneratorOptions(schema, useOrdinal);
    }

    private static MapperTypeInfo? ExtractMapperType(
        GeneratorAttributeSyntaxContext context,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var properties = ExtractPropertiesForType(typeSymbol, compilation, includeConstructorParameters: true);

        var namespaceName = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString();

        var typeReference = GetFullyQualifiedTypeReference(typeSymbol);
        var mapperName = $"{BuildNestedSafePrefix(typeSymbol)}Mapper";
        var isPublic = IsEffectivelyPublic(typeSymbol);

        return new MapperTypeInfo(
            namespaceName,
            typeSymbol.Name,
            new EquatableArray<PropertyColumnInfo>(properties),
            typeReference,
            mapperName,
            isPublic);
    }

    private static PropertyColumnInfo[] ExtractProperties(
        INamedTypeSymbol typeSymbol,
        INamedTypeSymbol? columnAttributeSymbol,
        INamedTypeSymbol? ignoreAttributeSymbol,
        bool includeConstructorParameters)
    {
        var allReadableProperties = CollectInheritedPublicProperties(typeSymbol);

        if (!includeConstructorParameters)
        {
            return ExtractReadableProperties(typeSymbol, allReadableProperties, columnAttributeSymbol, ignoreAttributeSymbol);
        }

        var propertyLookup = BuildPropertyLookup(allReadableProperties);
        var chosenCtor = SelectPositionalConstructor(typeSymbol, allReadableProperties, propertyLookup);

        var result = new List<PropertyColumnInfo>(allReadableProperties.Count);
        var matchedPropertyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (chosenCtor is not null)
        {
            foreach (var param in chosenCtor.Parameters)
            {
                var matchedProp = propertyLookup[param.Name];
                matchedPropertyNames.Add(matchedProp.Name);
                result.Add(CreatePropertyColumnInfo(
                    matchedProp,
                    param,
                    columnAttributeSymbol,
                    isConstructorParameter: true));
            }
        }

        foreach (var prop in allReadableProperties)
        {
            if (matchedPropertyNames.Contains(prop.Name))
            {
                continue;
            }

            if (!IsPubliclySettable(prop))
            {
                continue;
            }

            if (ignoreAttributeSymbol is not null && HasAttribute(prop, ignoreAttributeSymbol))
            {
                continue;
            }

            result.Add(CreatePropertyColumnInfo(
                prop,
                parameterSymbol: null,
                columnAttributeSymbol,
                isConstructorParameter: false));
        }

        return result.ToArray();
    }

    private static PropertyColumnInfo[] ExtractReadableProperties(
        INamedTypeSymbol typeSymbol,
        List<IPropertySymbol> properties,
        INamedTypeSymbol? columnAttributeSymbol,
        INamedTypeSymbol? ignoreAttributeSymbol)
    {
        var propertyLookup = BuildPropertyLookup(properties);
        var chosenCtor = SelectPositionalConstructor(typeSymbol, properties, propertyLookup);
        Dictionary<string, IParameterSymbol>? paramLookup = null;
        if (chosenCtor is not null)
        {
            paramLookup = new Dictionary<string, IParameterSymbol>(chosenCtor.Parameters.Length, StringComparer.OrdinalIgnoreCase);
            foreach (var p in chosenCtor.Parameters)
            {
                paramLookup[p.Name] = p;
            }
        }

        var result = new List<PropertyColumnInfo>(properties.Count);
        foreach (var prop in properties)
        {
            IParameterSymbol? matchedParam = null;
            if (paramLookup is not null)
            {
                paramLookup.TryGetValue(prop.Name, out matchedParam);
            }

            if (ignoreAttributeSymbol is not null &&
                (HasAttribute(prop, ignoreAttributeSymbol) ||
                 (matchedParam is not null && HasAttribute(matchedParam, ignoreAttributeSymbol))))
            {
                continue;
            }

            // For TVP / Merge source types we only read properties, so public getters (including positional records) are valid.
            if (prop.GetMethod is null || prop.GetMethod.DeclaredAccessibility != Accessibility.Public)
            {
                continue;
            }

            result.Add(CreatePropertyColumnInfo(
                prop,
                matchedParam,
                columnAttributeSymbol,
                isConstructorParameter: false));
        }

        return result.ToArray();
    }

    private static List<IPropertySymbol> CollectInheritedPublicProperties(INamedTypeSymbol typeSymbol)
    {
        var hierarchy = CollectTypeHierarchy(typeSymbol);
        var ordered = new List<IPropertySymbol>();
        var indexByName = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var type in hierarchy)
        {
            AddDeclaredPublicProperties(type, ordered, indexByName);
        }

        return ordered;
    }

    private static List<INamedTypeSymbol> CollectTypeHierarchy(INamedTypeSymbol typeSymbol)
    {
        var hierarchy = new List<INamedTypeSymbol>();
        for (var current = typeSymbol;
             current is not null && current.SpecialType != SpecialType.System_Object && current.SpecialType != SpecialType.System_ValueType;
             current = current.BaseType)
        {
            hierarchy.Add(current);
        }

        hierarchy.Reverse();
        return hierarchy;
    }

    private static void AddDeclaredPublicProperties(
        INamedTypeSymbol type,
        List<IPropertySymbol> ordered,
        Dictionary<string, int> indexByName)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is not IPropertySymbol prop || !IsMappablePublicProperty(prop))
            {
                continue;
            }

            if (indexByName.TryGetValue(prop.Name, out var existingIndex))
            {
                ordered[existingIndex] = prop;
            }
            else
            {
                indexByName[prop.Name] = ordered.Count;
                ordered.Add(prop);
            }
        }
    }

    private static bool IsMappablePublicProperty(IPropertySymbol prop)
    {
        if (prop.DeclaredAccessibility != Accessibility.Public || prop.IsStatic || prop.IsIndexer)
        {
            return false;
        }

        return !(prop.IsImplicitlyDeclared && string.Equals(prop.Name, "EqualityContract", StringComparison.Ordinal));
    }

    private static Dictionary<string, IPropertySymbol> BuildPropertyLookup(List<IPropertySymbol> properties)
    {
        var lookup = new Dictionary<string, IPropertySymbol>(properties.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var prop in properties.Where(p => !lookup.ContainsKey(p.Name)))
        {
            lookup[prop.Name] = prop;
        }

        return lookup;
    }

    private static IMethodSymbol? SelectPositionalConstructor(
        INamedTypeSymbol typeSymbol,
        List<IPropertySymbol> allProperties,
        Dictionary<string, IPropertySymbol> propertyLookup)
    {
        var hasPublicParameterlessCtor = typeSymbol.InstanceConstructors.Any(
            static c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0);

        var hasGetOnlyProperty = allProperties.Exists(static p => !IsPubliclySettable(p));

        var shouldPreferPositionalCtor = typeSymbol.IsRecord || !hasPublicParameterlessCtor || hasGetOnlyProperty;
        if (!shouldPreferPositionalCtor)
        {
            return null;
        }

        return typeSymbol.InstanceConstructors
            .Where(ctor => IsMatchingPositionalConstructor(typeSymbol, ctor, propertyLookup))
            .OrderByDescending(static ctor => ctor.Parameters.Length)
            .FirstOrDefault();
    }

    private static bool IsMatchingPositionalConstructor(
        INamedTypeSymbol typeSymbol,
        IMethodSymbol ctor,
        Dictionary<string, IPropertySymbol> propertyLookup)
    {
        if (ctor.DeclaredAccessibility != Accessibility.Public || ctor.Parameters.Length == 0)
        {
            return false;
        }

        // Skip compiler-generated record copy constructors.
        if (typeSymbol.IsRecord &&
            ctor.Parameters.Length == 1 &&
            SymbolEqualityComparer.Default.Equals(ctor.Parameters[0].Type, typeSymbol))
        {
            return false;
        }

        return AllParametersMatchProperties(ctor, propertyLookup);
    }

    private static bool AllParametersMatchProperties(
        IMethodSymbol ctor,
        Dictionary<string, IPropertySymbol> propertyLookup)
    {
        foreach (var param in ctor.Parameters)
        {
            if (!propertyLookup.TryGetValue(param.Name, out var prop))
            {
                return false;
            }

            if (!SymbolEqualityComparer.Default.Equals(param.Type, prop.Type))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPubliclySettable(IPropertySymbol propertySymbol)
    {
        return propertySymbol.SetMethod is not null &&
            propertySymbol.SetMethod.DeclaredAccessibility == Accessibility.Public;
    }

    private static PropertyColumnInfo CreatePropertyColumnInfo(
        IPropertySymbol propertySymbol,
        IParameterSymbol? parameterSymbol,
        INamedTypeSymbol? columnAttributeSymbol,
        bool isConstructorParameter)
    {
        var metadata = ExtractColumnMetadata(propertySymbol, parameterSymbol, columnAttributeSymbol);

        var type = propertySymbol.Type;
        var isNullableValueType = type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        var isNullable = type.NullableAnnotation == NullableAnnotation.Annotated || isNullableValueType;

        var effectiveType = isNullableValueType && type is INamedTypeSymbol named && named.TypeArguments.Length == 1
            ? named.TypeArguments[0]
            : type;

        var isEnum = effectiveType.TypeKind == TypeKind.Enum;
        string? enumUnderlyingType = null;
        if (isEnum && effectiveType is INamedTypeSymbol enumTypeSymbol)
        {
            enumUnderlyingType = enumTypeSymbol.EnumUnderlyingType?.ToDisplayString();
        }

        var propertyType = type.ToDisplayString(TypeFormat);

        return new PropertyColumnInfo(
            propertySymbol.Name,
            propertyType,
            metadata.ColumnName,
            metadata.Ordinal,
            isNullable,
            metadata.Length,
            metadata.Precision,
            metadata.Scale,
            metadata.SqlType,
            metadata.DateTimePrecision,
            isEnum,
            enumUnderlyingType,
            metadata.Deduplicate,
            isConstructorParameter);
    }

    private static bool HasAttribute(
        ISymbol symbol,
        INamedTypeSymbol attributeSymbol)
    {
        return symbol.GetAttributes()
            .Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attributeSymbol));
    }

    private static ColumnMetadata ExtractColumnMetadata(
        IPropertySymbol propertySymbol,
        IParameterSymbol? parameterSymbol,
        INamedTypeSymbol? columnAttributeSymbol)
    {
        var metadata = new ColumnMetadata(propertySymbol.Name);
        if (columnAttributeSymbol is null)
        {
            return metadata;
        }

        var columnAttribute = FindAttribute(propertySymbol, columnAttributeSymbol)
            ?? (parameterSymbol is not null ? FindAttribute(parameterSymbol, columnAttributeSymbol) : null);

        if (columnAttribute is null)
        {
            return metadata;
        }

        ApplyConstructorArguments(columnAttribute, ref metadata);
        ApplyNamedArguments(columnAttribute, ref metadata);
        return metadata;
    }

    private static AttributeData? FindAttribute(ISymbol symbol, INamedTypeSymbol attributeSymbol)
    {
        return symbol.GetAttributes()
            .FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attributeSymbol));
    }

    private static void ApplyConstructorArguments(AttributeData attribute, ref ColumnMetadata metadata)
    {
        foreach (var arg in attribute.ConstructorArguments)
        {
            if (arg.Type?.SpecialType == SpecialType.System_String && arg.Value is string name)
            {
                metadata.ColumnName = name;
            }
            else if (arg.Type?.SpecialType == SpecialType.System_Int32 && arg.Value is int ord)
            {
                metadata.Ordinal = ord;
            }
        }
    }

    private static void ApplyNamedArguments(AttributeData attribute, ref ColumnMetadata metadata)
    {
        foreach (var named in attribute.NamedArguments)
        {
            var value = named.Value.Value;
            switch (named.Key)
            {
                case "Name" when value is string name && !string.IsNullOrEmpty(name):
                    metadata.ColumnName = name;
                    break;
                case "Length" when value is int length:
                    metadata.Length = length;
                    break;
                case "Precision" when value is byte precision:
                    metadata.Precision = precision;
                    break;
                case "Scale" when value is byte scale:
                    metadata.Scale = scale;
                    break;
                case "SqlType" when value is string sqlType:
                    metadata.SqlType = sqlType;
                    break;
                case "DateTimePrecision" when value is byte dtPrecision:
                    metadata.DateTimePrecision = dtPrecision;
                    break;
                case "Deduplicate" when value is bool deduplicate:
                    metadata.Deduplicate = deduplicate;
                    break;
                default:
                    break;
            }
        }
    }

    private struct ColumnMetadata
    {
        public string ColumnName;
        public int? Ordinal;
        public int Length;
        public byte Precision;
        public byte Scale;
        public string? SqlType;
        public byte DateTimePrecision;
        public bool Deduplicate;

        public ColumnMetadata(string defaultColumnName)
        {
            ColumnName = defaultColumnName;
            Ordinal = null;
            Length = -2;
            Precision = 18;
            Scale = 4;
            SqlType = null;
            DateTimePrecision = 7;
            Deduplicate = false;
        }
    }
}
