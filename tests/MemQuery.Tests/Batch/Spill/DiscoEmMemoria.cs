using System.IO;
using System.Threading;
using MemQuery.Batch;

namespace MemQuery.Tests.Batch.Spill;

/// <summary>Disco temporário em memória para os testes: conta os arquivos criados e os que ainda estão abertos.</summary>
internal sealed class DiscoEmMemoria : ITempStorage
{
    private int _criados;
    private int _abertos;

    public int Criados => _criados;

    public int Abertos => _abertos;

    /// <summary>Faz a próxima escrita falhar, para testar a limpeza.</summary>
    public bool FalharNaEscrita { get; init; }

    public Stream Create()
    {
        Interlocked.Increment(ref _criados);
        Interlocked.Increment(ref _abertos);
        return new Arquivo(this);
    }

    private sealed class Arquivo(DiscoEmMemoria disco) : MemoryStream
    {
        private bool _fechado;

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (disco.FalharNaEscrita)
            {
                throw new IOException("disco cheio");
            }

            base.Write(buffer, offset, count);
        }

        protected override void Dispose(bool disposing)
        {
            if (!_fechado)
            {
                _fechado = true;
                Interlocked.Decrement(ref disco._abertos);
            }

            base.Dispose(disposing);
        }
    }
}
