using System;

namespace MemQuery.Docs.Samples;

/// <summary>
/// Dígitos verificadores de CPF e CNPJ (módulo 11), usados para provar que a massa de dados só tem números válidos e
/// fictícios. O CNPJ aceita o formato alfanumérico do leiaute S-1.3: cada caractere vale o código ASCII menos 48.
/// </summary>
/// <example>
/// <code>
/// var ok = MemQuery.Docs.Samples.Inscricao.CpfValido("91234567016");          // true
/// var matriz = MemQuery.Docs.Samples.Inscricao.CnpjValido("97316482000125");  // true
/// </code>
/// </example>
public static class Inscricao
{
    private static readonly int[] PesosCnpj = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    /// <summary>Confere os dois dígitos verificadores de um CPF com 11 dígitos, sem máscara.</summary>
    /// <param name="cpf">O CPF, só dígitos.</param>
    /// <returns><see langword="true"/> se o tamanho e os dígitos verificadores estiverem corretos e os 11 dígitos não forem todos iguais.</returns>
    public static bool CpfValido(string? cpf)
    {
        if (cpf is null || cpf.Length != 11 || !Digitos(cpf) || cpf.AsSpan().IndexOfAnyExcept(cpf[0]) < 0)
        {
            return false;
        }

        return cpf[9] - '0' == DvCpf(cpf, 9) && cpf[10] - '0' == DvCpf(cpf, 10);
    }

    /// <summary>Confere os dois dígitos verificadores de um CNPJ com 14 posições (numérico ou alfanumérico), sem máscara.</summary>
    /// <param name="cnpj">O CNPJ: 12 posições de letras maiúsculas ou dígitos e 2 dígitos verificadores.</param>
    /// <returns><see langword="true"/> se o formato e os dígitos verificadores estiverem corretos.</returns>
    public static bool CnpjValido(string? cnpj)
    {
        if (cnpj is null || cnpj.Length != 14 || !Digitos(cnpj.AsSpan(12)))
        {
            return false;
        }

        foreach (var c in cnpj.AsSpan(0, 12))
        {
            if (!char.IsAsciiDigit(c) && !char.IsAsciiLetterUpper(c))
            {
                return false;
            }
        }

        return cnpj[12] - '0' == DvCnpj(cnpj, 12) && cnpj[13] - '0' == DvCnpj(cnpj, 13);
    }

    private static bool Digitos(ReadOnlySpan<char> texto) => texto.IndexOfAnyExceptInRange('0', '9') < 0;

    private static int DvCpf(string cpf, int tamanho)
    {
        var soma = 0;
        for (var i = 0; i < tamanho; i++)
        {
            soma += (cpf[i] - '0') * (tamanho + 1 - i);
        }

        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    private static int DvCnpj(string cnpj, int tamanho)
    {
        var soma = 0;
        for (var i = 0; i < tamanho; i++)
        {
            soma += (cnpj[i] - '0') * PesosCnpj[i + 13 - tamanho];
        }

        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
