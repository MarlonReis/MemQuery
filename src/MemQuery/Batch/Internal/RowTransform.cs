using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace MemQuery.Batch.Internal;

/// <summary>
/// O que o leitor faz com cada item antes da fila de linhas (ADR 0033): devolve <see langword="false"/> para descartar
/// o item ou <see langword="true"/> com a linha a entregar.
/// </summary>
/// <typeparam name="TSource">Tipo do item lido do arquivo.</typeparam>
/// <typeparam name="T">Tipo da linha entregue.</typeparam>
/// <param name="item">O item lido.</param>
/// <param name="row">A linha, quando o item passa.</param>
/// <returns>Se o item passa.</returns>
internal delegate bool RowTransform<in TSource, T>(TSource item, out T row);

/// <summary>Para onde um leitor manda a linha que passou: a fila de linhas ou o acumulador parcial do leitor.</summary>
/// <typeparam name="T">Tipo da linha.</typeparam>
/// <param name="row">A linha.</param>
/// <param name="stop">Cancelado quando o lote para.</param>
/// <returns>Quando a linha foi aceita.</returns>
internal delegate ValueTask RowSink<in T>(T row, CancellationToken stop);

/// <summary>Monta as transformações: a identidade do lote sem filtro e a composição com <c>WHERE</c> e <c>SELECT</c>.</summary>
internal static class RowTransforms
{
    /// <summary>Entrega o item como está.</summary>
    /// <typeparam name="T">Tipo do item.</typeparam>
    /// <returns>A transformação identidade.</returns>
    public static RowTransform<T, T> Identity<T>() => static (T item, out T row) =>
    {
        row = item;
        return true;
    };

    /// <summary>Aplica <paramref name="transform"/> e depois descarta a linha que não passa em <paramref name="predicate"/>.</summary>
    /// <typeparam name="TSource">Tipo do item lido.</typeparam>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <param name="transform">O que já se fazia com o item.</param>
    /// <param name="predicate">O filtro.</param>
    /// <returns>A composição.</returns>
    public static RowTransform<TSource, T> Where<TSource, T>(RowTransform<TSource, T> transform, Func<T, bool> predicate)
        => (TSource item, out T row) => transform(item, out row) && predicate(row);

    /// <summary>Aplica <paramref name="transform"/> e depois projeta a linha que passou.</summary>
    /// <typeparam name="TSource">Tipo do item lido.</typeparam>
    /// <typeparam name="T">Tipo da linha.</typeparam>
    /// <typeparam name="TResult">Tipo da projeção.</typeparam>
    /// <param name="transform">O que já se fazia com o item.</param>
    /// <param name="projection">A projeção.</param>
    /// <returns>A composição.</returns>
    public static RowTransform<TSource, TResult> Select<TSource, T, TResult>(RowTransform<TSource, T> transform, Func<T, TResult> projection)
        => (TSource item, out TResult row) =>
        {
            if (transform(item, out var passed))
            {
                row = projection(passed);
                return true;
            }

            row = default!;   // descartado: quem chama só usa a linha quando o retorno é true
            return false;
        };
}

/// <summary>
/// Embrulha a exceção de um filtro ou projeção de quem consulta, lançada dentro de um leitor: não é falha do arquivo,
/// então para o lote e chega a quem enumera como a exceção original.
/// </summary>
/// <param name="inner">A exceção original.</param>
[SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "Interna: só o motor cria, sempre com a exceção original.")]
[SuppressMessage("Design", "CA1064:Exceptions should be public", Justification = "Nunca sai do motor: quem enumera recebe a exceção original.")]
internal sealed class PushdownException(Exception inner) : Exception(inner.Message, inner);
