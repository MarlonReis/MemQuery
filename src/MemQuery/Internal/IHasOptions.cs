namespace MemQuery.Internal;

/// <summary>Permite recuperar as opções de uma consulta vista apenas como sequência (por covariância).</summary>
internal interface IHasOptions
{
    FluentQueryOptions Options { get; }
}
