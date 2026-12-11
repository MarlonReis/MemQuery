using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace MemQuery.ArchitectureTests;

/// <summary>
/// Lê o IL de um método e devolve os construtores chamados com <c>newobj</c> ou os tipos citados pelas instruções
/// (métodos chamados, campos lidos ou gravados, tipos em <c>castclass</c>, <c>isinst</c>, <c>box</c>, <c>ldtoken</c>...).
/// </summary>
internal static class IlScanner
{
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    public static IEnumerable<MethodBase> ConstructedObjects(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        var position = 0;
        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE)
            {
                value = (short)(0xFE00 | il[position++]);
            }

            var opCode = OpCodesByValue[value];
            var operandSize = OperandSize(opCode, il, position);

            if (opCode == OpCodes.Newobj)
            {
                var token = BitConverter.ToInt32(il, position);
                MethodBase? constructor = null;
                try
                {
                    constructor = method.Module.ResolveMethod(token, GenericArguments(method.DeclaringType), GenericArguments(method));
                }
                catch (ArgumentException)
                {
                    // Tokens genéricos que não resolvem fora de contexto: ignorados.
                }

                if (constructor is not null)
                {
                    yield return constructor;
                }
            }

            position += operandSize;
        }
    }

    /// <summary>Tipos citados pelas instruções do método: o tipo que declara cada método e campo, e os tipos diretos.</summary>
    /// <param name="method">Método lido.</param>
    /// <returns>Os tipos, com repetição.</returns>
    public static IEnumerable<Type> ReferencedTypes(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        var position = 0;
        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE)
            {
                value = (short)(0xFE00 | il[position++]);
            }

            var opCode = OpCodesByValue[value];
            if (opCode.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
            {
                foreach (var type in Resolve(method, BitConverter.ToInt32(il, position)))
                {
                    yield return type;
                }
            }

            position += OperandSize(opCode, il, position);
        }
    }

    private static Type[] Resolve(MethodBase method, int token)
    {
        try
        {
            return method.Module.ResolveMember(token, GenericArguments(method.DeclaringType), GenericArguments(method)) switch
            {
                MethodBase m => [m.DeclaringType!, .. (m as MethodInfo)?.ReturnType is { } r ? [r] : Array.Empty<Type>(), .. m.GetParameters().Select(p => p.ParameterType)],
                FieldInfo f => [f.DeclaringType!, f.FieldType],
                Type t => [t],
                _ => [],
            };
        }
        catch (ArgumentException)
        {
            return [];   // tokens genéricos que não resolvem fora de contexto
        }
    }

    private static Type[]? GenericArguments(Type? type) => type is { IsGenericType: true } ? type.GetGenericArguments() : null;

    private static Type[]? GenericArguments(MethodBase method) => method.IsGenericMethod ? method.GetGenericArguments() : null;

    private static int OperandSize(OpCode opCode, byte[] il, int position) => opCode.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
        _ => 4,
    };
}
