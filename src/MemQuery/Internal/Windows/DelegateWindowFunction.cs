using System;
using System.Collections.Generic;

namespace MemQuery.Internal.Windows;

internal sealed class DelegateWindowFunction<T, TResult>(Func<WindowPartition<T>, IReadOnlyList<TResult>> compute) : IWindowFunction<T, TResult>
{
    public IReadOnlyList<TResult> Compute(WindowPartition<T> partition) => compute(partition);
}
