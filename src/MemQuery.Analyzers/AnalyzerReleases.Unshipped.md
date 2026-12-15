### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
MQ0001 | MemQuery | Warning | Expressão booleana passada como coluna em Where/And/Or
MQ0002 | MemQuery | Warning | Comparação com NULL (EqualTo(null)) é sempre UNKNOWN
MQ0003 | MemQuery | Warning | Resultado de consulta ou DML funcional descartado
MQ0004 | MemQuery | Info | Materialização indireta: use ToSet/ToMap
MQ0005 | MemQuery | Warning | Teste de nulo (string.IsNullOrEmpty) dentro de Satisfies, que nunca recebe NULL
