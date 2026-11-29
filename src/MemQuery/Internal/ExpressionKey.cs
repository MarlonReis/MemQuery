using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace MemQuery.Internal;

/// <summary>
/// Gera uma chave textual que identifica a <b>estrutura</b> de uma árvore de expressão
/// (tipos de nó, membros, tipos e constantes primitivas). Duas árvores com a mesma chave
/// compilam para funções equivalentes.
/// </summary>
internal static class ExpressionKey
{
    /// <summary>Devolve a chave, ou <see langword="null"/> quando a árvore não pode ser cacheada (por exemplo, closures).</summary>
    public static string? TryCreate(LambdaExpression expression)
    {
        var writer = new KeyWriter();
        writer.Visit(expression);
        return writer.Cacheable ? writer.ToString() : null;
    }

    private sealed class KeyWriter : ExpressionVisitor
    {
        private readonly StringBuilder _key = new();
        private readonly Dictionary<ParameterExpression, int> _parameters = [];

        public bool Cacheable { get; private set; } = true;

        public override Expression? Visit(Expression? node)
        {
            if (node is null)
            {
                _key.Append('ø');
                return null;
            }

            _key.Append('(').Append((int)node.NodeType).Append(':');
            AppendType(node.Type);
            var result = base.Visit(node);
            _key.Append(')');
            return result;
        }

        public override string ToString() => _key.ToString();

        protected override Expression VisitLambda<T>(Expression<T> node)
        {
            foreach (var p in node.Parameters)
            {
                _parameters.TryAdd(p, _parameters.Count);
            }

            return base.VisitLambda(node);
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            if (!_parameters.TryGetValue(node, out var index))
            {
                index = _parameters.Count;
                _parameters.Add(node, index);
            }

            _key.Append('p').Append(index);
            return node;
        }

        protected override Expression VisitConstant(ConstantExpression node)
        {
            // Só constantes de valor fixo e comparável entram na chave; objetos (closures) tornam a árvore não cacheável.
            switch (node.Value)
            {
                case null:
                    _key.Append("null");
                    break;
                case string s:
                    _key.Append('"').Append(s.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
                    break;
                case IFormattable f when node.Type.IsPrimitive || node.Type.IsEnum || node.Value is decimal or DateTime or DateTimeOffset or Guid or TimeSpan:
                    _key.Append(f.ToString(null, CultureInfo.InvariantCulture));
                    break;
                case bool b:
                    _key.Append(b ? "true" : "false");
                    break;
                case char c:
                    _key.Append('\'').Append(c).Append('\'');
                    break;
                default:
                    Cacheable = false;
                    break;
            }

            return node;
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            AppendMember(node.Member);
            return base.VisitMember(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            AppendMember(node.Method);
            return base.VisitMethodCall(node);
        }

        protected override Expression VisitUnary(UnaryExpression node)
        {
            if (node.Method is not null)
            {
                AppendMember(node.Method);
            }

            return base.VisitUnary(node);
        }

        protected override Expression VisitBinary(BinaryExpression node)
        {
            if (node.Method is not null)
            {
                AppendMember(node.Method);
            }

            return base.VisitBinary(node);
        }

        protected override Expression VisitNew(NewExpression node)
        {
            if (node.Constructor is not null)
            {
                AppendMember(node.Constructor);
            }

            return base.VisitNew(node);
        }

        protected override Expression VisitTypeBinary(TypeBinaryExpression node)
        {
            AppendType(node.TypeOperand);
            return base.VisitTypeBinary(node);
        }

        protected override Expression VisitExtension(Expression node)
        {
            Cacheable = false;
            return node;
        }

        protected override MemberBinding VisitMemberBinding(MemberBinding node)
        {
            _key.Append('{').Append((int)node.BindingType);
            AppendMember(node.Member);
            var result = base.VisitMemberBinding(node);
            _key.Append('}');
            return result;
        }

        private void AppendMember(MemberInfo member)
        {
            _key.Append('[');
            AppendType(member.DeclaringType);
            _key.Append("::").Append(member.Name);

            // Sobrecargas se distinguem pelos tipos dos parâmetros. MetadataToken não serve: não existe em Native AOT.
            var parameters = member switch
            {
                MethodBase m => m.GetParameters(),
                PropertyInfo p => p.GetIndexParameters(),
                _ => [],
            };
            foreach (var parameter in parameters)
            {
                _key.Append('(');
                AppendType(parameter.ParameterType);
                _key.Append(')');
            }

            if (member is MethodInfo { IsGenericMethod: true } method)
            {
                foreach (var argument in method.GetGenericArguments())
                {
                    _key.Append('<');
                    AppendType(argument);
                    _key.Append('>');
                }
            }

            _key.Append(']');
        }

        private void AppendType(Type? type)
            => _key.Append(type is null ? "?" : type.AssemblyQualifiedName ?? type.FullName ?? type.Name);
    }
}
