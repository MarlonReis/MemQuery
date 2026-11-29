using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary>Comparação com <c>NULL</c> literal (<c>coluna = NULL</c>): sempre <c>UNKNOWN</c>, também negada.</summary>
internal sealed class UnknownPredicate<T>(string description) : IPredicate<T>
{
    public SqlBool Evaluate(T row) => SqlBool.Unknown;

    public string Describe() => description;
}
