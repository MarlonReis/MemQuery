using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Predicates;

/// <summary>Nó da árvore de predicados do WHERE, avaliado com lógica de três valores.</summary>
/// <typeparam name="T">Tipo da linha.</typeparam>
internal interface IPredicate<in T>
{
    SqlBool Evaluate(T row);

    string Describe();
}
