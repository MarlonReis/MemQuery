# FluentQuery.Xml

Entrada por XML para o [FluentQuery.Core](https://www.nuget.org/packages/FluentQuery.Core).

```cs
using MemQuery.Xml;

var evento = XmlQuery.FromXml(xml).As<ESocialS1200>().Deserialize();

var itens = documentos.AsQuery()
    .SelectMany(x => XmlQuery.FromXml(x).As<ESocialS1200>().FromItem())   // um item por documento
    .Where(e => e.EvtRemun.IdeEvento.PerApur).EqualTo("2026-10");
```

- `As<T>()` usa o `XmlSerializer` (marcado com `[RequiresUnreferencedCode]`); `As(Func<string, T>)` aceita um
  desserializador próprio, compatível com trimming e Native AOT.
- Leitura segura: DTD proibido, sem resolvedor externo e sem expansão de entidades.
- O documento é lido inteiro na memória.

Documentação completa: <https://github.com/MarlonReis/FluentQuery>.
