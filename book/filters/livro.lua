-- Filtro do livro: o mesmo Markdown gera o PDF (LaTeX) e o EPUB.
--   # Título {.parte}           -> \part no PDF; capítulo de abertura de parte no EPUB
--   ::: mainmatter / apendices  -> \mainmatter, \appendix e \backmatter no PDF (some no EPUB)
--   ::: sumario                 -> \tableofcontents no PDF (o EPUB tem o próprio sumário)
--   ::: creditos                -> página de créditos
--   ::: objetivos / armadilha / dica -> caixas
--   [termo]{.indice}            -> entrada do índice remissivo (PDF)
--   `Codigo` e `SQL`            -> entradas automáticas do índice (PDF)
-- Os marcadores <!-- snippet: id --> e <!-- result: id --> dos testes somem da saída.

local latex = FORMAT:match('latex') ~= nil

local function raw(s) return pandoc.RawBlock('latex', s) end

local function escape(s)
  s = s:gsub('\\', '\\textbackslash{}')
  s = s:gsub('([#$%%&_{}])', '\\%1')
  s = s:gsub('~', '\\textasciitilde{}')
  s = s:gsub('%^', '\\textasciicircum{}')
  -- caracteres especiais do makeindex
  s = s:gsub('([!@|"])', '"%1')
  return s
end

local caixas = { objetivos = 'caixaobjetivos', armadilha = 'caixaarmadilha', dica = 'caixadica' }

function Div(el)
  local c = el.classes
  if c:includes('mainmatter') then
    return latex and { raw('\\mainmatter') } or {}
  elseif c:includes('apendices') then
    return latex and { raw('\\appendix') } or {}
  elseif c:includes('backmatter') then
    return latex and { raw('\\backmatter') } or {}
  elseif c:includes('sumario') then
    return latex and { raw('\\cleardoublepage\\tableofcontents') } or {}
  elseif c:includes('creditos') then
    if latex then
      local out = { raw('\\clearpage\\thispagestyle{empty}\\vspace*{\\fill}{\\small\\setlength{\\parskip}{4pt}') }
      for _, b in ipairs(el.content) do table.insert(out, b) end
      table.insert(out, raw('}'))
      return out
    end
    return el
  end
  for classe, ambiente in pairs(caixas) do
    if c:includes(classe) and latex then
      local out = { raw('\\begin{' .. ambiente .. '}') }
      for _, b in ipairs(el.content) do table.insert(out, b) end
      table.insert(out, raw('\\end{' .. ambiente .. '}'))
      return out
    end
  end
end

local romanos = { 'I', 'II', 'III', 'IV', 'V', 'VI' }
local parte = 0

function Header(el)
  if el.classes:includes('parte') then
    parte = parte + 1
    if latex then
      return raw('\\part{' .. pandoc.utils.stringify(el.content) .. '}')
    end
    table.insert(el.content, 1, pandoc.Str('Parte ' .. romanos[parte] .. ': '))
    return el
  end
end

-- Palavras-chave do SQL que entram no índice sob "SQL" (os demais textos em maiúsculas, como INSS, são dados).
local sql = {}
for p in ([[SELECT FROM WHERE AND OR NOT NULL IN BETWEEN LIKE ILIKE EXISTS ANY ALL JOIN INNER LEFT RIGHT FULL CROSS
  NATURAL USING LATERAL APPLY GROUP BY HAVING ORDER ASC DESC NULLS FIRST LAST OFFSET FETCH TIES LIMIT DISTINCT UNION
  INTERSECT EXCEPT CASE WHEN THEN ELSE END COALESCE NULLIF OVER PARTITION ROWS RANGE GROUPS PRECEDING FOLLOWING
  UNBOUNDED CURRENT ROW EXCLUDE WITH RECURSIVE PIVOT UNPIVOT INSERT UPDATE DELETE MERGE UPSERT RETURNING SUM AVG
  MIN MAX COUNT ROLLUP CUBE GROUPING SETS FILTER TABLESAMPLE UNKNOWN TRUE FALSE IS SIMILAR TO VALUES]]):gmatch('%S+') do
  sql[p] = true
end

local function ehSql(t)
  for p in t:gmatch('[^ ()*,]+') do
    if not sql[p] then return false end
  end
  return true
end

function RawBlock(el)
  if el.format == 'html' and el.text:match('^<!%-%- (%a+): [%w%-]+ %-%->$') then
    return {}
  end
end

function Span(el)
  if el.classes:includes('indice') and latex then
    local termo = pandoc.utils.stringify(el.content)
    local out = el.content
    table.insert(out, pandoc.RawInline('latex', '\\index{' .. escape(termo) .. '}'))
    return out
  end
end

-- Código inline no PDF: \texttt com pontos de quebra depois de . ( , < > = e espaços, para que nomes longos
-- (CardinalityViolationException, WhenNotMatchedBySourceDelete()) não passem da margem nas tabelas e parágrafos.
local escapes = {
  ['\\'] = '\\textbackslash{}', ['{'] = '\\{', ['}'] = '\\}', ['$'] = '\\$', ['&'] = '\\&',
  ['#'] = '\\#', ['^'] = '\\^{}', ['_'] = '\\_', ['%'] = '\\%', ['~'] = '\\textasciitilde{}',
  ['<'] = '\\textless{}', ['>'] = '\\textgreater{}', ['['] = '{[}', [']'] = '{]}', [' '] = '\\ ',
  ["'"] = '\\textquotesingle{}',
}
local quebras = { ['.'] = true, ['('] = true, [','] = true, ['<'] = true, ['>'] = true, ['='] = true, ['_'] = true }

local function codigoLatex(t)
  local partes = {}
  local anterior = ''
  for _, c in utf8.codes(t) do
    local ch = utf8.char(c)
    -- quebra também antes de uma maiúscula que segue uma minúscula (CardinalityViolation|Exception)
    if ch:match('%u') and anterior:match('%l') then partes[#partes + 1] = '\\allowbreak{}' end
    partes[#partes + 1] = escapes[ch] or ch
    if quebras[ch] then partes[#partes + 1] = '\\allowbreak{}' end
    anterior = ch
  end
  return '\\texttt{' .. table.concat(partes) .. '}'
end

function Code(el)
  if not latex then return nil end
  local t = el.text
  local entrada
  if t:match('^[A-Z][A-Z ()*,]*$') and #t >= 2 and ehSql(t) then
    entrada = 'SQL!' .. escape(t) .. '@\\texttt{' .. escape(t) .. '}'
  else
    local nome = t:gsub('%(%)$', '')
    if nome:match('^[A-Z][%w]*%a[%w]*$') or nome:match('^[A-Z][%w]*<[%w, ]+>$') or nome:match('^[A-Z]%w+%.%w+$') then
      local chave = nome:gsub('[<>,]', '')
      entrada = escape(chave) .. '@' .. codigoLatex(nome)
    end
  end
  local codigo = pandoc.RawInline('latex', codigoLatex(t))
  if entrada then
    return { codigo, pandoc.RawInline('latex', '\\index{' .. entrada .. '}') }
  end
  return codigo
end

-- Tabela curta (até 20 linhas, sem legenda): vira tabular, que não se parte entre páginas.
-- O longtable às vezes deixa o cabeçalho repetido sozinho no topo da página seguinte.
function Table(el)
  if not latex then return nil end
  local linhas = 0
  for _, corpo in ipairs(el.bodies) do linhas = linhas + #corpo.body end
  if linhas > 20 or #el.caption.long > 0 then return nil end
  local tex = pandoc.write(pandoc.Pandoc({ el }), 'latex')
  tex = tex:gsub('\\begin{longtable}%[%]', '\\begin{tabular}')
           :gsub('\\end{longtable}', '\\end{tabular}')
           :gsub('\\endhead\n', ''):gsub('\\endfirsthead\n', '')
  local rodape = tex:match('\\bottomrule\\noalign{}\n\\endlastfoot\n')
  if rodape then
    tex = tex:gsub('\\bottomrule\\noalign{}\n\\endlastfoot\n', '')
             :gsub('\\end{tabular}', '\\bottomrule\\noalign{}\n\\end{tabular}')
  end
  return pandoc.RawBlock('latex', '\\begin{tabelacurta}\n' .. tex .. '\n\\end{tabelacurta}')
end
