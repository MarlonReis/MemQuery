using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace MemQuery.Internal.Joins;

/// <summary>
/// Regras de chave de junção do SQL: uma chave nula, ou uma chave composta com qualquer parte nula,
/// nunca casa com nada (<c>NULL = NULL</c> é UNKNOWN).
/// </summary>
internal static class JoinKey
{
    // Membros públicos que o trimmer preserva no tipo da chave: tipos anônimos são lidos por reflexão (ADR 0012).
    public const DynamicallyAccessedMemberTypes KeyMembers = DynamicallyAccessedMemberTypes.PublicProperties;

    public static bool CanMatch<[DynamicallyAccessedMembers(KeyMembers)] TKey>(TKey key) => key switch
    {
        null => false,
        ITuple tuple => !TupleHasNull(tuple),
        _ when key.GetType() == typeof(TKey) => AnonymousMembers<TKey>.Properties is not { } properties || !HasNull(key, properties),
        _ => !IsAnonymous(key.GetType()) || !HasNull(key, RuntimeMembers(key.GetType())),
    };

    private static bool TupleHasNull(ITuple tuple)
    {
        for (var i = 0; i < tuple.Length; i++)
        {
            if (tuple[i] is null)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasNull(object key, PropertyInfo[] properties)
    {
        foreach (var property in properties)
        {
            if (property.GetValue(key) is null)
            {
                return true;
            }
        }

        return false;
    }

    // Chave declarada como object (raro: Func<T, object> devolvendo um tipo anônimo). O tipo só é conhecido em tempo
    // de execução; com trimming, as propriedades podem ter sido removidas e a regra de NULL composto deixa de valer.
    // Limitação documentada em docs/aot.md.
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Só alcançado quando TKey é object; limitação documentada em docs/aot.md.")]
    private static PropertyInfo[] RuntimeMembers(Type type) => RuntimeCache.GetOrAdd(type, static t => t.GetProperties());

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> RuntimeCache = new();

    // Stryker disable once Boolean : tipos anônimos são selados, então herdar ou não o atributo não muda nada.
    private static bool IsAnonymous(Type type)
        => type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)
           && type.Name.Contains("AnonymousType", StringComparison.Ordinal);

    // Cache por tipo de chave, sem dicionário: o tipo genérico carrega a anotação para o trimmer.
    private static class AnonymousMembers<[DynamicallyAccessedMembers(KeyMembers)] TKey>
    {
        public static readonly PropertyInfo[]? Properties = IsAnonymous(typeof(TKey)) ? typeof(TKey).GetProperties() : null;
    }
}
