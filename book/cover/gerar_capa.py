"""Gera as capas do livro em SVG, com a logo C do MemQuery.

- capa-ebook.svg: frente do eBook Kindle, 1600 x 2560 px (proporção 1,6:1 recomendada pelo KDP).
- capa-impresso.svg: capa completa do KDP Paperback (verso, lombada e frente), 6 x 9 pol., sangria de 0,125 pol.,
  lombada de páginas x 0,002252 pol. (papel branco, miolo em preto e branco). Sem texto na lombada abaixo de 79 páginas.

Uso: python3 gerar_capa.py <páginas> <logo.svg> <pasta de saída>
"""
import re
import sys
from pathlib import Path

TITULO = "MemQuery"
TITULO2 = "na prática"
SUBTITULO = ["Consultas SQL em memória para .NET,", "com exemplos do eSocial"]
AUTOR = "Marlon Reis"
FUNDO = "#14161C"
DESTAQUE = "#F97316"
TEXTO = "#F5F5F5"
FONTE = "TeX Gyre Heros, Helvetica, Arial, sans-serif"
VERSO = [
    "Filtre, agrupe, junte e totalize coleções .NET com a",
    "semântica do SQL, sem banco de dados.",
    "",
    "Este livro ensina o MemQuery do zero ao uso em produção:",
    "WHERE com lógica de três valores, JOINs, agregações,",
    "funções de janela, CTEs, DML funcional e leitura segura",
    "de XML, JSON e CSV, sempre com os eventos S-1010,",
    "S-1200 e S-1210 do eSocial.",
    "",
    "Todos os exemplos compilam e foram testados.",
]


def logo(svg_logo: str, x: float, y: float, tamanho: float) -> str:
    """A logo (viewBox 128 x 128) posicionada e escalada, sem os metadados."""
    corpo = re.sub(r"<metadata>.*?</metadata>", "", svg_logo, flags=re.S)
    corpo = re.sub(r"^.*?<svg[^>]*>", "", corpo, flags=re.S).replace("</svg>", "")
    corpo = corpo.replace('id="cg"', 'id="cg-logo"').replace("url(#cg)", "url(#cg-logo)")
    return f'<g transform="translate({x:.1f},{y:.1f}) scale({tamanho / 128:.4f})">{corpo}</g>'


def frente(svg_logo: str, x0: float, largura: float, altura: float, u: float) -> str:
    """Conteúdo da frente; u = tamanho de 1 polegada na unidade do desenho."""
    cx = x0 + largura / 2
    partes = [
        f'<rect x="{x0}" y="0" width="{largura}" height="{altura}" fill="{FUNDO}"/>',
        f'<rect x="{x0}" y="{altura * 0.62:.1f}" width="{largura}" height="{u * 0.06:.1f}" fill="{DESTAQUE}"/>',
        logo(svg_logo, cx - u * 1.1, altura * 0.13, u * 2.2),
        f'<text x="{cx}" y="{altura * 0.47:.1f}" text-anchor="middle" font-family="{FONTE}" font-weight="bold" '
        f'font-size="{u * 0.78:.1f}" fill="{TEXTO}">{TITULO}</text>',
        f'<text x="{cx}" y="{altura * 0.47 + u * 0.62:.1f}" text-anchor="middle" font-family="{FONTE}" '
        f'font-size="{u * 0.48:.1f}" fill="{DESTAQUE}">{TITULO2}</text>',
    ]
    for i, linha in enumerate(SUBTITULO):
        partes.append(f'<text x="{cx}" y="{altura * 0.70 + i * u * 0.32:.1f}" text-anchor="middle" '
                      f'font-family="{FONTE}" font-size="{u * 0.22:.1f}" fill="{TEXTO}">{linha}</text>')
    partes.append(f'<text x="{cx}" y="{altura * 0.90:.1f}" text-anchor="middle" font-family="{FONTE}" '
                  f'font-size="{u * 0.3:.1f}" fill="{TEXTO}">{AUTOR}</text>')
    return "\n".join(partes)


def main() -> None:
    paginas, caminho_logo, saida = int(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
    svg_logo = caminho_logo.read_text(encoding="utf-8")
    saida.mkdir(parents=True, exist_ok=True)

    # eBook: 1600 x 2560 px; a "polegada" do desenho é 1600 / 6.
    u = 1600 / 6
    ebook = (f'<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="2560" viewBox="0 0 1600 2560">\n'
             f'{frente(svg_logo, 0, 1600, 2560, u)}\n</svg>\n')
    (saida / "capa-ebook.svg").write_text(ebook, encoding="utf-8")

    # Impresso: unidades em pontos (72 por polegada).
    sangria, lombada = 0.125, paginas * 0.002252
    largura_pol, altura_pol = 2 * sangria + 2 * 6 + lombada, 9 + 2 * sangria
    P = 72
    W, H = largura_pol * P, altura_pol * P
    x_lombada, x_frente = (sangria + 6) * P, (sangria + 6 + lombada) * P
    verso = [f'<rect x="0" y="0" width="{W:.2f}" height="{H:.2f}" fill="{FUNDO}"/>']
    for i, linha in enumerate(VERSO):
        verso.append(f'<text x="{(sangria + 0.75) * P:.1f}" y="{(sangria + 1.5) * P + i * 15:.1f}" '
                     f'font-family="{FONTE}" font-size="10.5" fill="{TEXTO}">{linha}</text>')
    # área do código de barras exigida pelo KDP (2 x 1,2 pol., canto inferior direito do verso), mantida livre
    verso.append(f'<rect x="{(sangria + 6 - 0.25 - 2) * P:.1f}" y="{(sangria + 9 - 0.25 - 1.2) * P:.1f}" '
                 f'width="{2 * P}" height="{1.2 * P:.1f}" fill="#FFFFFF"/>')
    if paginas >= 79:
        verso.append(f'<text transform="translate({x_lombada + lombada * P / 2 + 3.5:.1f},{H / 2:.1f}) rotate(90)" '
                     f'text-anchor="middle" font-family="{FONTE}" font-size="10" fill="{TEXTO}">'
                     f'{TITULO} {TITULO2}  ·  {AUTOR}</text>')
    impresso = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{largura_pol}in" height="{altura_pol}in" '
                f'viewBox="0 0 {W:.2f} {H:.2f}">\n' + "\n".join(verso) + "\n"
                + frente(svg_logo, x_frente, 6 * P + sangria * P, H, P) + "\n</svg>\n")
    (saida / "capa-impresso.svg").write_text(impresso, encoding="utf-8")
    print(f"capa: {paginas} páginas, lombada {lombada:.3f} pol., capa completa {largura_pol:.3f} x {altura_pol:.3f} pol.")


if __name__ == "__main__":
    main()
