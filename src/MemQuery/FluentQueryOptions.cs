using System;

namespace MemQuery;

/// <summary>
/// Configuração imutável do MemQuery (raiz de composição). Toda consulta carrega as opções com que foi
/// criada, e as consultas derivadas (projeções, junções...) herdam as mesmas opções.
/// </summary>
/// <example>
/// <code>
/// var opcoes = new FluentQueryOptions { TimeProvider = new RelogioFixo(), RegexTimeout = TimeSpan.FromMilliseconds(200) };
/// var q = Query.From(funcionarios, opcoes).Where(f =&gt; f.Admissao).InThePast();
/// </code>
/// </example>
public sealed class FluentQueryOptions
{
    private readonly TimeSpan _regexTimeout = TimeSpan.FromSeconds(1);
    private readonly StringComparer _collation = StringComparer.Ordinal;

    /// <summary>Opções padrão: compilador com cache compartilhado, relógio do sistema, timeout de Regex de 1 segundo e COLLATE ordinal.</summary>
    public static FluentQueryOptions Default { get; } = new();

    /// <summary>Compilador de seletores de coluna. Padrão: <see cref="CachingExpressionCompiler.Shared"/>.</summary>
    public IExpressionCompiler ExpressionCompiler { get; init; } = CachingExpressionCompiler.Shared;

    /// <summary>Relógio usado por operadores relativos ao "agora" (<c>InThePast</c>, <c>InTheFuture</c>). Padrão: <see cref="TimeProvider.System"/>.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Tempo máximo de cada avaliação de expressão regular (proteção contra ReDoS). Padrão: 1 segundo.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando o valor não é positivo.</exception>
    public TimeSpan RegexTimeout
    {
        get => _regexTimeout;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            _regexTimeout = value;
        }
    }

    /// <summary>
    /// Comparador de texto da consulta (COLLATE), usado pelas coleções materializadas (<c>ToSet</c>, <c>ToMap</c>,
    /// <c>ToSortedSet</c>...) quando nenhum comparador é informado. Padrão: <see cref="StringComparer.Ordinal"/>.
    /// </summary>
    /// <remarks>
    /// Nesta versão vale só para a materialização; <c>ORDER BY</c>, <c>DISTINCT</c> e <c>GROUP BY</c> continuam
    /// ordinais, com o comparador passado em cada operação (ADR 0019, D5).
    /// </remarks>
    /// <exception cref="ArgumentNullException">Quando o valor é nulo.</exception>
    /// <example>
    /// <code>
    /// var opcoes = new FluentQueryOptions { Collation = StringComparer.OrdinalIgnoreCase };
    /// var setores = Query.From(funcionarios, opcoes).Select(f =&gt; f.Departamento?.Nome).ToSet();   // "TI" e "ti" contam uma vez
    /// </code>
    /// </example>
    public StringComparer Collation
    {
        get => _collation;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _collation = value;
        }
    }
}
