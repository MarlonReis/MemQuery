using System;

namespace MemQuery.Json;

/// <summary>Converte os bytes UTF-8 de um valor JSON (um item) no tipo pedido.</summary>
/// <typeparam name="T">Tipo do item.</typeparam>
/// <param name="utf8Json">Bytes do valor, do primeiro ao último token.</param>
/// <returns>O item.</returns>
/// <example>
/// <code>
/// using System.Text.Json;
/// using MemQuery.Json;
///
/// JsonItemParser&lt;Loja&gt; ler = bytes =&gt; JsonSerializer.Deserialize(bytes, ContextoJson.Default.Loja)!;
/// var lojas = JsonQuery.FromJson(lojasJson).As(ler).FromArray("$.dados.itens").ToList();
/// </code>
/// </example>
public delegate T JsonItemParser<out T>(ReadOnlySpan<byte> utf8Json);
