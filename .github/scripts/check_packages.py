"""Confere o conteúdo dos pacotes gerados por dotnet pack.

Cada .nupkg precisa ter README, ícone, licença MIT, XML docs, e o MemQuery precisa levar o analisador.
Cada pacote precisa ter o .snupkg de símbolos ao lado.

Uso: check_packages.py <pasta>
"""
import pathlib
import sys
import zipfile

pasta = pathlib.Path(sys.argv[1])
pacotes = sorted(p for p in pasta.glob("*.nupkg"))
esperados = {"MemQuery", "MemQuery.InPlace", "MemQuery.Xml", "MemQuery.Json", "MemQuery.Csv", "MemQuery.Extensions.DependencyInjection"}
erros = []

def nome_do_pacote(arquivo: pathlib.Path) -> str:
    """Id do pacote: o maior id esperado que é prefixo do nome do arquivo (MemQuery.Xml.0.1.0.nupkg -> MemQuery.Xml)."""
    return next((e for e in sorted(esperados, key=len, reverse=True) if arquivo.name.startswith(e + ".")), arquivo.stem)


encontrados = {nome_do_pacote(p) for p in pacotes}
if encontrados != esperados:
    erros.append(f"pacotes: esperados {sorted(esperados)}, encontrados {sorted(encontrados)}")

for pacote in pacotes:
    nome = nome_do_pacote(pacote)
    with zipfile.ZipFile(pacote) as z:
        arquivos = set(z.namelist())
        nuspec = z.read(f"{nome}.nuspec").decode("utf-8")
    assembly = nome     # id do pacote = nome do assembly
    exigidos = {"README.md", "LICENSE", "icon.png", f"lib/net8.0/{assembly}.dll", f"lib/net8.0/{assembly}.xml"}
    if nome == "MemQuery":
        exigidos.add("analyzers/dotnet/cs/MemQuery.Analyzers.dll")
    erros += [f"{pacote.name}: falta {a}" for a in sorted(exigidos - arquivos)]
    if "<license type=\"expression\">MIT</license>" not in nuspec:
        erros.append(f"{pacote.name}: licença MIT ausente no nuspec")
    if "<readme>README.md</readme>" not in nuspec:
        erros.append(f"{pacote.name}: readme ausente no nuspec")
    if "<icon>icon.png</icon>" not in nuspec:
        erros.append(f"{pacote.name}: ícone ausente no nuspec")
    if not pacote.with_suffix(".snupkg").exists():
        erros.append(f"{pacote.name}: falta o pacote de símbolos .snupkg")
    print(f"{pacote.name}: {len(arquivos)} arquivos")

if erros:
    sys.exit("\n".join(erros))
print("pacotes ok")
