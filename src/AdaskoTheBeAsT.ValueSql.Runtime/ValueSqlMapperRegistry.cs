using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// NativeAOT-compatible static generic registry populated automatically via <see cref="ModuleInitializerAttribute"/>
/// by source-generated mappers. Provides O(1), reflection-free mapper lookup by entity type.
/// </summary>
/// <typeparam name="T">The mapped entity type.</typeparam>
#pragma warning disable CA1000, MA0018 // Do not declare static members on generic types - intentional static-generic registry for AOT O(1) lookup
public static class ValueSqlMapperRegistry<T>
{
    private static IValueSqlMapperFast<T>? _fastMapper;

    /// <summary>
    /// Gets the registered fast mapper for <typeparamref name="T"/>, or <see langword="null"/> if none is registered.
    /// </summary>
    public static IValueSqlMapperFast<T>? FastMapper
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Volatile.Read(ref _fastMapper);
    }

    /// <summary>
    /// Registers the fast mapper instance for <typeparamref name="T"/>.
    /// Called automatically by source-generated module initializers.
    /// </summary>
    public static void Register(IValueSqlMapperFast<T> mapper)
    {
        ThrowHelpers.ValidateNotNull(mapper, nameof(mapper));
        Volatile.Write(ref _fastMapper, mapper);
    }

    /// <summary>
    /// Attempts to retrieve the registered fast mapper for <typeparamref name="T"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGetFastMapper([NotNullWhen(true)] out IValueSqlMapperFast<T>? mapper)
    {
        mapper = Volatile.Read(ref _fastMapper);
        return mapper is not null;
    }

    /// <summary>
    /// Gets the registered fast mapper for <typeparamref name="T"/>, throwing if none has been registered.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IValueSqlMapperFast<T> GetRequiredFastMapper()
    {
        var mapper = Volatile.Read(ref _fastMapper);
        if (mapper is null)
        {
            ThrowHelpers.ThrowInvalidOperation($"No ValueSql mapper is registered for type '{typeof(T).FullName}'.");
        }

        return mapper;
    }
}
#pragma warning restore CA1000, MA0018
