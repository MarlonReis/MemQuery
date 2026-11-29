using System;

namespace MemQuery.ParityTests;

/// <summary>Um banco por classe de teste.</summary>
public sealed class SqliteFixture : IDisposable
{
    public SqliteDatabase Database { get; } = new();

    public void Dispose() => Database.Dispose();
}
