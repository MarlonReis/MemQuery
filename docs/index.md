# MemQuery

Consultas fluentes em memória com a semântica do SQL sobre coleções .NET, XML, JSON e CSV. Com o MemQuery, as
regras que você escreveria em SQL (filtrar, cruzar, agrupar e conferir arquivos recebidos) rodam dentro da aplicação,
sem banco de dados:

- o mesmo resultado do SQL, conferido contra o SQLite em testes de paridade;
- `NULL` com a lógica de três valores e caminhos null-safe, sem `NullReferenceException`;
- nenhuma dependência além da BCL, com suporte a .NET 8, 9 e 10, trimming e Native AOT;
- leitura segura de XML, JSON e CSV de terceiros, com erros que apontam linha, coluna e SQLSTATE.

- [Guia](guia.md): a biblioteca do zero.
- [Cookbook](cookbook.md): receitas prontas.
- [Semântica de NULL](semantica-null.md) e [Cobertura SQL](cobertura-sql.md): o contrato com o SQL.
- [Arquitetura](arquitetura.md): pacotes, fontes de dados (JSON, CSV, XML) e regras de dependência.
- [Estudo](estudo/README.md): como funciona por dentro.
- [Referência da API](api/index.md): todos os tipos públicos, com exemplos.
