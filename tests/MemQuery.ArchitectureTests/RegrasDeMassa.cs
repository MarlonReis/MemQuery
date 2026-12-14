using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MemQuery.ArchitectureTests;

/// <summary>
/// Regras do processamento em massa (ADR 0030) como funções puras sobre um conjunto de tipos. Os testes as aplicam
/// aos pacotes publicados e a tipos de exemplo deste projeto (<c>Exemplos/Batch</c>), para provar que cada regra
/// falha quando é quebrada.
/// </summary>
internal static class RegrasDeMassa
{
    /// <summary>Namespace do motor de processamento em massa no núcleo.</summary>
    public const string NamespaceDoMotor = "MemQuery.Batch";

    /// <summary>Máximo de membros de uma interface pública nova (I do SOLID).</summary>
    public const int MaximoDeMembros = 3;

    private const BindingFlags Todos = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly string[] NamespacesProibidos = ["System.Xml", "System.Text.Json"];

    private static readonly string[] AssembliesDeFormato = ["MemQuery.Xml", "MemQuery.Json", "MemQuery.Csv"];

    /// <summary>Tipos de <paramref name="assemblies"/> no namespace <paramref name="ns"/> ou abaixo dele.</summary>
    /// <param name="ns">Namespace.</param>
    /// <param name="assemblies">Assemblies.</param>
    /// <returns>Os tipos.</returns>
    public static Type[] NoNamespace(string ns, params Assembly[] assemblies)
        => [.. assemblies.SelectMany(a => a.GetTypes()).Where(t => t.Namespace == ns || t.Namespace?.StartsWith(ns + ".", StringComparison.Ordinal) == true)];

    /// <summary>Membros de uma interface: métodos (sem acessores), propriedades e eventos declarados nela.</summary>
    /// <param name="interfaceType">A interface.</param>
    /// <returns>A quantidade.</returns>
    public static int Membros(Type interfaceType)
        => interfaceType.GetMethods(Todos).Count(m => !m.IsSpecialName)
            + interfaceType.GetProperties(Todos).Length
            + interfaceType.GetEvents(Todos).Length;

    /// <summary>Interfaces públicas com mais de <see cref="MaximoDeMembros"/> membros, com a contagem.</summary>
    /// <param name="tipos">Tipos a examinar.</param>
    /// <returns>Nome completo e membros de cada interface acima do limite.</returns>
    public static IReadOnlyDictionary<string, int> InterfacesGrandes(IEnumerable<Type> tipos)
        => tipos.Where(t => t.IsInterface && t.IsVisible)
            .Select(t => (Nome: t.FullName!, Membros: Membros(t)))
            .Where(x => x.Membros > MaximoDeMembros)
            .ToDictionary(x => x.Nome, x => x.Membros, StringComparer.Ordinal);

    /// <summary>Classes públicas que não são <c>sealed</c> nem abstratas (classes estáticas são as duas coisas).</summary>
    /// <param name="tipos">Tipos a examinar.</param>
    /// <returns>Os nomes completos.</returns>
    public static string[] ClassesPublicasAbertas(IEnumerable<Type> tipos)
        => [.. tipos.Where(t => t.IsVisible && t.IsClass && !t.IsSealed && !t.IsAbstract).Select(t => t.FullName!)];

    /// <summary>
    /// Dependências proibidas ao motor: <c>System.Xml*</c>, <c>System.Text.Json*</c> e os pacotes de formato. Olha
    /// assinaturas (base, interfaces, campos, propriedades, eventos, parâmetros, retornos, restrições genéricas) e o
    /// IL de cada método e construtor, inclusive dos tipos aninhados que o compilador gera (lambdas, iteradores).
    /// </summary>
    /// <param name="tipos">Tipos a examinar.</param>
    /// <returns>Cada violação como <c>Tipo -&gt; Dependência</c>.</returns>
    public static string[] DependenciasProibidas(IEnumerable<Type> tipos)
        => [.. tipos.SelectMany(t => Dependencias(t).Where(Proibida).Select(d => $"{t.FullName} -> {d.FullName}")).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static bool Proibida(Type t)
        => NamespacesProibidos.Any(ns => t.Namespace == ns || t.Namespace?.StartsWith(ns + ".", StringComparison.Ordinal) == true)
            || AssembliesDeFormato.Contains(t.Assembly.GetName().Name, StringComparer.Ordinal);

    private static IEnumerable<Type> Dependencias(Type tipo)
    {
        var diretas = new List<Type?> { tipo.BaseType };
        diretas.AddRange(tipo.GetInterfaces());
        diretas.AddRange(tipo.GetCustomAttributesData().Select(a => a.AttributeType));
        diretas.AddRange(tipo.GetFields(Todos).Select(f => f.FieldType));
        diretas.AddRange(tipo.GetProperties(Todos).Select(p => p.PropertyType));
        diretas.AddRange(tipo.GetEvents(Todos).Select(e => e.EventHandlerType));
        if (tipo.IsGenericTypeDefinition)
        {
            diretas.AddRange(tipo.GetGenericArguments().SelectMany(a => a.GetGenericParameterConstraints()));
        }

        var metodos = tipo.GetMethods(Todos).Cast<MethodBase>().Concat(tipo.GetConstructors(Todos)).ToArray();
        diretas.AddRange(metodos.OfType<MethodInfo>().Select(m => m.ReturnType));
        diretas.AddRange(metodos.SelectMany(m => m.GetParameters()).Select(p => p.ParameterType));
        diretas.AddRange(metodos.SelectMany(IlScanner.ReferencedTypes));

        return diretas.OfType<Type>().SelectMany(Expandir)
            .Concat(tipo.GetNestedTypes(Todos).SelectMany(Dependencias));
    }

    private static IEnumerable<Type> Expandir(Type tipo)
    {
        yield return tipo;
        if (tipo.HasElementType)
        {
            foreach (var t in Expandir(tipo.GetElementType()!))
            {
                yield return t;
            }
        }

        if (tipo.IsGenericType && !tipo.IsGenericTypeDefinition)
        {
            foreach (var t in tipo.GetGenericArguments().SelectMany(Expandir))
            {
                yield return t;
            }
        }
    }
}
