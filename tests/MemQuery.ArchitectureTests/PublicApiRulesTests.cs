using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace MemQuery.ArchitectureTests;

/// <summary>Princípios I e L, imutabilidade e encapsulamento da API pública.</summary>
public class PublicApiRulesTests
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    public static TheoryData<string> LibraryAssemblies => new() { "MemQuery", "MemQuery.Xml", "MemQuery.InPlace", "MemQuery.Extensions.DependencyInjection", "MemQuery.Json", "MemQuery.Csv" };

    private static Assembly Load(string name) => Assemblies.ByName(name);

    private static Type[] PublicTypes(Assembly assembly) => assembly.GetExportedTypes();

    private static IEnumerable<Type> OwnTypes(Assembly assembly)
        => assembly.GetTypes().Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute), false) && !t.Name.StartsWith('<'));

    [Theory]
    [MemberData(nameof(LibraryAssemblies))]
    public void InternalTypes_DoNotLeakIntoPublicSignatures(string assemblyName)
    {
        var leaks = new List<string>();

        foreach (var type in PublicTypes(Load(assemblyName)))
        {
            void Check(Type? t, string where)
            {
                foreach (var part in Flatten(t))
                {
                    if (!part.IsGenericParameter && !part.IsVisible)
                    {
                        leaks.Add($"{type.Name}.{where} expõe {part.Name}");
                    }
                }
            }

            Check(type.BaseType, "base");
            // Interfaces internas implementadas (como IHasOptions) não aparecem no contrato público.
            foreach (var i in type.GetInterfaces().Where(i => i.IsVisible))
            {
                Check(i, "interface");
            }

            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Check(m.ReturnType, m.Name);
                foreach (var p in m.GetParameters())
                {
                    Check(p.ParameterType, $"{m.Name}({p.Name})");
                }
            }

            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Check(p.PropertyType, p.Name);
            }

            foreach (var c in type.GetConstructors())
            {
                foreach (var p in c.GetParameters())
                {
                    Check(p.ParameterType, $"ctor({p.Name})");
                }
            }
        }

        Assert.Empty(leaks);
    }

    private static IEnumerable<Type> Flatten(Type? type)
    {
        if (type is null)
        {
            yield break;
        }

        if (type.HasElementType)
        {
            foreach (var t in Flatten(type.GetElementType()))
            {
                yield return t;
            }

            yield break;
        }

        yield return type.IsGenericType ? type.GetGenericTypeDefinition() : type;

        foreach (var argument in type.IsGenericType ? type.GetGenericArguments() : [])
        {
            foreach (var t in Flatten(argument))
            {
                yield return t;
            }
        }
    }

    [Theory]
    [MemberData(nameof(LibraryAssemblies))]
    public void PublicClasses_AreSealedOrStatic(string assemblyName)
    {
        var open = PublicTypes(Load(assemblyName))
            .Where(t => t.IsClass && !t.IsSealed && !t.IsAbstract)
            .Select(t => t.Name);

        Assert.Empty(open);
    }

    [Theory]
    [MemberData(nameof(LibraryAssemblies))]
    public void PublicTypes_AreImmutable(string assemblyName)
    {
        var violations = new List<string>();

        foreach (var type in PublicTypes(Load(assemblyName)).Where(t => !t.IsInterface && !t.IsEnum))
        {
            // Só o estado declarado pela biblioteca: as exceções herdam de System.Exception campos e setters que não
            // são nossos (_message, Source, HelpLink). ADR 0012.
            violations.AddRange(type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.DeclaringType?.Assembly == type.Assembly)
                .Where(f => !f.IsInitOnly)
                .Select(f => $"{type.Name}.{f.Name} não é readonly"));

            violations.AddRange(type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.DeclaringType?.Assembly == type.Assembly)
                .Where(p => p.SetMethod is { IsPublic: true } setter && !IsInitOnly(setter))
                .Select(p => $"{type.Name}.{p.Name} tem setter público"));
        }

        Assert.Empty(violations);
    }

    private static bool IsInitOnly(MethodInfo setter)
        => setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));

    [Theory]
    [MemberData(nameof(LibraryAssemblies))]
    public void NoMutableStaticState(string assemblyName)
    {
        var mutable = OwnTypes(Load(assemblyName))
            .SelectMany(t => t.GetFields(Declared | BindingFlags.Static).Where(f => f.IsStatic))
            .Where(f => !f.IsInitOnly && !f.IsLiteral)
            .Select(f => $"{f.DeclaringType!.Name}.{f.Name}");

        Assert.Empty(mutable);
    }
}
