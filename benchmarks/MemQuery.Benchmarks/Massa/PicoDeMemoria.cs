using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MemQuery.Benchmarks.Massa;

/// <summary>
/// Pico de memória física do processo. Usa <c>Process.PeakWorkingSet64</c>; onde ele não é preenchido (macOS
/// devolve 0), cai para o <c>ru_maxrss</c> do <c>getrusage</c>, que mede a mesma coisa.
/// </summary>
internal static partial class PicoDeMemoria
{
    /// <summary>Pico do processo atual, em bytes.</summary>
    /// <returns>O pico.</returns>
    public static long Bytes()
    {
        using var processo = Process.GetCurrentProcess();
        var pico = processo.PeakWorkingSet64;
        return pico > 0 || !OperatingSystem.IsMacOS() ? pico : MaxRssDoMacOs();
    }

    private static long MaxRssDoMacOs()
    {
        // struct rusage: ru_utime e ru_stime (2 timeval de 16 bytes) e depois ru_maxrss, que no macOS é em bytes.
        Span<long> uso = stackalloc long[18];
        return GetRusage(0, ref MemoryMarshal.GetReference(uso)) == 0 ? uso[4] : 0;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("libc", EntryPoint = "getrusage")]
    private static partial int GetRusage(int who, ref long usage);
}
