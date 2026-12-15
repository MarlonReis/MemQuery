using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace ESocial.S1010
{
    /// <summary>
    /// Contexto do System.Text.Json gerado em tempo de compilação para o S-1010: dispensa reflexão e funciona com
    /// trimming e Native AOT. Um contexto por evento, porque os três leiautes repetem nomes de grupo (<c>ideEvento</c>).
    /// </summary>
    /// <example>
    /// <code>
    /// var info = ESocial.S1010.S1010Json.Default.EventoS1010;
    /// </code>
    /// </example>
    [JsonSerializable(typeof(EventoS1010))]
    public sealed partial class S1010Json : JsonSerializerContext;
}

namespace ESocial.S1200
{
    /// <summary>Contexto do System.Text.Json gerado em tempo de compilação para o S-1200 (compatível com Native AOT).</summary>
    /// <example>
    /// <code>
    /// var info = ESocial.S1200.S1200Json.Default.EventoS1200;
    /// </code>
    /// </example>
    // begin-snippet: json-contexto
    [JsonSerializable(typeof(EventoS1200))]
    public sealed partial class S1200Json : JsonSerializerContext;
    // end-snippet
}

namespace ESocial.S1210
{
    /// <summary>
    /// Envelope do arquivo <c>S1210.json</c>: os pagamentos de uma competência, como um sistema de folha exportaria
    /// para conferência. Não faz parte do leiaute; os eventos dentro dele, sim.
    /// </summary>
    /// <example>
    /// <code>
    /// var lote = new ESocial.S1210.LotePagamentos { Empresa = "97316482", Competencia = "2026-10" };
    /// </code>
    /// </example>
    public sealed record LotePagamentos
    {
        /// <summary>Raiz do CNPJ do empregador (8 posições).</summary>
        [JsonPropertyName("empresa")]
        public string Empresa { get; init; } = "";

        /// <summary>Competência dos pagamentos, no formato <c>AAAA-MM</c>.</summary>
        [JsonPropertyName("competencia")]
        public string Competencia { get; init; } = "";

        /// <summary>Os eventos S-1210 da competência.</summary>
        [JsonPropertyName("eventos")]
        public Collection<EventoS1210> Eventos { get; init; } = [];
    }

    /// <summary>Contexto do System.Text.Json gerado em tempo de compilação para o S-1210 e o envelope (compatível com Native AOT).</summary>
    /// <example>
    /// <code>
    /// var info = ESocial.S1210.S1210Json.Default.LotePagamentos;
    /// </code>
    /// </example>
    [JsonSerializable(typeof(EventoS1210))]
    [JsonSerializable(typeof(LotePagamentos))]
    public sealed partial class S1210Json : JsonSerializerContext;
}
