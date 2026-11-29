using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Materialization;

/// <summary>Materializador definido por uma função: a forma das coleções da própria biblioteca.</summary>
internal sealed class DelegateMaterializer<T, TCollection>(Func<IEnumerable<T>, MaterializationContext, TCollection> build)
    : ICollectionMaterializer<T, TCollection>
{
    public TCollection Materialize(IEnumerable<T> rows, MaterializationContext context) => build(rows, context);
}
