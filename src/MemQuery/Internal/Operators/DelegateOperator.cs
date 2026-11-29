using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Operators;

/// <summary>Teste livre em C#, com descrição informada.</summary>
internal sealed class DelegateOperator<TProp>(Func<TProp, bool> test, string description) : IValueOperator<TProp>
{
    public bool Test(TProp value) => test(value);

    public string Describe() => description;
}
