// Exemplo completo do MemQuery.Extensions.DependencyInjection: as mesmas opções de consulta em toda a aplicação.
// Para rodar: dotnet new console -n Exemplo && cd Exemplo && dotnet add package MemQuery.Extensions.DependencyInjection,
// troque o Program.cs por este arquivo e rode dotnet run. Numa aplicação ASP.NET Core ou Worker Service, a chamada
// AddMemQuery vai em builder.Services, e o serviço recebe IQueryFactory pelo construtor do mesmo jeito.
using MemQuery;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();

// Registra IQueryFactory, MemQueryOptions, IExpressionCompiler, IFileSystem e FileBatchOptions como singletons
// (TryAdd: um registro feito antes, por exemplo num teste, prevalece).
services.AddMemQuery(new MemQueryOptions
{
    Collation = StringComparer.OrdinalIgnoreCase,      // "recife" e "Recife" são a mesma chave ao materializar
    RegexTimeout = TimeSpan.FromMilliseconds(200),     // limite para Matches com expressões de terceiros
});
services.AddSingleton(sp => new RelatorioDeClientes(sp.GetRequiredService<IQueryFactory>()));   // fábrica explícita: sem reflexão

using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
var relatorio = provider.GetRequiredService<RelatorioDeClientes>();

List<Cliente> clientes =
[
    new("Ana", "Recife", "ana@exemplo.com"),
    new("Bruno", "recife", "bruno@exemplo"),
    new("Carla", "Natal", null),
    new("Diego", "NATAL", "diego@exemplo.com"),
];

Console.WriteLine($"Cidades: {string.Join(", ", relatorio.Cidades(clientes).Order(StringComparer.Ordinal))}");
Console.WriteLine($"E-mails inválidos: {string.Join(", ", relatorio.EmailsInvalidos(clientes))}");
Console.WriteLine($"Mesma fábrica em toda a aplicação: {ReferenceEquals(provider.GetRequiredService<IQueryFactory>(), provider.GetRequiredService<IQueryFactory>())}");

/// <summary>Um cliente; o e-mail pode faltar (NULL).</summary>
internal sealed record Cliente(string Nome, string Cidade, string? Email);

/// <summary>Um serviço da aplicação: recebe a fábrica pelo construtor e herda as opções registradas.</summary>
internal sealed class RelatorioDeClientes(IQueryFactory consultas)
{
    /// <summary>SELECT DISTINCT cidade FROM clientes, com a collation da aplicação.</summary>
    public IReadOnlySet<string> Cidades(IEnumerable<Cliente> clientes)
        => consultas.From(clientes).Select(c => c.Cidade).ToSet();

    /// <summary>SELECT nome FROM clientes WHERE email NOT SIMILAR TO '...' (o NULL fica de fora, como no SQL).</summary>
    public IReadOnlyList<string> EmailsInvalidos(IEnumerable<Cliente> clientes)
        => consultas.From(clientes)
            .Where(c => c.Email).Not().Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")
            .Select(c => c.Nome)
            .ToList();
}
